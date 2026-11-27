using System;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public sealed class ShopStockBox : MonoBehaviour, IShopInteractable, IShopPersistent
{
    private const string SaveKey = "box";

    [SerializeField] private ShopProductCatalog catalog;
    [SerializeField] private InventoryStack[] startingStock = Array.Empty<InventoryStack>();

    private readonly ShopStock stock = new ShopStock();

    private void Awake()
    {
        foreach (InventoryStack stack in startingStock)
        {
            if (!catalog.TryGetProduct(stack.Item, out ShopProduct product))
                Debug.LogWarning($"{name} skipped starting stock that the catalog cannot sell.", this);
            for (int i = 0; product != null && i < stack.Amount; i++)
                stock.TryAdd(ShopUnit.Tracked(product, stack));
        }
    }

    public void Add(ShopUnit unit) => stock.TryAdd(unit);
    public void Capture(ShopSnapshot snapshot) => snapshot.AddUnits(SaveKey, stock.Units);
    public void Restore(ShopSnapshot snapshot) => stock.Replace(snapshot.TakeUnits(SaveKey));

    public void Describe(ShopInteractor interactor, ShopPrompt prompt)
    {
        IShopCarrier carrier = interactor.Carrier;
        ShopUnit next = stock.Next;
        prompt.SetTitle($"Back room stock   {stock.Count} items");
        if (next.IsEmpty) prompt.AddLine("Empty. Buy staples at the supply chute");
        else if (carrier.IsFull) prompt.AddLine($"{next.Name} x{stock.CountOf(next.Product)}   You can't carry any more");
        else
            prompt.AddLine($"{next.Name} x{stock.CountOf(next.Product)}").Offer(ShopVerb.Use, "Take " + next.Name, () => carrier.Hold(stock.TakeNext())).Offer(ShopVerb.UseAll, "Take all " + next.Name, () => TakeAll(carrier, next.Product));
        if (stock.IsMixed) prompt.Offer(ShopVerb.Cycle, "Next item", stock.SelectNext);
        if (!carrier.Next.IsEmpty) prompt.Offer(ShopVerb.Drop, "Store everything you carry", () => StoreAll(carrier));
    }

    private void TakeAll(IShopCarrier carrier, ShopProduct product)
    {
        while (!carrier.IsFull && stock.Next.Product == product)
            carrier.Hold(stock.TakeNext());
    }

    private void StoreAll(IShopCarrier carrier)
    {
        while (!carrier.Next.IsEmpty)
            stock.TryAdd(carrier.TakeNext());
    }
}
