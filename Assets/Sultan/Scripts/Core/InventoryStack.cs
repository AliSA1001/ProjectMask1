using System;
using UnityEngine;

[Serializable]
public struct InventoryStack
{
    public InventoryStack(ItemSO item, int amount, int ammo, float durability)
    {
        Item = item;
        Amount = amount;
        Ammo = ammo;
        Durability = durability;
    }

    [field: SerializeField] public ItemSO Item { get; private set; }
    [field: SerializeField, Min(1)] public int Amount { get; private set; }
    [field: SerializeField, Min(0)] public int Ammo { get; private set; }
    [field: SerializeField, Min(0)] public float Durability { get; private set; }
    public bool IsEmpty => Item == null || Amount <= 0;

    public InventoryStack WithAmount(int amount) => new InventoryStack(Item, amount, Ammo, Durability);
}
