using UnityEngine;

// The night sky over the street: a big low moon with a red halo and drifting clouds (shader Osama/Street/Night Sky),
// drawn on a sphere around the camera on top of the day sky and faded in as it gets dark (WorldLighting.Darkness).
// At night it also turns the moonlight so it really comes from the moon you see.
[AddComponentMenu("Shop/Street/Night Sky")]
[DefaultExecutionOrder(100)] // after WorldLighting has set the light for this frame
public class NightSky : MonoBehaviour
{
    [Tooltip("Material with the Osama/Street/Night Sky shader: colours of the sky, moon, halo and clouds")]
    [SerializeField] private Material material;

    [Header("Moon")]
    [Tooltip("Where the moon stands, in degrees around the horizon. 0 = +Z (behind the shop), 90 = +X, 180 = -Z (down the alley)")]
    [Range(0f, 360f)] [SerializeField] private float moonAzimuth = 180f;
    [Tooltip("How high the moon stands above the horizon, in degrees. Low looks bigger and more dramatic")]
    [Range(2f, 80f)] [SerializeField] private float moonElevation = 13f;
    [Tooltip("Turn the night light (WorldLighting's moon) so it shines from the moon you see")]
    [SerializeField] private bool lightFromTheMoon = true;
    [Tooltip("How much the moon and its red glow still shine through the fog. 0 = the fog hides it like everything else")]
    [Range(0f, 1f)] [SerializeField] private float throughFog = 0.85f;

    [Header("Fade")]
    [Tooltip("Darkness (0 day .. 1 night) where the night sky starts to show and where it is fully shown")]
    [SerializeField] private Vector2 showBetween = new Vector2(0.3f, 0.85f);
    [Tooltip("How far away the sky is drawn, in metres. Keep it inside the camera's far clip plane")]
    [SerializeField, Min(10f)] private float radius = 400f;

    private static readonly int MoonDirId = Shader.PropertyToID("_NightSkyMoonDir");
    private static readonly int FadeId = Shader.PropertyToID("_NightSkyFade");
    private static readonly int RadiusId = Shader.PropertyToID("_NightSkyRadius");
    private MeshRenderer dome, glow;
    private Material glowMaterial;

    public Vector3 MoonDirection
    {
        get
        {
            float az = moonAzimuth * Mathf.Deg2Rad, el = moonElevation * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el));
        }
    }

    private void Awake()
    {
        var go = new GameObject("Night Sky Dome");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = MakeSphere();
        dome = go.AddComponent<MeshRenderer>();
        dome.sharedMaterial = material;
        dome.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        dome.receiveShadows = false;
        dome.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        dome.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

        // the same sky once more, only the moon and its glow, drawn after the fog (the fog draws at 3100)
        if (material == null) return;
        glowMaterial = new Material(material) { name = material.name + " (through fog)" };
        var g = new GameObject("Moon Through Fog");
        g.transform.SetParent(transform, false);
        g.AddComponent<MeshFilter>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
        glow = g.AddComponent<MeshRenderer>();
        glow.sharedMaterial = glowMaterial;
        glow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        glow.receiveShadows = false;
        glow.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        glow.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
    }

    private void OnDestroy()
    {
        if (glowMaterial != null) Destroy(glowMaterial);
    }

    private void LateUpdate()
    {
        float fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(showBetween.x, showBetween.y, WorldLighting.Darkness));
        Shader.SetGlobalVector(MoonDirId, MoonDirection);
        Shader.SetGlobalFloat(FadeId, fade);
        Shader.SetGlobalFloat(RadiusId, radius);
        dome.enabled = fade > 0.001f && material != null;
        if (glow != null)
        {
            // follows the sky material, so changing its colours while playing changes both
            glowMaterial.CopyPropertiesFromMaterial(material);
            glowMaterial.SetFloat("_GlowOnly", 1f);
            glowMaterial.SetFloat("_ThroughFog", throughFog);
            glowMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            glowMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            glowMaterial.renderQueue = 3101;
            glow.enabled = dome.enabled && throughFog > 0f;
        }

        if (lightFromTheMoon && fade > 0f && RenderSettings.sun != null)
        {
            Quaternion fromMoon = Quaternion.LookRotation(-MoonDirection);
            Transform sun = RenderSettings.sun.transform;
            sun.rotation = Quaternion.Slerp(sun.rotation, fromMoon, fade);
        }
    }

    // a plain lat-long sphere of radius 1; the shader pushes it out around the camera, so its bounds are made huge
    private static Mesh MakeSphere()
    {
        const int Lon = 64, Lat = 32;
        var v = new Vector3[(Lon + 1) * (Lat + 1)];
        var t = new int[Lon * Lat * 6];
        int k = 0;
        for (int y = 0; y <= Lat; y++)
            for (int x = 0; x <= Lon; x++)
            {
                float a = x / (float)Lon * Mathf.PI * 2f, b = y / (float)Lat * Mathf.PI - Mathf.PI * 0.5f;
                v[y * (Lon + 1) + x] = new Vector3(Mathf.Cos(b) * Mathf.Sin(a), Mathf.Sin(b), Mathf.Cos(b) * Mathf.Cos(a));
            }
        for (int y = 0; y < Lat; y++)
            for (int x = 0; x < Lon; x++)
            {
                int i = y * (Lon + 1) + x;
                t[k++] = i; t[k++] = i + Lon + 1; t[k++] = i + 1;
                t[k++] = i + 1; t[k++] = i + Lon + 1; t[k++] = i + Lon + 2;
            }
        var mesh = new Mesh { name = "Night Sky Sphere", vertices = v, triangles = t };
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        return mesh;
    }
}
