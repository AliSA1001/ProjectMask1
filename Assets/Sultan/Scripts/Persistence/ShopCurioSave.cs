using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed class ShopCurioSave : MonoBehaviour, IShopPersistent
{
    private const string Floor = "floor";

    private (string place, PickupItem pickup)[] placed;

    private static IEnumerable<Shelf> Racks => Shelf.All.Where(shelf => !shelf.ForSale);

    public static string PlaceOf(Transform target) =>
        target.parent == null ? target.name : $"{PlaceOf(target.parent)}/{target.name}#{target.GetSiblingIndex()}";

    private void Awake() =>
        placed = FindObjectsByType<PickupItem>(FindObjectsSortMode.None).Select(pickup => (PlaceOf(pickup.transform), pickup)).ToArray();

    public void Capture(ShopSnapshot snapshot)
    {
        snapshot.Racks = Racks.ToDictionary(rack => PlaceOf(rack.transform), rack => rack.ExpansionLevel);
        snapshot.TakenPickups = placed.Where(entry => entry.pickup == null).Select(entry => entry.place).ToList();
        foreach (PickupItem pickup in FindObjectsByType<PickupItem>(FindObjectsSortMode.None).Except(placed.Select(entry => entry.pickup)))
            if (!pickup.Item.IsEmpty) snapshot.Add(Floor, pickup.Item, pickup.transform.position, pickup.transform.rotation);
    }

    public void Restore(ShopSnapshot snapshot)
    {
        Dictionary<string, int> levels = snapshot.Racks;
        foreach (Shelf rack in Racks)
            if (levels.TryGetValue(PlaceOf(rack.transform), out int level))
                for (int expanded = rack.ExpansionLevel; expanded < level; expanded++) rack.Expand();

        HashSet<string> taken = snapshot.TakenPickups.ToHashSet();
        foreach ((string place, PickupItem pickup) in placed)
            if (taken.Contains(place)) Destroy(pickup.gameObject);

        foreach ((ShopUnit unit, Vector3 position, Quaternion rotation) in snapshot.TakePlaced(Floor))
            PickupItem.Spawn(unit, position, rotation);
    }
}
