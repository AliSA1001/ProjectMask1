using UnityEngine;

[DefaultExecutionOrder(2), RequireComponent(typeof(ShopShelf))]
public sealed class ShopShelfSpot : MonoBehaviour
{
    [SerializeField] private ShelfSpot spot;

    public int Capacity => spot.IsOwned ? spot.Shelf.SlotCapacity : 1;

    private void OnEnable() => ShopLedger.OnChanged += Refresh;
    private void OnDisable() => ShopLedger.OnChanged -= Refresh;
    private void Start() => Refresh();

    private void Refresh()
    {
        GetComponent<ShopShelf>().enabled = spot.IsOwned;
        foreach (Collider part in GetComponentsInChildren<Collider>()) part.enabled = spot.IsOwned;
        foreach (Renderer part in GetComponentsInChildren<Renderer>()) part.enabled = spot.IsOwned;
        if (!spot.IsOwned) return;

        foreach (ShelfSlot slot in spot.Shelf.GetComponentsInChildren<ShelfSlot>())
            slot.GetComponent<Collider>().enabled = false;
    }
}
