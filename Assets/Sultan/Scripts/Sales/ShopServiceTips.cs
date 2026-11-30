using UnityEngine;

public sealed class ShopServiceTips : MonoBehaviour
{
    [SerializeField] private ShopCheckout checkout;
    [SerializeField] private ShopCustomerSpawner spawner;
    [SerializeField] private ShopHours hours;
    [SerializeField, Range(0f, 1f)] private float tipRate = 0.3f;
    [SerializeField, Range(0f, 1f)] private float streakStep = 0.25f;
    [SerializeField, Min(0)] private int streakCap = 4;

    public int Streak { get; private set; }
    public float Multiplier => 1f + streakStep * Mathf.Min(Streak, streakCap);

    private void OnEnable()
    {
        checkout.Pricing += AddTip;
        checkout.Sold += ExtendStreak;
        spawner.CustomerLeft += BreakStreakOnWalkout;
        hours.Closed += ResetStreak;
    }

    private void OnDisable()
    {
        checkout.Pricing -= AddTip;
        checkout.Sold -= ExtendStreak;
        spawner.CustomerLeft -= BreakStreakOnWalkout;
        hours.Closed -= ResetStreak;
    }

    private void AddTip(ShopSale sale) => sale.AddTip(Mathf.RoundToInt(sale.Price * tipRate * sale.Customer.Patience * Multiplier));
    private void ExtendStreak(ShopSale sale) => Streak++;
    private void ResetStreak(ShopHours source) => Streak = source.IsDayOver ? 0 : Streak;

    private void BreakStreakOnWalkout(ShopCustomer customer, ShopDeparture reason)
    {
        if (reason == ShopDeparture.LostPatience) Streak = 0;
    }
}
