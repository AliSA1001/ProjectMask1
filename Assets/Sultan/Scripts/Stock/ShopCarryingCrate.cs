using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class ShopCarryingCrate : MonoBehaviour, IShopInteractable, IShopCarrier, IShopPersistent, IShopStockHolder
{
    private const string SaveKey = "crate";

    [SerializeField] private ShopProductCatalog catalog;
    [SerializeField, Min(0.5f)] private float setDownReach = 1.3f;
    [SerializeField] private Transform[] spots = Array.Empty<Transform>();

    private readonly ShopStock stock = new ShopStock();
    private readonly List<GameObject> shown = new List<GameObject>();
    private BoxCollider box;
    private ShopInteractor holder;
    private Transform dockParent;
    private Pose dockPose;

    public bool IsDocked { get; private set; } = true;
    private string Title => $"Carrying crate   {stock.UnitCount} items";

    public ShopUnit Next =>
        catalog.TryGetProduct(stock.Selected.Item, out ShopProduct product) ? ShopUnit.Tracked(product, stock.Selected) : default;

    private void Awake()
    {
        box = GetComponent<BoxCollider>();
        dockParent = transform.parent;
        dockPose = new Pose(transform.localPosition, transform.localRotation);
    }

    public bool IsHeldBy(ShopInteractor interactor) => holder == interactor;
    public int CountOf(ItemSO item) => stock.CountOf(item);
    public bool CanHold(ShopUnit unit) => unit.IsTracked;
    public string ExplainRefusal(ShopUnit unit) => unit.IsLoose ? "Set the crate down to carry this by hand" : null;
    public void Hold(ShopUnit unit) => Pack(unit.Stock);
    public void Capture(ShopSnapshot snapshot) => snapshot.AddStocks(SaveKey, stock.Stacks);

    public void Describe(ShopInteractor interactor, ShopPrompt prompt) =>
        prompt.SetTitle(Title).AddLine(SelectedLine()).Offer(ShopVerb.Use, "Pick up", () => PickUp(interactor));

    public void DescribeLoad(ShopPrompt status)
    {
        status.SetTitle(Title).AddLine(SelectedLine() ?? "Empty");
        if (stock.Stacks.Count > 1) status.Offer(ShopVerb.Cycle, "Next stack", stock.SelectNext);
        status.Offer(ShopVerb.Drop, "Set down", TrySetDown);
    }

    public ShopUnit TakeNext()
    {
        ShopUnit next = Next;
        stock.TakeOne();
        ShowContents();
        return next;
    }

    public void Pack(params InventoryStack[] stacks)
    {
        foreach (InventoryStack stack in stacks)
            stock.Add(stack);
        ShowContents();
    }

    public void Dock()
    {
        Detach();
        transform.SetParent(dockParent, false);
        transform.SetLocalPositionAndRotation(dockPose.position, dockPose.rotation);
        IsDocked = true;
    }

    public void Restore(ShopSnapshot snapshot)
    {
        stock.Replace(snapshot.TakeStocks(SaveKey));
        ShowContents();
    }

    private void PickUp(ShopInteractor interactor)
    {
        holder = interactor;
        IsDocked = false;
        box.enabled = false;
        interactor.Equip(this, transform);
    }

    private bool TrySetDown()
    {
        Transform body = holder.transform;
        Vector3 forward = Vector3.ProjectOnPlane(body.forward, Vector3.up).normalized;
        Vector3 probe = body.position + forward * setDownReach + Vector3.up * 0.35f;
        if (!Physics.Raycast(probe, Vector3.down, out RaycastHit floor, 2.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
            Vector3.Dot(floor.normal, Vector3.up) < 0.8f)
            return false;

        Vector3 scale = transform.lossyScale;
        Vector3 extents = Vector3.Scale(box.size, scale) * 0.5f;
        Quaternion rotation = Quaternion.LookRotation(forward);
        Vector3 center = floor.point + Vector3.up * (extents.y + 0.02f);
        if (Physics.Linecast(body.position, center, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
            Physics.CheckBox(center, extents, rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return false;

        Detach();
        transform.SetParent(dockParent, true);
        transform.SetPositionAndRotation(center - rotation * Vector3.Scale(box.center, scale), rotation);
        return true;
    }

    private string SelectedLine() =>
        catalog.TryGetProduct(stock.Selected.Item, out ShopProduct product) ? ShopText.Stack(stock.Selected, product) : null;

    private void ShowContents()
    {
        shown.ForEach(Destroy);
        shown.Clear();
        for (int i = 0; i < stock.Stacks.Count && i < spots.Length; i++)
            if (catalog.TryGetProduct(stock.Stacks[i].Item, out ShopProduct product))
                shown.Add(product.CreateDisplay(spots[i]));
    }

    private void Detach()
    {
        holder.Unequip();
        holder = null;
        box.enabled = true;
    }
}
