public readonly struct ShopUnit
{
    private ShopUnit(ShopProduct product, InventoryStack stock)
    {
        Product = product;
        Stock = stock;
    }

    public ShopProduct Product { get; }
    public InventoryStack Stock { get; }
    public bool IsEmpty => Product == null;
    public bool IsTracked => !Stock.IsEmpty;
    public int Price => Product.Price;
    public string Name => Product.DisplayName;

    public static ShopUnit Loose(ShopProduct product) => new ShopUnit(product, default);

    public static ShopUnit Tracked(ShopProduct product, InventoryStack stock) =>
        product == null || stock.IsEmpty ? default : new ShopUnit(product, stock.WithAmount(1));
}
