using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class ShopCarryingCrate : MonoBehaviour, IShopInteractable, IShopCarrier, IShopPersistent
{
    private const string SaveKey = "crate";

    [SerializeField, Min(1)] private int capacity = 20;
    [SerializeField, Min(0.5f)] private float setDownReach = 1.3f;
    [SerializeField] private Transform[] spots = Array.Empty<Transform>();

    private readonly List<GameObject> shown = new List<GameObject>();
    private ShopLoad load;
    private BoxCollider box;
    private Transform home;
    private ShopInteractor holder;

    public IReadOnlyList<ShopUnit> Units => load.Units;
    public ShopUnit Next => load.Next;
    public bool IsFull => load.IsFull;

    private void Awake()
    {
        load = new ShopLoad("Carrying crate", capacity);
        box = GetComponent<BoxCollider>();
        home = transform.parent;
    }

    public bool Has(ShopProduct product) => load.Has(product);
    public bool TrySelect(ShopProduct product) => load.TrySelect(product);
    public void Capture(ShopSnapshot snapshot) => snapshot.AddUnits(SaveKey, load.Units);

    public void Describe(ShopInteractor interactor, ShopPrompt prompt)
    {
        prompt.SetTitle($"Carrying crate   {load.Units.Count}/{capacity}");
        if (load.Units.Count + interactor.HandCount > capacity) prompt.AddLine("No room for what you are holding");
        else prompt.Offer(ShopVerb.Use, "Pick up", () => PickUp(interactor));
    }

    public void DescribeLoad(ShopPrompt status)
    {
        load.DescribeLoad(status);
        status.Offer(ShopVerb.Drop, "Set down", TrySetDown);
    }

    public void Hold(ShopUnit unit)
    {
        load.Hold(unit);
        ShowContents();
    }

    public ShopUnit TakeNext()
    {
        ShopUnit next = load.TakeNext();
        ShowContents();
        return next;
    }

    public void Restore(ShopSnapshot snapshot)
    {
        load.Restore(snapshot.TakeUnits(SaveKey));
        ShowContents();
    }

    private void PickUp(ShopInteractor interactor)
    {
        holder = interactor;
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

        holder.Unequip();
        holder = null;
        box.enabled = true;
        transform.SetParent(home, true);
        transform.SetPositionAndRotation(center - rotation * Vector3.Scale(box.center, scale), rotation);
        return true;
    }

    private void ShowContents()
    {
        shown.ForEach(Destroy);
        shown.Clear();
        shown.AddRange(load.Products.Zip(spots, (product, spot) => product.CreateDisplay(spot)));
    }
}
