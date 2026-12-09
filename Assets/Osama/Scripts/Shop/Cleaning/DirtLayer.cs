using UnityEngine;

// a grime skin over one mesh of an item: a copy of the mesh pushed out a hair along its normals,
// with its own texture whose alpha is the grime. The copy uses the model's second UV set ("Unique", no overlaps)
// so every spot of the surface has its own pixels. Every pixel also knows where it sits on the model, so the brush,
// the rag and the spray work on a real patch of the surface around the point the mouse is on. (A circle on the UV
// layout would also hit bits of other islands, scattered over the item, even round the back.)
public class DirtLayer
{
    public readonly GameObject gameObject;
    public readonly MeshCollider collider;

    private readonly Texture2D texture;
    private readonly Material material;
    private readonly Mesh mesh;
    private readonly int size;
    private readonly float[] amount;
    private readonly Color32[] pixels;
    private readonly Color dirtColor;
    private readonly float thickness;
    private readonly float[] tone;
    private readonly float[] wet;
    // where each pixel sits on the model (the grime skin's own space), so water lands on a real patch of the
    // surface and not on a circle of the UV layout, which is cut into pieces all over the square
    private Vector3[] spot;
    // a coarse 3D grid over those positions, so a tool only looks at the pixels near it
    private float cell;
    private Vector3 gridMin;
    private int gx, gy, gz;
    private int[] cellStart;
    private int[] cellItems;
    private int soaked;          // pixels with any water on them, so drying can stop looking when there are none
    private float dryFactor = 1f;
    private float wetFactor = 1f;
    private bool changed;

    public float Remaining { get; private set; }
    public float Initial { get; private set; }
    public int Size => size;

    private DirtLayer(GameObject go, MeshCollider col, Texture2D tex, Material mat, Mesh shell, int res, float[] grime, Color32[] px, float[] shade, Color color, float thick)
    {
        gameObject = go;
        collider = col;
        texture = tex;
        material = mat;
        mesh = shell;
        size = res;
        amount = grime;
        pixels = px;
        tone = shade;
        dirtColor = color;
        thickness = thick;
        wet = new float[res * res];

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
        var tris = new System.Collections.Generic.List<int>();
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
        bool[] used = UsedPixels(uv, tris, res, shellVerts, out Vector3[] spots);
        Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Grime" };
        Material mat = settings.dirtMaterial != null ? new Material(settings.dirtMaterial) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        mat.mainTexture = tex;
        renderer.sharedMaterial = mat;

        float[] grime = new float[res * res];
        float[] shade = new float[res * res];
        Color32[] px = new Color32[res * res];
        Paint(grime, shade, res, grade, seed);
        for (int i = 0; i < grime.Length; i++)
            if (!used[i]) grime[i] = 0f;

        DirtLayer layer = new DirtLayer(go, col, tex, mat, shell, res, grime, px, shade, grade.dirtColor, grade.thickness);
        layer.spot = spots;
        layer.BuildGrid(0.02f);
        for (int i = 0; i < grime.Length; i++) layer.WritePixel(i);
        tex.SetPixels32(px);
        tex.Apply();
        return layer;
    }

    // how much a tool gets off dry grime and soaked grime, as parts of its strength
    public void SetWater(float dry, float soakedFactor)
    {
        dryFactor = dry;
        wetFactor = soakedFactor;
    }

    // a spritz of water landing at a point on the item: soaks the surface within 'radius' metres of it,
    // densest in the middle and speckled at the rim like a real spray
    public void SoakAt(Vector3 worldPoint, float radius, float amount)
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
                        float speckle = Mathf.PerlinNoise(p.x * 140f + seed, p.y * 140f + p.z * 90f);
                        float add = amount * Mathf.Clamp01((1f - d * d) * 1.5f) * (0.5f + 0.5f * speckle);
                        if (add <= 0.02f) continue;
                        if (wet[i] <= 0f) soaked++;
                        wet[i] = Mathf.Min(1f, wet[i] + add);
                        WritePixel(i);
                    }
                }
        changed = true;
    }

    // scrubs the surface within 'radius' metres of a point: full strength inside 'hardness', fading to the rim.
    // Soaked grime lets go easily, dry grime fights back. Returns how much came off
    public float ScrubAt(Vector3 worldPoint, float radius, float strength, float hardness, float onCrust = 1f)
    {
        if (!Near(worldPoint, radius, out Vector3 c, out float r, out int x0, out int x1, out int y0, out int y1, out int z0, out int z1)) return 0f;
        float r2 = r * r;
        float removed = 0f;
        for (int z = z0; z <= z1; z++)
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int ci = (z * gy + y) * gx + x;
                    for (int k = cellStart[ci]; k < cellStart[ci + 1]; k++)
                    {
                        int i = cellItems[k];
                        float before = amount[i];
                        if (before <= 0f) continue;
                        float d2 = (spot[i] - c).sqrMagnitude;
                        if (d2 > r2) continue;
                        float d = Mathf.Sqrt(d2 / r2);
                        float falloff = d < hardness ? 1f : 1f - (d - hardness) / Mathf.Max(0.001f, 1f - hardness);
                        float speed = Mathf.Lerp(dryFactor, wetFactor, wet[i]);
                        // crusted patches (drawn opaque) only give way to a tool made for them
                        if (tone[i] > 1.2f) speed *= onCrust;
                        float after = Mathf.Max(0f, before - strength * falloff * speed);
                        amount[i] = after;
                        removed += before - after;
                        WritePixel(i);
                    }
                }
        if (removed > 0f)
        {
            Remaining = Mathf.Max(0f, Remaining - removed);
            changed = true;
        }
        return removed;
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
        Transform t = gameObject.transform;
        c = t.InverseTransformPoint(worldPoint);
        Vector3 ls = t.lossyScale;
        r = radius / Mathf.Max(0.0001f, (Mathf.Abs(ls.x) + Mathf.Abs(ls.y) + Mathf.Abs(ls.z)) / 3f);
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
        Vector3 ls = gameObject.transform.lossyScale;
        float scale = Mathf.Max(0.0001f, (Mathf.Abs(ls.x) + Mathf.Abs(ls.y) + Mathf.Abs(ls.z)) / 3f);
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
        cell = Mathf.Max(metres / scale, Mathf.Max(extent.x, Mathf.Max(extent.y, extent.z)) / 48f);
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

    // water dries off a little every frame
    public void Dry(float deltaTime, float seconds)
    {
        if (soaked == 0) return;
        float step = deltaTime / Mathf.Max(0.1f, seconds);
        int left = 0;
        for (int i = 0; i < wet.Length; i++)
        {
            if (wet[i] <= 0f) continue;
            wet[i] = Mathf.Max(0f, wet[i] - step);
            if (wet[i] > 0f) left++;
            WritePixel(i);
        }
        soaked = left;
        changed = true;
    }

    public bool IsWet => soaked > 0;

    // the grime left at a texture coordinate, for working out what the camera can still see
    public float AmountAt(Vector2 uv)
    {
        int x = Mathf.Clamp(Mathf.RoundToInt(uv.x * size), 0, size - 1);
        int y = Mathf.Clamp(Mathf.RoundToInt(uv.y * size), 0, size - 1);
        return amount[y * size + x];
    }

    // takes the grime off every pixel the bench can't get at (the underside on the mat, the inside of a jar).
    // Nobody sees it there, and left in it would hold the clean mark out of reach
    public void KeepOnly(bool[] reach)
    {
        if (reach == null || reach.Length != amount.Length) return;
        Initial = 0f;
        for (int i = 0; i < amount.Length; i++)
        {
            if (!reach[i] && amount[i] > 0f)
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
    // half so the edges of the islands are covered too (that is where bilinear filtering reads)
    private static bool[] UsedPixels(Vector2[] uv, System.Collections.Generic.List<int> tris, int res, Vector3[] verts, out Vector3[] spots)
    {
        bool[] used = new bool[res * res];
        spots = new Vector3[res * res];
        for (int i = 0; i < spots.Length; i++) spots[i] = new Vector3(float.MaxValue, 0f, 0f);
        const float grow = 1.5f;
        for (int t = 0; t + 2 < tris.Count; t += 3)
        {
            Vector2 a = uv[tris[t]] * res, b = uv[tris[t + 1]] * res, c = uv[tris[t + 2]] * res;
            Vector3 pa = verts[tris[t]], pb = verts[tris[t + 1]], pc = verts[tris[t + 2]];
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
                        }
                        else spots[i] = pa;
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

    // what dirt actually looks like: a thin translucent film everywhere it settled, lighter dried crusts on top
    // in patches (the filthy grades), and dark specks. Shade > 1.2 marks crust, it gets drawn opaque
    private static void Paint(float[] grime, float[] shade, int res, CleaningSettingsSO.Grade grade, int seed)
    {
        float ox = seed * 13.37f % 100f;
        float oy = seed * 7.91f % 100f;
        float threshold = 1f - grade.coverage;
        bool crusty = grade.thickness > 1.0f;

        for (int y = 0; y < res; y++)
        {
            for (int x = 0; x < res; x++)
            {
                float u = (float)x / res;
                float v = (float)y / res;
                float big = Fbm(u * 4f + ox, v * 4f + oy, 4);
                float mid = Fbm(u * 11f + oy, v * 11f + ox, 3);
                float fine = Mathf.PerlinNoise(u * 48f + oy, v * 48f + ox);

                float cover = Mathf.Clamp01((big * 0.7f + mid * 0.3f - threshold * 0.85f) / 0.22f);
                float crust = crusty ? Mathf.Clamp01((mid - 0.55f) * 4f) * cover : 0f;
                float speck = fine > 0.8f ? 1f : 0f;

                int i = y * res + x;
                grime[i] = grade.thickness * Mathf.Clamp01(cover * (0.45f + 0.35f * fine) + crust * 0.6f + speck * cover * 0.3f);
                shade[i] = crust > 0.3f ? 1.35f + 0.3f * fine : speck > 0f ? 0.45f : 0.7f + 0.35f * mid;
            }
        }
    }

    private static float Fbm(float x, float y, int octaves)
    {
        float sum = 0f, amp = 0.5f, total = 0f;
        for (int o = 0; o < octaves; o++)
        {
            sum += Mathf.PerlinNoise(x, y) * amp;
            total += amp;
            x *= 2.03f;
            y *= 2.03f;
            amp *= 0.5f;
        }
        return sum / total;
    }

    private void WritePixel(int i)
    {
        float w = wet != null ? wet[i] : 0f;
        if (amount[i] <= 0f)
        {
            // clean, but still wet: a thin shine of water shows where the spray went
            pixels[i] = new Color32(205, 214, 220, (byte)(Mathf.Clamp01(0.2f * w) * 255f));
            return;
        }
        float a = Mathf.Clamp01(amount[i] / Mathf.Max(0.01f, thickness) * 1.25f);
        // thin grime is a stain, thick grime is crust, but never a flat coat of paint: some of the item always
        // shows through, more in the lighter patches, so it reads as dirt on something
        a = a * a * (3f - 2f * a);
        // crust is opaque, the film lets the item show through
        a *= tone[i] > 1.2f ? 0.95f : 0.5f + 0.3f * a;
        Color c = dirtColor * tone[i];
        // soaked grime goes darker and shows up more: the player sees what is still to do
        if (w > 0f)
        {
            c *= 1f - 0.38f * w;
            a = Mathf.Clamp01(a * (1f + 0.5f * w));
        }
        pixels[i] = new Color32(
            (byte)(Mathf.Clamp01(c.r) * 255f),
            (byte)(Mathf.Clamp01(c.g) * 255f),
            (byte)(Mathf.Clamp01(c.b) * 255f),
            (byte)(a * 0.96f * 255f));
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
    }

    public void Dispose()
    {
        if (gameObject != null) Object.Destroy(gameObject);
        Object.Destroy(texture);
        Object.Destroy(material);
        Object.Destroy(mesh);
    }
}
