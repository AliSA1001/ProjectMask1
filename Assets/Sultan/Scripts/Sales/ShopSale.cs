public sealed class ShopSale
{
    public ShopSale(ShopCustomer customer, ShopUnit unit)
    {
        Customer = customer;
        Unit = unit;
    }

    public ShopCustomer Customer { get; }
    public ShopUnit Unit { get; }
    public int Price => Unit.Price;
    public int Tip { get; private set; }
    public int Total => Price + Tip;

    public void AddTip(int amount) => Tip += amount;
}
