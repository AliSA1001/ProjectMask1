using TMPro;
using UnityEngine;

public sealed class ShopStatusView : MonoBehaviour
{
    [SerializeField] private ShopHours hours;
    [SerializeField] private ShopTill till;
    [SerializeField] private ShopServiceTips tips;
    [SerializeField] private TMP_Text moneyText;
    [SerializeField] private TMP_Text clockText;
    [SerializeField] private TMP_Text streakText;
    [SerializeField, Min(1f)] private float countUpSpeed = 6f;

    private float shownMoney;
    private long countedMoney = -1;

    private void LateUpdate()
    {
        CountMoney();
        clockText.text = $"{(hours.IsOpen ? "Open" : "Closed")}   {ShopText.Clock(hours.Hour)}";
        streakText.text = tips.Streak > 1 ? $"Service x{tips.Multiplier:0.##}" : "Serve fast for tips";
    }

    private void CountMoney()
    {
        long money = till.Balance;
        shownMoney = Mathf.MoveTowards(shownMoney, money, Mathf.Max(1f, Mathf.Abs(money - shownMoney) * countUpSpeed) * Time.deltaTime);
        long rounded = (long)Mathf.Round(shownMoney);
        if (rounded == countedMoney) return;

        countedMoney = rounded;
        moneyText.text = ShopText.Money(rounded);
    }
}
