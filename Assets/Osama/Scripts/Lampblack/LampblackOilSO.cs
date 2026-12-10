using UnityEngine;

// look A, oil and soot: blue shadows, lamp light in painted steps, brush strokes on everything.
// The shader side is LampblackOil.hlsl and the first pass of LampblackPost.shader
[CreateAssetMenu(menuName = "Lampblack/A - Oil and Soot")]
public class LampblackOilSO : LampblackLookSO
{
    [Header("Shadow")]
    [Tooltip("The blue the shadows are pulled towards")]
    [ColorUsage(false, true)] [SerializeField] private Color shadowBlue = new Color(0f, 0.031f, 0.087f);
    [Tooltip("How far the colour of things is pulled to that blue in the shadow. 0 = keeps its own colour, 1 = all blue")]
    [Range(0f, 1f)] [SerializeField] private float shadowPull = 0.6f;
    [Tooltip("What the shadow is multiplied by. Brighter = lighter shadows")]
    [ColorUsage(false, true)] [SerializeField] private Color shadowTint = new Color(0.10f, 0.165f, 0.25f);
    [Tooltip("How much corners and creases darken the shadow (SSAO)")]
    [Range(0f, 1f)] [SerializeField] private float shadowOcclusion = 1f;

    [Header("Lamp light")]
    [Tooltip("Painted steps for every stop of light (a stop = twice as bright). Lower = fewer, wider bands")]
    [Range(0.25f, 4f)] [SerializeField] private float stepsPerStop = 1.25f;
    [Tooltip("How soft the edge between two steps is. 0 = cut with a knife, 0.5 = no steps left")]
    [Range(0.01f, 0.5f)] [SerializeField] private float stepSoftness = 0.22f;
    [Tooltip("Colour at the rim of a pool of lamp light")]
    [ColorUsage(false, true)] [SerializeField] private Color ember = new Color(1f, 0.40f, 0.14f);
    [Tooltip("Colour in the heart of it")]
    [ColorUsage(false, true)] [SerializeField] private Color tallow = new Color(1f, 0.72f, 0.40f);
    [Tooltip("How bright the light still is where it counts as the rim, in stops. Lower = the rim colour sits further out")]
    [Range(-8f, 2f)] [SerializeField] private float rimStop = -3f;
    [Tooltip("How bright it has to be to count as the heart, in stops. Lower = a bigger heart")]
    [Range(-6f, 4f)] [SerializeField] private float heartStop = 1f;

    [Tooltip("The brightest the paint can get, in stops. Keeps things right next to a flame from burning out to white")]
    [Range(0f, 6f)] [SerializeField] private float brightestStop = 2.5f;
    [Tooltip("How fast lamp light turns the blue of the shadow warm. 0 = they just add up and turn grey")]
    [Range(0f, 40f)] [SerializeField] private float coversShadow = 14f;

    [Header("Sun, moon and shine")]
    [Tooltip("How much of the sky's light reaches the shadows by day. At night there is none anyway")]
    [Range(0f, 2f)] [SerializeField] private float daylight = 1f;
    [Tooltip("Strength of cold light (moon). It stays smooth, no steps")]
    [Range(0f, 3f)] [SerializeField] private float moonStrength = 1f;
    [Tooltip("Strength of highlights, the wet look of the paint")]
    [Range(0f, 3f)] [SerializeField] private float shine = 1f;

    [Header("Brush strokes")]
    [Tooltip("Tiling picture of the strokes (Art/Lampblack/lampblack_strokes)")]
    [SerializeField] private Texture2D strokes;
    [Tooltip("Size of that picture on a wall 3 metres away, in metres. Bigger = bigger strokes")]
    [Range(0.2f, 5f)] [SerializeField] private float strokeSize = 1.8f;
    [Tooltip("How much the strokes bend the light on a surface")]
    [Range(0f, 1.5f)] [SerializeField] private float strokeBend = 0.3f;
    [Tooltip("How much lighter or darker a stroke can be, in stops")]
    [Range(0f, 2f)] [SerializeField] private float strokeExposure = 0.5f;
    [Tooltip("How much the colour changes from stroke to stroke, warmer here, cooler there. 0 = every stroke has the same colour")]
    [Range(0f, 1f)] [SerializeField] private float strokeColour = 0.3f;
    [Tooltip("How much of the strokes is left in the shadow. Low = calm dark corners")]
    [Range(0f, 1f)] [SerializeField] private float strokesInShadow = 0.4f;
    [Tooltip("How much the strokes tear up the highlights")]
    [Range(0f, 1f)] [SerializeField] private float strokeBreaksShine = 0.3f;
    [Tooltip("How much of the strokes is left on the customers' masks")]
    [Range(0f, 1f)] [SerializeField] private float onMasks = 0.12f;

    [Header("Full screen")]
    [Tooltip("Size of the dabs of paint on the screen, in pixels at 1080p. 0 or 1 = off")]
    [Range(0f, 6f)] [SerializeField] private float dabRadius = 3f;
    [Tooltip("How long the dabs get along the edges of things. 0 = all round")]
    [Range(0f, 2f)] [SerializeField] private float dabLength = 1f;
    [Tooltip("How crisp the edges of the dabs are")]
    [Range(0.1f, 16f)] [SerializeField] private float dabSharpness = 8f;
    [Tooltip("Tiling picture of the cloth (Art/Lampblack/lampblack_canvas)")]
    [SerializeField] private Texture2D canvas;
    [Tooltip("How much of the cloth shows through the paint")]
    [Range(0f, 0.5f)] [SerializeField] private float canvasStrength = 0.045f;

    public override string Keyword => "LAMPBLACK_OIL";
    public override int PostPass => 1;

    public override void Send(LampblackGlobals shader)
    {
        shader.Set("_LB_OilShadowBlue", shadowBlue, shadowPull);
        shader.Set("_LB_OilShadowTint", shadowTint, shadowOcclusion);
        shader.Set("_LB_OilEmber", ember, rimStop);
        shader.Set("_LB_OilTallow", tallow, heartStop);
        shader.Set("_LB_OilSteps", stepsPerStop, stepSoftness, moonStrength, shine);
        shader.Set("_LB_OilStroke", 1f / strokeSize, strokeBend, strokeExposure, strokeBreaksShine);
        shader.Set("_LB_OilPaint", strokeColour, strokesInShadow, daylight);
        shader.Set("_LB_OilMask", onMasks, coversShadow, brightestStop);
        shader.Set("_LB_OilStrokeMap", strokes);
        shader.Set("_LB_OilPost", dabRadius, dabSharpness, canvasStrength, dabLength);
        shader.Set("_LB_OilCanvas", canvas);
    }
}
