using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[DefaultExecutionOrder(1)]
public sealed class ShopLedgerSave : MonoBehaviour, IShopPersistent
{
    private Dictionary<string, int> shelves = new Dictionary<string, int>();

    public void Capture(ShopSnapshot snapshot)
    {
        snapshot.Shelves = ShelfSpot.All.Where(spot => spot.IsOwned).ToDictionary(spot => spot.name, spot => spot.Shelf.ExpansionLevel);
        snapshot.Upgrades = ShopUpgrades.Known.ToDictionary(upgrade => upgrade.name, ShopUpgrades.LevelOf);
    }

    public void Restore(ShopSnapshot snapshot)
    {
        shelves = snapshot.Shelves;
        Dictionary<string, int> upgrades = snapshot.Upgrades;
        foreach (ShopUpgradeSO upgrade in ShopUpgrades.Known)
            if (upgrades.TryGetValue(upgrade.name, out int level)) ShopUpgrades.SetLevel(upgrade, level);
    }

    private void Start()
    {
        foreach (ShelfSpot spot in ShelfSpot.All)
        {
            if (!shelves.TryGetValue(spot.name, out int level) || spot.Build() is not Shelf shelf) continue;
            for (int expanded = shelf.ExpansionLevel; expanded < level; expanded++) shelf.Expand();
        }
    }
}
