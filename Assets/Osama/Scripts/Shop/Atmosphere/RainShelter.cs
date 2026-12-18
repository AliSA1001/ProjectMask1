using System.Collections.Generic;
using UnityEngine;

// a roof the rain has to respect: no drop falls inside this box, and under it the rain can sound quieter.
// Put it over any covered corner of the village
[AddComponentMenu("Shop/World/Rain Shelter")]
public class RainShelter : MonoBehaviour
{
    [Tooltip("Size of the dry box around this object, in metres")]
    [SerializeField] private Vector3 size = new Vector3(6f, 5f, 6f);
    [Tooltip("How loud the rain still is for somebody standing in the box. 1 = as loud as outside")]
    [Range(0f, 1f)] [SerializeField] private float rainVolume = 1f;

    private static readonly List<RainShelter> all = new List<RainShelter>();

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    public static bool Covers(Vector3 point)
    {
        foreach (RainShelter s in all) if (s.Inside(point)) return true;
        return false;
    }

    // how loud the rain sounds at this point. Under two roofs the quieter one counts
    public static float Volume(Vector3 point)
    {
        float volume = 1f;
        foreach (RainShelter s in all) if (s.Inside(point)) volume = Mathf.Min(volume, s.rainVolume);
        return volume;
    }

    private bool Inside(Vector3 point)
    {
        Vector3 p = transform.InverseTransformPoint(point);
        return Mathf.Abs(p.x) < size.x * 0.5f && Mathf.Abs(p.y) < size.y * 0.5f && Mathf.Abs(p.z) < size.z * 0.5f;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.4f, 0.7f, 1f, 0.6f);
        Gizmos.DrawWireCube(Vector3.zero, size);
    }
}
