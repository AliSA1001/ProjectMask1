using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[Serializable]
public sealed class ShopSnapshot
{
    private const int CurrentVersion = 7;

    [Serializable]
    private struct Entry
    {
        public string location;
        public string product;
        public int amount;
        public int ammo;
        public float durability;
        public int days;
        public string wear;
        public int cleaned;
        public Appraisal appraisal;
        public bool fake;
        public Vector3 position;
        public Quaternion rotation;
    }

    [Serializable]
    private struct Visitor
    {
        public int look;
        public string want;
        public int mood;
        public float due;
    }

    [Serializable]
    private struct Level
    {
        public string name;
        public int level;
    }

    [Serializable]
    public struct Amount
    {
        public string place;
        public float value;
    }

    [Serializable]
    public struct Spot
    {
        public string place;
        public Vector3 position;
        public Quaternion rotation;
    }

    [Serializable]
    public struct Complaint
    {
        public string item;
        public int paid;
        public int tier;
    }

    [SerializeField] private int version = CurrentVersion;
    [SerializeField] private List<Entry> units = new List<Entry>();
    [SerializeField] private List<Visitor> visitors = new List<Visitor>();
    [SerializeField] private List<string> memoryKeys = new List<string>();
    [SerializeField] private List<float> memoryValues = new List<float>();
    [SerializeField] private List<Level> shelves = new List<Level>();
    [SerializeField] private List<Level> upgrades = new List<Level>();
    [SerializeField] private List<Level> racks = new List<Level>();
    private readonly ShopProductCatalog catalog;

    public ShopSnapshot(ShopProductCatalog catalog) => this.catalog = catalog;

    [field: SerializeField] public int Day { get; set; }
    [field: SerializeField] public float Hour { get; set; }
    [field: SerializeField] public long Money { get; set; }
    [field: SerializeField] public int RegularStage { get; set; }
    [field: SerializeField] public float RegularDue { get; set; }
    [field: SerializeField] public float NextDrop { get; set; }
    [field: SerializeField] public float Goodwill { get; set; } = -1f;
    [field: SerializeField] public List<Amount> Dust { get; set; } = new List<Amount>();
    [field: SerializeField] public List<string> TakenPickups { get; set; } = new List<string>();
    [field: SerializeField] public List<Spot> Strewn { get; set; } = new List<Spot>();
    [field: SerializeField] public List<Complaint> Complaints { get; set; } = new List<Complaint>();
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

    public Dictionary<string, int> Shelves
    {
        get => Read(shelves);
        set => shelves = Write(value);
    }

    public Dictionary<string, int> Upgrades
    {
        get => Read(upgrades);
        set => upgrades = Write(value);
    }

    public Dictionary<string, int> Racks
    {
        get => Read(racks);
        set => racks = Write(value);
    }

    public void AddVisitor(int look, ShopProduct want, int mood, float due)
    {
        if (catalog.TryGetId(want, out string id)) visitors.Add(new Visitor { look = look, want = id, mood = mood, due = due });
    }

    public IEnumerable<ShopUnit> TakeUnits(string location) => TakePlaced(location).Select(placed => placed.unit);

    public IEnumerable<(ShopUnit unit, Vector3 position, Quaternion rotation)> TakePlaced(string location)
    {
        List<Entry> taken = units.FindAll(entry => entry.location == location);
        units.RemoveAll(entry => entry.location == location);
        return taken.Select(entry => (unit: ToUnit(entry), entry.position, entry.rotation)).Where(placed => !placed.unit.IsEmpty);
    }

    public void AddUnits(string location, IEnumerable<ShopUnit> source)
    {
        foreach (ShopUnit unit in source) Add(location, unit, Vector3.zero, Quaternion.identity);
    }

    public void Add(string location, ShopUnit unit, Vector3 position, Quaternion rotation)
    {
        if (!catalog.TryGetId(unit.Product, out string id))
        {
            Debug.LogError($"{unit.Product} has no catalog id, so it was left out of the save.");
            return;
        }

        units.Add(new Entry
        {
            location = location,
            product = id,
            amount = unit.Stock.Amount,
            ammo = unit.Stock.Ammo,
            durability = unit.Stock.Durability,
            days = unit.Days,
            wear = unit.Wear != null ? unit.Wear.name : string.Empty,
            cleaned = unit.Cleaned,
            appraisal = unit.Appraisal,
            fake = unit.Fake,
            position = position,
            rotation = rotation
        });
    }

    private static Dictionary<string, int> Read(List<Level> levels) => levels.ToDictionary(entry => entry.name, entry => entry.level);

    private static List<Level> Write(Dictionary<string, int> levels) =>
        levels.Select(pair => new Level { name = pair.Key, level = pair.Value }).ToList();

    private ShopUnit ToUnit(Entry entry)
    {
        catalog.TryResolve(entry.product, out ShopProduct product, out ItemSO item);
        InventoryStack stock = entry.amount == 0 ? default : new InventoryStack(item, entry.amount, entry.ammo, entry.durability);
        ShopUnit unit = ShopUnit.Of(product, stock, entry.days, catalog.Condition(entry.wear), entry.cleaned, entry.appraisal, entry.fake);
        return string.IsNullOrEmpty(entry.wear) ? catalog.Age(unit, entry.days) : unit;
    }
}
