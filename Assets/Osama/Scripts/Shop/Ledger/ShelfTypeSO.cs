using System;
using UnityEngine;

// a kind of shelf: what it costs to put up and every level it can be upgraded to.
// each level is one block in the inspector: its name, its perks, how many of the SAME item a slot
// holds, what it costs, and how the shelf looks at that level.
// more room per slot only pays off once you have more than one of something
[CreateAssetMenu(fileName = "ShelfType", menuName = "Shop/Shop World/Shelf Type")]
public class ShelfTypeSO : ScriptableObject
{
    // one level of the shelf: the first is the shelf as bought, each one after it is an upgrade
    [Serializable]
    public class Level
    {
        [Tooltip("name of this level in the ledger, above its picture")]
        public string name = "Plain Shelf";
        [Tooltip("what the ledger lists for this level, one perk per line")]
        [TextArea(2, 5)] public string features = "Holds 1 item per slot";
        [Tooltip("how many of the same item one slot holds")]
        [Min(1)] public int stackSize = 1;
        [Tooltip("what this level costs. On the first level this is the price of the shelf itself")]
        [Min(0)] public int cost = 120;
        [Tooltip("the frame and boards at this level, no slots in it. Empty = keeps the look of the level before")]
        public GameObject look;
        [Tooltip("a picture of that look, shown in the ledger")]
        public Sprite preview;
    }

    [Tooltip("name of this kind of shelf. Names the shelf object in the Hierarchy once it is bought")]
    public string displayName = "Wooden Shelf";
    [Tooltip("a line about it. Not shown in the game yet")]
    [TextArea(2, 4)] public string description = "Somewhere to put things people might pay for.";
    [Tooltip("picture for the ledger when no level has a Preview of its own")]
    public Sprite icon;
    [Tooltip("the shelf that shows up once it is bought: the Shelf component, its slots, the customer spot and an empty Look Root")]
    public GameObject prefab;

    [Tooltip("first entry = the shelf as you buy it, every entry after it is an upgrade")]
    public Level[] levels = { new Level() };

    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
    public int MaxLevel => levels == null || levels.Length == 0 ? 0 : levels.Length - 1;
    public int BuyPrice => levels != null && levels.Length > 0 ? levels[0].cost : 0;

    public Level GetLevel(int level)
    {
        if (levels == null || levels.Length == 0) return null;
        return levels[Mathf.Clamp(level, 0, levels.Length - 1)];
    }

    public int GetStackSize(int level)
    {
        Level l = GetLevel(level);
        return l != null ? Mathf.Max(1, l.stackSize) : 1;
    }

    // what it costs to go up TO this level
    public int GetUpgradeCost(int level)
    {
        if (levels == null || level <= 0 || level >= levels.Length) return 0;
        return levels[level].cost;
    }

    // a level with no look of its own borrows the closest one below it
    public GameObject GetLook(int level)
    {
        if (levels == null) return null;
        for (int i = Mathf.Min(level, levels.Length - 1); i >= 0; i--)
            if (levels[i].look != null) return levels[i].look;
        return null;
    }

    public Sprite GetPreview(int level)
    {
        if (levels != null)
            for (int i = Mathf.Min(level, levels.Length - 1); i >= 0; i--)
                if (levels[i].preview != null) return levels[i].preview;
        return icon;
    }
}
