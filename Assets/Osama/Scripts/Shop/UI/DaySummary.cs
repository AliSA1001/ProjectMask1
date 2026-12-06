using System.Text;
using TMPro;
using UnityEngine;

// the day's books: keeps count while the shop is open (sales, takings, the best sale, who left unhappy, what the
// bench and the desk did) and lays a paper card on the screen when the shop closes for the night
[AddComponentMenu("Shop/UI/Day Summary")]
public class DaySummary : MonoBehaviour
{
    [Header("Parts (set up by the Tools > Shop builders)")]
    [Tooltip("Canvas group of the paper card. Faded in when the shop closes, faded out while a station is open")]
    [SerializeField] private CanvasGroup card;
    [Tooltip("Text for the \"DAY 3 · CLOSING THE BOOKS\" heading")]
    [SerializeField] private TMP_Text title;
    [Tooltip("Text for the list of the day's numbers (customers, takings, best sale...)")]
    [SerializeField] private TMP_Text body;
    [Tooltip("Text for the \"The shop opens again at 8:00\" line")]
    [SerializeField] private TMP_Text footer;
    [Tooltip("Sound played when the card comes up. Optional")]
    [SerializeField] private AudioClip openSound;
    [Header("Timing")]
    [Tooltip("seconds the card stays before it fades")]
    [SerializeField, Min(0f)] private float showFor = 14f;

    private bool counting;
    private int countedDay = int.MinValue;
    private int customers, items, takings, unhappy, cleaned, certified, caught, wrongCalls;
    private string bestName;
    private int bestPrice;
    private int moneyAtOpen;
    private float starsAtOpen;
    private float visibleUntil;
    private float alpha;

    private static readonly Color Ink = new Color(0.25f, 0.18f, 0.12f);

    private void Start()
    {
        if (card != null) card.alpha = 0f;
        if (ShopManager.instance != null)
        {
            ShopManager.instance.OnSaleCompleted += Sale;
            ShopManager.instance.OnOpenChanged += OpenChanged;
            if (ShopManager.instance.IsOpen) BeginDay();
        }
        Customer.AnyLeftUnhappy += Unhappy;
        AppraisalStation.Judged += Judged;
        CleaningStation.Cleaned += WasCleaned;
    }

    private void OnDestroy()
    {
        if (ShopManager.instance != null)
        {
            ShopManager.instance.OnSaleCompleted -= Sale;
            ShopManager.instance.OnOpenChanged -= OpenChanged;
        }
        Customer.AnyLeftUnhappy -= Unhappy;
        AppraisalStation.Judged -= Judged;
        CleaningStation.Cleaned -= WasCleaned;
    }

    // ---------- keeping count

    private void BeginDay()
    {
        counting = true;
        customers = items = takings = unhappy = cleaned = certified = caught = wrongCalls = 0;
        bestName = null;
        bestPrice = 0;
        moneyAtOpen = ShopManager.instance != null ? ShopManager.instance.Money : 0;
        starsAtOpen = ShopReputation.instance != null ? ShopReputation.instance.Stars : 0f;
    }

    // the shop can be shut for a while and opened again the same day: keep counting the whole day,
    // the card shows the day so far each time it closes
    private void OpenChanged(bool open)
    {
        int day = DayManager.instance != null ? DayManager.instance.Day : -1;
        if (open)
        {
            if (day != countedDay || day < 0) BeginDay();
            counting = true;
            countedDay = day;
        }
        else if (counting) Show();
    }

    private void Sale(Customer who, int total)
    {
        customers++;
        takings += total;
        if (who == null) return;
        items += who.BasketCount;
        // what each item really fetched: its share of what was paid, haggling included
        int shelfSum = 0;
        foreach (ShopItem item in who.Basket) shelfSum += ShopManager.instance.GetSellPrice(item);
        foreach (ShopItem item in who.Basket)
        {
            int price = shelfSum > 0 ? Mathf.RoundToInt(total * (float)ShopManager.instance.GetSellPrice(item) / shelfSum) : 0;
            if (price <= bestPrice) continue;
            bestPrice = price;
            bestName = item.DisplayName;
        }
    }

    private void Unhappy(Customer who, Customer.Unhappy why) => unhappy++;

    private void WasCleaned(int percent) => cleaned++;

    private void Judged(Appraisal result)
    {
        if (result == Appraisal.Certified) certified++;
        else if (result == Appraisal.Forgery) caught++;
        else if (result == Appraisal.Doubtful) wrongCalls++;
    }

    // ---------- the card

    public void Show()
    {
        counting = false;
        if (card == null) return;

        int day = DayManager.instance != null ? DayManager.instance.Day : 1;
        if (title != null) title.text = "DAY " + day + "  ·  CLOSING THE BOOKS";

        var sb = new StringBuilder();
        Row(sb, "Customers served", customers.ToString());
        Row(sb, "Items sold", items.ToString());
        Row(sb, "Takings", ShopManager.FormatMoney(takings));
        if (bestName != null) Row(sb, "Best sale", bestName + "  " + ShopManager.FormatMoney(bestPrice));
        if (unhappy > 0) Row(sb, "Left unhappy", "<color=#8a2a18>" + unhappy + "</color>");
        if (cleaned > 0) Row(sb, "Cleaned at the bench", cleaned + (cleaned == 1 ? " item" : " items"));
        if (certified + caught + wrongCalls > 0)
        {
            string desk = "";
            if (certified > 0) desk += certified + " genuine";
            if (caught > 0) desk += (desk.Length > 0 ? ", " : "") + caught + " fake caught";
            if (wrongCalls > 0) desk += (desk.Length > 0 ? ", " : "") + "<color=#8a2a18>" + wrongCalls + " wrong</color>";
            Row(sb, "Appraised", desk);
        }
        int net = (ShopManager.instance != null ? ShopManager.instance.Money : 0) - moneyAtOpen;
        Row(sb, "Money today", (net >= 0 ? "<color=#3d6b2a>+" : "<color=#8a2a18>-") + ShopManager.FormatMoney(Mathf.Abs(net)) + "</color>");
        if (ShopReputation.instance != null)
        {
            float stars = ShopReputation.instance.Stars;
            float change = Mathf.Round((stars - starsAtOpen) * 10f) / 10f;
            string arrow = change > 0.05f ? "  <color=#3d6b2a>up</color>" : change < -0.05f ? "  <color=#8a2a18>down</color>" : "";
            Row(sb, "Name in the village", (Mathf.Floor(stars * 2f) / 2f).ToString("0.#") + " stars, " + ShopReputation.instance.Title + arrow);
        }
        if (body != null) body.text = sb.ToString().TrimEnd();

        int opens = DayManager.instance != null && DayManager.instance.Settings != null ? Mathf.RoundToInt(DayManager.instance.Settings.wakeUpHour) : 8;
        if (footer != null) footer.text = "The shop opens again at " + opens + ":00";

        if (openSound != null) Sfx.Play(openSound, 0.6f);
        visibleUntil = Time.time + showFor;
    }

    private static void Row(StringBuilder sb, string label, string value)
    {
        sb.Append(label).Append("<pos=56%>").Append(value).Append('\n');
    }

    private void LateUpdate()
    {
        if (card == null) return;
        // a station takes the whole screen: the card steps aside
        float target = Time.time < visibleUntil && !StationView.AnyOpen ? 1f : 0f;
        alpha = Mathf.MoveTowards(alpha, target, Time.unscaledDeltaTime * (target > alpha ? 2.5f : 1.2f));
        card.alpha = alpha;
        card.transform.localScale = Vector3.one * (0.96f + 0.04f * alpha);
    }
}
