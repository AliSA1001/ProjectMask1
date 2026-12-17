using System;
using System.Collections.Generic;
using UnityEngine;

// the customer brain. Walks in -> grabs stuff off the shelves -> lines up at the checkout -> leaves.
// Movement goes through ICustomerMover so the NavMesh can be swapped without touching this file
[AddComponentMenu("Shop/Customers/Customer")]
public class Customer : MonoBehaviour, IInteractable, IInteractionPrompt
{
    public enum State
    {
        Entering,
        Browsing, // shelves are empty, hang around a bit and look again
        WalkingToShelf,
        Taking,
        WalkingToCheckout,
        WaitingForCheckout,
        Leaving
    }

    [Header("Setup")]
    [Tooltip("What kind of customer this is (speed, patience, what they want, look). The spawner fills it in, set it only for a customer placed by hand")]
    [SerializeField] private CustomerTypeSO customerType;

    [Header("Parts (set up by the Tools > Shop builders)")]
    [Tooltip("Child point where a grabbed item is held. Replaced by the \"HandPoint\" of the real character model if it has one")]
    [SerializeField] private Transform handPoint;

    [Header("Placeholder look")]
    [Tooltip("Child that holds the placeholder body. Swapped for the customer type's model if it has one")]
    [SerializeField] private Transform visualRoot;
    [Tooltip("Placeholder body renderer, tinted with the customer type's body colour")]
    [SerializeField] private Renderer bodyRenderer;
    [Tooltip("Placeholder mask renderer, tinted with the customer type's mask colour")]
    [SerializeField] private Renderer maskRenderer;

    [Header("Tuning")]
    [Tooltip("Seconds the customer hangs around before looking at the shelves again when nothing was for sale")]
    [SerializeField, Min(0f)] private float browseTime = 3f;
    [Tooltip("How many times they look again on empty shelves before leaving unhappy")]
    [SerializeField, Min(0)] private int maxBrowseTries = 3;
    [Tooltip("How fast they turn to face the shelf or the counter, in degrees per second")]
    [SerializeField, Min(0f)] private float turnSpeed = 360f;

    public CustomerTypeSO Type => customerType;
    public State CurrentState { get; private set; }
    public IReadOnlyList<ShopUnit> Basket => basket;
    public int BasketCount => basket.Count;
    public int BasketTotal { get; private set; }
    public bool Paid { get; private set; }
    // the counter sets this while the player is busy ringing this customer up (haggling), so the patience stops
    public bool BeingServed { get; set; }
    public bool IsWaitingForCheckout => CurrentState == State.WaitingForCheckout;
    public bool IsCarrying => handVisual != null;
    public Transform HandItem => handVisual != null ? handVisual.transform : null;
    private const float HandMax = 0.26f;

    // 1 = all the patience left, 0 = about to give up (the badge over the head shows this as a ring)
    public float PatienceLeft01 => Patience > 0f ? 1f - Mathf.Clamp01((Time.time - queueJoinTime) / Patience) : 1f;

    // what a customer with a shopping list came for, for the thought bubble. Null for "anything"
    public Sprite WantedIcon
    {
        get
        {
            if (customerType == null || customerType.wantedProducts == null) return null;
            foreach (ShopProduct p in customerType.wantedProducts)
                if (p != null && p.Icon != null) return p.Icon;
            return null;
        }
    }

    public enum Unhappy
    {
        NothingToBuy,
        StormedOut,
        WaitedTooLong
    }

    // any customer leaving in a bad mood, the reputation listens to this
    public static event Action<Customer, Unhappy> AnyLeftUnhappy;

    public event Action<Customer, State> OnStateChanged;
    public event Action<Customer, ShopUnit, Vector3> OnTook; // lifted an item off a shelf, and where
    public event Action<Customer> OnLeft; // fired right before the object gets destroyed

    private ICustomerMover mover;
    private CheckoutCounter checkout;
    private Transform entrancePoint;
    private Transform exitPoint;

    private readonly List<ShopUnit> basket = new List<ShopUnit>();
    private ShelfSlot targetSlot;
    private int itemsWanted;
    private int browseTries;
    private float stateTimer;
    private float queueJoinTime;
    private GameObject handVisual;

    private float PickDelay => customerType != null ? customerType.pickDelay : 1f;
    private float Patience => customerType != null ? customerType.patience : 0f;

    private void Awake()
    {
        mover = GetComponent<ICustomerMover>();
        if (mover == null)
            Debug.LogError("Customer has no ICustomerMover, add a NavMeshCustomerMover", this);
    }

    // the spawner calls this right after Instantiate. Everything is optional so a customer
    // dropped into the scene by hand still works
    public void Setup(CustomerTypeSO type, Transform entrance, Transform exit, CheckoutCounter counter)
    {
        customerType = type;
        entrancePoint = entrance;
        exitPoint = exit;
        checkout = counter;
    }

    private void Start()
    {
        if (checkout == null)
            checkout = ShopManager.instance != null ? ShopManager.instance.Checkout : FindFirstObjectByType<CheckoutCounter>();

        if (customerType != null)
        {
            ApplyLook();
            mover.SetSpeed(customerType.moveSpeed);
            itemsWanted = customerType.RollItemCount();
        }
        else
        {
            itemsWanted = 1;
        }

        if (entrancePoint != null)
        {
            mover.MoveTo(entrancePoint.position);
            SetState(State.Entering);
        }
        else
        {
            LookForProduct();
        }
    }

    private void Update()
    {
        if (mover == null) return;
        stateTimer += Time.deltaTime;

        switch (CurrentState)
        {
            case State.Entering:
                if (mover.HasArrived) LookForProduct();
                break;

            case State.Browsing:
                if (stateTimer >= browseTime) LookForProduct();
                break;

            case State.WalkingToShelf:
                if (targetSlot == null || targetSlot.IsEmpty)
                {
                    // somebody (probably the player) grabbed it before we got there
                    LookForProduct();
                }
                else if (mover.HasArrived)
                {
                    mover.Stop();
                    SetState(State.Taking);
                }
                break;

            case State.Taking:
                if (targetSlot != null) FaceTowards(targetSlot.transform.position);
                if (stateTimer >= PickDelay) GrabProduct();
                break;

            case State.WalkingToCheckout:
                if (mover.HasArrived)
                {
                    mover.Stop();
                    SetState(State.WaitingForCheckout);
                }
                break;

            case State.WaitingForCheckout:
                if (checkout != null) FaceTowards(checkout.transform.position);
                if (!BeingServed && Patience > 0f && Time.time - queueJoinTime > Patience) GiveUp();
                break;

            case State.Leaving:
                if (mover.HasArrived) Despawn();
                break;
        }
    }

    // ---------- shopping ----------

    private void LookForProduct()
    {
        ClearTarget();

        if (basket.Count < itemsWanted && ShopManager.instance != null)
            targetSlot = ShopManager.instance.FindSlotFor(this);

        if (targetSlot != null)
        {
            targetSlot.TryReserve(this);
            mover.MoveTo(targetSlot.Shelf.CustomerStandPoint.position);
            SetState(State.WalkingToShelf);
        }
        else if (basket.Count > 0)
        {
            GoToCheckout();
        }
        else if (browseTries < maxBrowseTries)
        {
            browseTries++;
            SetState(State.Browsing);
        }
        else
        {
            AnyLeftUnhappy?.Invoke(this, Unhappy.NothingToBuy);
            Leave(); // nothing to buy
        }
    }

    public bool Wants(ShopProduct product)
    {
        return customerType == null || customerType.Wants(product);
    }

    private void GrabProduct()
    {
        if (targetSlot != null && !targetSlot.IsEmpty)
        {
            int price = targetSlot.Price; // read it before Take() clears it
            Vector3 from = targetSlot.transform.position;
            ShopUnit item = targetSlot.Take();
            if (!item.IsEmpty)
            {
                basket.Add(item);
                BasketTotal += price;
                ShowInHand(item);
                OnTook?.Invoke(this, item, from);
            }
        }

        targetSlot = null;
        LookForProduct(); // keeps going until the basket is full
    }

    private void ClearTarget()
    {
        if (targetSlot != null) targetSlot.ReleaseReservation(this);
        targetSlot = null;
    }

    private void ShowInHand(ShopUnit item)
    {
        if (handPoint == null || item.Product.DisplayPrefab == null) return;

        if (handVisual != null) Destroy(handVisual);
        handVisual = Instantiate(item.Product.DisplayPrefab, handPoint.position, transform.rotation * Quaternion.Euler(0f, 180f, 0f), handPoint);
        foreach (Collider c in handVisual.GetComponentsInChildren<Collider>()) c.enabled = false;
        foreach (Renderer r in handVisual.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        item.ApplyLook(handVisual);

        // held like a real thing: big pieces are carried a little smaller so they fit in one hand and do not swallow
        // the arm, and it sits on the palm (the models stand on their bottom)
        Bounds b = default;
        bool any = false;
        foreach (Renderer r in handVisual.GetComponentsInChildren<Renderer>())
        {
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        if (any)
        {
            float biggest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (biggest > HandMax) handVisual.transform.localScale *= HandMax / biggest;
        }
    }

    // ---------- checkout ----------

    private void GoToCheckout()
    {
        if (checkout == null)
        {
            Leave();
            return;
        }

        queueJoinTime = Time.time;
        mover.MoveTo(checkout.Join(this));
        SetState(State.WalkingToCheckout);
    }

    // the counter calls this when the line moves forward
    public void MoveToQueueSpot(Vector3 position)
    {
        if (CurrentState != State.WalkingToCheckout && CurrentState != State.WaitingForCheckout) return;

        mover.MoveTo(position);
        SetState(State.WalkingToCheckout);
    }

    // the counter calls this once the player rang them up
    public void CompletePurchase()
    {
        Paid = true;
        if (checkout != null) checkout.Leave(this);
        Leave();
    }

    // stormed off without paying (haggling went too far). The goods go back on a shelf that takes them,
    // whatever does not fit lands on the floor by the counter so nothing is lost
    public void WalkOut()
    {
        Vector3 drop = checkout != null ? checkout.transform.position + checkout.transform.forward * 0.8f : transform.position;
        foreach (ShopUnit item in basket)
        {
            bool placed = false;
            foreach (Shelf shelf in Shelf.All)
            {
                foreach (ShelfSlot slot in shelf.Slots)
                {
                    if (!slot.CanAccept(item)) continue;
                    placed = slot.TryPlace(item);
                    if (placed) break;
                }
                if (placed) break;
            }

            if (!placed)
            {
                Vector2 jitter = UnityEngine.Random.insideUnitCircle * 0.3f;
                PickupItem.Spawn(item, drop + new Vector3(jitter.x, 0.05f, jitter.y), Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
            }
        }

        basket.Clear();
        BasketTotal = 0;
        if (handVisual != null) Destroy(handVisual);
        if (checkout != null) checkout.Leave(this);
        AnyLeftUnhappy?.Invoke(this, Unhappy.StormedOut);
        Leave();
    }

    private void GiveUp()
    {
        // ran out of patience. Right now they just walk off with the stuff,
        // change this if you'd rather have them put it back or drop it
        if (checkout != null) checkout.Leave(this);
        AnyLeftUnhappy?.Invoke(this, Unhappy.WaitedTooLong);
        Leave();
    }

    private void Leave()
    {
        ClearTarget();
        SetState(State.Leaving);

        if (exitPoint != null) mover.MoveTo(exitPoint.position);
        else Despawn();
    }

    private void Despawn()
    {
        OnLeft?.Invoke(this);
        Destroy(gameObject);
    }

    // ---------- helpers ----------

    private void SetState(State newState)
    {
        CurrentState = newState;
        stateTimer = 0f;
        OnStateChanged?.Invoke(this, newState);
    }

    private void FaceTowards(Vector3 point)
    {
        Vector3 dir = point - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;

        Quaternion target = Quaternion.LookRotation(dir);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
    }

    private static Transform FindChild(Transform t, string name)
    {
        foreach (Transform c in t)
        {
            if (c.name == name) return c;
            Transform f = FindChild(c, name);
            if (f != null) return f;
        }
        return null;
    }

    private void ApplyLook()
    {
        if (customerType.visualPrefab != null && visualRoot != null)
        {
            // real character instead of the placeholder capsule. It brings its own hand to hold the goods in
            Destroy(visualRoot.gameObject);
            visualRoot = Instantiate(customerType.visualPrefab, transform).transform;
            Transform hand = FindChild(visualRoot, "HandPoint");
            if (hand != null)
            {
                if (handPoint != null && handPoint != hand) Destroy(handPoint.gameObject);
                handPoint = hand;
            }
            return;
        }

        if (bodyRenderer != null) bodyRenderer.material.color = customerType.bodyColor;
        if (maskRenderer != null) maskRenderer.material.color = customerType.maskColor;
    }

    // ---------- player interaction (looking at the customer while he waits) ----------

    public string GetPrompt()
    {
        string label = customerType != null ? customerType.displayName : "Customer";

        if (IsWaitingForCheckout && checkout != null && checkout.Front == this)
            return $"{label} - {BasketCount} item(s) - {ShopManager.FormatMoney(BasketTotal)}\n>Complete sale";

        if (CurrentState == State.WalkingToCheckout || CurrentState == State.WaitingForCheckout)
            return $"{label}\nWaiting in line";

        return label;
    }

    public void Interact()
    {
        if (checkout != null) checkout.TryServe(this);
    }
}
