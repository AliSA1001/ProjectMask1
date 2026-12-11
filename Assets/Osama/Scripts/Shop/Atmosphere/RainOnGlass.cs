using UnityEngine;

// rain on the window panes. Lays a thin sheet just outside every pane and draws the drops on it
// (Osama/Shop/Rain On Glass): they bead up while it rains, run down in jerks, catch the lamps and flare when the
// lightning goes. Dry glass shows nothing. The sheets are made at the start, so the panes must stay where they
// are (an upgrade only swaps their material). One in the scene, the scene builder adds it with the panes
[AddComponentMenu("Shop/Atmosphere/Rain On Glass")]
[DisallowMultipleComponent]
public class RainOnGlass : MonoBehaviour
{
    [Tooltip("The drops material (Osama/Shop/Rain On Glass). Nothing shows if empty")]
    [SerializeField] private Material dropsMaterial;
    [Tooltip("The window panes to rain on")]
    [SerializeField] private Renderer[] panes;
    [Tooltip("Where the middle of the building is: a sheet goes on the side of its pane away from here")]
    [SerializeField] private Transform inside;

    private static readonly int PaneSizeId = Shader.PropertyToID("_PaneSize");

    private void Start()
    {
        if (dropsMaterial == null || panes == null) return;
        Vector3 middle = inside != null ? inside.position : transform.position;
        foreach (Renderer pane in panes)
            if (pane != null) Sheet(pane, middle);
    }

    private void Sheet(Renderer pane, Vector3 middle)
    {
        Bounds b = pane.bounds;
        // a pane is thin one way: that way is through it, and the outside is the side away from the middle
        bool alongZ = b.size.x < b.size.z;
        Vector3 outward = alongZ ? Vector3.right : Vector3.forward;
        if (Vector3.Dot(b.center - middle, outward) < 0f) outward = -outward;
        float width = alongZ ? b.size.z : b.size.x;
        float height = b.size.y;

        GameObject go = new GameObject("Rain On " + pane.name);
        go.transform.SetParent(transform, false);
        // the sheet faces out of the building, a couple of millimetres off the glass
        go.transform.SetPositionAndRotation(b.center + outward * (Mathf.Min(b.size.x, b.size.z) * 0.5f + 0.002f),
                                            Quaternion.LookRotation(-outward, Vector3.up));

        go.AddComponent<MeshFilter>().sharedMesh = Quad(width, height);
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = dropsMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        MaterialPropertyBlock block = new MaterialPropertyBlock();
        block.SetVector(PaneSizeId, new Vector4(width, height, 0f, 0f));
        r.SetPropertyBlock(block);
    }

    // a flat sheet, middle at 0, u across and v up, so the drops can tell which way is down
    private static Mesh Quad(float width, float height)
    {
        float x = width * 0.5f, y = height * 0.5f;
        Mesh m = new Mesh { name = "Rain Sheet" };
        m.vertices = new[] { new Vector3(-x, -y, 0f), new Vector3(x, -y, 0f), new Vector3(-x, y, 0f), new Vector3(x, y, 0f) };
        m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
        Vector4 t = new Vector4(1f, 0f, 0f, -1f);
        m.tangents = new[] { t, t, t, t };
        m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        m.RecalculateBounds();
        return m;
    }
}
