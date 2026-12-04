using UnityEngine;

// a beam of sun (or moon) light coming in through a window, with dust drifting in it. Sits in the window opening,
// its local +Z points INTO the room and X/Y span the glass. Each frame the beam is stretched along the real light
// direction until it hits the floor, and it fades with the angle of the light, the time of day and how grimy the
// window is. Needs a soft additive material (Particles/Unlit, Additive, both faces) that fades along V
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
[AddComponentMenu("Shop/Atmosphere/Light Shaft")]
public class LightShaft : MonoBehaviour
{
    [Header("Beam")]
    [Tooltip("width and height of the glass, in metres")]
    [SerializeField] private Vector2 size = new Vector2(1.6f, 1.2f);
    [Tooltip("Longest the beam can get, in metres, when it does not reach the floor first")]
    [SerializeField, Min(0f)] private float maxLength = 7f;
    [Tooltip("world height of the floor the beam lands on")]
    [SerializeField] private float floorHeight = 0.01f;
    [Tooltip("How bright the beam is. 0 = invisible")]
    [Range(0f, 2f)] [SerializeField] private float strength = 0.45f;
    [Tooltip("the grime on this window, a dirty window lets less light in")]
    [SerializeField] private MessSpot grime;
    [Tooltip("How much a fully dirty window dims the beam and the fill light, 0..1. 1 = a dirty window lets no light in")]
    [Range(0f, 1f)] [SerializeField] private float grimeDims = 0.65f;

    [Header("Daylight through the window (optional)")]
    [Tooltip("a soft spot light into the room that follows the daylight, beam or no beam")]
    [SerializeField] private Light fill;
    [Tooltip("Intensity of the fill light at full daylight with a clean window")]
    [SerializeField, Min(0f)] private float fillStrength = 2f;

    [Header("Dust in the beam (optional)")]
    [Tooltip("Particle system for the dust specks. It gets shaped to the beam by itself")]
    [SerializeField] private ParticleSystem motes;
    [Tooltip("Dust specks per second in a full beam. A dirtier shop has more")]
    [SerializeField, Min(0f)] private float motesPerSecond = 18f;

    private Mesh mesh;
    private MeshRenderer view;
    private MaterialPropertyBlock block;
    private Vector3 builtFor;
    private float rebuildTimer;

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private readonly Vector3[] verts = new Vector3[16];

    private void Awake()
    {
        view = GetComponent<MeshRenderer>();
        view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        view.receiveShadows = false;
        block = new MaterialPropertyBlock();

        mesh = new Mesh { name = "Light Shaft" };
        mesh.MarkDynamic();
        mesh.vertices = verts;
        Vector2[] uv = new Vector2[16];
        int[] tris = new int[24];
        for (int f = 0; f < 4; f++)
        {
            int v = f * 4;
            uv[v] = new Vector2(0f, 0f);
            uv[v + 1] = new Vector2(1f, 0f);
            uv[v + 2] = new Vector2(1f, 1f);
            uv[v + 3] = new Vector2(0f, 1f);
            int t = f * 6;
            tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
            tris[t + 3] = v; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
        }
        mesh.uv = uv;
        // the particle shader multiplies by the vertex colour
        Color[] colors = new Color[16];
        for (int i = 0; i < colors.Length; i++) colors[i] = Color.white;
        mesh.colors = colors;
        mesh.triangles = tris;
        GetComponent<MeshFilter>().sharedMesh = mesh;

        if (motes != null)
        {
            ParticleSystem.ShapeModule shape = motes.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Mesh;
            shape.meshShapeType = ParticleSystemMeshShapeType.Triangle;
            shape.mesh = mesh;
        }
    }

    private void LateUpdate()
    {
        WorldLighting world = WorldLighting.instance;
        float intensity = 0f;
        Vector3 local = Vector3.forward;

        if (world != null)
        {
            local = transform.InverseTransformDirection(world.LightDirection);
            // how straight the light comes in through this window
            float facing = Mathf.Clamp01((local.z - 0.05f) / 0.6f);
            float clean = grime != null ? 1f - grimeDims * grime.Dirt : 1f;
            intensity = strength * Mathf.SmoothStep(0f, 1f, facing) * world.Daylight * clean;
            // moonlight is much weaker, give it a little help so the night beams still show
            if (!world.IsDay) intensity *= 2.2f;
        }

        UpdateFill(world);

        bool on = intensity > 0.004f;
        view.enabled = on;
        SetMotes(on ? intensity / Mathf.Max(0.01f, strength) : 0f);
        if (!on) return;

        rebuildTimer -= Time.deltaTime;
        if (rebuildTimer <= 0f || Vector3.Angle(builtFor, local) > 0.4f)
        {
            Build(local.normalized);
            rebuildTimer = 0.5f;
        }

        Color c = world.LightColor * intensity;
        c.a = 1f;
        view.GetPropertyBlock(block);
        block.SetColor(BaseColor, c);
        view.SetPropertyBlock(block);
    }

    private void UpdateFill(WorldLighting world)
    {
        if (fill == null) return;
        float sky = world != null ? 1f - WorldLighting.Darkness : 0f;
        float clean = grime != null ? 1f - grimeDims * grime.Dirt : 1f;
        float target = fillStrength * sky * clean;
        fill.intensity = Mathf.MoveTowards(fill.intensity, target, Time.deltaTime * 2f);
        fill.enabled = fill.intensity > 0.01f;
        if (world != null) fill.color = Color.Lerp(new Color(0.82f, 0.88f, 1f), world.LightColor, 0.35f);
    }

    private void SetMotes(float amount)
    {
        if (motes == null) return;
        ParticleSystem.EmissionModule emission = motes.emission;
        emission.rateOverTime = motesPerSecond * Mathf.Clamp01(amount) * (0.35f + 0.65f * MessSpot.Dirtiness);
    }

    // four sides of a slanted box from the glass to the floor, each side with UVs running away from the window
    private void Build(Vector3 dir)
    {
        builtFor = dir;
        Vector3 worldDir = transform.TransformDirection(dir);
        float hx = size.x * 0.5f, hy = size.y * 0.5f;

        Vector3[] near =
        {
            new Vector3(-hx, -hy, 0f), new Vector3(hx, -hy, 0f), new Vector3(hx, hy, 0f), new Vector3(-hx, hy, 0f)
        };
        Vector3[] far = new Vector3[4];
        for (int i = 0; i < 4; i++)
        {
            float length = maxLength;
            float y = transform.TransformPoint(near[i]).y;
            if (worldDir.y < -0.01f) length = Mathf.Min(length, (y - floorHeight) / -worldDir.y);
            far[i] = near[i] + dir * Mathf.Max(0.05f, length) / Mathf.Max(0.001f, transform.lossyScale.x);
        }

        for (int f = 0; f < 4; f++)
        {
            int a = f, b = (f + 1) % 4, v = f * 4;
            verts[v] = near[a];
            verts[v + 1] = near[b];
            verts[v + 2] = far[b];
            verts[v + 3] = far[a];
        }

        mesh.vertices = verts;
        mesh.RecalculateBounds();
    }

    public void Setup(Vector2 glassSize, MessSpot windowGrime, ParticleSystem dust)
    {
        size = glassSize;
        grime = windowGrime;
        motes = dust;
    }
}
