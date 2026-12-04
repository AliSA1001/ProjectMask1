using System;
using UnityEngine;

// which page group of the ledger an upgrade sits in
public enum UpgradeGroup
{
    Shop,
    Lighting,
    Outside,
    Decor
}

// something the player can order from the ledger to make the shop nicer: new floor boards, walls, lamps, the
// sign out front, a clock... Level 0 is how the shop starts (shabby), every level after it is bought in order.
// Each level is worth some prestige, which goes into the reputation. What the levels LOOK like lives in the
// scene, on UpgradeLook components that point at this asset (Assets > Create > Shop > Shop World > Shop Upgrade)
[CreateAssetMenu(fileName = "ShopUpgrade", menuName = "Shop/Shop World/Shop Upgrade")]
public class ShopUpgradeSO : ScriptableObject
{
    // one level of the upgrade: the first is how the shop starts, each one after it is bought in order
    [Serializable]
    public class Level
    {
        [Tooltip("name of this level in the ledger, above its picture")]
        public string name = "Level";
        [Tooltip("what the ledger lists for this level, one line each")]
        [TextArea(2, 5)] public string features;
        [Tooltip("price of this level. The first level (how the shop starts) costs nothing")]
        [Min(0)] public int cost;
        [Tooltip("how much this level adds to the shop's standing, in total (not on top of the level before)")]
        [Min(0)] public int prestige;
        [Tooltip("picture in the ledger")]
        public Sprite preview;
    }

    [Tooltip("title of this upgrade in the ledger. Empty = the asset's file name")]
    public string displayName = "Floor";
    [Tooltip("a line about it. Not shown in the game yet")]
    [TextArea(2, 4)] public string description;
    [Tooltip("which group of the ledger it is listed with. The ledger lists the groups in this order: Shop, Lighting, Outside, Decor")]
    public UpgradeGroup group = UpgradeGroup.Shop;
    [Tooltip("lower comes first in the ledger, within its group")]
    public int order;

    [Tooltip("first entry = how the shop starts")]
    public Level[] levels = { new Level { name = "Old" }, new Level { name = "New", cost = 100, prestige = 3 } };

    [Tooltip("buying a level also clears this kind of dirt where the new look goes (new boards = no dust on them)")]
    public MessSurface clearsMess = MessSurface.None;
    [Tooltip("played when a level gets put in. Empty = the ledger's buy sound only")]
    public AudioClip buildSound;

    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
    public int MaxLevel => levels == null || levels.Length == 0 ? 0 : levels.Length - 1;

    public Level GetLevel(int level)
    {
        if (levels == null || levels.Length == 0) return null;
        return levels[Mathf.Clamp(level, 0, levels.Length - 1)];
    }

    public int CostOf(int level)
    {
        Level l = level > 0 && levels != null && level < levels.Length ? levels[level] : null;
        return l != null ? l.cost : 0;
    }

    public int PrestigeAt(int level)
    {
        Level l = GetLevel(level);
        return l != null ? l.prestige : 0;
    }

    public Sprite PreviewOf(int level)
    {
        if (levels == null) return null;
        for (int i = Mathf.Min(level, levels.Length - 1); i >= 0; i--)
            if (levels[i].preview != null) return levels[i].preview;
        return null;
    }
}
