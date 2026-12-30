using System.Collections.Generic;
using UnityEngine;

public class IndoorZone : MonoBehaviour
{
    [SerializeField] private Vector3 size = new Vector3(6f, 3f, 6f);

    private static readonly List<IndoorZone> zones = new List<IndoorZone>();
    private static AudioListener listener;
    private static int checkedFrame = -1;
    private static bool inside;

    private void OnEnable()
    {
        zones.Add(this);
    }

    private void OnDisable()
    {
        zones.Remove(this);
    }

   
    public static Transform Listener
    {
        get
        {
            if (listener == null || !listener.isActiveAndEnabled) listener = FindFirstObjectByType<AudioListener>();
            return listener != null ? listener.transform : null;
        }
    }

    public static bool ListenerInside
    {
        get
        {
            if (checkedFrame == Time.frameCount) return inside;
            checkedFrame = Time.frameCount;
            inside = false;

            Transform ears = Listener;
            if (ears == null) return false;
            foreach (IndoorZone zone in zones)
            {
                if (zone.Contains(ears.position))
                {
                    inside = true;
                    break;
                }
            }
            return inside;
        }
    }

    private bool Contains(Vector3 point)
    {
        Vector3 local = transform.InverseTransformPoint(point);
        Vector3 half = size * 0.5f;
        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
    }

    private void OnDrawGizmos()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, 0.75f, 0.3f, 0.12f);
        Gizmos.DrawCube(Vector3.zero, size);
        Gizmos.color = new Color(1f, 0.75f, 0.3f, 0.9f);
        Gizmos.DrawWireCube(Vector3.zero, size);
    }
}