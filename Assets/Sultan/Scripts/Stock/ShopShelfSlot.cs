using TMPro;
using UnityEngine;

public sealed class ShopShelfSlot : MonoBehaviour, IShopInteractable
{
    [SerializeField] private Transform anchor;
    [SerializeField] private TMP_Text priceLabel;
    [SerializeField] private GameObject priceCard;
    [SerializeField] private ShopProduct startingProduct;

    private GameObject display;
    private ShopCustomer reservedBy;
    private ShopShelf shelf;

    public ShopUnit Unit { get; private set; }
    public bool IsEmpty => Unit.IsEmpty;
    public bool IsAvailable => !IsEmpty && reservedBy == null;

    private void Awake()
    {
        shelf = GetComponentInParent<ShopShelf>();
        Replace(ShopUnit.Loose(startingProduct));
    }

    public bool TryReserve(ShopCustomer customer)
    {
        if (!IsAvailable) return false;

        reservedBy = customer;
        return true;
    }

    public void Release(ShopCustomer customer)
    {
        if (reservedBy == customer) reservedBy = null;
    }

    public ShopUnit Take()
    {
        ShopUnit unit = Unit;
        Replace(default);
        return unit;
    }

    public void Replace(ShopUnit unit)
    {
        if (display != null) Destroy(display);
        Unit = unit;
        reservedBy = null;
        display = unit.IsEmpty ? null : unit.Product.CreateDisplay(anchor);
        if (priceCard != null) priceCard.SetActive(!unit.IsEmpty);
        if (priceLabel != null) priceLabel.text = unit.IsEmpty ? string.Empty : ShopText.Money(unit.Price);
    }

    public void Describe(ShopInteractor interactor, ShopPrompt prompt)
    {
        IShopCarrier carrier = interactor.Carrier;
        ShopUnit next = carrier.Next;
        if (IsEmpty)
        {
            prompt.SetTitle("Empty spot");
            if (!next.IsEmpty) prompt.Offer(ShopVerb.Use, "Place " + next.Name, () => Replace(carrier.TakeNext()));
        }
        else
        {
            prompt.SetTitle(Unit.Name + "   " + ShopText.Money(Unit.Price));
            if (Unit.IsTracked) prompt.AddLine(ShopText.Condition(Unit.Stock));
            if (reservedBy != null) prompt.AddLine("A customer is reaching for this");
            else if (carrier.IsFull) prompt.AddLine("You can't carry any more");
            else prompt.Offer(ShopVerb.Use, "Take " + Unit.Name, () => carrier.Hold(Take()));
        }

        if (!next.IsEmpty && shelf.HasRoom) prompt.Offer(ShopVerb.UseAll, "Fill the shelf", () => shelf.Fill(carrier));
    }
}
