using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// money, what the player is carrying, open/closed and a little "+$17" when a sale goes through.
// All fields are optional, leave one empty and it gets skipped
[AddComponentMenu("Shop/UI/Shop HUD")]
public class ShopHUD : MonoBehaviour
{
    [Header("Parts (set up by the Tools > Shop builders)")]
    [Tooltip("Text that shows the player's money. Rolls to the new value and flashes green (money in) or red (money out)")]
    [SerializeField] private TMP_Text moneyText;
    [Tooltip("Text that lists what the player is carrying and which item gets placed next")]
    [SerializeField] private TMP_Text carryText;
    [Tooltip("Text that shows OPEN or CLOSED")]
    [SerializeField] private TMP_Text shopStateText;
    [Tooltip("Text that pops up \"+$17  Customer\" when a sale goes through")]
    [SerializeField] private TMP_Text saleText;
    [Header("Timing")]
    [Tooltip("Seconds the sale popup stays on screen")]
    [SerializeField, Min(0f)] private float salePopupTime = 2.5f;

    [Header("Reputation (optional)")]
    [Tooltip("five Filled images, one per star, filled left to right")]
    [SerializeField] private Image[] starFills;
    [Tooltip("Text that shows the shop's reputation title for its current stars")]
    [SerializeField] private TMP_Text reputationTitle;
    [Tooltip("one short line when something changes the shop's name (a customer stormed out, the shop got cleaner)")]
    [SerializeField] private TMP_Text noticeText;
    [Tooltip("Seconds each notice line stays on screen. It fades in fast and fades out slowly")]
    [SerializeField, Min(0f)] private float noticeTime = 3.2f;
    [Tooltip("Colour of a notice line with good news")]
    [SerializeField] private Color goodNotice = new Color(0.93f, 0.86f, 0.66f);
    [Tooltip("Colour of a notice line with bad news")]
    [SerializeField] private Color badNotice = new Color(0.9f, 0.45f, 0.36f);

    [Header("Stepping aside")]
    [Tooltip("faded out while the bench, the appraisal desk or the lockbox is open, so they do not peek out from under its cards")]
    [SerializeField] private GameObject[] hideAtStations;
    [Tooltip("How fast those objects fade out and back in. 6 = a full fade in about 0.17 seconds. Higher = faster")]
    [SerializeField, Min(0f)] private float fadeSpeed = 6f;

    private Coroutine saleRoutine;
    private CanvasGroup[] stepAside;
    private float shown = 1f;
    private readonly Queue<(string text, bool good)> notices = new Queue<(string, bool)>();
    private Coroutine noticeRoutine;

    private void Start()
    {
        if (ShopManager.instance != null)
        {
            ShopManager.instance.OnMoneyChanged += UpdateMoney;
            ShopManager.instance.OnOpenChanged += UpdateShopState;
            ShopManager.instance.OnSaleCompleted += ShowSale;
            UpdateMoney(ShopManager.instance.Money);
            UpdateShopState(ShopManager.instance.IsOpen);
        }

        if (PlayerCarry.instance != null)
            PlayerCarry.instance.OnChanged += UpdateCarry;

        if (ShopReputation.instance != null)
        {
            ShopReputation.instance.OnChanged += UpdateReputation;
            ShopReputation.instance.OnNotice += QueueNotice;
        }

        if (saleText != null) saleText.gameObject.SetActive(false);
        if (noticeText != null) noticeText.gameObject.SetActive(false);
        UpdateCarry();
        UpdateReputation();

        if (hideAtStations != null)
        {
            stepAside = new CanvasGroup[hideAtStations.Length];
            for (int i = 0; i < hideAtStations.Length; i++)
            {
                if (hideAtStations[i] == null) continue;
                CanvasGroup g = hideAtStations[i].GetComponent<CanvasGroup>();
                if (g == null) g = hideAtStations[i].AddComponent<CanvasGroup>();
                stepAside[i] = g;
            }
        }
    }

    private void LateUpdate()
    {
        RollMoney();
        if (stepAside == null) return;
        float target = StationView.AnyOpen ? 0f : 1f;
        if (Mathf.Approximately(shown, target)) return;
        shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * fadeSpeed);
        foreach (CanvasGroup g in stepAside)
            if (g != null) g.alpha = shown;
    }

    private void OnDestroy()
    {
        if (ShopManager.instance != null)
        {
            ShopManager.instance.OnMoneyChanged -= UpdateMoney;
            ShopManager.instance.OnOpenChanged -= UpdateShopState;
            ShopManager.instance.OnSaleCompleted -= ShowSale;
        }
        if (PlayerCarry.instance != null) PlayerCarry.instance.OnChanged -= UpdateCarry;
        if (ShopReputation.instance != null)
        {
            ShopReputation.instance.OnChanged -= UpdateReputation;
            ShopReputation.instance.OnNotice -= QueueNotice;
        }
    }

    // ---------- reputation ----------

    private void UpdateReputation()
    {
        ShopReputation rep = ShopReputation.instance;
        float stars = rep != null ? rep.Stars : 0f;

        if (starFills != null)
        {
            // shown in half stars, like the ledger
            float half = Mathf.Floor(stars * 2f + 0.0001f) * 0.5f;
            for (int i = 0; i < starFills.Length; i++)
                if (starFills[i] != null) starFills[i].fillAmount = Mathf.Clamp01(half - i);
        }

        if (reputationTitle != null) reputationTitle.text = rep != null ? rep.Title : "";
    }

    private void QueueNotice(string text, bool good)
    {
        if (noticeText == null || string.IsNullOrEmpty(text)) return;
        // the same line twice in a row is just noise
        foreach (var n in notices) if (n.text == text) return;
        notices.Enqueue((text, good));
        if (noticeRoutine == null) noticeRoutine = StartCoroutine(ShowNotices());
    }

    private IEnumerator ShowNotices()
    {
        while (notices.Count > 0)
        {
            var (text, good) = notices.Dequeue();
            noticeText.text = text;
            noticeText.gameObject.SetActive(true);

            Color c = good ? goodNotice : badNotice;
            for (float t = 0f; t < noticeTime; t += Time.unscaledDeltaTime)
            {
                // quick fade in, slow fade out
                float a = Mathf.Min(Mathf.Clamp01(t / 0.25f), Mathf.Clamp01((noticeTime - t) / 0.8f));
                c.a = a;
                noticeText.color = c;
                yield return null;
            }
        }
        noticeText.gameObject.SetActive(false);
        noticeRoutine = null;
    }

    // the number rolls to its new value instead of jumping, and glows green for money in, red for money out
    private float shownMoney = -1f;
    private int targetMoney;
    private float moneyFlash;
    private bool moneyUp;
    private Color moneyColour;
    private bool moneyColourKnown;

    private void UpdateMoney(int money)
    {
        if (moneyText == null) return;
        if (!moneyColourKnown)
        {
            moneyColour = moneyText.color;
            moneyColourKnown = true;
        }
        if (shownMoney < 0f)
        {
            shownMoney = money;
            moneyText.text = ShopManager.FormatMoney(money);
        }
        else if (money != targetMoney)
        {
            moneyUp = money > targetMoney;
            moneyFlash = 1f;
        }
        targetMoney = money;
    }

    private void RollMoney()
    {
        if (moneyText == null || shownMoney < 0f) return;
        if (!Mathf.Approximately(shownMoney, targetMoney))
        {
            // fast for big sums, never longer than about half a second
            float speed = Mathf.Max(8f, Mathf.Abs(targetMoney - shownMoney) * 3.5f);
            shownMoney = Mathf.MoveTowards(shownMoney, targetMoney, speed * Time.unscaledDeltaTime);
            moneyText.text = ShopManager.FormatMoney(Mathf.RoundToInt(shownMoney));
        }
        if (moneyFlash > 0f)
        {
            moneyFlash = Mathf.Max(0f, moneyFlash - Time.unscaledDeltaTime * 1.4f);
            Color hit = moneyUp ? new Color(0.62f, 0.9f, 0.5f) : new Color(0.95f, 0.45f, 0.35f);
            moneyText.color = Color.Lerp(moneyColour, hit, moneyFlash * moneyFlash);
            moneyText.rectTransform.localScale = Vector3.one * (1f + 0.12f * moneyFlash * moneyFlash);
        }
    }

    private void UpdateShopState(bool open)
    {
        if (shopStateText != null) shopStateText.text = open ? "OPEN" : "CLOSED";
    }

    private void ShowSale(Customer customer, int total)
    {
        if (saleText == null) return;

        string who = customer != null && customer.Type != null ? customer.Type.displayName : "Customer";
        saleText.text = $"+{ShopManager.FormatMoney(total)}   {who}";
        saleText.gameObject.SetActive(true);

        if (saleRoutine != null) StopCoroutine(saleRoutine);
        saleRoutine = StartCoroutine(HideSaleLater());
    }

    private IEnumerator HideSaleLater()
    {
        yield return new WaitForSeconds(salePopupTime);
        saleText.gameObject.SetActive(false);
        saleRoutine = null;
    }

    private void UpdateCarry()
    {
        if (carryText == null) return;

        PlayerCarry carry = PlayerCarry.instance;
        if (carry == null || carry.IsEmpty)
        {
            carryText.text = "Hands: empty";
            return;
        }

        // group the same items together: "Old Jar x2, Pistol Ammo". A dirty jar and a clean jar
        // are different items, they sell for different money, so they get their own entry
        List<ShopItem> order = new List<ShopItem>();
        List<int> counts = new List<int>();
        foreach (ShopItem item in carry.Items)
        {
            int at = order.FindIndex(o => o.StacksWith(item));
            if (at >= 0) counts[at]++;
            else
            {
                order.Add(item);
                counts.Add(1);
            }
        }

        List<string> parts = new List<string>();
        for (int i = 0; i < order.Count; i++)
            parts.Add(counts[i] > 1 ? Name(order[i]) + " x" + counts[i] : Name(order[i]));

        carryText.text = $"Hands ({carry.Count}/{carry.Capacity}): {string.Join(", ", parts)}\nNext to place: {Name(carry.Selected)}";
    }

    // the name in its rarity colour, so a Legendary in your hands stands out. Two jars that differ only in how
    // well they were cleaned or what the desk said get a small tag each, or the list would read "Old Jar, Old Jar"
    private static string Name(ShopItem item)
    {
        RaritySO rarity = ShopManager.instance != null ? ShopManager.instance.Settings.RarityOf(item.product) : item.Rarity;
        string name = rarity != null ? rarity.Coloured(item.DisplayName) : item.DisplayName;
        if (item.IsCleaned) name += " <size=80%><color=#a9c98f>" + (item.cleaned >= 100 ? "spotless" : item.cleaned + "%") + "</color></size>";
        if (item.IsAppraised) name += " <size=80%>" + item.AppraisalLabel + "</size>";
        return name;
    }
}
