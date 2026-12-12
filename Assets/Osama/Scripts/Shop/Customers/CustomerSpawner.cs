using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// spawns customers outside while the shop is open. Right click the component -> "Spawn Now" to test
[AddComponentMenu("Shop/Customers/Customer Spawner")]
[DisallowMultipleComponent]
public class CustomerSpawner : MonoBehaviour
{
    [Header("Setup")]
    [Tooltip("The Customer prefab that gets spawned. Nothing spawns if empty")]
    [SerializeField] private Customer customerPrefab;
    [Tooltip("Kinds of customer that can show up. Picked at random, weighted by each type's spawn weight")]
    [SerializeField] private CustomerTypeSO[] customerTypes;

    [Header("Points")]
    [Tooltip("Where customers appear, outside the shop. Snapped to the NavMesh. Nothing spawns if empty")]
    [SerializeField] private Transform spawnPoint;
    [Tooltip("Where they walk to first, usually just inside the door")]
    [SerializeField] private Transform entrancePoint;
    [Tooltip("Where they go when done. Empty = back to the spawn point")]
    [SerializeField] private Transform exitPoint;

    [Header("Timing")]
    [Tooltip("real seconds between two customers, picked at random in this range. With 30 s to the game hour and the "
             + "shop open 8:00 to 20:00 that is about 8 visitors a day at the start, 13 once the shop has a name")]
    [SerializeField] private Vector2 spawnInterval = new Vector2(32f, 52f);
    [Tooltip("never more than this many in the shop at once")]
    [SerializeField, Min(1)] private int maxCustomers = 2;
    [Tooltip("Only spawn while the ShopManager says the shop is open (and never without a ShopManager). Untick to spawn all the time")]
    [SerializeField] private bool onlyWhileShopOpen = true;

    private readonly List<Customer> alive = new List<Customer>();
    private float nextSpawnTime;

    public int AliveCount
    {
        get
        {
            alive.RemoveAll(c => c == null);
            return alive.Count;
        }
    }

    private void Start()
    {
        // the first one comes sooner, so the morning does not start with a long empty wait
        nextSpawnTime = Time.time + Random.Range(spawnInterval.x, spawnInterval.y) * 0.35f;
    }

    private void Update()
    {
        if (onlyWhileShopOpen && (ShopManager.instance == null || !ShopManager.instance.IsOpen)) return;
        if (Time.time < nextSpawnTime) return;

        // customers that got destroyed some other way (scene change, killed, ...) never fire OnLeft
        alive.RemoveAll(c => c == null);
        if (alive.Count >= maxCustomers)
        {
            // a full shop does not mean the next one is already waiting at the door: start a fresh wait
            ScheduleNext();
            return;
        }

        Spawn();
        ScheduleNext();
    }

    [ContextMenu("Spawn Now")]
    private void SpawnNow()
    {
        if (Application.isPlaying) Spawn();
    }

    public Customer Spawn(CustomerTypeSO type = null)
    {
        if (type == null) type = PickType();
        if (type == null || customerPrefab == null || spawnPoint == null) return null;

        // snap to the navmesh so the agent doesn't complain if the point is a bit off
        Vector3 pos = spawnPoint.position;
        if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 2f, NavMesh.AllAreas)) pos = hit.position;

        Customer customer = Instantiate(customerPrefab, pos, spawnPoint.rotation);
        customer.name = type.displayName;
        customer.Setup(type, entrancePoint, exitPoint != null ? exitPoint : spawnPoint,
            ShopManager.instance != null ? ShopManager.instance.Checkout : null);
        customer.OnLeft += HandleLeft;

        alive.Add(customer);
        return customer;
    }

    private void HandleLeft(Customer customer)
    {
        alive.Remove(customer);
    }

    private CustomerTypeSO PickType()
    {
        if (customerTypes == null || customerTypes.Length == 0) return null;

        float total = 0f;
        foreach (CustomerTypeSO t in customerTypes)
            if (t != null) total += t.spawnWeight;

        if (total <= 0f) return customerTypes[0];

        float roll = Random.Range(0f, total);
        foreach (CustomerTypeSO t in customerTypes)
        {
            if (t == null) continue;
            roll -= t.spawnWeight;
            if (roll <= 0f) return t;
        }
        return customerTypes[customerTypes.Length - 1];
    }

    private void ScheduleNext()
    {
        // a shop with a good name sees people more often
        nextSpawnTime = Time.time + Random.Range(spawnInterval.x, spawnInterval.y) * ShopReputation.SpawnIntervalMultiplier;
    }
}
