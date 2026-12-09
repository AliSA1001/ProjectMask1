using System.Collections.Generic;
using UnityEngine;

public sealed class ShopItemLink : MonoBehaviour, IShopPersistent
{
    private const string SaveKey = "bench";

    [SerializeField] private ShopProductCatalog catalog;

    private readonly List<ShopUnit> parked = new List<ShopUnit>();

    public static ShopItemLink Current { get; private set; }

    private static PlayerCarry Hands => PlayerCarry.instance;

    public bool IsFull => Hands == null || Hands.IsFull;
    public ShopUnit Selected => Hands != null && Hands.HasSelected ? ToUnit(Hands.Selected, out _) : default;

    private void OnEnable() => Current = this;
    private void OnDisable() => Current = null;

    public bool Accepts(ShopUnit unit) => catalog.FindOf(unit.Product) != null;

    public void Hold(ShopUnit unit)
    {
        if (!Hands.TryAdd(new ShopItem(catalog.FindOf(unit.Product), unit.Wear, unit.Fake, unit.Appraisal, unit.Cleaned))) return;
        if (!unit.Found) parked.Add(unit);
    }

    public ShopUnit TakeSelected()
    {
        ShopUnit unit = ToUnit(Hands.TakeSelected(), out int own);
        if (own >= 0) parked.RemoveAt(own);
        return unit;
    }

    public void Capture(ShopSnapshot snapshot) => snapshot.AddUnits(SaveKey, parked);

    public void Restore(ShopSnapshot snapshot)
    {
        parked.Clear();
        parked.AddRange(snapshot.TakeUnits(SaveKey));
    }

    private ShopUnit ToUnit(ShopItem item, out int own)
    {
        own = -1;
        if (!catalog.TryMatch(item.product, out ShopProduct product)) return default;

        own = item.fake ? -1 : parked.FindIndex(unit => unit.Product == product && unit.Wear == item.condition);
        if (own < 0) return ShopUnit.Of(product, default, 0, item.Condition, item.cleaned, item.appraisal, item.fake, true);

        ShopUnit was = parked[own];
        return item.IsSpotless
            ? ShopUnit.Of(product, was.Stock, 0, null, 0, item.appraisal, false, false)
            : ShopUnit.Of(product, was.Stock, was.Days, item.condition, item.cleaned, item.appraisal, false, false);
    }
}
