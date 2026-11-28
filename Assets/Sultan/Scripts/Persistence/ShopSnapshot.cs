using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[Serializable]
public sealed class ShopSnapshot
{
    private const int CurrentVersion = 3;

    [Serializable]
    private struct Entry
    {
        public string location;
        public string product;
        public int amount;
        public int ammo;
        public float durability;
    }

    [SerializeField] private int version = CurrentVersion;
    [SerializeField] private List<Entry> stocks = new List<Entry>();
    [SerializeField] private List<Entry> units = new List<Entry>();
    private readonly ShopProductCatalog catalog;

    public ShopSnapshot(ShopProductCatalog catalog) => this.catalog = catalog;

    [field: SerializeField] public int Shift { get; set; }
    [field: SerializeField] public ShopRecords Records { get; set; } = new ShopRecords();
    public bool IsCurrent => version == CurrentVersion;
    public IEnumerable<ShopUnit> Leftovers => units.Select(ToUnit).Where(unit => !unit.IsEmpty);

    public IEnumerable<InventoryStack> TakeStocks(string location) => Take(stocks, location).Select(ToStack).Where(stack => !stack.IsEmpty);
    public IEnumerable<ShopUnit> TakeUnits(string location) => Take(units, location).Select(ToUnit).Where(unit => !unit.IsEmpty);

    public void AddStocks(string location, IEnumerable<InventoryStack> source)
    {
        foreach (InventoryStack stack in source)
            if (catalog.TryGetProduct(stack.Item, out ShopProduct product))
                Add(stocks, location, product, stack);
    }

    public void AddUnits(string location, IEnumerable<ShopUnit> source)
    {
        foreach (ShopUnit unit in source)
            Add(units, location, unit.Product, unit.Stock);
    }

    private void Add(List<Entry> target, string location, ShopProduct product, InventoryStack stack)
    {
        if (!catalog.TryGetId(product, out string id))
        {
            Debug.LogError($"{product} has no catalog id, so it was left out of the save.");
            return;
        }

        target.Add(new Entry
        {
            location = location,
            product = id,
            amount = stack.Amount,
            ammo = stack.Ammo,
            durability = stack.Durability
        });
    }

    private static List<Entry> Take(List<Entry> source, string location)
    {
        List<Entry> taken = source.FindAll(entry => entry.location == location);
        source.RemoveAll(entry => entry.location == location);
        return taken;
    }

    private InventoryStack ToStack(Entry entry)
    {
        catalog.TryResolve(entry.product, out _, out ItemSO item);
        return new InventoryStack(item, entry.amount, entry.ammo, entry.durability);
    }

    private ShopUnit ToUnit(Entry entry)
    {
        catalog.TryResolve(entry.product, out ShopProduct product, out _);
        return entry.amount == 0 ? ShopUnit.Loose(product) : ShopUnit.Tracked(product, ToStack(entry));
    }
}
