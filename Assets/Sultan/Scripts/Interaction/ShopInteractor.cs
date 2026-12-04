using System;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent, RequireComponent(typeof(PlayerInput))]
public sealed class ShopInteractor : MonoBehaviour, IShopPersistent
{
    private const string HandsKey = "hands";

    [SerializeField] private Camera view;
    [SerializeField, Min(0.5f)] private float reach = 3f;
    [SerializeField] private LayerMask layers = Physics.DefaultRaycastLayers;
    [SerializeField] private Vector3 carryOffset = new Vector3(0.3f, -0.6f, 0.82f);
    [SerializeField, Min(1)] private int handCapacity = 6;

    private readonly InputActionMap keys = new InputActionMap("Shop");
    private PlayerInput input;
    private ShopLoad hands;
    private IShopCarrier equipped;
    private string useKey;
    private bool inventoryOpen;
    private bool combinedInventoryOpen;

    public event Action<ShopInteractor, ShopVerb> Acted;

    public ShopPrompt Prompt { get; } = new ShopPrompt();
    public ShopPrompt Load { get; } = new ShopPrompt();
    public IShopCarrier Carrier => equipped ?? hands;
    public int HandCount => hands.Units.Count;
    public bool CanAct => isActiveAndEnabled && input.enabled && !inventoryOpen && !combinedInventoryOpen;

    private void Awake()
    {
        hands = new ShopLoad("Hands", handCapacity);
        input = GetComponent<PlayerInput>();
        useKey = input.actions["Interact"].GetBindingDisplayString();
        Bind(ShopVerb.UseAll, "<Keyboard>/f");
        Bind(ShopVerb.Cycle, "<Keyboard>/q");
        Bind(ShopVerb.Drop, "<Keyboard>/g");
    }

    private void OnEnable()
    {
        keys.Enable();
        Inventory.OnOpenANDCloseMainInventoryEvent += SetInventoryOpen;
        CombineInventory.OnIsInCombainInventory += SetCombinedInventoryOpen;
    }

    private void OnDisable()
    {
        keys.Disable();
        Inventory.OnOpenANDCloseMainInventoryEvent -= SetInventoryOpen;
        CombineInventory.OnIsInCombainInventory -= SetCombinedInventoryOpen;
        Prompt.Clear();
    }

    private void OnDestroy() => keys.Dispose();
    private void Update() => Refresh(CanAct ? FindTarget() : null);

    public void OnInteract(InputAction.CallbackContext context)
    {
        if (context.started) Press(ShopVerb.Use);
    }

    public string KeyFor(ShopVerb verb) => verb == ShopVerb.Use ? useKey : keys[verb.ToString()].GetBindingDisplayString();
    public void Unequip() => equipped = null;
    public IShopCarrier HolderOf(ShopProduct product) => Carrier.TrySelect(product) ? Carrier : hands.TrySelect(product) ? hands : null;
    public void Capture(ShopSnapshot snapshot) => snapshot.AddUnits(HandsKey, hands.Units);
    public void Restore(ShopSnapshot snapshot) => hands.Restore(snapshot.TakeUnits(HandsKey));

    public void Equip(IShopCarrier carrier, Transform item)
    {
        while (!hands.IsEmpty && !carrier.IsFull) carrier.Hold(hands.TakeNext());
        equipped = carrier;
        item.SetParent(view.transform, false);
        item.SetLocalPositionAndRotation(carryOffset, Quaternion.identity);
    }

    private void Bind(ShopVerb verb, string binding) =>
        keys.AddAction(verb.ToString(), InputActionType.Button, binding).performed += _ => Press(verb);

    private void Press(ShopVerb verb)
    {
        if (!CanAct) return;

        Refresh(FindTarget());
        if (Prompt.Run(verb) || Load.Run(verb)) Acted?.Invoke(this, verb);
    }

    private void Refresh(IShopInteractable target)
    {
        Prompt.Clear();
        target?.Describe(this, Prompt);
        Load.Clear();
        if (equipped != null || !hands.IsEmpty) Carrier.DescribeLoad(Load);
        Load.RemoveOffersUsedBy(Prompt);
    }

    private IShopInteractable FindTarget()
    {
        Transform eye = view.transform;
        if (!Physics.Raycast(eye.position, eye.forward, out RaycastHit hit, reach, layers, QueryTriggerInteraction.Collide) ||
            hit.collider.transform.IsChildOf(transform))
            return null;

        return hit.collider.GetComponentInParent<IShopInteractable>();
    }

    private void SetInventoryOpen(bool open) => inventoryOpen = open;
    private void SetCombinedInventoryOpen(bool open) => combinedInventoryOpen = open;
}
