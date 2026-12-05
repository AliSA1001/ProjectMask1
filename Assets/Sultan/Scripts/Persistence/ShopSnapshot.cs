using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[Serializable]
public sealed class ShopSnapshot
{
    private const int CurrentVersion = 6;

    [Serializable]
    private struct Entry
    {
        public string location;
        public string product;
        public int amount;
        public int ammo;
        public float durability;
    }

    [Serializable]
    private struct Visitor
    {
        public int look;
        public string want;
        public int mood;
        public float due;
    }

    [SerializeField] private int version = CurrentVersion;
    [SerializeField] private List<Entry> units = new List<Entry>();
    [SerializeField] private List<Visitor> visitors = new List<Visitor>();
    [SerializeField] private List<string> memoryKeys = new List<string>();
    [SerializeField] private List<float> memoryValues = new List<float>();
    private readonly ShopProductCatalog catalog;

    public ShopSnapshot(ShopProductCatalog catalog) => this.catalog = catalog;

    [field: SerializeField] public int Day { get; set; }
    [field: SerializeField] public float Hour { get; set; }
    [field: SerializeField] public long Money { get; set; }
    [field: SerializeField] public int RegularStage { get; set; }
    [field: SerializeField] public float RegularDue { get; set; }
    [field: SerializeField] public float NextDrop { get; set; }
    public bool IsCurrent => version == CurrentVersion;
    public IEnumerable<ShopUnit> Leftovers => units.Select(ToUnit).Where(unit => !unit.IsEmpty);

    public IEnumerable<(int look, ShopProduct want, int mood, float due)> Visitors => visitors
        .Select(visitor => (visitor.look, want: catalog.TryResolve(visitor.want, out ShopProduct want, out _) ? want : null, visitor.mood, visitor.due))
        .Where(visitor => visitor.want != null);

    public Dictionary<string, float> Memory
    {
        get => memoryKeys.Zip(memoryValues, (key, value) => (key, value)).ToDictionary(note => note.key, note => note.value);
        set
        {
            memoryKeys = value.Keys.ToList();
            memoryValues = value.Values.ToList();
        }
    }

    public void AddVisitor(int look, ShopProduct want, int mood, float due)
    {
        if (catalog.TryGetId(want, out string id)) visitors.Add(new Visitor { look = look, want = id, mood = mood, due = due });
    }

    public IEnumerable<ShopUnit> TakeUnits(string location)
    {
        List<Entry> taken = units.FindAll(entry => entry.location == location);
        units.RemoveAll(entry => entry.location == location);
        return taken.Select(ToUnit).Where(unit => !unit.IsEmpty);
    }

    public void AddUnits(string location, IEnumerable<ShopUnit> source)
    {
        foreach (ShopUnit unit in source)
        {
            if (!catalog.TryGetId(unit.Product, out string id))
            {
                Debug.LogError($"{unit.Product} has no catalog id, so it was left out of the save.");
                continue;
            }

            units.Add(new Entry
            {
                location = location,
                product = id,
                amount = unit.Stock.Amount,
                ammo = unit.Stock.Ammo,
                durability = unit.Stock.Durability
            });
        }
    }

    private ShopUnit ToUnit(Entry entry)
    {
        catalog.TryResolve(entry.product, out ShopProduct product, out ItemSO item);
        return entry.amount == 0
            ? ShopUnit.Loose(product)
            : ShopUnit.Tracked(product, new InventoryStack(item, entry.amount, entry.ammo, entry.durability));
    }
}
