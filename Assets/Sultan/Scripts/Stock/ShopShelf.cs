using System;
using System.Linq;
using UnityEngine;

public sealed class ShopShelf : MonoBehaviour, IShopPersistent
{
    [SerializeField] private string saveId;
    [SerializeField] private Transform standPoint;

    public ShopShelfSlot[] Slots { get; private set; }
    public Vector3 StandPosition => standPoint.position;
    public bool HasRoom => Array.Exists(Slots, slot => slot.IsEmpty);

    private void Awake()
    {
        Slots = GetComponentsInChildren<ShopShelfSlot>(true);
        if (string.IsNullOrEmpty(saveId)) Debug.LogError($"{name} needs a save id so its goods survive a reload.", this);
    }

    public void Fill(IShopCarrier carrier)
    {
        foreach (ShopShelfSlot slot in Slots)
            if (slot.IsEmpty && !carrier.Next.IsEmpty) slot.Replace(carrier.TakeNext());
    }

    public void Capture(ShopSnapshot snapshot)
    {
        foreach (ShopShelfSlot slot in Slots)
            if (!slot.IsEmpty) snapshot.AddUnits(KeyOf(slot), new[] { slot.Unit });
    }

    public void Restore(ShopSnapshot snapshot)
    {
        foreach (ShopShelfSlot slot in Slots)
            slot.Replace(snapshot.TakeUnits(KeyOf(slot)).FirstOrDefault());
    }

    private string KeyOf(ShopShelfSlot slot) => saveId + "/" + slot.name;
}
