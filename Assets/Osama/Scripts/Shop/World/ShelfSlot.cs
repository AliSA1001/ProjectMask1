using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// one spot on a shelf. Holds a stack of the same item (same product, condition and appraisal stamp),
// as many as the shelf's expansion level allows. Shows a model for every copy and a small price card in front.
// the full details (rarity, condition, how many) only show up when the player looks at the slot
// lives on a child of a Shelf, one per spot
[AddComponentMenu("Shop/World/Shelf Slot")]
public class ShelfSlot : MonoBehaviour, IInteractable, IInteractionPrompt
{
    [Header("Stacking")]
    [Tooltip("Where the model gets spawned. Defaults to this transform")]
    [SerializeField] private Transform anchor;
    [Tooltip("where each extra copy goes, front to back like a real shop shelf. Local offset in metres between copies")]
    [SerializeField] private Vector3 stackStep = new Vector3(0.035f, 0f, 0.09f); // back and a little sideways, so the ones behind peek out

    [Header("Price card (set up by the Tools > Shop builders, all optional)")]
    [Tooltip("the little folded card, hidden while the slot is empty")]
    [SerializeField] private GameObject priceCard;
    [Tooltip("renderer of the card. Its face material is swapped to the rarity's card")]
    [SerializeField] private Renderer priceCardRenderer;
    [Tooltip("which material slot on the card is the printed face (0 = the first material)")]
    [SerializeField, Min(0)] private int priceCardFaceIndex;
    [Tooltip("Child text on the card that shows the price, coloured by rarity")]
    [SerializeField] private TMP_Text priceLabel;

    public Shelf Shelf { get; private set; }
    public ShopItem Item => stack.Count > 0 ? stack[0] : ShopItem.None;
    public int Count => stack.Count;
    public int Price { get; private set; } // per item, locked in when the first one goes down
    public Customer ReservedBy { get; private set; }

    public int Capacity => Shelf != null ? Shelf.SlotCapacity : 1;
    public bool IsEmpty => stack.Count == 0;
    public bool IsFull => Count >= Capacity;
    public bool IsReserved => ReservedBy != null;
    public ProductSO Product => Item.product; // older code reads slot.Product, leave it working

    public event Action<ShelfSlot> OnChanged;

    // every copy is kept on its own: two jars that look the same can still be one real and one fake
    private readonly List<ShopItem> stack = new List<ShopItem>();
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

        if (IsEmpty) Price = ShopManager.instance != null ? ShopManager.instance.GetSellPrice(item) : item.product.basePrice;

        stack.Add(item);
        RefreshLook();
        OnChanged?.Invoke(this);
        return true;
    }

    // takes the front one off the stack and hands it back. Used by the player and by customers
    public ShopItem Take()
    {
        if (IsEmpty) return ShopItem.None;

        ShopItem taken = stack[stack.Count - 1];
        stack.RemoveAt(stack.Count - 1);
        ReservedBy = null;
        if (IsEmpty) Price = 0;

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

    // models and price card. The shelf calls this too after an expansion
    public void RefreshLook()
    {
        RefreshVisuals();
        RefreshCard();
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
            Item.ApplyLook(copy);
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

    // just the price, small, on a card in the rarity's colours. Nothing else on the shelf itself
    private void RefreshCard()
    {
        bool forSale = Shelf == null || Shelf.ForSale;
        if (priceCard != null) priceCard.SetActive(!IsEmpty && forSale);
        if (IsEmpty)
        {
            if (priceLabel != null) priceLabel.text = "";
            return;
        }

        RaritySO rarity = ShopManager.instance != null ? ShopManager.instance.Settings.RarityOf(Item.product) : Item.Rarity;

        if (priceCardRenderer != null && rarity != null && rarity.priceCardMaterial != null)
        {
            Material[] mats = priceCardRenderer.sharedMaterials;
            if (priceCardFaceIndex >= 0 && priceCardFaceIndex < mats.Length && mats[priceCardFaceIndex] != rarity.priceCardMaterial)
            {
                mats[priceCardFaceIndex] = rarity.priceCardMaterial;
                priceCardRenderer.sharedMaterials = mats;
            }
        }

        if (priceLabel == null) return;
        priceLabel.text = ShopManager.FormatMoney(Price);
        if (rarity != null) priceLabel.color = rarity.tagTextColor;
    }

    // ---------- player ----------

    public string GetPrompt()
    {
        PlayerCarry carry = PlayerCarry.instance;
        bool holding = carry != null && carry.HasSelected;

        bool storage = Shelf != null && !Shelf.ForSale;
        string empty = storage ? "Empty rack space" : "Empty slot";
        if (IsEmpty)
        {
            if (!holding) return empty;
            return empty + "\n>" + (storage ? "Store " : "Place ") + ItemLine(carry.Selected);
        }

        string info = ItemLine(Item) + "\n" + (Count > 1 ? Count + " in stock" : "1 in stock") + "   (room for " + Capacity + ")";

        if (holding && CanAccept(carry.Selected)) return info + "\n>Add another";
        if (holding && Item.StacksWith(carry.Selected)) return info + "\nShelf is full, expand it in the ledger";
        if (carry == null || carry.IsFull) return info;

        return info + "\n>Take one back";
    }

    // "Old Jar  Rare  Dirty  Certified  $12"
    public static string ItemLine(ShopItem item)
    {
        if (!item.IsValid) return "";

        ShopSettingsSO settings = ShopManager.instance != null ? ShopManager.instance.Settings : null;
        RaritySO rarity = settings != null ? settings.RarityOf(item.product) : item.Rarity;
        ConditionSO condition = settings != null ? settings.ConditionOf(item) : item.condition;
        int price = ShopManager.instance != null ? ShopManager.instance.GetSellPrice(item) : item.product.basePrice;

        string line = item.DisplayName;
        if (rarity != null) line += "  " + rarity.Coloured(rarity.DisplayName);
        if (condition != null) line += "  " + condition.DisplayName;
        string clean = ShopSettingsSO.CleanLabel(item);
        if (clean.Length > 0) line += "  " + clean;
        if (item.IsAppraised) line += "  " + item.AppraisalLabel;
        return line + "  " + ShopManager.FormatMoney(price);
    }

    public void Interact()
    {
        PlayerCarry carry = PlayerCarry.instance;
        if (carry == null) return;

        // holding something that fits here: put it down (on an empty slot or on top of the stack)
        if (carry.HasSelected && CanAccept(carry.Selected))
        {
            ShopItem placing = carry.Selected;
            if (TryPlace(placing))
            {
                carry.TakeSelected();
                ItemAudio.Place(placing, anchor.position);
            }
            return;
        }

        // otherwise grab one back, as long as the hands have room
        if (!IsEmpty && !carry.IsFull)
        {
            ShopItem taken = Take();
            carry.TryAdd(taken);
            ItemAudio.Pickup(taken, anchor.position);
        }
    }
}
