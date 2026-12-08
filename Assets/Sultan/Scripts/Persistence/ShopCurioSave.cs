using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed class ShopCurioSave : MonoBehaviour, IShopPersistent
{
    private const string Hands = "hands";
    private const string Floor = "floor";

    [SerializeField] private PlayerCarry carry;
    [SerializeField] private ShopProductCatalog catalog;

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
        snapshot.Curios = carry.Items.Select(item => Write(item, Hands)).ToList();
        foreach (ShelfSlot slot in Racks.SelectMany(rack => rack.Slots))
            snapshot.Curios.AddRange(Restack(slot).Select(item => Write(item, PlaceOf(slot.transform))));
        foreach (PickupItem pickup in FindObjectsByType<PickupItem>(FindObjectsSortMode.None).Except(placed.Select(entry => entry.pickup)))
            if (pickup.Item.IsValid) snapshot.Curios.Add(Write(pickup.Item, Floor, pickup.transform));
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

        Dictionary<string, ShelfSlot> slots = Racks.SelectMany(rack => rack.Slots).ToDictionary(slot => PlaceOf(slot.transform));
        foreach (ShopSnapshot.Curio curio in snapshot.Curios)
        {
            ShopItem item = Read(curio);
            if (!item.IsValid) continue;
            if (curio.place == Hands) carry.TryAdd(item);
            else if (curio.place == Floor) PickupItem.Spawn(item, curio.position, curio.rotation);
            else if (slots.TryGetValue(curio.place, out ShelfSlot slot)) slot.TryPlace(item);
        }
    }

    private static List<ShopItem> Restack(ShelfSlot slot)
    {
        var stack = new List<ShopItem>();
        while (!slot.IsEmpty) stack.Insert(0, slot.Take());
        foreach (ShopItem item in stack) slot.TryPlace(item);
        return stack;
    }

    private static ShopSnapshot.Curio Write(ShopItem item, string place, Transform at = null) => new ShopSnapshot.Curio
    {
        place = place,
        product = item.product.name,
        condition = item.condition != null ? item.condition.name : "",
        fake = item.fake,
        appraisal = item.appraisal,
        cleaned = item.cleaned,
        position = at != null ? at.position : Vector3.zero,
        rotation = at != null ? at.rotation : Quaternion.identity
    };

    private ShopItem Read(ShopSnapshot.Curio curio) =>
        new ShopItem(catalog.Find(curio.product), catalog.Condition(curio.condition), curio.fake, curio.appraisal, curio.cleaned);
}
