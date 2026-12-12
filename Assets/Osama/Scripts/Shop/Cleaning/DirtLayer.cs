using System.Collections.Generic;
using UnityEngine;

// a grime skin over one mesh of an item: a copy of the mesh pushed out a hair along its normals,
// with its own texture whose alpha is the grime. The copy uses the model's second UV set ("Unique", no overlaps)
// so every spot of the surface has its own pixels. Every pixel also knows where it sits on the model, so the brush,
// the rag and the spray work on a real patch of the surface around the point the mouse is on.
//
// Three things sit on every pixel, the way they do on a real dirty object:
//  - stuck grime: a film of dust and grease everywhere, and on the filthy grades dried crusts on top, fading into each other.
//    Dust settles on what faces up, mud splashes gather low down
//  - mud: grime a tool has churned up with water. It is half way off: one pass of the rag lifts it, while it is
//    wet it runs down the item in streaks, and left to dry it sets again as a stain
//  - water, and how far it has soaked into the grime. Dry crust barely gives; after a second of soaking it does
// Nothing comes off a tool that stands still: a stroke is worth the distance it travels over the surface
public class DirtLayer
{
    // one bit of a stroke: how much work it does and what kind of tool does it
    public struct Stroke
    {
        public float passes;          // full passes this bit is worth (distance moved over the tool's width)
        public float strength;        // grime a full pass takes off right under the middle of the tool
        public float hardness;        // 1 = same strength to the rim, 0 = soft rim
        public float onCrust;         // how well it shifts dried crust, 1 = fully
        public float pickUp;          // how much of the mud under it a pass lifts (2 = most of it)
        public float churn;           // of the soaked grime it scrapes loose, the share left behind as mud
        public Vector3 across;        // world direction across the stroke: the streaks run along the stroke
        public float streak;          // streak width in metres, 0 = an even wipe
        public float streakContrast;  // 0..1
        public float seed;            // a new pattern for every stroke
    }

    // what a bit of scrubbing did: for the score, the sound and the crumbs on the mat
    public struct Result
    {
        public float off;     // stuck grime gone from the item
        public float mud;     // stuck grime turned to mud on the spot
        public float lifted;  // mud picked up
        public float crumbs;  // of 'off': dry crust knocked off
        public float dust;    // of 'off': dry film wiped off
        public float wetWork; // grime that came off wet (bubbles)

        public void Add(Result o)
        {
            off += o.off;
            mud += o.mud;
            lifted += o.lifted;
            crumbs += o.crumbs;
            dust += o.dust;
            wetWork += o.wetWork;
        }
    }

    // mud counts as half gone in the score: the crust is broken, the wiping is still to do
    public const float MudWeight = 0.5f;

    public readonly GameObject gameObject;
    public readonly MeshCollider collider;

    private readonly Texture2D texture;
    private readonly Texture2D glossTexture;
    private readonly Material material;
    private readonly Mesh mesh;
    private readonly int size;
    private readonly float[] amount;
    private readonly float[] loose;
    private readonly float[] wet;
    private readonly float[] soak;
    private readonly float[] tone;
    private readonly float[] crust;     // 0 = thin film, 1 = dried crust, and every shade between
    private readonly float[] resist;
    private readonly Color32[] pixels;
    private readonly Color32[] gloss;
    private readonly Color dirtColor;
    private readonly float thickness;
    private readonly float unit;        // metres per unit of the skin's own space
    private readonly Vector3 downLocal; // straight down, in the skin's own space (the turntable only turns round Y)

    // where each pixel sits on the model and which way it faces (the skin's own space)
    private Vector3[] spot;
    private Vector3[] normal;
    private bool[] reach;
    private int[] down; // where mud on a pixel runs to: a pixel, Off (drips off) or Stays; worked out when first needed
    // how far mud hops each step down, in metres: about a pixel and a half, so a streak runs on without gaps
    private float flowStep = 0.004f;
    private const int Unknown = int.MinValue, Off = -1, Stays = -2;

    // a coarse 3D grid over those positions, so a tool only looks at the pixels near it
    private float cell;
    private Vector3 gridMin;
    private int gx, gy, gz;
    private int[] cellStart;
    private int[] cellItems;

    private readonly List<int> mudPixels = new List<int>();
    private readonly bool[] onMudList;
    private readonly List<Vector3> drips = new List<Vector3>();
    private float flowClock;
    private int soaked;
    private bool changed;

    private float crustDry = 0.18f, crustWet = 1.8f, filmDry = 0.6f, filmWet = 1.4f;
    private float soakSeconds = 1f, drySeconds = 12f, mudFlow = 6f, mudSets = 0.35f;

    public float Remaining { get; private set; }
    public float Initial { get; private set; }
    public int Size => size;
    public bool IsWet => soaked > 0;
    public bool HasMud => mudPixels.Count > 0;
    // where mud dripped off the item since the last ClearDrips, in world space
    public IReadOnlyList<Vector3> Drips => drips;
    public Color DirtColor => dirtColor;

    private DirtLayer(GameObject go, MeshCollider col, Texture2D tex, Texture2D glossTex, Material mat, Mesh shell, int res,
                      float[] grime, float[] shade, float[] crustiness, float[] stubborn, Color color, float thick, float unitMetres, Vector3 downDir)
    {
        gameObject = go;
        collider = col;
        texture = tex;
        glossTexture = glossTex;
        material = mat;
        mesh = shell;
        size = res;
        amount = grime;
        tone = shade;
        crust = crustiness;
        resist = stubborn;
        dirtColor = color;
        thickness = thick;
        unit = unitMetres;
        downLocal = downDir;
        int n = res * res;
        loose = new float[n];
        wet = new float[n];
        soak = new float[n];
        pixels = new Color32[n];
        gloss = new Color32[n];
        onMudList = new bool[n];

        for (int i = 0; i < amount.Length; i++) Initial += amount[i];
        Remaining = Initial;
    }

    // null when the mesh can't be read (turn on Read/Write in the model import settings)
    public static DirtLayer Create(MeshFilter source, CleaningSettingsSO settings, CleaningSettingsSO.Grade grade, int seed)
    {
        Mesh src = source != null ? source.sharedMesh : null;
        if (src == null || !src.isReadable) return null;

        Vector3[] verts = src.vertices;
        Vector3[] normals = src.normals;
        Vector2[] uv = src.uv2 != null && src.uv2.Length == verts.Length ? src.uv2 : src.uv;
        if (uv == null || uv.Length != verts.Length || normals.Length != verts.Length) return null;

        // push the copy out along the normals, in the mesh's own space but by a distance measured in metres
        Vector3 scale = source.transform.lossyScale;
        float s = Mathf.Max(0.0001f, (Mathf.Abs(scale.x) + Mathf.Abs(scale.y) + Mathf.Abs(scale.z)) / 3f);
        float push = settings.dirtOffset / s;
        Vector3[] shellVerts = new Vector3[verts.Length];
        for (int i = 0; i < verts.Length; i++) shellVerts[i] = verts[i] + normals[i] * push;

        Mesh shell = new Mesh { name = src.name + "_Grime", indexFormat = src.indexFormat };
        shell.vertices = shellVerts;
        shell.normals = normals;
        shell.uv = uv;
        // one material for the whole skin, so all the sub meshes go into one list
        var tris = new List<int>();
        for (int sm = 0; sm < src.subMeshCount; sm++) tris.AddRange(src.GetTriangles(sm));
        shell.SetTriangles(tris, 0);
        shell.RecalculateBounds();

        GameObject go = new GameObject("Grime");
        go.transform.SetParent(source.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = shell;
        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        MeshCollider col = go.AddComponent<MeshCollider>();
        col.sharedMesh = shell;

        int res = Mathf.Max(64, settings.dirtResolution);
        // only the pixels some triangle actually uses get grime. The rest of the square is never on the
        // model, so dirt there could never be scrubbed and the bench could never reach its clean mark
        bool[] used = UsedPixels(uv, tris, res, shellVerts, normals, out Vector3[] spots, out Vector3[] facing);
        Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Grime" };
        Material mat = settings.dirtMaterial != null ? new Material(settings.dirtMaterial) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        mat.mainTexture = tex;

        // the shine: wet grime and mud glisten, dry dust is matte. Only when the grime material comes with its gloss
        // map switched on (the builder does that), so a game build is sure to have that shader variant
        Texture2D glossTex = null;
        if (mat.HasProperty("_MetallicGlossMap") && (mat.IsKeywordEnabled("_METALLICSPECGLOSSMAP") || Application.isEditor))
        {
            glossTex = new Texture2D(res, res, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "GrimeGloss" };
            mat.SetTexture("_MetallicGlossMap", glossTex);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 1f);
            if (mat.HasProperty("_SmoothnessTextureChannel")) mat.SetFloat("_SmoothnessTextureChannel", 0f);
        }
        renderer.sharedMaterial = mat;

        // which way is up in the skin's own space: the dust lies on top, the drips run down
        Vector3 upLocal = go.transform.InverseTransformVector(Vector3.up);
        if (upLocal.sqrMagnitude < 1e-12f) upLocal = Vector3.up;
        upLocal.Normalize();

        float[] grime = new float[res * res];
        float[] shade = new float[res * res];
        float[] crusts = new float[res * res];
        float[] stubborn = new float[res * res];
        Paint(grime, shade, crusts, stubborn, used, spots, facing, upLocal, s, grade, seed);

        DirtLayer layer = new DirtLayer(go, col, tex, glossTex, mat, shell, res, grime, shade, crusts, stubborn, grade.dirtColor, grade.thickness, s, -upLocal);
        layer.spot = spots;
        layer.normal = facing;
        layer.BuildGrid(0.01f);
        layer.flowStep = FlowHop(tris, shellVerts, used, s);
        for (int i = 0; i < grime.Length; i++) layer.WritePixel(i);
        tex.SetPixels32(layer.pixels);
        tex.Apply();
        if (glossTex != null)
        {
            glossTex.SetPixels32(layer.gloss);
            glossTex.Apply();
        }
        return layer;
    }

    // how fast grime gives, as parts of a tool's strength: dried crust and film, dry and soaked.
    // soakIn = seconds water takes to soften crust, dryIn = seconds a wet patch takes to dry,
    // flow = how fast wet mud runs down, sets = how fast mud left dry sets back into a stain
    public void SetWater(float crustDryScrub, float crustWetScrub, float filmDryScrub, float filmWetScrub, float soakIn, float dryIn, float flow, float sets)
    {
        crustDry = crustDryScrub;
        crustWet = crustWetScrub;
        filmDry = filmDryScrub;
        filmWet = filmWetScrub;
        soakSeconds = Mathf.Max(0.05f, soakIn);
        drySeconds = Mathf.Max(0.1f, dryIn);
        mudFlow = Mathf.Max(0f, flow);
        mudSets = Mathf.Max(0f, sets);
    }

    // a spritz of water landing at a point on the item: soaks the surface within 'radius' metres of it,
    // densest in the middle and speckled at the rim like a real spray
    public void SoakAt(Vector3 worldPoint, float radius, float strength)
    {
        if (!Near(worldPoint, radius, out Vector3 c, out float r, out int x0, out int x1, out int y0, out int y1, out int z0, out int z1)) return;
        float r2 = r * r;
        float seed = worldPoint.x * 91.7f + worldPoint.z * 37.3f;
        for (int z = z0; z <= z1; z++)
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int ci = (z * gy + y) * gx + x;
                    for (int k = cellStart[ci]; k < cellStart[ci + 1]; k++)
                    {
                        int i = cellItems[k];
                        Vector3 p = spot[i];
                        float d2 = (p - c).sqrMagnitude;
                        if (d2 > r2) continue;
                        float d = Mathf.Sqrt(d2 / r2);
                        float speckle = Mathf.PerlinNoise(p.x * unit * 140f + seed, p.y * unit * 140f + p.z * unit * 90f);
                        float add = strength * Mathf.Clamp01((1f - d * d) * 1.5f) * (0.5f + 0.5f * speckle);
                        if (add <= 0.02f) continue;
                        if (wet[i] <= 0f && soak[i] <= 0f) soaked++;
                        wet[i] = Mathf.Min(1f, wet[i] + add);
                        if (loose[i] > 0f) ListMud(i);
                        WritePixel(i);
                    }
                }
        changed = true;
    }

    // one bit of a stroke over the surface within 'radius' metres of a point. Mud under the tool is lifted first
    // (the rag takes most of it, the brush pushes it about), then the stuck grime gives: dry crust hardly at all,
    // soaked crust readily, and a brush leaves what it scrapes off soaked grime behind as mud
    public Result ScrubAt(Vector3 worldPoint, float radius, Stroke s)
    {
        Result res = default;
        if (s.passes <= 0f) return res;
        if (!Near(worldPoint, radius, out Vector3 c, out float r, out int x0, out int x1, out int y0, out int y1, out int z0, out int z1)) return res;
        float r2 = r * r;
        float hardness = s.hardness;

        // the streaks are fixed on the model, lined up with the stroke: bristle lines, wipe marks
        Vector3 across = Vector3.zero;
        float freq = 0f;
        if (s.streak > 0f && s.streakContrast > 0f && s.across.sqrMagnitude > 1e-8f)
        {
            across = gameObject.transform.InverseTransformDirection(s.across).normalized;
            freq = unit / s.streak;
        }

        for (int z = z0; z <= z1; z++)
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int ci = (z * gy + y) * gx + x;
                    for (int k = cellStart[ci]; k < cellStart[ci + 1]; k++)
                    {
                        int i = cellItems[k];
                        if (amount[i] <= 0f && loose[i] <= 0f) continue;
                        float d2 = (spot[i] - c).sqrMagnitude;
                        if (d2 > r2) continue;
                        float d = Mathf.Sqrt(d2 / r2);
                        float falloff = d < hardness ? 1f : 1f - (d - hardness) / Mathf.Max(0.001f, 1f - hardness);
                        float work = s.passes * falloff;
                        if (freq > 0f)
                        {
                            float n = Mathf.PerlinNoise(Vector3.Dot(spot[i], across) * freq + s.seed, s.seed * 0.37f + 3.1f);
                            work *= Mathf.Max(0.12f, 1f + s.streakContrast * (n - 0.5f) * 2.6f);
                        }
                        if (work <= 0f) continue;

                        // mud first: it sits on top
                        float take = 0f;
                        if (loose[i] > 0f && s.pickUp > 0f)
                        {
                            take = loose[i] * (1f - Mathf.Exp(-s.pickUp * work));
                            loose[i] -= take;
                            if (loose[i] < 0.0005f) { take += loose[i]; loose[i] = 0f; }
                            res.lifted += take;
                        }

                        float bite = 0f, mud = 0f;
                        float before = amount[i];
                        if (before > 0f)
                        {
                            // even a thin crust holds like one: only the faint rim of a patch wipes like film
                            float cr = Mathf.Clamp01(crust[i] * 1.6f);
                            // a film takes the water at once, a crust needs a moment to soften
                            float soft = Mathf.Lerp(Mathf.Max(soak[i], wet[i]), soak[i], cr);
                            float speed = Mathf.Lerp(Mathf.Lerp(filmDry, filmWet, soft), Mathf.Lerp(crustDry, crustWet, soft) * s.onCrust, cr);
                            bite = Mathf.Min(before, s.strength * work * speed / resist[i]);
                            if (bite > 0f)
                            {
                                float after = before - bite;
                                if (after < 0.002f) { bite = before; after = 0f; }
                                amount[i] = after;
                                float wetness = Mathf.Clamp01(Mathf.Max(wet[i], soft) * 1.25f);
                                mud = bite * s.churn * wetness;
                                loose[i] += mud;
                                res.mud += mud;
                                float gone = bite - mud;
                                res.off += gone;
                                res.crumbs += gone * (1f - wetness) * cr;
                                res.dust += gone * (1f - wetness) * (1f - cr);
                                res.wetWork += bite * wetness;
                            }
                        }

                        if (take > 0f || bite > 0f)
                        {
                            Remaining -= bite - MudWeight * mud + MudWeight * take;
                            if (loose[i] > 0f) ListMud(i);
                            WritePixel(i);
                            changed = true;
                        }
                    }
                }
        if (Remaining < 0f) Remaining = 0f;
        return res;
    }

    // marks the pixels within 'radius' metres of any of the points, given in this skin's own space (the reach mask
    // the bench builds at the start)
    public void MarkNear(bool[] mask, System.Collections.Generic.List<Vector3> points, float radius)
    {
        if (cellStart == null || points.Count == 0) return;
        Vector3 ls = gameObject.transform.lossyScale;
        float r = radius / Mathf.Max(0.0001f, (Mathf.Abs(ls.x) + Mathf.Abs(ls.y) + Mathf.Abs(ls.z)) / 3f);
        float r2 = r * r;
        Vector3 boxMin = gridMin - Vector3.one * r;
        Vector3 span = new Vector3(gx, gy, gz) * cell + Vector3.one * (2f * r);
        float box = Mathf.Max(r * 0.5f, Mathf.Max(span.x, Mathf.Max(span.y, span.z)) / 64f);
        bool ownBoxCounts = box * 1.7321f <= r;
        int bx = Mathf.FloorToInt(span.x / box) + 1, by = Mathf.FloorToInt(span.y / box) + 1, bz = Mathf.FloorToInt(span.z / box) + 1;
        int around = Mathf.CeilToInt(r / box);

        int[] start = new int[bx * by * bz + 1];
        int[] boxOf = new int[points.Count];
        for (int p = 0; p < points.Count; p++)
        {
            Vector3 q = (points[p] - boxMin) / box;
            int x = Mathf.FloorToInt(q.x), y = Mathf.FloorToInt(q.y), z = Mathf.FloorToInt(q.z);
            boxOf[p] = x < 0 || y < 0 || z < 0 || x >= bx || y >= by || z >= bz ? -1 : (z * by + y) * bx + x;
            if (boxOf[p] >= 0) start[boxOf[p] + 1]++;
        }
        for (int b = 0; b < bx * by * bz; b++) start[b + 1] += start[b];
        Vector3[] sorted = new Vector3[start[bx * by * bz]];
        int[] fill = (int[])start.Clone();
        for (int p = 0; p < points.Count; p++)
            if (boxOf[p] >= 0) sorted[fill[boxOf[p]]++] = points[p];

        foreach (int i in cellItems)
        {
            if (mask[i]) continue;
            Vector3 s = spot[i];
            Vector3 q = (s - boxMin) / box;
            int x = Mathf.Clamp(Mathf.FloorToInt(q.x), 0, bx - 1), y = Mathf.Clamp(Mathf.FloorToInt(q.y), 0, by - 1), z = Mathf.Clamp(Mathf.FloorToInt(q.z), 0, bz - 1);
            int own = (z * by + y) * bx + x;
            if (ownBoxCounts && start[own + 1] > start[own])
            {
                mask[i] = true;
                continue;
            }
            for (int nz = Mathf.Max(0, z - around); nz <= Mathf.Min(bz - 1, z + around) && !mask[i]; nz++)
                for (int ny = Mathf.Max(0, y - around); ny <= Mathf.Min(by - 1, y + around) && !mask[i]; ny++)
                    for (int nx = Mathf.Max(0, x - around); nx <= Mathf.Min(bx - 1, x + around) && !mask[i]; nx++)
                    {
                        int b = (nz * by + ny) * bx + nx;
                        for (int j = start[b]; j < start[b + 1]; j++)
                            if ((sorted[j] - s).sqrMagnitude <= r2)
                            {
                                mask[i] = true;
                                break;
                            }
                    }
        }
    }

    // the grid cells a sphere touches, in this skin's own space. False when the skin has no grid or the
    // sphere misses it entirely
    private bool Near(Vector3 worldPoint, float radius, out Vector3 c, out float r, out int x0, out int x1, out int y0, out int y1, out int z0, out int z1)
    {
        c = default;
        r = 0f;
        x0 = x1 = y0 = y1 = z0 = z1 = 0;
        if (cellStart == null) return false;
        c = gameObject.transform.InverseTransformPoint(worldPoint);
        r = radius / unit;
        return Cells(c, r, out x0, out x1, out y0, out y1, out z0, out z1);
    }

    private bool Cells(Vector3 c, float r, out int x0, out int x1, out int y0, out int y1, out int z0, out int z1)
    {
        x0 = Mathf.FloorToInt((c.x - r - gridMin.x) / cell);
        x1 = Mathf.FloorToInt((c.x + r - gridMin.x) / cell);
        y0 = Mathf.FloorToInt((c.y - r - gridMin.y) / cell);
        y1 = Mathf.FloorToInt((c.y + r - gridMin.y) / cell);
        z0 = Mathf.FloorToInt((c.z - r - gridMin.z) / cell);
        z1 = Mathf.FloorToInt((c.z + r - gridMin.z) / cell);
        if (x1 < 0 || y1 < 0 || z1 < 0 || x0 >= gx || y0 >= gy || z0 >= gz) return false;
        x0 = Mathf.Max(0, x0); y0 = Mathf.Max(0, y0); z0 = Mathf.Max(0, z0);
        x1 = Mathf.Min(gx - 1, x1); y1 = Mathf.Min(gy - 1, y1); z1 = Mathf.Min(gz - 1, z1);
        return true;
    }

    // sorts every used pixel into a 3D grid of cells about 'metres' wide
    private void BuildGrid(float metres)
    {
        Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        int used = 0;
        for (int i = 0; i < spot.Length; i++)
        {
            if (spot[i].x == float.MaxValue) continue;
            min = Vector3.Min(min, spot[i]);
            max = Vector3.Max(max, spot[i]);
            used++;
        }
        if (used == 0) return;

        Vector3 extent = max - min;
        cell = Mathf.Max(metres / unit, Mathf.Max(extent.x, Mathf.Max(extent.y, extent.z)) / 48f);
        gridMin = min;
        gx = Mathf.Max(1, Mathf.FloorToInt(extent.x / cell) + 1);
        gy = Mathf.Max(1, Mathf.FloorToInt(extent.y / cell) + 1);
        gz = Mathf.Max(1, Mathf.FloorToInt(extent.z / cell) + 1);
        int cells = gx * gy * gz;

        int[] count = new int[cells + 1];
        int[] cellOf = new int[spot.Length];
        for (int i = 0; i < spot.Length; i++)
        {
            if (spot[i].x == float.MaxValue) { cellOf[i] = -1; continue; }
            Vector3 p = spot[i] - min;
            int x = Mathf.Min(gx - 1, (int)(p.x / cell)), y = Mathf.Min(gy - 1, (int)(p.y / cell)), z = Mathf.Min(gz - 1, (int)(p.z / cell));
            int ci = (z * gy + y) * gx + x;
            cellOf[i] = ci;
            count[ci + 1]++;
        }
        for (int i = 0; i < cells; i++) count[i + 1] += count[i];
        cellStart = (int[])count.Clone();
        cellItems = new int[used];
        int[] fill = (int[])count.Clone();
        for (int i = 0; i < spot.Length; i++)
            if (cellOf[i] >= 0) cellItems[fill[cellOf[i]]++] = i;
    }

    // every frame: the water dries off and soaks in, wet mud runs down, dry mud sets
    public void Tick(float deltaTime)
    {
        if (soaked > 0)
        {
            float dryStep = deltaTime / drySeconds;
            float soakStep = deltaTime / soakSeconds;
            int left = 0;
            for (int i = 0; i < wet.Length; i++)
            {
                float w = wet[i], sk = soak[i];
                if (w <= 0f && sk <= 0f) continue;
                if (w > 0f) w = Mathf.Max(0f, w - dryStep);
                // water works its way into the grime over a second, and leaves with the surface water
                sk = sk < w ? Mathf.Min(w, sk + soakStep) : w;
                wet[i] = w;
                soak[i] = sk;
                if (w > 0f || sk > 0f) left++;
                WritePixel(i);
            }
            soaked = left;
            changed = true;
        }
        Flow(deltaTime);
    }

    private const float FlowTick = 0.05f;
    private readonly List<int> moveFrom = new List<int>();
    private readonly List<int> moveTo = new List<int>();
    private readonly List<float> moveAmount = new List<float>();

    // wet mud runs down the item a pixel at a time and drips off its lowest edges; mud with no water left sets
    private void Flow(float deltaTime)
    {
        if (mudPixels.Count == 0) return;
        flowClock += deltaTime;
        if (flowClock < FlowTick) return;
        float tick = Mathf.Min(flowClock, 0.25f);
        flowClock = 0f;

        moveFrom.Clear();
        moveTo.Clear();
        moveAmount.Clear();
        for (int n = mudPixels.Count - 1; n >= 0; n--)
        {
            int i = mudPixels[n];
            if (loose[i] <= 0.0005f)
            {
                loose[i] = 0f;
                onMudList[i] = false;
                mudPixels[n] = mudPixels[mudPixels.Count - 1];
                mudPixels.RemoveAt(mudPixels.Count - 1);
                WritePixel(i);
                continue;
            }
            float w = wet[i];
            if (w < 0.05f)
            {
                // dried where it was left: a stain again, a little thinner than the grime it came from
                float set = loose[i] * Mathf.Clamp01(mudSets * tick);
                loose[i] -= set;
                amount[i] += set * 0.8f;
                if (crust[i] > 0.15f)
                {
                    crust[i] = 0.15f;
                    tone[i] = Mathf.Min(tone[i], 0.85f);
                }
                WritePixel(i);
                continue;
            }
            if (w < 0.3f || loose[i] < 0.01f) continue;
            int j = DownOf(i);
            if (j == Stays) continue;
            moveFrom.Add(i);
            moveTo.Add(j);
            // the same speed in metres whatever the hop: a short hop moves more of it each time. Steeper runs faster
            moveAmount.Add(loose[i] * Mathf.Clamp01(mudFlow * w * tick * 0.005f / flowStep * Steepness(i, out _)));
        }

        Transform t = gameObject.transform;
        for (int m = 0; m < moveFrom.Count; m++)
        {
            int i = moveFrom[m], j = moveTo[m];
            float move = Mathf.Min(loose[i], moveAmount[m]);
            loose[i] -= move;
            if (j == Off)
            {
                if (drips.Count < 24 && move > 0.004f) drips.Add(t.TransformPoint(spot[i]));
            }
            else
            {
                loose[j] += move;
                // the water runs with it, so a streak keeps going for a while
                float w = wet[i] * 0.85f;
                if (wet[j] < w)
                {
                    if (wet[j] <= 0f && soak[j] <= 0f) soaked++;
                    wet[j] = w;
                }
                ListMud(j);
                WritePixel(j);
            }
            wet[i] *= 0.97f;
            WritePixel(i);
        }
        Recount();
        changed = true;
    }

    // the exact grime left, now and then, so small sums don't drift
    private void Recount()
    {
        float sum = 0f, mud = 0f;
        for (int i = 0; i < amount.Length; i++)
        {
            sum += amount[i];
            mud += loose[i];
        }
        Remaining = sum + MudWeight * mud;
        Mud = mud;
    }

    // the mud on the item, as of the last flow step
    public float Mud { get; private set; }

    // where mud on pixel i runs: downhill along the surface, to the pixel a hop away that way. Off when that is a part
    // nobody can reach, or when the surface simply ends below it (the bottom edge: it drips off there). Stays where
    // the surface is near flat, or where it pools in a hollow
    private int DownOf(int i)
    {
        if (down == null)
        {
            down = new int[spot.Length];
            for (int k = 0; k < down.Length; k++) down[k] = Unknown;
        }
        if (down[i] != Unknown) return down[i];

        // on the underside of something it just falls off
        if (Vector3.Dot(normal[i], downLocal) > 0.5f)
        {
            down[i] = Off;
            return Off;
        }
        float steep = Steepness(i, out Vector3 downhill);
        if (steep < 0.2f)
        {
            down[i] = Stays;
            return Stays;
        }

        float step = flowStep / unit;
        Vector3 p = spot[i];
        Vector3 target = p + downhill * step;
        float r = step * 0.8f;
        float r2 = r * r;
        int best = Stays;
        bool anyNear = false;
        float bestD = float.MaxValue;
        if (Cells(target, r, out int x0, out int x1, out int y0, out int y1, out int z0, out int z1))
        {
            Vector3 ni = normal[i];
            for (int z = z0; z <= z1; z++)
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        int ci = (z * gy + y) * gx + x;
                        for (int k = cellStart[ci]; k < cellStart[ci + 1]; k++)
                        {
                            int j = cellItems[k];
                            if (j == i) continue;
                            Vector3 q = spot[j];
                            float d2 = (q - target).sqrMagnitude;
                            if (d2 > r2) continue;
                            // the same face of the surface, not the inside wall a few millimetres away
                            if (Vector3.Dot(normal[j], ni) < 0.25f) continue;
                            anyNear = true;
                            if (Vector3.Dot(q - p, downLocal) < step * 0.1f * steep || d2 >= bestD) continue;
                            best = j;
                            bestD = d2;
                        }
                    }
        }
        if (best >= 0 && reach != null && !reach[best]) best = Off;
        // nothing at all a hop below on a steep face: that is the bottom edge, it drips off
        else if (best == Stays && !anyNear && steep > 0.6f) best = Off;
        down[i] = best;
        return best;
    }

    // how steep the surface is at a pixel (0 flat, 1 a wall) and which way is downhill along it
    private float Steepness(int i, out Vector3 downhill)
    {
        Vector3 n = normal[i];
        Vector3 slope = downLocal - n * Vector3.Dot(downLocal, n);
        float steep = slope.magnitude;
        downhill = steep > 1e-5f ? slope / steep : Vector3.zero;
        // an overhang (the surface faces down) is as good as a wall: the mud falls off it
        return Vector3.Dot(n, downLocal) > 0.3f ? 1f : steep;
    }

    public void ClearDrips() => drips.Clear();

    // a pixel and a half of the grime texture, in metres on the model (the surface area over the pixels in use)
    private static float FlowHop(List<int> tris, Vector3[] verts, bool[] used, float unit)
    {
        double area = 0;
        for (int t = 0; t + 2 < tris.Count; t += 3)
            area += Vector3.Cross(verts[tris[t + 1]] - verts[tris[t]], verts[tris[t + 2]] - verts[tris[t]]).magnitude * 0.5;
        int count = 0;
        foreach (bool u in used) if (u) count++;
        if (count == 0 || area <= 0) return 0.004f;
        float texel = Mathf.Sqrt((float)(area / count)) * unit;
        return Mathf.Clamp(texel * 1.5f, 0.0015f, 0.006f);
    }

    private void ListMud(int i)
    {
        if (onMudList[i]) return;
        onMudList[i] = true;
        mudPixels.Add(i);
    }

    // the grime left at a texture coordinate, for working out what the camera can still see
    public float AmountAt(Vector2 uv)
    {
        int x = Mathf.Clamp(Mathf.RoundToInt(uv.x * size), 0, size - 1);
        int y = Mathf.Clamp(Mathf.RoundToInt(uv.y * size), 0, size - 1);
        int i = y * size + x;
        return amount[i] + loose[i];
    }

    // takes the grime off every pixel the bench can't get at (the underside on the mat, the inside of a jar).
    // Nobody sees it there, and left in it would hold the clean mark out of reach
    public void KeepOnly(bool[] reachable)
    {
        if (reachable == null || reachable.Length != amount.Length) return;
        reach = reachable;
        Initial = 0f;
        for (int i = 0; i < amount.Length; i++)
        {
            if (!reachable[i] && amount[i] > 0f)
            {
                amount[i] = 0f;
                WritePixel(i);
                changed = true;
            }
            Initial += amount[i];
        }
        Remaining = Initial;
        Upload();
    }

    public void Thin(float share)
    {
        for (int i = 0; i < amount.Length; i++)
        {
            if (amount[i] <= 0f) continue;
            amount[i] *= 1f - share;
            WritePixel(i);
        }
        Remaining = Initial * (1f - share);
        changed = true;
        Upload();
    }

    // marks every pixel of the grime texture that lies on a triangle of the UV layout, grown by a pixel and a
    // half so the edges of the islands are covered too (that is where bilinear filtering reads). Each one also
    // gets the point on the model it shows and the way the surface faces there
    private static bool[] UsedPixels(Vector2[] uv, List<int> tris, int res, Vector3[] verts, Vector3[] vertNormals, out Vector3[] spots, out Vector3[] facing)
    {
        bool[] used = new bool[res * res];
        spots = new Vector3[res * res];
        facing = new Vector3[res * res];
        for (int i = 0; i < spots.Length; i++) spots[i] = new Vector3(float.MaxValue, 0f, 0f);
        const float grow = 1.5f;
        for (int t = 0; t + 2 < tris.Count; t += 3)
        {
            Vector2 a = uv[tris[t]] * res, b = uv[tris[t + 1]] * res, c = uv[tris[t + 2]] * res;
            Vector3 pa = verts[tris[t]], pb = verts[tris[t + 1]], pc = verts[tris[t + 2]];
            Vector3 na = vertNormals[tris[t]], nb = vertNormals[tris[t + 1]], nc = vertNormals[tris[t + 2]];
            float area = Cross(a, b, c);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - grow));
            int x1 = Mathf.Min(res - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + grow));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)) - grow));
            int y1 = Mathf.Min(res - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)) + grow));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int i = y * res + x;
                    if (used[i]) continue;
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    if (Inside(p, a, b, c) || Near(p, a, b, grow) || Near(p, b, c, grow) || Near(p, c, a, grow))
                    {
                        used[i] = true;
                        // where on the model this pixel is: barycentric position in the triangle, clamped for the
                        // grown edge pixels that sit just outside it
                        if (Mathf.Abs(area) > 1e-9f)
                        {
                            float wa = Mathf.Clamp01(Cross(p, b, c) / area);
                            float wb = Mathf.Clamp01(Cross(p, c, a) / area);
                            float wc = Mathf.Clamp01(1f - wa - wb);
                            float sum = Mathf.Max(1e-6f, wa + wb + wc);
                            spots[i] = (pa * wa + pb * wb + pc * wc) / sum;
                            facing[i] = (na * wa + nb * wb + nc * wc).normalized;
                        }
                        else
                        {
                            spots[i] = pa;
                            facing[i] = na;
                        }
                    }
                }
        }
        return used;
    }

    private static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = Cross(p, a, b), d2 = Cross(p, b, c), d3 = Cross(p, c, a);
        bool neg = d1 < 0f || d2 < 0f || d3 < 0f;
        bool pos = d1 > 0f || d2 > 0f || d3 > 0f;
        return !(neg && pos);
    }

    private static float Cross(Vector2 p, Vector2 a, Vector2 b) => (a.x - p.x) * (b.y - p.y) - (b.x - p.x) * (a.y - p.y);

    // within 'dist' pixels of the edge a-b
    private static bool Near(Vector2 p, Vector2 a, Vector2 b, float dist)
    {
        Vector2 ab = b - a;
        float len = ab.sqrMagnitude;
        float t = len > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len) : 0f;
        return (a + ab * t - p).sqrMagnitude <= dist * dist;
    }

    // what dirt actually looks like, laid out on the model itself (not on the UV square, so it runs on across the
    // seams): a film wherever it settled, thicker on what faces up and low down where the mud splashed, dried
    // crusts in patches on the filthy grades, dark specks. Crust is drawn near opaque.
    // 'coverage' is met exactly: the dirtiest share of the surface gets dirt
    private static void Paint(float[] grime, float[] shade, float[] crustOut, float[] stubborn, bool[] used, Vector3[] spots, Vector3[] facing,
                              Vector3 up, float unit, CleaningSettingsSO.Grade grade, int seed)
    {
        Vector3 o1 = new Vector3(seed * 1.37f % 50f + 20f, seed * 0.71f % 50f + 20f, seed * 2.13f % 50f + 20f);
        Vector3 o2 = new Vector3(o1.y + 11f, o1.z + 7f, o1.x + 3f);
        bool crusty = grade.thickness > 1.0f;
        int n = grime.Length;

        float lo = float.MaxValue, hi = float.MinValue;
        for (int i = 0; i < n; i++)
        {
            if (!used[i]) continue;
            float h = Vector3.Dot(spots[i], up);
            lo = Mathf.Min(lo, h);
            hi = Mathf.Max(hi, h);
        }
        float span = Mathf.Max(1e-6f, hi - lo);

        float[] field = new float[n];
        float[] lumpy = new float[n];
        float[] fine = new float[n];
        var fieldList = new List<float>(n / 2);
        var lumpyList = new List<float>(n / 2);
        var fineList = new List<float>(n / 2);
        var stubbornList = new List<float>(n / 2);
        for (int i = 0; i < n; i++)
        {
            if (!used[i]) continue;
            Vector3 p = spots[i] * unit; // metres
            float big = Fbm3(p * 9f + o1, 3);
            float mid = Fbm3(p * 26f + o2, 3);
            float height = (Vector3.Dot(spots[i], up) - lo) / span;
            float faceUp = Vector3.Dot(facing[i], up);
            // dust settles on top, mud splashes up from below; the underside stays cleanest
            field[i] = big * 0.75f + mid * 0.25f + 0.05f * faceUp + 0.06f * (1f - height);
            lumpy[i] = mid + 0.05f * (1f - height);
            fine[i] = Noise3(p * 150f + o2);
            stubborn[i] = Fbm3(p * 55f + o1 * 0.5f, 2);
            stubbornList.Add(stubborn[i]);
            fieldList.Add(field[i]);
            lumpyList.Add(lumpy[i]);
            fineList.Add(fine[i]);
        }
        if (fieldList.Count == 0) return;

        float fieldCut = Quantile(fieldList, 1f - grade.coverage, out float fieldSpread);
        float crustShare = crusty ? Mathf.Clamp(0.05f + (grade.thickness - 1f) * 0.15f, 0.05f, 0.35f) : 0f;
        float crustCut = Quantile(lumpyList, 1f - crustShare, out float lumpySpread);
        float speckCut = Quantile(fineList, 0.93f, out _);
        float fineLow = Quantile(fineList, 0.05f, out _), fineHigh = Quantile(fineList, 0.95f, out _);
        // some spots hold on harder than others, so the grime comes away in patches, not as one even fade
        float holdLow = Quantile(stubbornList, 0.05f, out _), holdHigh = Quantile(stubbornList, 0.95f, out _);

        for (int i = 0; i < n; i++)
        {
            if (!used[i])
            {
                grime[i] = 0f;
                shade[i] = 0.7f;
                crustOut[i] = 0f;
                stubborn[i] = 1f;
                continue;
            }
            float f01 = Mathf.InverseLerp(fineLow, fineHigh, fine[i]);
            stubborn[i] = Mathf.Lerp(0.65f, 1.5f, Mathf.InverseLerp(holdLow, holdHigh, stubborn[i]));
            float cover = Smooth01((field[i] - fieldCut) / Mathf.Max(1e-4f, fieldSpread * 0.9f) + 0.5f);
            float crust = crusty ? Smooth01((lumpy[i] - crustCut) / Mathf.Max(1e-4f, lumpySpread * 0.8f) + 0.5f) * cover : 0f;
            float speck = fine[i] > speckCut ? 1f : 0f;
            grime[i] = grade.thickness * Mathf.Clamp01(cover * (0.45f + 0.35f * f01) + crust * 0.6f + speck * cover * 0.3f);
            crustOut[i] = crust;
            float filmShade = speck > 0f ? 0.45f : 0.7f + 0.35f * Mathf.Clamp01((lumpy[i] - crustCut) / Mathf.Max(1e-4f, lumpySpread * 2f) + 0.6f);
            shade[i] = Mathf.Lerp(filmShade, 1.35f + 0.3f * f01, Smooth01(crust * 1.4f));
        }
    }

    // the value under which 'q' of the list falls, and how widely the values spread (their standard deviation)
    private static float Quantile(List<float> values, float q, out float spread)
    {
        float[] sorted = values.ToArray();
        System.Array.Sort(sorted);
        double sum = 0, sum2 = 0;
        foreach (float v in sorted)
        {
            sum += v;
            sum2 += v * v;
        }
        double mean = sum / sorted.Length;
        spread = (float)System.Math.Sqrt(System.Math.Max(0.0, sum2 / sorted.Length - mean * mean));
        int k = Mathf.Clamp(Mathf.RoundToInt(q * (sorted.Length - 1)), 0, sorted.Length - 1);
        return sorted[k];
    }

    private static float Smooth01(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }

    // a cheap 3D noise: 2D Perlin on three crossing planes
    private static float Noise3(Vector3 p)
    {
        return (Mathf.PerlinNoise(p.x, p.y) + Mathf.PerlinNoise(p.y + 31.4f, p.z + 17.1f) + Mathf.PerlinNoise(p.z + 53.7f, p.x + 9.2f)) / 3f;
    }

    private static float Fbm3(Vector3 p, int octaves)
    {
        float sum = 0f, amp = 0.5f, total = 0f;
        for (int o = 0; o < octaves; o++)
        {
            sum += Noise3(p) * amp;
            total += amp;
            p *= 2.03f;
            amp *= 0.5f;
        }
        return sum / total;
    }

    private static readonly Color WaterTint = new Color(0.78f, 0.82f, 0.85f);
    private static readonly Color MudGrey = new Color(0.36f, 0.32f, 0.27f);

    private void WritePixel(int i)
    {
        float w = wet[i];
        float sk = soak[i];

        // the stuck grime: a stain when thin, crust when thick, never a flat coat of paint
        float aS = 0f;
        Color cS = Color.black;
        if (amount[i] > 0f)
        {
            float a = Mathf.Clamp01(amount[i] / Mathf.Max(0.01f, thickness) * 1.25f);
            a = a * a * (3f - 2f * a);
            float cr = crust[i];
            // crust is near opaque, the film lets the item show through
            a *= Mathf.Lerp(0.5f + 0.3f * a, 0.95f, cr);
            cS = dirtColor * tone[i];
            // soaked grime goes darker and shows up more: the player sees it soften
            float damp = Mathf.Lerp(Mathf.Max(w, sk), sk, cr);
            cS *= 1f - 0.38f * damp;
            aS = Mathf.Clamp01(a * (1f + 0.4f * damp));
        }

        // mud on top: churned grime, darker and a little grey with the water in it
        float aM = 0f;
        Color cM = Color.black;
        if (loose[i] > 0f)
        {
            float m = Mathf.Clamp01(loose[i] / Mathf.Max(0.01f, thickness * 0.45f));
            aM = m * m * (3f - 2f * m) * 0.9f;
            cM = Color.Lerp(dirtColor * 0.95f, MudGrey, 0.3f) * (1f - 0.3f * w);
        }

        float alpha = aM + aS * (1f - aM);
        Color c = alpha > 0f ? (cM * aM + cS * aS * (1f - aM)) / alpha : WaterTint;
        // water: a thin film that shows on clean wet patches
        float aW = 0.24f * w;
        if (alpha < aW)
        {
            c = Color.Lerp(WaterTint, c, aW > 0f ? alpha / aW : 0f);
            alpha = aW;
        }

        pixels[i] = new Color32(
            (byte)(Mathf.Clamp01(c.r) * 255f),
            (byte)(Mathf.Clamp01(c.g) * 255f),
            (byte)(Mathf.Clamp01(c.b) * 255f),
            (byte)(Mathf.Clamp01(alpha * 0.96f) * 255f));

        // wet things shine, dry dust and crust are matte
        float smooth = Mathf.Lerp(amount[i] <= 0f ? 0f : Mathf.Lerp(0.12f, 0.05f, crust[i]), 0.86f, w);
        if (loose[i] > 0f) smooth = Mathf.Max(smooth, 0.4f + 0.45f * w);
        gloss[i] = new Color32(0, 0, 0, (byte)(Mathf.Clamp01(smooth) * 255f));
    }

    // fades what is left, used when the item counts as clean so the last specks don't hang around
    public void FadeAll(float t)
    {
        Color baseColor = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : Color.white;
        baseColor.a = 1f - t;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", baseColor);
        material.color = baseColor;
    }

    public void Upload()
    {
        if (!changed) return;
        changed = false;
        texture.SetPixels32(pixels);
        texture.Apply(false);
        if (glossTexture != null)
        {
            glossTexture.SetPixels32(gloss);
            glossTexture.Apply(false);
        }
    }

    public void Dispose()
    {
        if (gameObject != null) Object.Destroy(gameObject);
        Object.Destroy(texture);
        if (glossTexture != null) Object.Destroy(glossTexture);
        Object.Destroy(material);
        Object.Destroy(mesh);
    }
}
