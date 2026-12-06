using System;
using System.Collections.Generic;
using UnityEngine;

// central place for money, open/closed and "where can a customer find something to buy".
// Shelves register themselves (Shelf.All) so the only thing to wire here is the settings asset
// put one in the scene
[AddComponentMenu("Shop/Core/Shop Manager")]
[DisallowMultipleComponent]
public class ShopManager : MonoBehaviour
{
    public static ShopManager instance { get; private set; }

    [Header("Setup")]
    [Tooltip("Shop settings asset: starting money, currency symbol and how sell prices are worked out. Uses built-in defaults if empty.")]
    [SerializeField] private ShopSettingsSO settings;
    [Tooltip("The counter where customers pay. Found automatically if empty")]
    [SerializeField] private CheckoutCounter checkout;
    [Tooltip("Used when there is no DayManager in the scene")]
    [SerializeField] private bool openAtStart = true;
    [Tooltip("Follow the DayManager: closed at night")]
    [SerializeField] private bool closeAtNight = true;
    [Tooltip("The player opens the shop each morning by turning the OPEN / CLOSED sign (Prefabs/Shop/ShopSign). Off, or no sign in the scene: it opens by itself when the day starts")]
    [SerializeField] private bool openByHand = true;

    public ShopSettingsSO Settings => settings;
    public CheckoutCounter Checkout => checkout;
    public int Money { get; private set; }
    public bool IsOpen { get; private set; }
    // a sign is in the scene and the setting is on: mornings start closed until the player turns the sign
    public bool OpensByHand => openByHand && ShopSign.Count > 0;
    // nobody gets in at night, the sign can't be turned to OPEN until morning
    public bool CanOpen => !closeAtNight || DayManager.instance == null || !DayManager.instance.IsNight;

    public event Action<int> OnMoneyChanged;
    public event Action<Customer, int> OnSaleCompleted;
    public event Action<bool> OnOpenChanged;

    private readonly List<ShelfSlot> candidates = new List<ShelfSlot>();

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;

        if (settings == null)
        {
            Debug.LogWarning("ShopManager has no ShopSettings asset, using defaults", this);
            settings = ScriptableObject.CreateInstance<ShopSettingsSO>();
        }
        if (checkout == null) checkout = FindFirstObjectByType<CheckoutCounter>();

        Money = settings.startingMoney;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (DayManager.instance != null) DayManager.instance.OnPhaseChanged -= HandlePhaseChanged;
    }

    private void Start()
    {
        if (closeAtNight && DayManager.instance != null)
        {
            DayManager.instance.OnPhaseChanged += HandlePhaseChanged;
            SetOpen(!DayManager.instance.IsNight && !OpensByHand);
        }
        else if (openAtStart && !OpensByHand)
        {
            SetOpen(true);
        }
    }

    // night shuts the shop. The morning opens it again, unless the player does that with the sign
    private void HandlePhaseChanged(DayPhase phase)
    {
        if (phase == DayPhase.Night) SetOpen(false);
        else if (!OpensByHand) SetOpen(true);
    }

    // for the sign and anything that comes later (a menu button, a key, a cutscene): opens unless it is night.
    // Closing is just SetOpen(false)
    public bool TryOpen()
    {
        if (!CanOpen) return false;
        SetOpen(true);
        return true;
    }

    // closed just means no new customers show up, the ones inside finish what they were doing
    public void SetOpen(bool open)
    {
        if (IsOpen == open) return;
        IsOpen = open;
        OnOpenChanged?.Invoke(open);
    }

    public int GetSellPrice(ShopItem item)
    {
        return settings.GetSellPrice(item);
    }

    public int GetSellPrice(ProductSO product)
    {
        return settings.GetSellPrice(product);
    }

    public static string FormatMoney(int amount)
    {
        if (instance != null && instance.settings != null) return instance.settings.FormatMoney(amount);
        return "$" + amount;
    }

    public void AddMoney(int amount)
    {
        if (amount == 0) return;
        Money += amount;
        OnMoneyChanged?.Invoke(Money);
    }

    // for buying stuff from the other shops in town later on
    public bool TrySpend(int amount)
    {
        if (amount > Money) return false;
        AddMoney(-amount);
        return true;
    }

    public void CompleteSale(Customer customer, int total)
    {
        AddMoney(total);
        OnSaleCompleted?.Invoke(customer, total);
    }

    // picks a stocked slot for the customer. Random on purpose so they spread over the shelves,
    // if you want smarter customers (closest shelf, budget, ...) this is the place
    public ShelfSlot FindSlotFor(Customer customer)
    {
        candidates.Clear();

        foreach (Shelf shelf in Shelf.All)
        {
            if (!shelf.ForSale) continue; // the storeroom racks are the player's, not the customers'
            foreach (ShelfSlot slot in shelf.Slots)
            {
                if (slot.IsEmpty) continue;
                if (slot.IsReserved && slot.ReservedBy != customer) continue;
                if (!customer.Wants(slot.Item.product)) continue;
                candidates.Add(slot);
            }
        }

        if (candidates.Count == 0) return null;
        return candidates[UnityEngine.Random.Range(0, candidates.Count)];
    }
}
