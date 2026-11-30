using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed class ShopSupplyChute : MonoBehaviour, IShopInteractable, IShopPersistent
{
    private const string SaveKey = "chute";

    [SerializeField] private ShopHours hours;
    [SerializeField] private ShopTill till;
    [SerializeField] private ShopProduct[] staples = Array.Empty<ShopProduct>();
    [SerializeField, Min(1)] private int batchPerStaple = 3;
    [SerializeField, Min(1)] private int capacity = 12;
    [SerializeField, Min(0.5f)] private float dropHours = 3f;
    [SerializeField, Range(0.1f, 1f)] private float costRate = 0.5f;
    [SerializeField] private Transform[] spots = Array.Empty<Transform>();

    private readonly List<GameObject> displays = new List<GameObject>();
    private ShopStock stock;
    private float nextDrop;

    public event Action<int> Dropped;

    private void Awake() => stock = new ShopStock(capacity);

    private void Update()
    {
        if (hours.IsOpen && hours.Now >= nextDrop) Drop();
    }

    public void Capture(ShopSnapshot snapshot)
    {
        snapshot.AddUnits(SaveKey, stock.Units);
        snapshot.NextDrop = nextDrop;
    }

    public void Restore(ShopSnapshot snapshot)
    {
        stock.Replace(snapshot.TakeUnits(SaveKey));
        nextDrop = snapshot.NextDrop;
        Refresh();
    }

    public void Describe(ShopInteractor interactor, ShopPrompt prompt)
    {
        IShopCarrier carrier = interactor.Carrier;
        ShopUnit next = stock.Next;
        prompt.SetTitle($"Supply chute   {stock.Count}/{capacity}");
        if (next.IsEmpty)
        {
            prompt.AddLine("Ration tins and bandages slide down every few minutes while the shop is open");
            return;
        }

        int cost = CostOf(next);
        prompt.AddLine($"{next.Name} x{stock.CountOf(next.Product)}   {ShopText.Money(cost)} each");
        if (carrier.IsFull) prompt.AddLine("You can't carry any more");
        else if (till.Balance < cost) prompt.AddLine("Not enough money");
        else
            prompt.Offer(ShopVerb.Use, $"Buy {next.Name} for {ShopText.Money(cost)}", () => TryBuy(carrier)).Offer(ShopVerb.UseAll, "Buy all " + next.Name, () => BuyAll(carrier, next.Product));
        if (stock.IsMixed) prompt.Offer(ShopVerb.Cycle, "Next item", stock.SelectNext);
    }

    private void Drop()
    {
        nextDrop = hours.Now + dropHours;
        int before = stock.Count;
        for (int i = 0; i < batchPerStaple; i++)
            foreach (ShopProduct staple in staples)
                stock.TryAdd(ShopUnit.Loose(staple));
        Refresh();
        if (stock.Count > before) Dropped?.Invoke(stock.Count - before);
    }

    private int CostOf(ShopUnit unit) => Mathf.CeilToInt(unit.Price * costRate);

    private bool TryBuy(IShopCarrier carrier)
    {
        ShopUnit next = stock.Next;
        if (next.IsEmpty || carrier.IsFull || !till.TrySpend(CostOf(next))) return false;

        carrier.Hold(stock.TakeNext());
        Refresh();
        return true;
    }

    private void BuyAll(IShopCarrier carrier, ShopProduct product)
    {
        while (stock.Next.Product == product && TryBuy(carrier)) { }
    }

    private void Refresh()
    {
        displays.ForEach(Destroy);
        displays.Clear();
        displays.AddRange(stock.Units.Zip(spots, (unit, spot) => unit.Product.CreateDisplay(spot)));
    }
}
