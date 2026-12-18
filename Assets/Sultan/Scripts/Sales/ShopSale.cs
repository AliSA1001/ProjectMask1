public sealed class ShopSale
{
    public ShopSale(ShopCustomer customer, ShopUnit unit, int agreed = 0)
    {
        Customer = customer;
        Unit = unit;
        Price = agreed > 0 ? agreed : unit.Price;
    }

    public ShopCustomer Customer { get; }
    public ShopUnit Unit { get; }
    public int Price { get; }
    public int Tip { get; private set; }
    public int Total => Price + Tip;

    public void AddTip(int amount) => Tip += amount;
}
