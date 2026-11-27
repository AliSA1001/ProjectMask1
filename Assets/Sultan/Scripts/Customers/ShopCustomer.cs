using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

[RequireComponent(typeof(NavMeshAgent))]
public sealed class ShopCustomer : MonoBehaviour, IShopInteractable
{
    [SerializeField, Min(5f)] private float patienceSeconds = 40f;
    [SerializeField, Range(0f, 1f)] private float rearPatienceRate = 0.35f;
    [SerializeField, Min(2f)] private float browseSeconds = 14f;
    [SerializeField, Min(0.1f)] private float decisionSeconds = 0.8f;
    [SerializeField, Min(0f)] private float pickSeconds = 1.1f;
    [SerializeField, Min(5f)] private float walkTimeout = 30f;
    [SerializeField, Min(1f)] private float featuredWeight = 4f;
    [SerializeField, Min(0.5f)] private float turnSpeed = 6f;

    private NavMeshAgent agent;
    private NavMeshPath path;
    private ShopVisit visit;
    private Transform handPoint;
    private ShopShelfSlot target;
    private GameObject carried;
    private float patience;
    private int queuePosition = -1;
    private bool leaving;

    public event Action<ShopCustomer, ShopDeparture> Left;

    public ShopUnit Basket { get; private set; }
    public Transform BadgePoint { get; private set; }
    public bool IsQueueing => !Basket.IsEmpty;
    public bool IsReadyToPay => IsQueueing && queuePosition == 0 && HasArrived;
    public bool IsCarrying => carried != null;
    public float Patience => Mathf.Clamp01(patience / patienceSeconds);
    public float Speed => agent.velocity.magnitude;

    private bool HasArrived => agent.isOnNavMesh && !agent.pathPending &&
                               agent.remainingDistance <= Mathf.Max(0.2f, agent.stoppingDistance + 0.05f);

    private string Activity =>
        leaving ? "Heading out" :
        IsQueueing ? "Waiting in line with " + Basket.Name :
        target != null ? "Reaching for something" :
        "Looking around";

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        path = new NavMeshPath();
    }

    public void Dress(GameObject look)
    {
        Transform[] parts = Instantiate(look, transform, false).GetComponentsInChildren<Transform>(true);
        handPoint = Array.Find(parts, part => part.name == "HandPoint");
        BadgePoint = Array.Find(parts, part => part.name == "HeadTop");
    }

    public void Begin(ShopVisit context)
    {
        visit = context;
        patience = patienceSeconds;
        if (TryWalk(visit.Entrance)) StartCoroutine(Visit());
        else Destroy(gameObject);
    }

    public bool TryHandOver(out ShopUnit unit)
    {
        unit = Basket;
        if (!IsReadyToPay) return false;

        Basket = default;
        Leave(ShopDeparture.Served);
        return true;
    }

    public void Leave(ShopDeparture reason)
    {
        if (leaving) return;

        leaving = true;
        StopAllCoroutines();
        ReleaseClaims();
        Left?.Invoke(this, reason);
        StartCoroutine(WalkOut());
    }

    public void Describe(ShopInteractor interactor, ShopPrompt prompt)
    {
        if (IsReadyToPay)
            prompt.SetTitle(Basket.Name + "   " + ShopText.Money(Basket.Price))
                .AddLine("Patience " + ShopText.Percent(Patience))
                .Offer(ShopVerb.Use, "Ring up the sale", () => visit.Checkout.TryServe(this));
        else
            prompt.SetTitle("Customer").AddLine(Activity);
    }

    private IEnumerator Visit()
    {
        yield return Walk();
        float browseLeft = browseSeconds;
        while (!IsQueueing)
        {
            yield return new WaitForSeconds(decisionSeconds);
            browseLeft -= decisionSeconds;
            if (TryChooseGoods()) yield return Pick();
            else if (browseLeft <= 0f) Leave(ShopDeparture.FoundNothing);
            else if (HasArrived) TryWalk(visit.Shelves[Random.Range(0, visit.Shelves.Count)].StandPosition);
        }

        visit.Checkout.Join(this);
        while (true)
        {
            yield return null;
            WaitInLine();
        }
    }

    private IEnumerator Pick()
    {
        yield return Walk();
        for (float picking = 0f; picking < pickSeconds; picking += Time.deltaTime)
        {
            Face(target.transform.position);
            yield return null;
        }

        Basket = target.Take();
        target = null;
        carried = Basket.Product.CreateDisplay(handPoint);
    }

    private IEnumerator Walk()
    {
        float giveUp = Time.time + walkTimeout;
        do yield return null;
        while (!HasArrived && Time.time <= giveUp);
        if (!HasArrived) Leave(ShopDeparture.FoundNothing);
    }

    private IEnumerator WalkOut()
    {
        if (TryWalk(visit.Exit)) yield return Walk();
        Destroy(gameObject);
    }

    private bool TryChooseGoods()
    {
        if (!visit.TryPickGoods(featuredWeight, out ShopShelf shelf, out ShopShelfSlot slot) ||
            !TryWalk(shelf.StandPosition) || !slot.TryReserve(this))
            return false;

        target = slot;
        return true;
    }

    private void WaitInLine()
    {
        ShopCheckout checkout = visit.Checkout;
        int position = checkout.PositionOf(this);
        patience -= Time.deltaTime * (position == 0 ? 1f : rearPatienceRate);
        if (patience <= 0f)
        {
            Leave(ShopDeparture.LostPatience);
        }
        else if (position != queuePosition)
        {
            queuePosition = position;
            TryWalk(checkout.SpotFor(position));
        }
        else if (HasArrived)
        {
            Face(position == 0 ? checkout.CounterPosition : checkout.SpotFor(position - 1));
        }
    }

    private void ReleaseClaims()
    {
        if (target != null) target.Release(this);
        visit.Checkout.Release(this, Basket);
        if (!Basket.IsEmpty) Destroy(carried);
        Basket = default;
    }

    private void Face(Vector3 point)
    {
        Vector3 direction = point - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;

        Quaternion goal = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.Slerp(transform.rotation, goal, 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));
    }

    private bool TryWalk(Vector3 destination) =>
        agent.isOnNavMesh && NavMesh.SamplePosition(destination, out NavMeshHit hit, 1f, agent.areaMask) &&
        agent.CalculatePath(hit.position, path) && path.status == NavMeshPathStatus.PathComplete && agent.SetPath(path);
}
