using System;
using UnityEngine;

public sealed class ShopShelf : MonoBehaviour, IShopPersistent
{
    [SerializeField] private string saveId;
    [SerializeField] private Transform standPoint;
    [SerializeField] private Shelf rack;

    public ShopShelfSlot[] Slots { get; private set; }
    public Vector3 StandPosition => standPoint.position;
    public int SlotCapacity => TryGetComponent(out ShopShelfSpot spot) ? spot.Capacity : rack != null ? rack.SlotCapacity : 1;

    private void Awake()
    {
        Slots = GetComponentsInChildren<ShopShelfSlot>(true);
        if (string.IsNullOrEmpty(saveId)) Debug.LogError($"{name} needs a save id so its goods survive a reload.", this);
    }

    public bool HasRoom(ShopUnit unit) => Array.Exists(Slots, slot => slot.CanTake(unit));

    public void Fill(IShopCarrier carrier)
    {
        foreach (ShopShelfSlot slot in Slots)
            while (slot.CanTake(carrier.Next)) slot.Put(carrier.TakeNext());
    }

    public void Capture(ShopSnapshot snapshot)
    {
        foreach (ShopShelfSlot slot in Slots)
            snapshot.AddUnits(KeyOf(slot), slot.Units);
    }

    public void Restore(ShopSnapshot snapshot)
    {
        foreach (ShopShelfSlot slot in Slots)
            slot.Replace(snapshot.TakeUnits(KeyOf(slot)));
    }

    private string KeyOf(ShopShelfSlot slot) => saveId + "/" + slot.name;
}
