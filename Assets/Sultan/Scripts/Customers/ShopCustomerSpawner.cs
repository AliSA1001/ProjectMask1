using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

public sealed class ShopCustomerSpawner : MonoBehaviour, IShopPersistent
{
    private const string PromisedKey = "promised";
    private const string ReturnNode = "Visitor_Return";

    [Serializable]
    private struct Errand
    {
        public bool asks;
        public ShopProduct want;
    }

    [SerializeField] private ShopCustomer template;
    [SerializeField] private GameObject[] looks = Array.Empty<GameObject>();
    [SerializeField] private Errand[] errands = Array.Empty<Errand>();
    [SerializeField] private ShopShift shift;
    [SerializeField] private ShopVisit visit;
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private Vector2 spawnInterval = new Vector2(5f, 9f);
    [SerializeField, Min(0f)] private float firstVisitDelay = 2f;
    [SerializeField, Min(1)] private int maxCustomers = 3;

    private readonly List<ShopCustomer> customers = new List<ShopCustomer>();
    private readonly Queue<(GameObject look, ShopProduct want)> promised = new Queue<(GameObject, ShopProduct)>();
    private int returning;
    private float nextVisit = float.PositiveInfinity;

    public event Action<ShopCustomer, ShopDeparture> CustomerLeft;

    public int Present => customers.Count;

    private void OnEnable()
    {
        shift.Opened += Open;
        shift.Closing += SendEveryoneHome;
    }

    private void OnDisable()
    {
        shift.Opened -= Open;
        shift.Closing -= SendEveryoneHome;
    }

    private void Update()
    {
        customers.RemoveAll(customer => customer == null);
        if (!shift.AcceptsCustomers || Time.time < nextVisit) return;

        nextVisit = Time.time + Random.Range(spawnInterval.x, spawnInterval.y);
        if (customers.Count < maxCustomers) SpawnNext();
    }

    public void Capture(ShopSnapshot snapshot) =>
        snapshot.AddUnits(PromisedKey, promised.Select(promise => ShopUnit.Loose(promise.want)));

    public void Restore(ShopSnapshot snapshot)
    {
        foreach (ShopUnit unit in snapshot.TakeUnits(PromisedKey))
            promised.Enqueue((looks[Random.Range(0, looks.Length)], unit.Product));
    }

    private void Open(ShopShift openedShift)
    {
        nextVisit = Time.time + firstVisitDelay;
        returning = promised.Count;
    }

    private void SpawnNext()
    {
        if (returning > 0)
        {
            returning--;
            (GameObject look, ShopProduct want) = promised.Dequeue();
            Spawn(look, ReturnNode, want);
            return;
        }

        Errand errand = errands[Random.Range(0, errands.Length)];
        Spawn(looks[Random.Range(0, looks.Length)], errand.asks ? "Visitor_Ask" : null, errand.want);
    }

    private void Spawn(GameObject look, string question, ShopProduct want)
    {
        if (!NavMesh.SamplePosition(spawnPoint.position, out NavMeshHit hit, 1f, NavMesh.AllAreas)) return;

        ShopCustomer customer = Instantiate(template, hit.position, spawnPoint.rotation);
        customer.Dress(look);
        customer.Left += Settle;
        customers.Add(customer);
        customer.Begin(visit, question, want);
    }

    private void Settle(ShopCustomer leaver, ShopDeparture reason)
    {
        if (reason == ShopDeparture.Promised || (reason == ShopDeparture.SentHome && leaver.Question == ReturnNode))
            promised.Enqueue((leaver.Look, leaver.Want));
        CustomerLeft?.Invoke(leaver, reason);
    }

    private void SendEveryoneHome(ShopShift closingShift)
    {
        foreach (ShopCustomer customer in customers)
            if (customer != null) customer.Leave(ShopDeparture.SentHome);
    }
}
