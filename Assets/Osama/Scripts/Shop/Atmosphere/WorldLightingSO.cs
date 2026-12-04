using UnityEngine;

// how the world is lit through the day: sun and moon colour and strength, the ambient light, fog, the sky and the
// stars. Colours are gradients over the 24 hours (left = midnight, middle = noon), strengths are curves keyed
// by the hour (0..24). Assets > Create > Shop > Shop World > World Lighting
[CreateAssetMenu(fileName = "WorldLighting", menuName = "Shop/Shop World/World Lighting")]
public class WorldLightingSO : ScriptableObject
{
    [Header("Sun and moon")]
    [Tooltip("hour the sun comes up (0..24). From sunrise to sunset the one sky light is the sun, the rest of the time it is the moon")]
    [Range(0f, 24f)] public float sunrise = 5.8f;
    [Tooltip("hour the sun goes down (0..24)")]
    [Range(0f, 24f)] public float sunset = 19.6f;
    [Tooltip("how high the sun climbs at midday, in degrees above the horizon. Higher = shorter shadows")]
    [Range(5f, 85f)] public float sunHighest = 52f;
    [Tooltip("how high the moon climbs in the middle of the night, in degrees above the horizon")]
    [Range(5f, 85f)] public float moonHighest = 38f;
    [Tooltip("colour of the sunlight over the day. Left = midnight, middle = noon, right = midnight again")]
    public Gradient sunColor;
    [Tooltip("strength of the sunlight by hour (curve runs 0..24). About 2 = bright noon, 0 = no sun")]
    public AnimationCurve sunIntensity;
    [Tooltip("colour of the moonlight, the same all night")]
    public Color moonColor = new Color(0.55f, 0.66f, 0.95f);
    [Tooltip("strength of the moonlight by hour (curve runs 0..24). Only used between sunset and sunrise")]
    public AnimationCurve moonIntensity;

    [Header("How dark it is (lamps outside, window glow, stars): 0 day, 1 night")]
    [Tooltip("darkness by hour (curve runs 0..24), 0 = day, 1 = night. Outside lamps switch on above about 0.45, windows glow and the daylight through them fades with it")]
    public AnimationCurve darkness;

    [Header("Ambient light (sky / horizon / ground)")]
    [Tooltip("soft light from above over the day, lights the shady sides of things. Left = midnight, middle = noon")]
    public Gradient ambientSky;
    [Tooltip("soft light from the sides (the horizon) over the day. Left = midnight, middle = noon")]
    public Gradient ambientHorizon;
    [Tooltip("soft light bouncing up from the ground over the day, also the colour under the horizon in the sky. Left = midnight, middle = noon")]
    public Gradient ambientGround;
    [Tooltip("ambient is multiplied by this while the player is indoors, a roof keeps the sky out")]
    [Range(0f, 1f)] public float indoorAmbient = 0.55f;
    [Tooltip("indoors it never gets darker than this, so a candlelit shop at night is dim but readable")]
    public Color indoorMinimum = new Color(0.1f, 0.088f, 0.092f);
    [Tooltip("how strong sky reflections are outside / inside")]
    public Vector2 reflections = new Vector2(0.6f, 0.18f);

    [Header("Fog")]
    [Tooltip("fog colour over the day. Left = midnight, middle = noon")]
    public Gradient fogColor;
    [Tooltip("fog thickness by hour (curve runs 0..24). Higher = thicker fog: 0.01 is a light haze, 0.03 a misty dawn")]
    public AnimationCurve fogDensity;

    [Header("Sky (procedural skybox)")]
    [Tooltip("colour of the sky over the day. Left = midnight, middle = noon")]
    public Gradient skyTint;
    [Tooltip("brightness of the sky by hour (curve runs 0..24). Higher = brighter sky")]
    public AnimationCurve skyExposure;
    [Tooltip("how thick the air looks by hour (curve runs 0..24). Higher = redder, hazier sky, like at sunrise and sunset")]
    public AnimationCurve atmosphere;
    [Tooltip("how much the stars show by hour (curve runs 0..24), 0 = hidden, 1 = fully shown")]
    public AnimationCurve stars;

    [Header("Picture (post fx)")]
    [Tooltip("brightness of the whole picture by hour (curve runs 0..24), in stops. Higher = brighter")]
    public AnimationCurve exposure;
    [Tooltip("extra exposure indoors, the eye gets used to the dark")]
    public float indoorExposure = 0.45f;
    [Tooltip("white balance, minus = colder")]
    public AnimationCurve temperature;
    [Tooltip("darkening at the screen edges by hour (curve runs 0..24), 0 = none, 1 = heavy")]
    public AnimationCurve vignette;

    [Header("Windows from outside at night")]
    [Tooltip("glow colour of the windows seen from outside, fades in with Darkness. Black from inside on purpose")]
    [ColorUsage(false, true)] public Color windowGlow = new Color(0.75f, 0.4f, 0.15f);

    [Header("No clock in the scene")]
    [Tooltip("the hour to light the scene at when there is no DayManager in it, handy for testing a look")]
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
