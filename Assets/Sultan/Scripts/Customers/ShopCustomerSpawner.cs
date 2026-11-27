using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

public sealed class ShopCustomerSpawner : MonoBehaviour
{
    [SerializeField] private ShopCustomer template;
    [SerializeField] private GameObject[] looks = Array.Empty<GameObject>();
    [SerializeField] private ShopShift shift;
    [SerializeField] private ShopVisit visit;
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private Vector2 spawnInterval = new Vector2(5f, 9f);
    [SerializeField, Min(0f)] private float firstVisitDelay = 2f;
    [SerializeField, Min(1)] private int maxCustomers = 3;

    private readonly List<ShopCustomer> customers = new List<ShopCustomer>();
    private float nextVisit = float.PositiveInfinity;

    public event Action<ShopCustomer, ShopDeparture> CustomerLeft;

    public int Present => customers.Count;

    private void OnEnable()
    {
        shift.Opened += ScheduleFirstVisit;
        shift.Closing += SendEveryoneHome;
    }

    private void OnDisable()
    {
        shift.Opened -= ScheduleFirstVisit;
        shift.Closing -= SendEveryoneHome;
    }

    private void Update()
    {
        customers.RemoveAll(customer => customer == null);
        if (!shift.AcceptsCustomers || Time.time < nextVisit) return;

        nextVisit = Time.time + Random.Range(spawnInterval.x, spawnInterval.y);
        if (customers.Count < maxCustomers) Spawn();
    }

    private void ScheduleFirstVisit(ShopShift openedShift) => nextVisit = Time.time + firstVisitDelay;

    private void Spawn()
    {
        if (!NavMesh.SamplePosition(spawnPoint.position, out NavMeshHit hit, 1f, NavMesh.AllAreas)) return;

        ShopCustomer customer = Instantiate(template, hit.position, spawnPoint.rotation);
        customer.Dress(looks[Random.Range(0, looks.Length)]);
        customer.Left += (leaver, reason) => CustomerLeft?.Invoke(leaver, reason);
        customers.Add(customer);
        customer.Begin(visit);
    }

    private void SendEveryoneHome(ShopShift closingShift)
    {
        foreach (ShopCustomer customer in customers)
            if (customer != null) customer.Leave(ShopDeparture.SentHome);
    }
}
