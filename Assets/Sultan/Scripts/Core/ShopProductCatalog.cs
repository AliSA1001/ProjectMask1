using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Sultan/Shop Product Catalog")]
public sealed class ShopProductCatalog : ScriptableObject
{
    [Serializable]
    private struct RarityPrice
    {
        public RaritySO rarity;
        [Range(0f, 1f)] public float price;
    }

    [Serializable]
    private struct Entry
    {
        public string id;
        public ItemSO item;
        public ShopProduct product;
    }

    [SerializeField] private Entry[] entries = Array.Empty<Entry>();
    [SerializeField] private ConditionSO[] wear = Array.Empty<ConditionSO>();
    [SerializeField, Min(1)] private int daysPerWear = 3;
    [SerializeField] private ConditionSO[] conditions = Array.Empty<ConditionSO>();
    [SerializeField, Range(0f, 1f)] private float certifiedPrice = 1f;
    [SerializeField, Range(0f, 1f)] private float doubtfulPrice = 0.6f;
    [SerializeField, Range(0f, 1f)] private float forgeryPrice = 0.4f;
    [SerializeField] private RarityPrice[] unappraised = Array.Empty<RarityPrice>();

    public static ShopProductCatalog Current { get; private set; }

    private void OnEnable() => Current = this;

    public ShopUnit Age(ShopUnit unit, int days)
    {
        if (unit.IsEmpty) return unit;

        ConditionSO worn = days < daysPerWear || wear.Length == 0 ? null : wear[Mathf.Min(days / daysPerWear - 1, wear.Length - 1)];
        return unit.Aged(days, worn != null && (unit.Wear == null || worn.grade < unit.Wear.grade) ? worn : unit.Wear);
    }

    public ConditionSO Condition(string name) => Array.Find(conditions, condition => condition.name == name);

    public float StampMultiplier(ShopProduct product, Appraisal appraisal) => appraisal switch
    {
        Appraisal.Certified => certifiedPrice,
        Appraisal.Doubtful => doubtfulPrice,
        Appraisal.Forgery => forgeryPrice,
        _ => UnappraisedPrice(product.Rarity)
    };

    public bool TryGetProduct(ItemSO item, out ShopProduct product)
    {
        product = item == null ? null : Find(entry => entry.item == item).product;
        return product != null;
    }

    public bool TryGetId(ShopProduct product, out string id)
    {
        id = Find(entry => entry.product == product).id;
        return !string.IsNullOrEmpty(id);
    }

    public bool TryResolve(string id, out ShopProduct product, out ItemSO item)
    {
        Entry entry = Find(candidate => candidate.id == id);
        product = entry.product;
        item = entry.item;
        return product != null;
    }

    private float UnappraisedPrice(RaritySO rarity)
    {
        int index = Array.FindIndex(unappraised, cut => cut.rarity == rarity);
        return index < 0 ? 1f : unappraised[index].price;
    }

    private Entry Find(Predicate<Entry> match) => Array.Find(entries, entry => entry.product != null && match(entry));
}
