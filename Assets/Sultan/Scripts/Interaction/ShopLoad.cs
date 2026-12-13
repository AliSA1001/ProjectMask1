using System.Collections.Generic;

public sealed class ShopLoad : IShopCarrier
{
    private readonly string title;
    private readonly ShopStock stock;

    public ShopLoad(string title, int capacity)
    {
        this.title = title;
        stock = new ShopStock(capacity);
    }

    public IReadOnlyList<ShopUnit> Units => stock.Units;
    public IEnumerable<ShopProduct> Products => stock.Products;
    public ShopUnit Next => stock.Next;
    public bool IsFull => stock.IsFull;
    public bool IsEmpty => stock.Count == 0;

    public void Hold(ShopUnit unit) => stock.TryAdd(unit);
    public ShopUnit TakeNext() => stock.TakeNext();
    public bool Has(ShopProduct product) => stock.CountOf(product) > 0;
    public bool TrySelect(ShopProduct product) => stock.TrySelect(product);
    public void Restore(IEnumerable<ShopUnit> units) => stock.Replace(units);

    public void DescribeLoad(ShopPrompt status)
    {
        status.SetTitle($"{title}   {stock.Count}/{stock.Capacity}")
            .AddLine(IsEmpty ? "Empty" : $"Next: {ShopText.Label(Next)}   x{stock.CountOf(Next.Product)}");
        if (stock.IsMixed) status.Offer(ShopVerb.Cycle, "Next item", stock.SelectNext);
    }
}
