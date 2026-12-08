using UnityEngine;

[DefaultExecutionOrder(-99)]
public sealed class ShopManagerLink : MonoBehaviour
{
    [SerializeField] private ShopHours hours;
    [SerializeField] private ShopTill till;
    [SerializeField] private ShopCheckout checkout;

    private int mirrored;

    private static ShopManager Shop => ShopManager.instance;

    private void OnEnable() => checkout.Sold += Report;
    private void OnDisable() => checkout.Sold -= Report;
    private void Start()
    {
        mirrored = Shop.Money;
        LateUpdate();
    }

    private void LateUpdate()
    {
        till.Add(Shop.Money - mirrored);
        Shop.AddMoney((int)till.Balance - Shop.Money);
        mirrored = Shop.Money;
        Shop.SetOpen(hours.IsOpen);
    }

    private void Report(ShopSale sale)
    {
        mirrored += sale.Total;
        Shop.CompleteSale(null, sale.Total);
    }
}
