using System.Collections.Generic;
using UnityEngine;

// marks the inside of the shop: one box per room. Other systems ask ShopInterior.Contains(point) to know if the
// player is indoors (the light dims to indoor levels, the birds outside get muffled). Put it on the building,
// the boxes are in the building's local space
[AddComponentMenu("Shop/Atmosphere/Shop Interior")]
public class ShopInterior : MonoBehaviour
{
    private static readonly List<ShopInterior> all = new List<ShopInterior>();

    [Tooltip("centre and size of every room, local to this object, in metres. Select the object to see the boxes")]
    [SerializeField] private Bounds[] rooms = { new Bounds(new Vector3(0f, 1.5f, 0f), new Vector3(10f, 3f, 10f)) };

    public IReadOnlyList<Bounds> Rooms => rooms;

    private void OnEnable()
    {
        if (!all.Contains(this)) all.Add(this);
    }

    private void OnDisable()
    {
        all.Remove(this);
    }

    public static bool Contains(Vector3 worldPoint)
    {
        foreach (ShopInterior interior in all)
            if (interior.ContainsPoint(worldPoint)) return true;
        return false;
    }

    // a random spot on the floor of some room, for creaks and mice
    public static bool RandomFloorPoint(out Vector3 point)
    {
        point = Vector3.zero;
        if (all.Count == 0) return false;
        ShopInterior interior = all[Random.Range(0, all.Count)];
        if (interior.rooms == null || interior.rooms.Length == 0) return false;

        Bounds b = interior.rooms[Random.Range(0, interior.rooms.Length)];
        Vector3 local = new Vector3(Random.Range(b.min.x, b.max.x), b.min.y + 0.1f, Random.Range(b.min.z, b.max.z));
        point = interior.transform.TransformPoint(local);
        return true;
    }

    // a random spot just under the ceiling of some room, where the thunder shakes dust out of the boards
    public static bool RandomCeilingPoint(out Vector3 point)
    {
        point = Vector3.zero;
        if (all.Count == 0) return false;
        ShopInterior interior = all[Random.Range(0, all.Count)];
        if (interior.rooms == null || interior.rooms.Length == 0) return false;

        Bounds b = interior.rooms[Random.Range(0, interior.rooms.Length)];
        Vector3 local = new Vector3(Random.Range(b.min.x + 0.4f, b.max.x - 0.4f), b.max.y - 0.04f, Random.Range(b.min.z + 0.4f, b.max.z - 0.4f));
        point = interior.transform.TransformPoint(local);
        return true;
    }

    public bool ContainsPoint(Vector3 worldPoint)
    {
        Vector3 local = transform.InverseTransformPoint(worldPoint);
        foreach (Bounds b in rooms)
            if (b.Contains(local)) return true;
        return false;
    }

    public void SetRooms(Bounds[] value)
    {
        rooms = value;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.9f, 0.7f, 0.3f, 0.5f);
        foreach (Bounds b in rooms) Gizmos.DrawWireCube(b.center, b.size);
    }
}
