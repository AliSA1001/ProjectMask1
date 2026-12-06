using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Sultan/Shop Product Catalog")]
public sealed class ShopProductCatalog : ScriptableObject
{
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
    [SerializeField] private ProductSO[] finds = Array.Empty<ProductSO>();
    [SerializeField] private ConditionSO[] conditions = Array.Empty<ConditionSO>();

    public ShopUnit Age(ShopUnit unit, int days)
    {
        if (unit.IsEmpty) return unit;

        ConditionSO worn = days < daysPerWear || wear.Length == 0 ? null : wear[Mathf.Min(days / daysPerWear - 1, wear.Length - 1)];
        return unit.Aged(days, worn != null && (unit.Wear == null || worn.grade < unit.Wear.grade) ? worn : unit.Wear);
    }

    public ProductSO FindOf(ShopProduct product) => product == null ? null : Array.Find(finds, find => find.name == product.name);
    public ProductSO Find(string name) => Array.Find(finds, find => find.name == name);
    public ConditionSO Condition(string name) => Array.Find(conditions, condition => condition.name == name);

    public bool TryMatch(ProductSO find, out ShopProduct product)
    {
        product = find == null ? null : Find(entry => entry.product.name == find.name).product;
        return product != null;
    }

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

    private Entry Find(Predicate<Entry> match) => Array.Find(entries, entry => entry.product != null && match(entry));
}
