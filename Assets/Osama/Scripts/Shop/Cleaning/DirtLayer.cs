using UnityEngine;

// a grime skin over one mesh of an item: a copy of the mesh pushed out a hair along its normals,
// with its own texture whose alpha is the grime. Scrubbing lowers the grime where the mouse ray hits.
// the copy uses the model's second UV set ("Unique", no overlaps) so every spot of the surface has its own pixels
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
        bool[] used = UsedPixels(uv, tris, res);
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
        for (int i = 0; i < grime.Length; i++) layer.WritePixel(i);
        tex.SetPixels32(px);
        tex.Apply();
        return layer;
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

    // a disc of pixels around a texture coordinate, used to build the reach mask
    public static void MarkDisc(bool[] mask, int size, Vector2 uv, int radius)
    {
        int cx = Mathf.RoundToInt(uv.x * size), cy = Mathf.RoundToInt(uv.y * size);
        for (int y = cy - radius; y <= cy + radius; y++)
        {
            if (y < 0 || y >= size) continue;
            for (int x = cx - radius; x <= cx + radius; x++)
            {
                if (x < 0 || x >= size) continue;
                if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= radius * radius) mask[y * size + x] = true;
            }
        }
    }

    // marks every pixel of the grime texture that lies on a triangle of the UV layout, grown by a pixel and a
    // half so the edges of the islands are covered too (that is where bilinear filtering reads)
    private static bool[] UsedPixels(Vector2[] uv, System.Collections.Generic.List<int> tris, int res)
    {
        bool[] used = new bool[res * res];
        const float grow = 1.5f;
        for (int t = 0; t + 2 < tris.Count; t += 3)
        {
            Vector2 a = uv[tris[t]] * res, b = uv[tris[t + 1]] * res, c = uv[tris[t + 2]] * res;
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
                    if (Inside(p, a, b, c) || Near(p, a, b, grow) || Near(p, b, c, grow) || Near(p, c, a, grow)) used[i] = true;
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
        float a = Mathf.Clamp01(amount[i] / Mathf.Max(0.01f, thickness) * 1.25f);
        // thin grime is a stain, thick grime is crust, but never a flat coat of paint: some of the item always
        // shows through, more in the lighter patches, so it reads as dirt on something
        a = a * a * (3f - 2f * a);
        // crust is opaque, the film lets the item show through
        a *= tone[i] > 1.2f ? 0.95f : 0.5f + 0.3f * a;
        Color c = dirtColor * tone[i];
        pixels[i] = new Color32(
            (byte)(Mathf.Clamp01(c.r) * 255f),
            (byte)(Mathf.Clamp01(c.g) * 255f),
            (byte)(Mathf.Clamp01(c.b) * 255f),
            (byte)(a * 0.96f * 255f));
    }

    // removes grime in a soft circle around a texture coordinate. Returns how much came off
    public float Scrub(Vector2 uv, float radius, float strength, float hardness)
    {
        int cx = Mathf.RoundToInt(uv.x * size);
        int cy = Mathf.RoundToInt(uv.y * size);
        int r = Mathf.Max(1, Mathf.RoundToInt(radius * size));
        float removed = 0f;

        for (int y = cy - r; y <= cy + r; y++)
        {
            if (y < 0 || y >= size) continue;
            for (int x = cx - r; x <= cx + r; x++)
            {
                if (x < 0 || x >= size) continue;
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r;
                if (d > 1f) continue;

                float falloff = d < hardness ? 1f : 1f - (d - hardness) / Mathf.Max(0.001f, 1f - hardness);
                int i = y * size + x;
                float before = amount[i];
                if (before <= 0f) continue;

                float after = Mathf.Max(0f, before - strength * falloff);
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
