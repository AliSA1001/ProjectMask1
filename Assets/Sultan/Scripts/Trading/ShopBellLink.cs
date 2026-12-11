using UnityEngine;

[RequireComponent(typeof(DoorBell))]
public sealed class ShopBellLink : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<ShopCustomer>() == null) return;

        MessKeeper.Traffic();
        GetComponent<DoorBell>().Ring();
    }
}
