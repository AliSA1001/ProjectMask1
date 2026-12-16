using System;
using System.Collections.Generic;
using UnityEngine;

// what can come out of a locked box. Weights are relative: 2 is twice as likely as 1
[CreateAssetMenu(fileName = "LootTable", menuName = "Shop/Minigames/Loot Table")]
public class LootTableSO : ScriptableObject
{
    // one product that can come out of the box
    [Serializable]
    public class Entry
    {
        [Tooltip("the product that can come out")]
        public ShopProduct product;
        [Tooltip("how likely it is next to the others. 2 = twice as likely as 1, 0 = never")]
        [Min(0f)] public float weight = 1f;
    }

    // one condition the loot can come out in
    [Serializable]
    public class ConditionChance
    {
        [Tooltip("the condition the item comes out in")]
        public ConditionSO condition;
        [Tooltip("how likely it is next to the others. 2 = twice as likely as 1, 0 = never")]
        [Min(0f)] public float weight = 1f;
    }

    [Tooltip("the products that can come out, each item rolled on its own")]
    public Entry[] entries;
    [Tooltip("how many items, rolled between x and y")]
    public Vector2Int itemCount = new Vector2Int(2, 4);
    [Tooltip("how dirty the loot comes out. Empty = the default condition")]
    public ConditionChance[] conditions;

    public List<ShopUnit> Roll()
    {
        var result = new List<ShopUnit>();
        int count = UnityEngine.Random.Range(itemCount.x, Mathf.Max(itemCount.x, itemCount.y) + 1);
        for (int i = 0; i < count; i++)
        {
            ShopProduct product = Pick(entries, e => e.weight)?.product;
            if (product == null) continue;
            ConditionSO condition = Pick(conditions, c => c.weight)?.condition;
            bool fake = product.CanBeFake && UnityEngine.Random.value < product.FakeChance;
            result.Add(ShopUnit.Of(product, default, 0, condition != null ? condition : ShopSettingsSO.DefaultCondition, 0, Appraisal.None, fake));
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
