using System.Collections.Generic;
using System.Linq;

public sealed class ShopStock
{
    private readonly List<ShopUnit> units = new List<ShopUnit>();
    private readonly int capacity;
    private ShopProduct selected;

    public ShopStock(int capacity = int.MaxValue) => this.capacity = capacity;

    public IReadOnlyList<ShopUnit> Units => units;
    public int Count => units.Count;
    public int Capacity => capacity;
    public bool IsFull => units.Count >= capacity;
    public IEnumerable<ShopProduct> Products => units.Select(unit => unit.Product).Distinct();
    public bool IsMixed => Products.Skip(1).Any();
    public ShopUnit Next => units.Count == 0 ? default : units[NextIndex];

    private int NextIndex
    {
        get
        {
            int index = units.FindLastIndex(unit => unit.Product == selected);
            return index >= 0 ? index : units.Count - 1;
        }
    }

    public int CountOf(ShopProduct product) => units.Count(unit => unit.Product == product);

    public bool TryAdd(ShopUnit unit)
    {
        if (unit.IsEmpty || IsFull) return false;

        units.Add(unit);
        return true;
    }

    public ShopUnit TakeNext()
    {
        if (units.Count == 0) return default;

        int index = NextIndex;
        ShopUnit next = units[index];
        units.RemoveAt(index);
        selected = next.Product;
        return next;
    }

    public bool TrySelect(ShopProduct product)
    {
        if (CountOf(product) == 0) return false;

        selected = product;
        return true;
    }

    public void SelectNext()
    {
        List<ShopProduct> products = Products.ToList();
        if (products.Count > 1) selected = products[(products.IndexOf(Next.Product) + 1) % products.Count];
    }

    public void Replace(IEnumerable<ShopUnit> source)
    {
        units.Clear();
        units.AddRange(source.Where(unit => !unit.IsEmpty));
    }
}
