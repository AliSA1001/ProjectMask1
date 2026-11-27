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
