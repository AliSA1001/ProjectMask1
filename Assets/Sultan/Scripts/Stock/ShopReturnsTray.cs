using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed class ShopReturnsTray : MonoBehaviour, IShopInteractable, IShopPersistent
{
    private const string SaveKey = "returns";

    [SerializeField] private Transform[] spots = Array.Empty<Transform>();

    private readonly ShopStock stock = new ShopStock();
    private readonly List<GameObject> displays = new List<GameObject>();

    public void Capture(ShopSnapshot snapshot) => snapshot.AddUnits(SaveKey, stock.Units);

    public void Add(ShopUnit unit)
    {
        if (stock.TryAdd(unit)) Refresh();
    }

    public void Restore(ShopSnapshot snapshot)
    {
        stock.Replace(snapshot.TakeUnits(SaveKey));
        Refresh();
    }

    public void Describe(ShopInteractor interactor, ShopPrompt prompt)
    {
        IShopCarrier carrier = interactor.Carrier;
        prompt.SetTitle($"Returns crate   {stock.Count} waiting");
        if (stock.Count == 0) prompt.AddLine("Unpaid goods end up here");
        else if (carrier.IsFull) prompt.AddLine("You can't carry any more");
        else
            prompt.Offer(ShopVerb.Use, "Collect " + stock.Next.Name, () => Collect(carrier, 1)).Offer(ShopVerb.UseAll, "Collect all", () => Collect(carrier, stock.Count));
    }

    private void Collect(IShopCarrier carrier, int amount)
    {
        for (int i = 0; i < amount && !carrier.IsFull; i++)
            carrier.Hold(stock.TakeNext());
        Refresh();
    }

    private void Refresh()
    {
        displays.ForEach(Destroy);
        displays.Clear();
        displays.AddRange(stock.Units.Zip(spots, (unit, spot) => unit.Product.CreateDisplay(spot)));
    }
}
