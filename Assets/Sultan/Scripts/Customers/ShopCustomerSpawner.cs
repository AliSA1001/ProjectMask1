using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

public sealed class ShopCustomerSpawner : MonoBehaviour, IShopPersistent
{
    private const string ReturnNode = "Visitor_Return";

    [Serializable]
    private struct Errand
    {
        public bool asks;
        public ShopProduct want;
    }

    private enum Stage { Asking, Promised, Refused, Served }

    [SerializeField] private ShopCustomer template;
    [SerializeField] private CustomerTypeSO[] types = Array.Empty<CustomerTypeSO>();
    [SerializeField] private Errand[] errands = Array.Empty<Errand>();
    [SerializeField] private CustomerTypeSO regularType;
    [SerializeField] private ShopProduct regularWant;
    [SerializeField] private ShopHours hours;
    [SerializeField] private ShopVisit visit;
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private Vector2 spawnInterval = new Vector2(5f, 9f);
    [SerializeField, Min(0f)] private float firstVisitDelay = 2f;
    [SerializeField, Min(1)] private int maxCustomers = 3;
    [SerializeField, Min(0.5f)] private float laterHours = 3f;
    [SerializeField] private bool regularReturnsOnOpen = true;

    private readonly List<ShopCustomer> customers = new List<ShopCustomer>();
    private readonly List<(CustomerTypeSO type, ShopProduct want, int mood, float due)> expected = new List<(CustomerTypeSO, ShopProduct, int, float)>();
    private ShopCustomer regular;
    private Stage stage;
    private float regularDue;
    private bool returnAtOnce;
    private float nextVisit = float.PositiveInfinity;

    public event Action<ShopCustomer, ShopDeparture> CustomerLeft;

    public int Present => customers.Count;
    public float VisitPace { get; set; } = 1f;

    private void OnEnable()
    {
        hours.Opened += Open;
        hours.Closing += SendEveryoneHome;
    }

    private void OnDisable()
    {
        hours.Opened -= Open;
        hours.Closing -= SendEveryoneHome;
    }

    private void Update()
    {
        customers.RemoveAll(customer => customer == null);
        if (!hours.IsOpen || Time.time < nextVisit) return;

        nextVisit = Time.time + Random.Range(spawnInterval.x, spawnInterval.y) * VisitPace;
        if (customers.Count(customer => !customer.IsAside) < maxCustomers) SpawnNext();
    }

    public void Capture(ShopSnapshot snapshot)
    {
        snapshot.RegularStage = (int)stage;
        snapshot.RegularDue = regularDue;
        snapshot.Memory = visit.Memory;
        foreach (var visitor in expected)
            snapshot.AddVisitor(Array.IndexOf(types, visitor.type), visitor.want, visitor.mood, visitor.due);
    }

    public void Restore(ShopSnapshot snapshot)
    {
        stage = (Stage)snapshot.RegularStage;
        regularDue = snapshot.RegularDue;
        visit.Memory = snapshot.Memory;
        foreach (var visitor in snapshot.Visitors.Where(visitor => visitor.look >= 0 && visitor.look < types.Length))
            expected.Add((types[visitor.look], visitor.want, visitor.mood, visitor.due));
    }

    private void Open(ShopHours source)
    {
        nextVisit = Time.time + firstVisitDelay;
        returnAtOnce = regularReturnsOnOpen;
    }

    private void SpawnNext()
    {
        int due = expected.FindIndex(visitor => hours.Now >= visitor.due);
        if (regular == null && stage != Stage.Served && (returnAtOnce || hours.Now >= regularDue))
        {
            returnAtOnce = false;
            regular = Spawn(regularType, regularWant, "Regular_" + stage, 0, false);
        }
        else if (due >= 0)
        {
            var visitor = expected[due];
            expected.RemoveAt(due);
            Spawn(visitor.type, visitor.want, ReturnNode, visitor.mood, false);
        }
        else
        {
            Errand errand = errands[Random.Range(0, errands.Length)];
            Spawn(PickType(), errand.want, errand.asks ? "Visitor_Ask" : null, Random.Range(1, 4), true);
        }
    }

    private CustomerTypeSO PickType()
    {
        float roll = Random.Range(0f, types.Sum(type => type.spawnWeight));
        foreach (CustomerTypeSO type in types)
            if ((roll -= type.spawnWeight) <= 0f) return type;
        return types[types.Length - 1];
    }

    private ShopCustomer Spawn(CustomerTypeSO type, ShopProduct want, string question, int mood, bool browses)
    {
        if (!NavMesh.SamplePosition(spawnPoint.position, out NavMeshHit hit, 1f, NavMesh.AllAreas)) return null;

        ShopCustomer customer = Instantiate(template, hit.position, spawnPoint.rotation);
        customer.Dress(type);
        customer.Left += Settle;
        customers.Add(customer);
        customer.Begin(visit, want, question, mood, browses);
        return customer;
    }

    private void Settle(ShopCustomer leaver, ShopDeparture reason)
    {
        bool promised = reason == ShopDeparture.Later || reason == ShopDeparture.Tomorrow;
        float due = (reason == ShopDeparture.Later ? hours.Now + laterHours : hours.Tomorrow) + Random.Range(0f, 2f);
        if (leaver == regular)
        {
            regularDue = due;
            if (reason == ShopDeparture.Served) stage = Stage.Served;
            else if (reason == ShopDeparture.Refused) stage = Stage.Refused;
            else if (promised) stage = Stage.Promised;
        }
        else if (promised || (reason == ShopDeparture.SentHome && leaver.Question == ReturnNode))
        {
            expected.Add((leaver.Type, leaver.Want, leaver.Mood, due));
        }

        CustomerLeft?.Invoke(leaver, reason);
    }

    private void SendEveryoneHome(ShopHours source)
    {
        foreach (ShopCustomer customer in customers)
            if (customer != null) customer.Leave(ShopDeparture.SentHome);
    }
}
