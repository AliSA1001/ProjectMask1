using System.Linq;
using UnityEngine;

public sealed class ShopShelfWear : MonoBehaviour
{
    [SerializeField] private ShopHours hours;
    [SerializeField] private ShopProductCatalog catalog;
    [SerializeField] private Transform shelvesRoot;

    private void OnEnable() => hours.DayStarted += Age;
    private void OnDisable() => hours.DayStarted -= Age;

    private void Age(ShopHours source)
    {
        foreach (ShopShelfSlot slot in shelvesRoot.GetComponentsInChildren<ShopShelf>().Where(shelf => shelf.enabled).SelectMany(shelf => shelf.Slots))
            if (!slot.IsEmpty)
            {
                int days = slot.Units.Max(unit => unit.Days) + 1;
                slot.Replace(slot.Units.Select(unit => catalog.Age(unit, days)).ToList());
            }
    }
}
