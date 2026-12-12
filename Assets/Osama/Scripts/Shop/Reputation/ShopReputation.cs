using System;
using UnityEngine;

// how the village sees the shop, 0..5 stars. Listens to everything that matters (cleaning, upgrades bought in
// the ledger, sales, haggles, customers storming out, forgeries) and works out the score. A better name brings
// customers in more often and makes them willing to pay more. One in the scene, next to the ShopManager.
//
//   ShopReputation.instance.Stars                 -> 0..5 (half steps are what the HUD shows)
//   ShopReputation.SpawnIntervalMultiplier        -> the spawner multiplies its wait by this
//   ShopReputation.PayMultiplier / PatienceBonus  -> what haggling customers can stretch to
//   OnNotice(text, good)                          -> the HUD shows these as a short line
[AddComponentMenu("Shop/Reputation/Shop Reputation")]
[DisallowMultipleComponent]
public class ShopReputation : MonoBehaviour
{
    public static ShopReputation instance { get; private set; }

    [Tooltip("Reputation settings asset: how cleaning, upgrades, sales and angry customers move the score, and what a good name gives back. Uses built-in defaults if empty")]
    [SerializeField] private ReputationSettingsSO settings;

    public ReputationSettingsSO Settings => settings;
    public float Goodwill { get; private set; }
    public float CleanPart { get; private set; }
    public float ComfortPart { get; private set; }
    public float GoodwillPart { get; private set; }
    public float Score { get; private set; }
    public float Score01 => Score / 100f;
    public float Stars => Score / 20f;
    public string Title => settings != null ? settings.TitleFor(Stars) : "";

    public event Action OnChanged;
    public event Action<string, bool> OnNotice;

    private bool dirty;

    // fakes sold without a check: nobody notices at the till, the buyer finds out at home and is back next morning
    private struct Complaint
    {
        public string item;
        public int paid;
        public int tier;
    }
    private readonly System.Collections.Generic.List<Complaint> complaints = new System.Collections.Generic.List<Complaint>();
    private int halfStars = -1;
    private int cleanBand = -1;

    // what other systems read. Neutral when there is no reputation in the scene
    public static float SpawnIntervalMultiplier =>
        instance != null && instance.settings != null
            ? Mathf.Lerp(instance.settings.spawnIntervalAtWorst, instance.settings.spawnIntervalAtBest, instance.Score01)
            : 1f;

    public static float PayMultiplier =>
        instance != null && instance.settings != null
            ? Mathf.Lerp(instance.settings.payMultiplier.x, instance.settings.payMultiplier.y, instance.Score01)
            : 1f;

    public static int PatienceBonus =>
        instance != null && instance.settings != null ? Mathf.FloorToInt(instance.settings.patienceAtBest * instance.Score01 + 0.001f) : 0;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(this);
            return;
        }
        instance = this;

        if (settings == null) settings = ScriptableObject.CreateInstance<ReputationSettingsSO>();
        Goodwill = settings.startGoodwill;
    }

    private void Start()
    {
        MessSpot.OnAnyChanged += MarkDirty;
        ShopUpgrades.OnChanged += HandleUpgrade;
        Customer.AnyLeftUnhappy += HandleUnhappy;
        HaggleGame.Finished += HandleHaggle;
        if (ShopManager.instance != null) ShopManager.instance.OnSaleCompleted += HandleSale;
        if (DayManager.instance != null) DayManager.instance.OnDayChanged += HandleNewDay;

        Recalculate(false);
    }

    private void OnDestroy()
    {
        MessSpot.OnAnyChanged -= MarkDirty;
        ShopUpgrades.OnChanged -= HandleUpgrade;
        Customer.AnyLeftUnhappy -= HandleUnhappy;
        HaggleGame.Finished -= HandleHaggle;
        if (ShopManager.instance != null) ShopManager.instance.OnSaleCompleted -= HandleSale;
        if (DayManager.instance != null) DayManager.instance.OnDayChanged -= HandleNewDay;
        if (instance == this) instance = null;
    }

    // cleaning changes the dirt every frame, so the sum gets worked out once per frame at most
    private void MarkDirty() => dirty = true;

    private void LateUpdate()
    {
        if (!dirty) return;
        dirty = false;
        Recalculate(true);
    }

    // ---------------------------------------------------------------- what happened

    public void AddGoodwill(float amount, string notice = null)
    {
        if (Mathf.Approximately(amount, 0f)) return;
        Goodwill = Mathf.Clamp(Goodwill + amount, 0f, settings.goodwillPoints);
        if (!string.IsNullOrEmpty(notice)) Notice(notice, amount > 0f);
        Recalculate(true);
    }

    private void HandleSale(Customer customer, int total)
    {
        float gain = settings.perSale;
        if (customer != null)
        {
            gain += settings.perExtraItem * Mathf.Max(0, customer.BasketCount - 1);

            // what each item came to of the total, in case the price was haggled
            int shelfSum = 0;
            foreach (ShopItem item in customer.Basket) shelfSum += ShopManager.instance.GetSellPrice(item);

            foreach (ShopItem item in customer.Basket)
            {
                if (item.fake && item.appraisal == Appraisal.Certified)
                {
                    AddGoodwill(settings.soldCertifiedForgery, "Word is out: you sold a fake as genuine");
                }
                else if (item.fake && item.appraisal == Appraisal.None)
                {
                    int share = shelfSum > 0 ? Mathf.RoundToInt(total * (float)ShopManager.instance.GetSellPrice(item) / shelfSum) : 0;
                    complaints.Add(new Complaint
                    {
                        item = item.DisplayName,
                        paid = share,
                        tier = item.Rarity != null ? item.Rarity.tier : 2
                    });
                }
                else if (!item.fake && item.appraisal == Appraisal.Certified)
                {
                    gain += settings.soldCertifiedGenuine;
                }
            }
        }
        AddGoodwill(gain);
    }

    private void HandleUnhappy(Customer customer, Customer.Unhappy why)
    {
        switch (why)
        {
            case Customer.Unhappy.StormedOut: AddGoodwill(settings.stormedOut, "A customer stormed out"); break;
            case Customer.Unhappy.NothingToBuy: AddGoodwill(settings.leftEmptyHanded, "Left empty handed, the shelves had nothing for them"); break;
            case Customer.Unhappy.WaitedTooLong: AddGoodwill(settings.gaveUpWaiting, "Got tired of waiting at the counter"); break;
        }
    }

    private void HandleHaggle(HaggleGame.Outcome outcome)
    {
        if (outcome == HaggleGame.Outcome.Pleased) AddGoodwill(settings.hagglePleased, "A happy customer, they'll tell the others");
        else if (outcome == HaggleGame.Outcome.Fair) AddGoodwill(settings.haggleFair);
    }

    private void HandleUpgrade(ShopUpgradeSO upgrade, int level)
    {
        ShopUpgradeSO.Level l = upgrade.GetLevel(level);
        if (l != null && level > 0) Notice(l.name + "  -  the shop looks better", true);
        Recalculate(true);
    }

    private void HandleNewDay(int day)
    {
        Goodwill = Mathf.Lerp(Goodwill, settings.startGoodwill, settings.nightlyDrift);
        Recalculate(true);
        Comeback();
    }

    // yesterday's buyers of unchecked fakes at the door: their money back, and the village hears about it
    private void Comeback()
    {
        foreach (Complaint c in complaints)
        {
            int refund = 0;
            if (settings.refundFoundForgeries && ShopManager.instance != null)
            {
                refund = Mathf.Min(c.paid, ShopManager.instance.Money);
                if (refund > 0) ShopManager.instance.AddMoney(-refund);
            }
            float loss = settings.soldUncheckedForgery * Mathf.Max(1, c.tier - 1);
            AddGoodwill(loss, "The " + c.item + " you sold was a fake. The buyer is back"
                              + (refund > 0 ? ", refunded " + ShopManager.FormatMoney(refund) : ""));
        }
        complaints.Clear();
    }

    // ---------------------------------------------------------------- the score

    private void Recalculate(bool announce)
    {
        float clean = MessSpot.Cleanliness;
        CleanPart = settings.cleanPoints * clean;
        ComfortPart = settings.comfortPoints * Mathf.Clamp01(ShopUpgrades.TotalPrestige / settings.prestigeForFullComfort);
        GoodwillPart = Mathf.Clamp(Goodwill, 0f, settings.goodwillPoints);
        Score = Mathf.Clamp(CleanPart + ComfortPart + GoodwillPart, 0f, 100f);

        int half = Mathf.FloorToInt(Stars * 2f + 0.0001f);
        if (announce && halfStars >= 0 && half != halfStars)
        {
            bool up = half > halfStars;
            Sfx.Play(up ? settings.starUp : settings.starDown, settings.volume);
            Notice((up ? "Reputation up: " : "Reputation down: ") + Title, up);
        }
        halfStars = half;

        // a nudge every quarter of the way to a spotless shop
        int band = Mathf.FloorToInt(clean * 4f + 0.0001f);
        if (announce && cleanBand >= 0 && band > cleanBand)
            Notice(band >= 4 ? "Not a speck of dust left" : "The shop is getting cleaner", true);
        cleanBand = band;

        OnChanged?.Invoke();
    }

    private void Notice(string text, bool good)
    {
        OnNotice?.Invoke(text, good);
    }
}
