using System;
using System.Collections.Generic;
using UnityEngine;

// a bunch of slots plus the spot a customer stands on to grab stuff.
// Every enabled shelf is in Shelf.All so the ShopManager needs zero manual wiring.
//
// upgrading swaps only what is under Look Root (frame, boards, trim). The slots and whatever is
// sitting in them stay exactly where they are, so an upgrade never knocks stock off the shelf
[AddComponentMenu("Shop/World/Shelf")]
[DisallowMultipleComponent]
public class Shelf : MonoBehaviour
{
    private static readonly List<Shelf> all = new List<Shelf>();
    public static IReadOnlyList<Shelf> All => all;

    [Header("Setup")]
    [Tooltip("which kind of shelf this is, decides its levels. The ShelfSpot sets it when bought")]
    [SerializeField] private ShelfTypeSO shelfType;

    [Header("Parts (set up by the Tools > Shop builders)")]
    [Tooltip("empty object that holds the shelf's look. Gets cleared and refilled on every upgrade, so keep the slots OUT of it")]
    [SerializeField] private Transform lookRoot;
    [Tooltip("Where a customer stands to grab stuff from this shelf. Empty = the shelf's own position")]
    [SerializeField] private Transform customerStandPoint;
    [Tooltip("Leave empty to grab every ShelfSlot under this object")]
    [SerializeField] private ShelfSlot[] slots;

    [Header("Customers")]
    [Tooltip("untick for storeroom racks: customers never buy from them and the slots show no price card")]
    [SerializeField] private bool forSale = true;

    public IReadOnlyList<ShelfSlot> Slots => slots;
    public Transform CustomerStandPoint => customerStandPoint != null ? customerStandPoint : transform;
    public ShelfTypeSO Type => shelfType;
    public bool ForSale => forSale;
    public string Label { get; private set; }

    public int ExpansionLevel { get; private set; }
    public int SlotCapacity => shelfType != null ? shelfType.GetStackSize(ExpansionLevel) : 1;
    public bool CanExpand => shelfType != null && ExpansionLevel < shelfType.MaxLevel;
    public int NextExpansionCost => CanExpand ? shelfType.GetUpgradeCost(ExpansionLevel + 1) : 0;
    public int NextSlotCapacity => CanExpand ? shelfType.GetStackSize(ExpansionLevel + 1) : SlotCapacity;

    public ShelfTypeSO.Level CurrentLevel => shelfType != null ? shelfType.GetLevel(ExpansionLevel) : null;
    public ShelfTypeSO.Level NextLevel => CanExpand ? shelfType.GetLevel(ExpansionLevel + 1) : null;

    public event Action<Shelf> OnExpanded;

    public bool HasStock
    {
        get
        {
            foreach (ShelfSlot slot in slots)
                if (!slot.IsEmpty) return true;
            return false;
        }
    }

    private void Awake()
    {
        if (slots == null || slots.Length == 0)
            slots = GetComponentsInChildren<ShelfSlot>();
    }

    private void Start()
    {
        // a shelf dropped straight into a scene, not bought through a spot, still gets its look
        ApplyLook();
    }

    private void OnEnable()
    {
        if (!all.Contains(this)) all.Add(this);
    }

    private void OnDisable()
    {
        all.Remove(this);
    }

    // the ShelfSpot calls this right after it spawns the shelf
    public void Setup(ShelfTypeSO type, string label)
    {
        if (type != null) shelfType = type;
        Label = label;
        ApplyLook();
    }

    // the ledger takes the money first, this just does it
    public bool Expand()
    {
        if (!CanExpand) return false;

        ExpansionLevel++;
        ApplyLook();
        foreach (ShelfSlot slot in slots) slot.RefreshLook();
        OnExpanded?.Invoke(this);
        return true;
    }

    private void ApplyLook()
    {
        if (shelfType == null || lookRoot == null) return;

        GameObject look = shelfType.GetLook(ExpansionLevel);
        if (look == null) return; // no art for this type yet, keep what the prefab already shows

        for (int i = lookRoot.childCount - 1; i >= 0; i--)
        {
            GameObject old = lookRoot.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(old);
            else DestroyImmediate(old);
        }

        GameObject spawned = Instantiate(look, lookRoot);
        spawned.transform.localPosition = Vector3.zero;
        spawned.transform.localRotation = Quaternion.identity;
    }
}
