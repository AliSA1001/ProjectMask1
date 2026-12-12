using UnityEngine;

// A wire (or a thin rope) hung between this object and another point, sagging in the middle like a real one.
// Builds a thin tube mesh when the game starts and when you change it in the editor. Crows can sit on it: give it
// perches and they are spread along the sag.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
[AddComponentMenu("Shop/Street/Hanging Wire")]
public class HangingWire : MonoBehaviour
{
    [Tooltip("Where the wire ends (the start is this object)")]
    [SerializeField] private Transform end;
    [Tooltip("How far the middle hangs below the straight line, in metres")]
    [SerializeField, Min(0f)] private float sag = 0.6f;
    [Tooltip("Thickness of the wire in metres")]
    [SerializeField, Min(0.002f)] private float thickness = 0.03f;
    [Tooltip("How many pieces the curve is made of")]
    [SerializeField, Range(4, 64)] private int pieces = 24;
    [Tooltip("Crow perches to spread along the wire (they are moved onto it, facing across it)")]
    [SerializeField] private CrowPerch[] perches;
    [Tooltip("How much the wire sways in the wind, in metres")]
    [SerializeField, Min(0f)] private float sway = 0.03f;

    private Mesh mesh;
    private Vector3 builtFrom, builtTo;
    private float builtSag;

    private void OnEnable() { Build(); }
    private void OnValidate() { if (isActiveAndEnabled) Build(); }

    private void Update()
    {
        if (end == null) return;
        if (transform.position != builtFrom || end.position != builtTo || !Mathf.Approximately(sag, builtSag)) Build();
        else if (Application.isPlaying && sway > 0f) Build();
    }

    // the point a fraction t (0..1) along the wire, in world space
    public Vector3 PointAt(float t)
    {
        Vector3 a = transform.position, b = end != null ? end.position : a;
        float wind = Application.isPlaying ? Mathf.Sin(Time.time * 0.9f + a.x) * sway : 0f;
        float s = 4f * t * (1f - t);
        return Vector3.Lerp(a, b, t) + Vector3.down * (sag * s) + Vector3.Cross((b - a).normalized, Vector3.up) * (wind * s);
    }

    private void Build()
    {
        if (end == null) return;
        if (mesh == null) { mesh = new Mesh { name = "Wire" }; mesh.MarkDynamic(); }
        GetComponent<MeshFilter>().sharedMesh = mesh;
        builtFrom = transform.position; builtTo = end.position; builtSag = sag;

        const int Sides = 5;
        var v = new Vector3[(pieces + 1) * Sides];
        var n = new Vector3[v.Length];
        var tri = new int[pieces * Sides * 6];
        Vector3 along = (builtTo - builtFrom).normalized;
        Vector3 side = Vector3.Cross(along, Vector3.up).normalized;
        if (side.sqrMagnitude < 0.5f) side = Vector3.right;
        Vector3 up = Vector3.Cross(side, along);
        float r = thickness * 0.5f;
        for (int i = 0; i <= pieces; i++)
        {
            Vector3 p = transform.InverseTransformPoint(PointAt(i / (float)pieces));
            for (int k = 0; k < Sides; k++)
            {
                float a = k / (float)Sides * Mathf.PI * 2f;
                Vector3 dir = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                Vector3 local = transform.InverseTransformDirection(dir);
                v[i * Sides + k] = p + local * r / Mathf.Max(transform.lossyScale.x, 1e-4f);
                n[i * Sides + k] = local;
            }
        }
        int t = 0;
        for (int i = 0; i < pieces; i++)
            for (int k = 0; k < Sides; k++)
            {
                int a = i * Sides + k, b = i * Sides + (k + 1) % Sides;
                tri[t++] = a; tri[t++] = b; tri[t++] = a + Sides;
                tri[t++] = b; tri[t++] = b + Sides; tri[t++] = a + Sides;
            }
        mesh.Clear();
        mesh.vertices = v; mesh.normals = n; mesh.triangles = tri;
        mesh.RecalculateBounds();

        if (perches != null && !Application.isPlaying)
            for (int i = 0; i < perches.Length; i++)
            {
                if (perches[i] == null) continue;
                float f = (i + 1f) / (perches.Length + 1f);
                perches[i].transform.position = PointAt(f) + Vector3.up * r;
                perches[i].transform.rotation = Quaternion.LookRotation(side);
            }
    }

    private void OnDrawGizmosSelected()
    {
        if (end == null) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(transform.position, end.position);
    }
}
