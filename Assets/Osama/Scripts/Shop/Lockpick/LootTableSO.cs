using System;
using System.Collections.Generic;
using UnityEngine;

// what can come out of a locked box. Weights are relative: 2 is twice as likely as 1
[CreateAssetMenu(fileName = "LootTable", menuName = "Shop/Minigames/Loot Table")]
public class LootTableSO : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public ProductSO product;
        [Min(0f)] public float weight = 1f;
    }

    [Serializable]
    public class ConditionChance
    {
        public ConditionSO condition;
        [Min(0f)] public float weight = 1f;
    }

    public Entry[] entries;
    [Tooltip("how many items, rolled between x and y")]
    public Vector2Int itemCount = new Vector2Int(2, 4);
    [Tooltip("how dirty the loot comes out. Empty = the default condition")]
    public ConditionChance[] conditions;

    public List<ShopItem> Roll()
    {
        var result = new List<ShopItem>();
        int count = UnityEngine.Random.Range(itemCount.x, Mathf.Max(itemCount.x, itemCount.y) + 1);
        for (int i = 0; i < count; i++)
        {
            ProductSO product = Pick(entries, e => e.weight)?.product;
            if (product == null) continue;
            ConditionSO condition = Pick(conditions, c => c.weight)?.condition;
            bool fake = product.CanBeFake && UnityEngine.Random.value < product.fakeChance;
            result.Add(new ShopItem(product, condition, fake));
        }
        return result;
    }

    private static T Pick<T>(T[] options, Func<T, float> weight) where T : class
    {
        if (options == null || options.Length == 0) return null;
        float total = 0f;
        foreach (T o in options) if (o != null) total += Mathf.Max(0f, weight(o));
        if (total <= 0f) return null;

        float roll = UnityEngine.Random.value * total;
        foreach (T o in options)
        {
            if (o == null) continue;
            roll -= Mathf.Max(0f, weight(o));
            if (roll <= 0f) return o;
        }
        return options[options.Length - 1];
    }
}
