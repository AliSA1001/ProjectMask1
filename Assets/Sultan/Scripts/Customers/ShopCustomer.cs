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
    [SerializeField, Min(0.5f)] private float turnSpeed = 6f;
    [SerializeField, Min(0.1f)] private float speedScale = 0.54f;
    [SerializeField, Min(5f)] private float waitSeconds = 60f;

    private NavMeshAgent agent;
    private NavMeshPath path;
    private ShopVisit visit;
    private Transform handPoint;
    private ShopShelfSlot target;
    private GameObject carried;
    private ShopInteractor shopkeeper;
    private float patience;
    private int queuePosition = -1;
    private bool browses;
    private bool asked;
    private bool leaving;

    public event Action<ShopCustomer, ShopDeparture> Left;
    public event Action<ShopCustomer> Picking;
    public event Action<ShopCustomer> Lifted;

    public ShopUnit Basket { get; private set; }
    public string Question { get; private set; }
    public ShopProduct Want { get; private set; }
    public int Mood { get; private set; }
    public bool Searched { get; private set; }
    public ShopProduct Wanted => Basket.IsEmpty ? Want : Basket.Product;
    public CustomerTypeSO Type { get; private set; }
    public Transform BadgePoint { get; private set; }
    public Transform Carried => carried != null ? carried.transform : null;
    public bool IsQueueing => (queuePosition >= 0 || IsAside) && !leaving;
    public bool IsAtCounter => IsQueueing && queuePosition == 0 && HasArrived;
    public bool IsCarrying => carried != null;
    public bool Haggles { get; set; }
    public bool IsReadyToPay => (IsAtCounter || IsAside) && !Basket.IsEmpty;
    public bool IsAside => visit != null && visit.Checkout.IsAside(this);
    public float Patience => Mathf.Clamp01(patience / patienceSeconds);
    public float Speed => agent.velocity.magnitude;

    private string WaitingNode => Question.Remove(Question.IndexOf('_')) + "_Waiting";
    private bool HasArrived => agent.isOnNavMesh && !agent.pathPending &&
                               agent.remainingDistance <= Mathf.Max(0.2f, agent.stoppingDistance + 0.05f);

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        path = new NavMeshPath();
    }

    public void Dress(CustomerTypeSO type)
    {
        Type = type;
        agent.speed = type.moveSpeed * speedScale;
        pickSeconds = type.pickDelay;
        Transform[] parts = Instantiate(type.visualPrefab, transform, false).GetComponentsInChildren<Transform>(true);
        handPoint = Array.Find(parts, part => part.name == "HandPoint");
        BadgePoint = Array.Find(parts, part => part.name == "HeadTop");
    }

    public void Begin(ShopVisit context, ShopProduct want, string question, int mood, bool browseFirst)
    {
        visit = context;
        Want = want;
        Question = question;
        Mood = mood;
        browses = browseFirst;
        Haggles = Type != null && (question == null || !question.StartsWith("Regular")) && Random.value < Type.haggleChance;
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
                .Offer(ShopVerb.Use, Haggles && visit.Checkout.CanHaggle ? "Haggle" : "Ring up the sale", () => visit.Checkout.TryServe(this));
        else if (IsAtCounter || IsAside && HasArrived)
            prompt.Offer(ShopVerb.Use, "Talk", () => shopkeeper = interactor);
    }

    private IEnumerator Visit()
    {
        yield return Walk();
        if (browses) yield return Browse();
        if (Basket.IsEmpty && Question == null)
        {
            Leave(ShopDeparture.FoundNothing);
            yield break;
        }

        visit.Checkout.Join(this);
        while (true)
        {
            yield return null;
            if (shopkeeper == null) WaitInLine();
            else yield return Talk();
        }
    }

    private IEnumerator Browse()
    {
        for (float left = browseSeconds; left > 0f && Basket.IsEmpty; left -= decisionSeconds)
        {
            yield return new WaitForSeconds(decisionSeconds);
            if (TryChooseGoods()) yield return Pick();
            else if (HasArrived) TryWalk(visit.Shelves[Random.Range(0, visit.Shelves.Count)].StandPosition);
        }
    }

    private IEnumerator Talk()
    {
        IShopCarrier holder = shopkeeper.HolderOf(Want);
        shopkeeper = null;
        yield return visit.Talk(asked ? WaitingNode : Question, this, holder != null);
        string answer = visit.Answer;
        if (answer == "sold" && holder.TrySelect(Want))
        {
            Basket = holder.TakeNext();
            carried = Basket.CreateDisplay(handPoint);
            Lifted?.Invoke(this);
            visit.Checkout.TryServe(this);
        }
        else if (answer == "wait" || answer == "shelf")
        {
            patience = patienceSeconds;
            asked = true;
            Searched = answer == "shelf";
            if (Searched) yield return Fetch();
            else visit.Checkout.StepAside(this);
        }
        else Leave(answer switch
        {
            "later" => ShopDeparture.Later,
            "tomorrow" => ShopDeparture.Tomorrow,
            "refuse" => ShopDeparture.Refused,
            _ => ShopDeparture.Declined
        });
    }

    private IEnumerator Fetch()
    {
        visit.Checkout.Release(this, default);
        queuePosition = -1;
        yield return Browse();
        visit.Checkout.Join(this);
    }

    private IEnumerator Pick()
    {
        yield return Walk();
        Picking?.Invoke(this);
        for (float picking = 0f; picking < pickSeconds; picking += Time.deltaTime)
        {
            Face(target.transform.position);
            yield return null;
        }

        Basket = target.Take(this);
        target = null;
        carried = Basket.CreateDisplay(handPoint);
        Lifted?.Invoke(this);
    }

    private IEnumerator Walk()
    {
        float giveUp = Time.time + walkTimeout;
        do yield return null;
        while (!HasArrived && Time.time <= giveUp);
        if (!HasArrived) Leave(ShopDeparture.Stuck);
    }

    private IEnumerator WalkOut()
    {
        if (TryWalk(visit.Exit)) yield return Walk();
        Destroy(gameObject);
    }

    private bool TryChooseGoods()
    {
        if (!visit.TryPickGoods(Want, out ShopShelf shelf, out ShopShelfSlot slot) ||
            !TryWalk(shelf.StandPosition) || !slot.TryReserve(this))
            return false;

        target = slot;
        return true;
    }

    private void WaitInLine()
    {
        ShopCheckout checkout = visit.Checkout;
        int position = checkout.PositionOf(this);
        if (!ShopStationPause.Active) patience -= Time.deltaTime * (asked && Basket.IsEmpty ? patienceSeconds / waitSeconds : position == 0 ? 1f : rearPatienceRate);
        if (patience <= 0f)
        {
            Leave(ShopDeparture.LostPatience);
        }
        else if (position != queuePosition)
        {
            queuePosition = position;
            TryWalk(position < 0 ? checkout.AsideSpotFor(this) : checkout.SpotFor(position));
        }
        else if (HasArrived)
        {
            Face(position <= 0 ? checkout.CounterPosition : checkout.SpotFor(position - 1));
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
