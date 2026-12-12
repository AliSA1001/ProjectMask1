using System.Collections.Generic;
using UnityEngine;

// a place in the shop where a shelf can stand. Until it gets bought it only shows its marker
// (a chalk outline on the floor or whatever you give it), then the ledger buys it and the shelf appears.
// drop as many as you like into the shop room, the ledger finds them all by itself
[AddComponentMenu("Shop/Ledger/Shelf Spot")]
[DisallowMultipleComponent]
public class ShelfSpot : MonoBehaviour
{
    private static readonly List<ShelfSpot> all = new List<ShelfSpot>();
    public static IReadOnlyList<ShelfSpot> All => all;

    [Header("Setup")]
    [Tooltip("Which shelf gets built here. Its prefab is spawned on this spot and its buy price is what the ledger asks")]
    [SerializeField] private ShelfTypeSO shelfType;
    [Tooltip("what the ledger calls it, like By the window")]
    [SerializeField] private string label = "Shelf";
    [Tooltip("already standing when the game starts, the shop's first shelves")]
    [SerializeField] private bool ownedAtStart;
    [Tooltip("shown while the spot is still for sale. Optional")]
    [SerializeField] private GameObject lockedMarker;
    [Tooltip("only for the gizmo, how big the shelf is so you can see where it will stand")]
    [SerializeField] private Vector3 footprint = new Vector3(1.6f, 1.8f, 0.45f);

    public ShelfTypeSO Type => shelfType;
    public string Label => string.IsNullOrEmpty(label) ? name : label;
    public Shelf Shelf { get; private set; }
    public bool IsOwned => Shelf != null;
    public int Price => shelfType != null ? shelfType.BuyPrice : 0;

    private void OnEnable()
    {
        if (!all.Contains(this)) all.Add(this);
    }

    private void OnDisable()
    {
        all.Remove(this);
    }

    private void Start()
    {
        if (lockedMarker != null) lockedMarker.SetActive(!ownedAtStart);
        if (ownedAtStart) Build();
    }

    // puts the shelf up. The ledger takes the money first, this only builds
    public Shelf Build()
    {
        if (IsOwned) return Shelf;

        if (shelfType == null || shelfType.prefab == null)
        {
            Debug.LogWarning("ShelfSpot has no shelf type or the type has no prefab", this);
            return null;
        }

        GameObject go = Instantiate(shelfType.prefab, transform.position, transform.rotation, transform);
        go.name = shelfType.DisplayName;

        Shelf = go.GetComponentInChildren<Shelf>();
        if (Shelf == null)
        {
            Debug.LogWarning("the shelf prefab has no Shelf component on it", go);
            return null;
        }

        Shelf.Setup(shelfType, Label);
        if (lockedMarker != null) lockedMarker.SetActive(false);
        return Shelf;
    }

    private void OnDrawGizmos()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = ownedAtStart ? new Color(0.4f, 0.9f, 0.5f, 0.9f) : new Color(1f, 0.75f, 0.3f, 0.9f);
        Gizmos.DrawWireCube(new Vector3(0f, footprint.y * 0.5f, 0f), footprint);

        // the shelf's front (where the price tags are and customers stand) is the spot's -Z
        Vector3 front = new Vector3(0f, 0.05f, -footprint.z * 0.5f);
        Gizmos.DrawLine(front, front + Vector3.back * 0.6f);
        Gizmos.DrawSphere(front + Vector3.back * 0.6f, 0.06f);
    }
}
