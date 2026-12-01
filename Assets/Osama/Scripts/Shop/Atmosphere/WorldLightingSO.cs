using UnityEngine;

// how the world is lit through the day: sun and moon colour and strength, the ambient light, fog, the sky and the
// stars. Colours are gradients over the 24 hours (left = midnight, middle = noon), strengths are curves keyed
// by the hour (0..24). Assets > Create > Shop > World Lighting
[CreateAssetMenu(fileName = "WorldLighting", menuName = "Shop/World Lighting")]
public class WorldLightingSO : ScriptableObject
{
    [Header("Sun and moon")]
    [Range(0f, 24f)] public float sunrise = 5.8f;
    [Range(0f, 24f)] public float sunset = 19.6f;
    [Range(5f, 85f)] public float sunHighest = 52f;
    [Range(5f, 85f)] public float moonHighest = 38f;
    public Gradient sunColor;
    public AnimationCurve sunIntensity;
    public Color moonColor = new Color(0.55f, 0.66f, 0.95f);
    public AnimationCurve moonIntensity;

    [Header("How dark it is (lamps outside, window glow, stars): 0 day, 1 night")]
    public AnimationCurve darkness;

    [Header("Ambient light (sky / horizon / ground)")]
    public Gradient ambientSky;
    public Gradient ambientHorizon;
    public Gradient ambientGround;
    [Tooltip("ambient is multiplied by this while the player is indoors, a roof keeps the sky out")]
    [Range(0f, 1f)] public float indoorAmbient = 0.55f;
    [Tooltip("indoors it never gets darker than this, so a candlelit shop at night is dim but readable")]
    public Color indoorMinimum = new Color(0.1f, 0.088f, 0.092f);
    [Tooltip("how strong sky reflections are outside / inside")]
    public Vector2 reflections = new Vector2(0.6f, 0.18f);

    [Header("Fog")]
    public Gradient fogColor;
    public AnimationCurve fogDensity;

    [Header("Sky (procedural skybox)")]
    public Gradient skyTint;
    public AnimationCurve skyExposure;
    public AnimationCurve atmosphere;
    public AnimationCurve stars;

    [Header("Picture (post fx)")]
    public AnimationCurve exposure;
    [Tooltip("extra exposure indoors, the eye gets used to the dark")]
    public float indoorExposure = 0.45f;
    [Tooltip("white balance, minus = colder")]
    public AnimationCurve temperature;
    public AnimationCurve vignette;

    [Header("Windows from outside at night")]
    [ColorUsage(false, true)] public Color windowGlow = new Color(0.75f, 0.4f, 0.15f);

    [Header("No clock in the scene")]
    [Range(0f, 24f)] public float previewHour = 10f;

    // the starting look. Called when the asset is made (and by Reset in the inspector menu), never at runtime
    public void FillDefaults()
    {
        sunColor = Make(
            (0.00f, new Color(1f, 0.45f, 0.2f)), (0.245f, new Color(1f, 0.45f, 0.2f)), (0.29f, new Color(1f, 0.74f, 0.5f)),
            (0.40f, new Color(1f, 0.92f, 0.8f)), (0.55f, new Color(1f, 0.95f, 0.88f)), (0.70f, new Color(1f, 0.86f, 0.7f)),
            (0.78f, new Color(1f, 0.58f, 0.32f)), (0.82f, new Color(0.95f, 0.36f, 0.18f)));
        sunIntensity = Curve((5.8f, 0f), (6.6f, 0.6f), (8f, 1.45f), (12f, 2.1f), (16f, 1.85f), (18.5f, 0.9f), (19.6f, 0f));
        moonIntensity = Curve((0f, 0.32f), (4f, 0.28f), (5.8f, 0f), (19.6f, 0f), (20.6f, 0.2f), (24f, 0.32f));
        darkness = Curve((0f, 1f), (5.4f, 1f), (7f, 0f), (18.2f, 0f), (19.9f, 1f), (24f, 1f));
        ambientSky = Make(
            (0.00f, new Color(0.07f, 0.085f, 0.15f)), (0.22f, new Color(0.08f, 0.09f, 0.16f)), (0.27f, new Color(0.45f, 0.4f, 0.42f)),
            (0.42f, new Color(0.6f, 0.65f, 0.72f)), (0.68f, new Color(0.6f, 0.62f, 0.66f)), (0.79f, new Color(0.5f, 0.36f, 0.32f)),
            (0.86f, new Color(0.08f, 0.09f, 0.16f)), (1.00f, new Color(0.07f, 0.085f, 0.15f)));
        ambientHorizon = Make(
            (0.00f, new Color(0.055f, 0.06f, 0.09f)), (0.22f, new Color(0.06f, 0.065f, 0.1f)), (0.27f, new Color(0.46f, 0.37f, 0.32f)),
            (0.42f, new Color(0.52f, 0.52f, 0.5f)), (0.68f, new Color(0.52f, 0.5f, 0.47f)), (0.79f, new Color(0.52f, 0.33f, 0.25f)),
            (0.86f, new Color(0.06f, 0.065f, 0.1f)), (1.00f, new Color(0.055f, 0.06f, 0.09f)));
        ambientGround = Make(
            (0.00f, new Color(0.02f, 0.02f, 0.03f)), (0.25f, new Color(0.03f, 0.03f, 0.035f)), (0.42f, new Color(0.18f, 0.16f, 0.13f)),
            (0.70f, new Color(0.17f, 0.15f, 0.12f)), (0.84f, new Color(0.03f, 0.03f, 0.035f)), (1.00f, new Color(0.02f, 0.02f, 0.03f)));
        fogColor = Make(
            (0.00f, new Color(0.035f, 0.045f, 0.07f)), (0.22f, new Color(0.05f, 0.06f, 0.09f)), (0.26f, new Color(0.55f, 0.52f, 0.52f)),
            (0.40f, new Color(0.56f, 0.6f, 0.64f)), (0.70f, new Color(0.55f, 0.57f, 0.6f)), (0.79f, new Color(0.5f, 0.34f, 0.28f)),
            (0.86f, new Color(0.05f, 0.06f, 0.09f)), (1.00f, new Color(0.035f, 0.045f, 0.07f)));
        fogDensity = Curve((0f, 0.016f), (5.5f, 0.02f), (7f, 0.028f), (9.5f, 0.012f), (13f, 0.008f), (18f, 0.01f), (20.5f, 0.015f), (24f, 0.016f));
        skyTint = Make(
            (0.00f, new Color(0.1f, 0.12f, 0.22f)), (0.23f, new Color(0.14f, 0.15f, 0.26f)), (0.27f, new Color(0.6f, 0.52f, 0.52f)),
            (0.40f, new Color(0.44f, 0.45f, 0.47f)), (0.70f, new Color(0.45f, 0.45f, 0.46f)), (0.79f, new Color(0.64f, 0.46f, 0.4f)),
            (0.85f, new Color(0.14f, 0.15f, 0.26f)), (1.00f, new Color(0.1f, 0.12f, 0.22f)));
        skyExposure = Curve((0f, 0.06f), (5.2f, 0.08f), (6.4f, 0.8f), (9f, 1.5f), (16f, 1.45f), (19f, 0.95f), (20.4f, 0.08f), (24f, 0.06f));
        atmosphere = Curve((0f, 0.6f), (6f, 1.6f), (8f, 1.35f), (17f, 1.35f), (19.5f, 1.7f), (21f, 0.6f), (24f, 0.6f));
        stars = Curve((0f, 1f), (4.6f, 1f), (6f, 0f), (19.4f, 0f), (21f, 1f), (24f, 1f));
        exposure = Curve((0f, 0.3f), (6f, 0.2f), (12f, 0.15f), (18f, 0.15f), (21f, 0.3f), (24f, 0.3f));
        temperature = Curve((0f, -18f), (5.5f, -12f), (7f, 8f), (10f, 0f), (16f, 2f), (19f, 14f), (21f, -18f), (24f, -18f));
        vignette = Curve((0f, 0.36f), (7f, 0.26f), (12f, 0.22f), (19f, 0.28f), (21f, 0.36f), (24f, 0.36f));
    }

    private void Reset()
    {
        FillDefaults();
    }

    // ---------------------------------------------------------------- helpers for the defaults

    public static Gradient Make(params (float t, Color c)[] keys)
    {
        Gradient g = new Gradient();
        GradientColorKey[] colors = new GradientColorKey[keys.Length];
        for (int i = 0; i < keys.Length; i++) colors[i] = new GradientColorKey(keys[i].c, keys[i].t);
        g.SetKeys(colors, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return g;
    }

    public static AnimationCurve Curve(params (float hour, float value)[] keys)
    {
        AnimationCurve c = new AnimationCurve();
        foreach (var k in keys) c.AddKey(k.hour, k.value);
        for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0f);
        return c;
    }
}
