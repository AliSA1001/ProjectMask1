using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class ShopCheckout : MonoBehaviour, IShopInteractable
{
    [SerializeField] private Transform[] queuePoints = Array.Empty<Transform>();
    [SerializeField] private Transform counterPoint;
    [SerializeField] private ShopReturnsTray returnsTray;

    private readonly List<ShopCustomer> queue = new List<ShopCustomer>();

    public event Action<ShopSale> Pricing;
    public event Action<ShopSale> Sold;

    public Vector3 CounterPosition => counterPoint.position;
    private ShopCustomer Front => queue.Count == 0 ? null : queue[0];

    public void Join(ShopCustomer customer) => queue.Add(customer);
    public int PositionOf(ShopCustomer customer) => queue.IndexOf(customer);
    public Vector3 SpotFor(int position) => queuePoints[Mathf.Clamp(position, 0, queuePoints.Length - 1)].position;

    public void Release(ShopCustomer customer, ShopUnit unpaid)
    {
        queue.Remove(customer);
        returnsTray.Add(unpaid);
    }

    public bool TryServe(ShopCustomer customer)
    {
        if (customer != Front || !customer.TryHandOver(out ShopUnit unit)) return false;

        var sale = new ShopSale(customer, unit);
        Pricing?.Invoke(sale);
        Sold?.Invoke(sale);
        return true;
    }

    public void Describe(ShopInteractor interactor, ShopPrompt prompt)
    {
        ShopCustomer front = Front;
        if (front != null && front.IsReadyToPay) front.Describe(interactor, prompt);
        else prompt.SetTitle("Counter").AddLine(front == null ? "Nobody is waiting" : "A customer is on the way");
    }
}
