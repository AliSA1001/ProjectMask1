using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

[Serializable]
public sealed class ShopVisit
{
    [SerializeField] private Transform shelvesRoot;
    [SerializeField] private ShopCheckout checkout;
    [SerializeField] private ShopDemand demand;
    [SerializeField] private Transform entrance;
    [SerializeField] private Transform exit;

    private ShopShelf[] shelves;

    public IReadOnlyList<ShopShelf> Shelves => shelves ??= shelvesRoot.GetComponentsInChildren<ShopShelf>(true);
    public ShopCheckout Checkout => checkout;
    public Vector3 Entrance => entrance.position;
    public Vector3 Exit => exit.position;

    public bool TryPickGoods(float featuredWeight, out ShopShelf shelf, out ShopShelfSlot slot)
    {
        shelf = null;
        slot = null;
        float total = 0f;
        foreach (ShopShelf candidateShelf in Shelves)
        foreach (ShopShelfSlot candidate in candidateShelf.Slots)
        {
            if (!candidate.IsAvailable) continue;

            float weight = candidate.Unit.Product == demand.Featured ? featuredWeight : 1f;
            total += weight;
            if (Random.value * total > weight) continue;

            shelf = candidateShelf;
            slot = candidate;
        }

        return slot != null;
    }
}
