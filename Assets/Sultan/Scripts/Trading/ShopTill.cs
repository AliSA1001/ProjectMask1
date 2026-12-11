using UnityEngine;

public sealed class ShopTill : MonoBehaviour, IShopPersistent
{
    [SerializeField] private ShopCheckout checkout;
    [SerializeField, Min(0)] private int startingMoney = 10;

    public long Balance { get; private set; }

    private void Awake() => Balance = startingMoney;
    private void OnEnable() => checkout.Sold += Deposit;
    private void OnDisable() => checkout.Sold -= Deposit;

    public void Capture(ShopSnapshot snapshot) => snapshot.Money = Balance;
    public void Restore(ShopSnapshot snapshot) => Balance = snapshot.Money;
    public void Add(long amount) => Balance += amount;

    public bool TrySpend(int amount)
    {
        if (amount > Balance) return false;

        Balance -= amount;
        return true;
    }

    private void Deposit(ShopSale sale) => Balance += sale.Total;
}
