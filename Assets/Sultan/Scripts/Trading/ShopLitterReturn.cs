using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

public sealed class ShopLitterReturn : MonoBehaviour, IShopPersistent
{
    [SerializeField] private ShopHours hours;
    [SerializeField, Range(0f, 1f)] private float returnChance = 0.35f;
    [SerializeField, Range(0f, 1f)] private float samePlaceChance = 0.3f;
    [SerializeField, Min(0f)] private float wander = 3f;

    private readonly Dictionary<MessSpot, Pose> homes = new Dictionary<MessSpot, Pose>();

    private void Awake()
    {
        foreach (MessSpot spot in FindObjectsByType<MessSpot>(FindObjectsSortMode.None))
            if (!spot.Regrows && !spot.Traffic && spot.Surface == MessSurface.Floor && (spot.Kind == MessKind.Litter || spot.Kind == MessKind.Stain))
                homes[spot] = new Pose(spot.transform.position, spot.transform.rotation);
    }

    private void OnEnable() => hours.DayStarted += Scatter;
    private void OnDisable() => hours.DayStarted -= Scatter;

    public void Capture(ShopSnapshot snapshot) => snapshot.Strewn = homes.Keys
        .Where(spot => spot.transform.position != homes[spot].position)
        .Select(spot => new ShopSnapshot.Spot { place = ShopCurioSave.PlaceOf(spot.transform), position = spot.transform.position, rotation = spot.transform.rotation })
        .ToList();

    public void Restore(ShopSnapshot snapshot)
    {
        Dictionary<string, ShopSnapshot.Spot> strewn = snapshot.Strewn.ToDictionary(spot => spot.place);
        foreach (MessSpot spot in homes.Keys)
            if (strewn.TryGetValue(ShopCurioSave.PlaceOf(spot.transform), out ShopSnapshot.Spot at))
                spot.transform.SetPositionAndRotation(at.position, at.rotation);
    }

    private void Scatter(ShopHours source)
    {
        foreach ((MessSpot spot, Pose home) in homes)
        {
            if (spot == null || !spot.IsClean || Random.value > returnChance) continue;

            Pose at = Random.value < samePlaceChance ? home : Elsewhere(home);
            spot.transform.SetPositionAndRotation(at.position, at.rotation);
            spot.SetDirt(1f);
        }
    }

    private Pose Elsewhere(Pose home)
    {
        Collider floor = FloorUnder(home.position);
        for (int tries = 0; tries < 8; tries++)
        {
            Vector2 step = Random.insideUnitCircle * wander;
            if (!NavMesh.SamplePosition(home.position + new Vector3(step.x, 0f, step.y), out NavMeshHit hit, 0.5f, NavMesh.AllAreas) ||
                Mathf.Abs(hit.position.y - home.position.y) > 0.25f)
                continue;

            Vector3 place = new Vector3(hit.position.x, home.position.y, hit.position.z);
            if (FloorUnder(place) != floor ||
                Physics.Linecast(home.position + Vector3.up * 0.3f, place + Vector3.up * 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                continue;
            return new Pose(place, Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up) * home.rotation);
        }

        return home;
    }

    private static Collider FloorUnder(Vector3 point) => Physics
        .RaycastAll(point + Vector3.up * 0.25f, Vector3.down, 0.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
        .Where(hit => hit.collider.GetComponentInParent<MessSpot>() == null)
        .OrderBy(hit => hit.distance)
        .Select(hit => hit.collider)
        .FirstOrDefault();
}
