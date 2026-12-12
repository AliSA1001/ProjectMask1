using System;
using System.Collections.Generic;
using UnityEngine;

// what the player is holding right now. Kept dead simple on purpose, when the inventory is ready
// this is the only class that has to change (make it read/write the inventory instead of this list)
// goes on the player, one only
[AddComponentMenu("Shop/Player/Player Carry")]
[DisallowMultipleComponent]
public class PlayerCarry : MonoBehaviour
{
    public static PlayerCarry instance { get; private set; }

    [Tooltip("How many items the player can carry at once")]
    [SerializeField, Min(1)] private int capacity = 6;

    private readonly List<ShopItem> items = new List<ShopItem>();

    public event Action OnChanged;

    public int Count => items.Count;
    public int Capacity => capacity;
    public bool IsFull => items.Count >= capacity;
    public bool IsEmpty => items.Count == 0;
    public IReadOnlyList<ShopItem> Items => items;

    // the one that gets placed next. Last picked up = first placed, like a stack in your arms
    public bool HasSelected => items.Count > 0;
    public ShopItem Selected => items.Count > 0 ? items[items.Count - 1] : ShopItem.None;

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
        }
        else
        {
            Destroy(this);
        }
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    public bool TryAdd(ShopItem item)
    {
        if (!item.IsValid || IsFull) return false;

        items.Add(item);
        OnChanged?.Invoke();
        return true;
    }

    public ShopItem TakeSelected()
    {
        if (items.Count == 0) return ShopItem.None;

        ShopItem item = items[items.Count - 1];
        items.RemoveAt(items.Count - 1);
        OnChanged?.Invoke();
        return item;
    }
}
