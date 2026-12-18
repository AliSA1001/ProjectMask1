using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(1)]
public sealed class ShopReputationLink : MonoBehaviour, IShopPersistent
{
    [SerializeField] private ShopCustomerSpawner spawner;
    [SerializeField] private ShopCheckout checkout;
    [SerializeField] private float cleanSale = 0.2f;

    private List<ShopSnapshot.Complaint> complaints = new List<ShopSnapshot.Complaint>();

    private static ShopReputation Reputation => ShopReputation.instance;

    private void OnEnable()
    {
        spawner.CustomerLeft += Rate;
        checkout.Sold += Judge;
    }

    private void OnDisable()
    {
        spawner.CustomerLeft -= Rate;
        checkout.Sold -= Judge;
    }

    private void Start() => DayManager.instance.OnDayChanged += Comeback;

    private void OnDestroy()
    {
        if (DayManager.instance != null) DayManager.instance.OnDayChanged -= Comeback;
    }

    private void Update() => spawner.VisitPace = ShopReputation.SpawnIntervalMultiplier;

    public void Capture(ShopSnapshot snapshot)
    {
        snapshot.Complaints = new List<ShopSnapshot.Complaint>(complaints);
        if (Reputation != null) snapshot.Goodwill = Reputation.Goodwill;
    }

    public void Restore(ShopSnapshot snapshot)
    {
        complaints = snapshot.Complaints;
        if (Reputation != null && snapshot.Goodwill >= 0f) Reputation.AddGoodwill(snapshot.Goodwill - Reputation.Goodwill);
    }

    private void Rate(ShopCustomer customer, ShopDeparture reason)
    {
        if (Reputation == null) return;
        if (reason == ShopDeparture.LostPatience) Reputation.AddGoodwill(Reputation.Settings.gaveUpWaiting);
        else if (reason == ShopDeparture.FoundNothing) Reputation.AddGoodwill(Reputation.Settings.leftEmptyHanded);
    }

    private void Judge(ShopSale sale)
    {
        if (Reputation == null) return;

        ShopUnit unit = sale.Unit;
        if (unit.IsClean) Reputation.AddGoodwill(cleanSale);
        if (unit.Fake && unit.Appraisal == Appraisal.Certified)
            Reputation.AddGoodwill(Reputation.Settings.soldCertifiedForgery, "Word is out: you sold a fake as genuine");
        else if (unit.Fake && unit.Appraisal == Appraisal.None)
            complaints.Add(new ShopSnapshot.Complaint { item = unit.Name, paid = sale.Total, tier = unit.Rarity != null ? unit.Rarity.tier : 2 });
        else if (!unit.Fake && unit.Appraisal == Appraisal.Certified)
            Reputation.AddGoodwill(Reputation.Settings.soldCertifiedGenuine);
    }

    private void Comeback(int day)
    {
        if (Reputation == null) return;

        foreach (ShopSnapshot.Complaint complaint in complaints)
        {
            int refund = Reputation.Settings.refundFoundForgeries ? Mathf.Min(complaint.paid, ShopManager.instance.Money) : 0;
            if (refund > 0) ShopManager.instance.AddMoney(-refund);
            Reputation.AddGoodwill(Reputation.Settings.soldUncheckedForgery * Mathf.Max(1, complaint.tier - 1),
                $"The {complaint.item} you sold was a fake. The buyer is back" + (refund > 0 ? ", refunded " + ShopManager.FormatMoney(refund) : string.Empty));
        }

        complaints.Clear();
    }
}
