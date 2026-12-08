using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed class ShopMessSave : MonoBehaviour, IShopPersistent
{
    public void Capture(ShopSnapshot snapshot) =>
        snapshot.Dust = MessSpot.All.Select(spot => new ShopSnapshot.Amount { place = ShopCurioSave.PlaceOf(spot.transform), value = spot.Dirt }).ToList();

    public void Restore(ShopSnapshot snapshot)
    {
        Dictionary<string, float> dust = snapshot.Dust.ToDictionary(entry => entry.place, entry => entry.value);
        foreach (MessSpot spot in MessSpot.All)
            if (dust.TryGetValue(ShopCurioSave.PlaceOf(spot.transform), out float dirt)) spot.SetDirt(dirt);
    }
}
