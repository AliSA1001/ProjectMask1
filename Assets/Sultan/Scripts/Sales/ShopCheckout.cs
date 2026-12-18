using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class ShopCheckout : MonoBehaviour, IShopInteractable
{
    [SerializeField] private Transform[] queuePoints = Array.Empty<Transform>();
    [SerializeField] private Transform counterPoint;
    [SerializeField] private Transform[] asidePoints = Array.Empty<Transform>();
    [SerializeField] private ShopReturnsTray returnsTray;

    private readonly List<ShopCustomer> queue = new List<ShopCustomer>();
    private readonly HashSet<ShopCustomer> waiting = new HashSet<ShopCustomer>();
    private ShopCustomer[] aside;

    public Func<ShopCustomer, bool> Haggle { get; set; }

    public event Action<ShopSale> Pricing;
    public event Action<ShopSale> Sold;

    public bool CanHaggle => Haggle != null;
    public Vector3 CounterPosition => counterPoint.position;
    private ShopCustomer Front => queue.Count == 0 ? null : queue[0];

    private void Awake() => aside = new ShopCustomer[asidePoints.Length];

    public void Join(ShopCustomer customer) => queue.Add(customer);
    public int PositionOf(ShopCustomer customer) => queue.IndexOf(customer);
    public Vector3 SpotFor(int position) => queuePoints[Mathf.Clamp(position, 0, queuePoints.Length - 1)].position;
    public bool IsAside(ShopCustomer customer) => Array.IndexOf(aside, customer) >= 0;
    public Vector3 AsideSpotFor(ShopCustomer customer) => asidePoints[Mathf.Max(0, Array.IndexOf(aside, customer))].position;

    public void StepAside(ShopCustomer customer)
    {
        int free = Array.IndexOf(aside, null);
        queue.Remove(customer);
        if (IsAside(customer)) return;
        if (free >= 0) aside[free] = customer;
        else
        {
            queue.Add(customer);
            waiting.Add(customer);
        }
    }

    public void Release(ShopCustomer customer, ShopUnit unpaid)
    {
        queue.Remove(customer);
        waiting.Remove(customer);
        int spot = Array.IndexOf(aside, customer);
        if (spot >= 0) aside[spot] = Promote();
        returnsTray.Add(unpaid);
    }

    private ShopCustomer Promote()
    {
        ShopCustomer next = queue.Find(waiting.Contains);
        queue.Remove(next);
        waiting.Remove(next);
        return next;
    }

    public bool TryServe(ShopCustomer customer, int agreed = 0)
    {
        if (customer != Front && !IsAside(customer)) return false;
        if (agreed == 0 && customer.Haggles && customer.IsReadyToPay && Haggle != null && Haggle(customer)) return true;
        if (!customer.TryHandOver(out ShopUnit unit)) return false;

        var sale = new ShopSale(customer, unit, agreed);
        Pricing?.Invoke(sale);
        Sold?.Invoke(sale);
        return true;
    }

    public void Describe(ShopInteractor interactor, ShopPrompt prompt)
    {
        ShopCustomer front = Front;
        if (front != null && front.IsAtCounter) front.Describe(interactor, prompt);
    }
}
