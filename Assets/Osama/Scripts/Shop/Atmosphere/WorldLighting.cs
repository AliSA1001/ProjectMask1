using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// day and night. Reads the hour from the DayManager and moves one directional light along the sun's path by day
// and the moon's by night, tints the ambient light, the fog and the sky, fades the stars in, and pushes the post fx
// (exposure, white balance, vignette). Indoors the ambient drops (the roof keeps the sky out) so the lamps and the
// light through the windows do the work. One in the scene, the scene builder wires it.
//
// other scripts read WorldLighting.instance.LightDirection / LightColor / Daylight, and WorldLighting.Darkness.
// Rain (Weather) hides the sun and the stars behind clouds and thickens the fog, lightning lights up the sky
[AddComponentMenu("Shop/Atmosphere/World Lighting")]
[DisallowMultipleComponent]
public class WorldLighting : MonoBehaviour
{
    public static WorldLighting instance { get; private set; }

    [Header("Setup")]
    [Tooltip("World lighting asset: sun / moon colours, ambient, fog, sky and post fx over the day. Uses built-in defaults if empty")]
    [SerializeField] private WorldLightingSO settings;

    [Header("Parts (set up by the Tools > Shop builders)")]
    [Tooltip("the one directional light: the sun by day, the moon by night")]
    [SerializeField] private Light sky;
    [Tooltip("procedural skybox material (a copy is used at runtime, the asset is never changed)")]
    [SerializeField] private Material skybox;
    [Tooltip("the scene's global post fx volume, its profile gets copied at runtime")]
    [SerializeField] private Volume volume;

    [Header("Stars")]
    [Tooltip("soft dot, additive (Particles/Unlit). Empty = no stars")]
    [SerializeField] private Material starMaterial;
    [Tooltip("How many stars are in the night sky. Only read when the game starts")]
    [SerializeField, Min(0)] private int starCount = 1600;
    [Tooltip("How far away the star dome is, in metres. Keep it inside the camera's far clip plane")]
    [SerializeField, Min(0f)] private float starDistance = 70f;

    [Header("Windows that glow at night (seen from outside)")]
    [Tooltip("Window glass renderers that glow warm at night when seen from outside (colour from the settings)")]
    [SerializeField] private Renderer[] windows;

    // where the light travels (sun -> ground), its colour and how strong it is right now, 0..1 of a bright noon
    public Vector3 LightDirection { get; private set; } = Vector3.down;
    public Color LightColor { get; private set; } = Color.white;
    public float Daylight { get; private set; }
    public bool IsDay { get; private set; } = true;
    public float Hour { get; private set; }

    // 0 bright day .. 1 full night. Lamps outside light up past about half
    public static float Darkness => instance != null ? instance.darknessNow : 0f;

    private float darknessNow;
    private float indoor;
    private Material skyInstance;
    private Transform stars;
    private Renderer starRenderer;
    private MaterialPropertyBlock block;
    private ColorAdjustments grading;
    private WhiteBalance balance;
    private Vignette vignette;

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(this);
            return;
        }
        instance = this;
        block = new MaterialPropertyBlock();

        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<WorldLightingSO>();
            settings.FillDefaults();
        }

        if (skybox != null)
        {
            skyInstance = new Material(skybox);
            RenderSettings.skybox = skyInstance;
        }

        if (sky != null) RenderSettings.sun = sky;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;

        if (volume != null && volume.profile != null)
        {
            // .profile hands back a runtime copy, so play mode never edits the asset
            VolumeProfile p = volume.profile;
            p.TryGet(out grading);
            p.TryGet(out balance);
            p.TryGet(out vignette);
        }

        if (starMaterial != null) BuildStars();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (skyInstance != null) Destroy(skyInstance);
    }

    private void LateUpdate()
    {
        Hour = DayManager.instance != null ? DayManager.instance.Hour : settings.previewHour;
        float t = Hour / 24f;

        Camera cam = ViewCamera.Current;
        bool inside = cam != null && ShopInterior.Contains(cam.transform.position);
        indoor = Mathf.MoveTowards(indoor, inside ? 1f : 0f, Time.deltaTime * 1.2f);

        UpdateSunAndMoon(t);
        UpdateAmbient(t);
        UpdateSky(t);
        UpdatePicture();
        UpdateStars(cam);
        UpdateWindows();
    }

    // ---------------------------------------------------------------- sun / moon

    private void UpdateSunAndMoon(float t)
    {
        float h = Hour;
        IsDay = h >= settings.sunrise && h <= settings.sunset;

        float azimuth, elevation;
        if (IsDay)
        {
            float k = Mathf.InverseLerp(settings.sunrise, settings.sunset, h);
            // up in the east (+X), over the front of the shop (-Z) at noon, down in the west
            azimuth = Mathf.Lerp(90f, 270f, k);
            elevation = Mathf.Sin(k * Mathf.PI) * settings.sunHighest + 2f;
        }
        else
        {
            float nightLength = 24f - settings.sunset + settings.sunrise;
            float since = h > settings.sunset ? h - settings.sunset : h + 24f - settings.sunset;
            float k = Mathf.Clamp01(since / nightLength);
            azimuth = Mathf.Lerp(100f, 260f, k);
            elevation = Mathf.Sin(k * Mathf.PI) * settings.moonHighest + 4f;
        }

        float az = azimuth * Mathf.Deg2Rad, el = elevation * Mathf.Deg2Rad;
        // azimuth 0 = +Z, 90 = +X, 180 = -Z
        Vector3 toLight = new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el));
        LightDirection = -toLight;

        float strength = IsDay ? settings.sunIntensity.Evaluate(h) : settings.moonIntensity.Evaluate(h);
        // rain clouds take most of the sun, the red moon still gets through
        strength *= 1f - (IsDay ? 0.7f : 0.5f) * Weather.Rain;
        LightColor = IsDay ? settings.sunColor.Evaluate(t) : settings.moonColor;
        Daylight = IsDay ? Mathf.Clamp01(strength / 1.2f) : Mathf.Clamp01(strength / 1.2f);
        darknessNow = Mathf.Clamp01(settings.darkness.Evaluate(h));

        if (sky == null) return;
        sky.transform.rotation = Quaternion.LookRotation(LightDirection);
        sky.color = LightColor;
        sky.intensity = Mathf.Max(0f, strength);
        sky.enabled = strength > 0.002f;
        sky.shadowStrength = IsDay ? 0.92f : 0.75f;
    }

    // ---------------------------------------------------------------- ambient, fog

    private void UpdateAmbient(float t)
    {
        // rain clouds take light away, a lightning flash lights everything up for a moment
        float dim = Mathf.Lerp(1f, settings.indoorAmbient, indoor) * (1f - 0.4f * Weather.Rain + 1.5f * Weather.Flash);
        Color floor = settings.indoorMinimum * indoor;
        RenderSettings.ambientSkyColor = Max(settings.ambientSky.Evaluate(t) * dim, floor);
        RenderSettings.ambientEquatorColor = Max(settings.ambientHorizon.Evaluate(t) * dim, floor);
        RenderSettings.ambientGroundColor = Max(settings.ambientGround.Evaluate(t) * dim, floor * 0.7f);
        RenderSettings.reflectionIntensity = Mathf.Lerp(settings.reflections.x, settings.reflections.y, indoor) * Mathf.Lerp(1f, 0.35f, darknessNow);

        Color fog = settings.fogColor.Evaluate(t);
        RenderSettings.fogColor = Color.Lerp(fog, new Color(0.3f, 0.32f, 0.35f) * fog.maxColorComponent, 0.5f * Weather.Rain);
        RenderSettings.fogDensity = Mathf.Max(0f, settings.fogDensity.Evaluate(Hour)) + 0.012f * Weather.Rain;
    }

    private static Color Max(Color a, Color b)
    {
        return new Color(Mathf.Max(a.r, b.r), Mathf.Max(a.g, b.g), Mathf.Max(a.b, b.b), 1f);
    }

    private void UpdateSky(float t)
    {
        if (skyInstance == null) return;
        skyInstance.SetColor("_SkyTint", settings.skyTint.Evaluate(t));
        skyInstance.SetFloat("_Exposure", Mathf.Max(0f, settings.skyExposure.Evaluate(Hour)) * (1f - 0.5f * Weather.Rain) + 2f * Weather.Flash);
        skyInstance.SetFloat("_AtmosphereThickness", Mathf.Max(0f, settings.atmosphere.Evaluate(Hour)));
        skyInstance.SetColor("_GroundColor", settings.ambientGround.Evaluate(t) * 1.6f);
        // the "sun" disc is the moon at night, smaller
        skyInstance.SetFloat("_SunSize", IsDay ? 0.035f : 0.022f);
    }

    private void UpdatePicture()
    {
        if (grading != null)
        {
            grading.postExposure.overrideState = true;
            grading.postExposure.value = settings.exposure.Evaluate(Hour) + settings.indoorExposure * indoor;
        }
        if (balance != null)
        {
            balance.temperature.overrideState = true;
            balance.temperature.value = settings.temperature.Evaluate(Hour);
        }
        if (vignette != null)
        {
            vignette.intensity.overrideState = true;
            vignette.intensity.value = settings.vignette.Evaluate(Hour);
        }
    }

    // ---------------------------------------------------------------- stars

    private void UpdateStars(Camera cam)
    {
        if (stars == null) return;

        float alpha = Mathf.Clamp01(settings.stars.Evaluate(Hour)) * (1f - Weather.Rain);
        starRenderer.enabled = alpha > 0.01f;
        if (!starRenderer.enabled) return;

        if (cam != null) stars.position = cam.transform.position;
        starRenderer.GetPropertyBlock(block);
        block.SetColor(BaseColor, new Color(1f, 1f, 1f, alpha));
        starRenderer.SetPropertyBlock(block);
    }

    // a dome of tiny quads that always faces the middle. Moves with the camera so it never gets closer
    private void BuildStars()
    {
        GameObject go = new GameObject("Stars");
        go.transform.SetParent(transform, false);
        stars = go.transform;

        int n = Mathf.Max(0, starCount);
        Vector3[] verts = new Vector3[n * 4];
        Vector2[] uvs = new Vector2[n * 4];
        Color[] colors = new Color[n * 4];
        int[] tris = new int[n * 6];

        System.Random rng = new System.Random(1907);
        for (int i = 0; i < n; i++)
        {
            // even over the dome, a bit thicker near the horizon like through more air
            float u = (float)rng.NextDouble();
            float elevation = Mathf.Asin(Mathf.Lerp(0.04f, 1f, u * u * 0.4f + u * 0.6f));
            float azimuth = (float)rng.NextDouble() * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(elevation) * Mathf.Sin(azimuth), Mathf.Sin(elevation), Mathf.Cos(elevation) * Mathf.Cos(azimuth));
            Vector3 centre = dir * starDistance;

            // most stars faint and small, a handful bright
            float r = (float)rng.NextDouble();
            float size = Mathf.Lerp(0.07f, 0.42f, Mathf.Pow(r, 6f)) * starDistance / 70f;
            float bright = Mathf.Lerp(0.25f, 1f, Mathf.Pow((float)rng.NextDouble(), 2.5f));
            float warm = (float)rng.NextDouble();
            Color c = warm < 0.15f ? new Color(1f, 0.85f, 0.7f) : warm > 0.8f ? new Color(0.75f, 0.85f, 1f) : Color.white;
            c *= bright;
            c.a = 1f;

            Vector3 right = Vector3.Cross(Vector3.up, dir);
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            right.Normalize();
            Vector3 up = Vector3.Cross(dir, right);

            int v = i * 4;
            verts[v] = centre + (-right - up) * size;
            verts[v + 1] = centre + (right - up) * size;
            verts[v + 2] = centre + (right + up) * size;
            verts[v + 3] = centre + (-right + up) * size;
            uvs[v] = new Vector2(0f, 0f);
            uvs[v + 1] = new Vector2(1f, 0f);
            uvs[v + 2] = new Vector2(1f, 1f);
            uvs[v + 3] = new Vector2(0f, 1f);
            colors[v] = colors[v + 1] = colors[v + 2] = colors[v + 3] = c;

            int k = i * 6;
            tris[k] = v; tris[k + 1] = v + 2; tris[k + 2] = v + 1;
            tris[k + 3] = v; tris[k + 4] = v + 3; tris[k + 5] = v + 2;
        }

        Mesh mesh = new Mesh { name = "Stars" };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.colors = colors;
        mesh.triangles = tris;
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * starDistance * 2.2f);

        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        starRenderer = go.AddComponent<MeshRenderer>();
        starRenderer.sharedMaterial = starMaterial;
        starRenderer.shadowCastingMode = ShadowCastingMode.Off;
        starRenderer.receiveShadows = false;
    }

    // ---------------------------------------------------------------- windows

    private void UpdateWindows()
    {
        if (windows == null) return;
        // only from outside: standing inside, a window at night should look black, not lit
        Color glow = settings.windowGlow * Mathf.SmoothStep(0f, 1f, darknessNow) * (1f - indoor);
        foreach (Renderer r in windows)
        {
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetColor(EmissionColor, glow);
            r.SetPropertyBlock(block);
        }
    }
}
