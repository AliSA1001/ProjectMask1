using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

public sealed class ShopShelfSlot : MonoBehaviour, IShopInteractable
{
    [SerializeField] private Transform anchor;
    [SerializeField] private TMP_Text priceLabel;
    [SerializeField] private GameObject priceCard;
    [SerializeField] private ShopProduct startingProduct;
    [SerializeField] private Vector3 stackStep = new Vector3(0.035f, 0f, 0.09f);

    private readonly List<ShopUnit> units = new List<ShopUnit>();
    private readonly List<GameObject> displays = new List<GameObject>();
    private readonly List<ShopCustomer> reservedBy = new List<ShopCustomer>();
    private ShopShelf shelf;

    public IReadOnlyList<ShopUnit> Units => units;
    public ShopUnit Unit => IsEmpty ? default : units[units.Count - 1];
    public bool IsEmpty => units.Count == 0;
    public bool IsAvailable => units.Count > reservedBy.Count;

    private void Awake()
    {
        shelf = GetComponentInParent<ShopShelf>();
        Replace(new[] { ShopUnit.Loose(startingProduct) });
    }

    public bool CanTake(ShopUnit unit) => !unit.IsEmpty && (IsEmpty || units.Count < shelf.SlotCapacity && Unit.StacksWith(unit));

    public bool TryReserve(ShopCustomer customer)
    {
        if (!IsAvailable) return false;

        reservedBy.Add(customer);
        return true;
    }

    public void Release(ShopCustomer customer) => reservedBy.Remove(customer);

    public ShopUnit Take(ShopCustomer customer = null)
    {
        ShopUnit unit = Unit;
        reservedBy.Remove(customer);
        if (!IsEmpty) units.RemoveAt(units.Count - 1);
        Refresh();
        return unit;
    }

    public void Put(ShopUnit unit)
    {
        units.Add(unit);
        Refresh();
    }

    public void Replace(IEnumerable<ShopUnit> source)
    {
        units.Clear();
        units.AddRange(source.Where(unit => !unit.IsEmpty));
        reservedBy.Clear();
        Refresh();
    }

    public void Describe(ShopInteractor interactor, ShopPrompt prompt)
    {
        IShopCarrier carrier = interactor.Carrier;
        ShopItemLink bench = ShopItemLink.Current;
        ShopUnit next = carrier.Next;
        ShopUnit find = next.IsEmpty && bench != null ? bench.Selected : default;
        string verb = IsEmpty ? "Place " : "Add ";
        prompt.SetTitle(IsEmpty ? "Empty spot" : Unit.Name + "   " + ShopText.Money(Unit.Price) + (shelf.SlotCapacity > 1 ? $"   {units.Count}/{shelf.SlotCapacity}" : string.Empty));
        if (!IsEmpty)
        {
            if (Unit.Wear != null) prompt.AddLine(Unit.Wear.DisplayName);
            if (Unit.Cleaned > 0) prompt.AddLine(Unit.Cleaned >= 100 ? "Spotless" : $"Cleaned {Unit.Cleaned}%");
            if (Unit.Appraisal != Appraisal.None) prompt.AddLine(Unit.Appraisal.ToString());
            if (Unit.IsTracked) prompt.AddLine(ShopText.Condition(Unit.Stock));
        }

        if (CanTake(next)) prompt.Offer(ShopVerb.Use, verb + next.Name, () => Put(carrier.TakeNext()));
        else if (CanTake(find)) prompt.Offer(ShopVerb.Use, verb + find.Name, () => Put(bench.TakeSelected()));
        else if (IsEmpty) { }
        else if (!IsAvailable) prompt.AddLine("A customer is reaching for this");
        else if (!Unit.IsClean && bench != null && bench.Accepts(Unit))
        {
            if (bench.IsFull) prompt.AddLine("You can't carry any more");
            else prompt.Offer(ShopVerb.Use, "Take " + Unit.Name, () => bench.Hold(Take()));
        }
        else if (carrier.IsFull) prompt.AddLine("You can't carry any more");
        else prompt.Offer(ShopVerb.Use, "Take " + Unit.Name, () => carrier.Hold(Take()));

        if (shelf.HasRoom(next)) prompt.Offer(ShopVerb.UseAll, "Fill the shelf", () => shelf.Fill(carrier));
    }

    private void Refresh()
    {
        displays.ForEach(Destroy);
        displays.Clear();
        for (int i = 0; i < units.Count; i++)
        {
            GameObject display = units[i].CreateDisplay(anchor);
            display.transform.localPosition += stackStep * (i - (units.Count - 1) * 0.5f);
            displays.Add(display);
        }

        if (priceCard != null) priceCard.SetActive(!IsEmpty);
        if (priceLabel != null) priceLabel.text = IsEmpty ? string.Empty : ShopText.Money(Unit.Price);
    }
}
