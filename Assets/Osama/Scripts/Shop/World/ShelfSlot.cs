using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// one spot on a shelf. Holds a stack of the exact same item (same product, same condition),
// as many as the shelf's expansion level allows. Shows a model for every copy and a price tag under it
public class ShelfSlot : MonoBehaviour, IInteractable, IInteractionPrompt
{
    [Tooltip("Where the model gets spawned. Defaults to this transform")]
    [SerializeField] private Transform anchor;
    [SerializeField] private TMP_Text priceLabel; // optional
    [Tooltip("the tag art behind the price, swapped to the rarity's own tag. Optional")]
    [SerializeField] private SpriteRenderer tagRenderer;
    [Tooltip("where each extra copy goes, front to back like a real shop shelf")]
    [SerializeField] private Vector3 stackStep = new Vector3(0.035f, 0f, 0.09f); // back and a little sideways, so the ones behind peek out

    public Shelf Shelf { get; private set; }
    public ShopItem Item { get; private set; }
    public int Count { get; private set; }
    public int Price { get; private set; } // per item, locked in when the first one goes down
    public Customer ReservedBy { get; private set; }

    public int Capacity => Shelf != null ? Shelf.SlotCapacity : 1;
    public bool IsEmpty => Count == 0;
    public bool IsFull => Count >= Capacity;
    public bool IsReserved => ReservedBy != null;
    public ProductSO Product => Item.product; // older code reads slot.Product, leave it working

    public event Action<ShelfSlot> OnChanged;

    private readonly List<GameObject> visuals = new List<GameObject>();

    private void Awake()
    {
        Shelf = GetComponentInParent<Shelf>();
        if (anchor == null) anchor = transform;
        RefreshLook();
    }

    // empty, or the same item with room left
    public bool CanAccept(ShopItem item)
    {
        if (!item.IsValid) return false;
        if (IsEmpty) return true;
        return !IsFull && Item.StacksWith(item);
    }

    public bool TryPlace(ShopItem item)
    {
        if (!CanAccept(item)) return false;

        if (IsEmpty)
        {
            Item = item;
            Price = ShopManager.instance != null ? ShopManager.instance.GetSellPrice(item) : item.product.basePrice;
        }

        Count++;
        RefreshLook();
        OnChanged?.Invoke(this);
        return true;
    }

    // takes one off the stack and hands it back. Used by the player and by customers
    public ShopItem Take()
    {
        if (IsEmpty) return ShopItem.None;

        ShopItem taken = Item;
        Count--;
        ReservedBy = null;

        if (Count == 0)
        {
            Item = ShopItem.None;
            Price = 0;
        }

        RefreshLook();
        OnChanged?.Invoke(this);
        return taken;
    }

    // a customer reserves the slot while walking to it so two of them don't go for the same product
    public bool TryReserve(Customer customer)
    {
        if (IsEmpty) return false;
        if (IsReserved && ReservedBy != customer) return false;

        ReservedBy = customer;
        return true;
    }

    public void ReleaseReservation(Customer customer)
    {
        if (ReservedBy == customer) ReservedBy = null;
    }

    // models, tag and price. The shelf calls this too after an expansion
    public void RefreshLook()
    {
        RefreshVisuals();
        RefreshLabel();
    }

    private void RefreshVisuals()
    {
        // only touch what changed, so adding the 3rd jar does not rebuild the first two
        while (visuals.Count > Count)
        {
            int last = visuals.Count - 1;
            if (visuals[last] != null) Destroy(visuals[last]);
            visuals.RemoveAt(last);
        }

        if (IsEmpty || Item.product.displayPrefab == null) return;

        while (visuals.Count < Count)
        {
            GameObject copy = Instantiate(Item.product.displayPrefab, anchor);
            foreach (Collider c in copy.GetComponentsInChildren<Collider>()) c.enabled = false;
            if (Item.condition != null) Item.condition.ApplyTo(copy);
            visuals.Add(copy);
        }

        // centred on the slot, so one item sits in the middle and a full stack fills the depth
        Vector3 start = -stackStep * (Count - 1) * 0.5f;
        for (int i = 0; i < visuals.Count; i++)
        {
            if (visuals[i] == null) continue;
            visuals[i].transform.localPosition = start + stackStep * i;
            visuals[i].transform.localRotation = Quaternion.identity;
        }
    }

    private void RefreshLabel()
    {
        RaritySO rarity = IsEmpty ? null : ShopManager.instance != null ? ShopManager.instance.Settings.RarityOf(Item.product) : Item.Rarity;

        if (tagRenderer != null)
        {
            Sprite tag = rarity != null ? rarity.shelfTag : null;
            tagRenderer.sprite = tag;
            tagRenderer.enabled = tag != null;
        }

        if (priceLabel == null) return;

        if (IsEmpty)
        {
            priceLabel.text = "";
            return;
        }

        priceLabel.text = Count > 1 ? ShopManager.FormatMoney(Price) + "  x" + Count : ShopManager.FormatMoney(Price);
        if (rarity != null) priceLabel.color = rarity.tagTextColor;
    }

    // ---------- player ----------

    public string GetPrompt()
    {
        PlayerCarry carry = PlayerCarry.instance;
        bool holding = carry != null && carry.HasSelected;

        if (IsEmpty)
        {
            if (!holding) return "Empty slot";
            return "Empty slot\n>Place " + ItemLine(carry.Selected);
        }

        string info = ItemLine(Item) + "   " + Count + "/" + Capacity;

        if (holding && CanAccept(carry.Selected)) return info + "\n>Add another";
        if (holding && Item.StacksWith(carry.Selected)) return info + "\nShelf is full, expand it in the ledger";
        if (carry == null || carry.IsFull) return info;

        return info + "\n>Take one back";
    }

    // "Old Jar  Rare  Dirty  $12"
    private static string ItemLine(ShopItem item)
    {
        if (!item.IsValid) return "";

        ShopSettingsSO settings = ShopManager.instance != null ? ShopManager.instance.Settings : null;
        RaritySO rarity = settings != null ? settings.RarityOf(item.product) : item.Rarity;
        ConditionSO condition = settings != null ? settings.ConditionOf(item) : item.condition;
        int price = ShopManager.instance != null ? ShopManager.instance.GetSellPrice(item) : item.product.basePrice;

        string line = item.DisplayName;
        if (rarity != null) line += "  " + rarity.Coloured(rarity.DisplayName);
        if (condition != null) line += "  " + condition.DisplayName;
        return line + "  " + ShopManager.FormatMoney(price);
    }

    public void Interact()
    {
        PlayerCarry carry = PlayerCarry.instance;
        if (carry == null) return;

        // holding something that fits here: put it down (on an empty slot or on top of the stack)
        if (carry.HasSelected && CanAccept(carry.Selected))
        {
            if (TryPlace(carry.Selected)) carry.TakeSelected();
            return;
        }

        // otherwise grab one back, as long as the hands have room
        if (!IsEmpty && !carry.IsFull) carry.TryAdd(Take());
    }
}
