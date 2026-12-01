using System;
using System.Collections.Generic;
using UnityEngine;

// what the player has bought so far for the shop itself. The ledger lists every upgrade some UpgradeLook in the
// scene points at (so a room only offers what it can show), pays through the ShopManager and bumps the level.
//
//   ShopUpgrades.LevelOf(floor)    -> 0 at the start
//   ShopUpgrades.TryUpgrade(floor) -> pays and puts in the next level
//   ShopUpgrades.TotalPrestige     -> what the reputation reads
public static class ShopUpgrades
{
    private static readonly Dictionary<ShopUpgradeSO, int> levels = new Dictionary<ShopUpgradeSO, int>();
    private static readonly List<ShopUpgradeSO> known = new List<ShopUpgradeSO>();
    private static readonly List<UpgradeLook> looks = new List<UpgradeLook>();

    // the upgrade and its new level
    public static event Action<ShopUpgradeSO, int> OnChanged;

    public static IReadOnlyList<ShopUpgradeSO> Known => known;

    // play mode can start without a domain reload, so the static state has to be wiped by hand
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        levels.Clear();
        known.Clear();
        looks.Clear();
        OnChanged = null;
    }

    public static void Register(UpgradeLook look)
    {
        if (look == null || look.Upgrade == null) return;
        if (!looks.Contains(look)) looks.Add(look);
        if (known.Contains(look.Upgrade)) return;

        known.Add(look.Upgrade);
        known.Sort((a, b) =>
        {
            int g = a.group.CompareTo(b.group);
            return g != 0 ? g : a.order.CompareTo(b.order);
        });
    }

    public static void Unregister(UpgradeLook look)
    {
        looks.Remove(look);
    }

    public static int LevelOf(ShopUpgradeSO upgrade)
    {
        if (upgrade == null) return 0;
        return levels.TryGetValue(upgrade, out int level) ? level : 0;
    }

    public static bool CanUpgrade(ShopUpgradeSO upgrade)
    {
        return upgrade != null && LevelOf(upgrade) < upgrade.MaxLevel;
    }

    public static int NextCost(ShopUpgradeSO upgrade)
    {
        return CanUpgrade(upgrade) ? upgrade.CostOf(LevelOf(upgrade) + 1) : 0;
    }

    public static bool TryUpgrade(ShopUpgradeSO upgrade)
    {
        if (!CanUpgrade(upgrade)) return false;

        int price = NextCost(upgrade);
        if (ShopManager.instance != null && !ShopManager.instance.TrySpend(price)) return false;

        SetLevel(upgrade, LevelOf(upgrade) + 1);

        // the old surface goes, and the dirt on it with it
        foreach (UpgradeLook look in looks)
            if (look != null && look.Upgrade == upgrade) look.Installed();

        return true;
    }

    // for save games and testing
    public static void SetLevel(ShopUpgradeSO upgrade, int level)
    {
        if (upgrade == null) return;
        level = Mathf.Clamp(level, 0, upgrade.MaxLevel);
        if (LevelOf(upgrade) == level && levels.ContainsKey(upgrade)) return;

        levels[upgrade] = level;
        OnChanged?.Invoke(upgrade, level);
    }

    // everything bought so far, added up
    public static int TotalPrestige
    {
        get
        {
            int total = 0;
            foreach (ShopUpgradeSO upgrade in known)
                total += upgrade.PrestigeAt(LevelOf(upgrade));
            return total;
        }
    }

    // the most prestige the shop could have with everything bought, for the ledger
    public static int MaxPrestige
    {
        get
        {
            int total = 0;
            foreach (ShopUpgradeSO upgrade in known)
                total += upgrade.PrestigeAt(upgrade.MaxLevel);
            return total;
        }
    }
}
