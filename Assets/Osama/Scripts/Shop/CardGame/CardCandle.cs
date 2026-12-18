using UnityEngine;

// a player's candle on the table: how much of it is left is how much he can still spend this round.
// It burns down when cards are played, blazes up when it is charged and goes out when its owner passes
[AddComponentMenu("Shop/Cards/Card Candle")]
public class CardCandle : MonoBehaviour
{
    [Header("Parts")]
    [Tooltip("The wax column. It is scaled along its height")]
    [SerializeField] private Transform wax;
    [Tooltip("Wick and flame, they ride on top of the wax")]
    [SerializeField] private Transform top;
    [Tooltip("The flame itself")]
    [SerializeField] private Renderer flame;
    [Tooltip("The light of the flame")]
    [SerializeField] private Light glow;
    [Tooltip("The number beside the candle")]
    [SerializeField] private TMPro.TMP_Text number;

    [Header("Tuning")]
    [Tooltip("Height of the wax when the candle is full, in metres")]
    [SerializeField, Min(0.01f)] private float fullHeight = 0.17f;
    [Tooltip("How quickly the wax follows, per second")]
    [SerializeField, Min(0.1f)] private float speed = 2.2f;
    [Tooltip("How nervous the flame is")]
    [Range(0f, 0.6f)] [SerializeField] private float flicker = 0.14f;
    [Tooltip("Colour of the flame. Too bright and it turns white on the screen")]
    [ColorUsage(false, true)] [SerializeField] private Color flameColor = new Color(2.6f, 1.15f, 0.3f);

    private float shown = 1f, want = 1f;
    private float burning, flare;
    private bool lit;
    private float brightness, seed;
    private Vector3 flameScale, waxScale;
    private Vector3 topBase;
    private Color tint = Color.white, wantTint = Color.white;
    private ParticleSystem smoke;
    private MaterialPropertyBlock block;
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        brightness = glow != null ? glow.intensity : 0f;
        seed = Random.value * 100f;
        if (flame != null) flameScale = flame.transform.localScale;
        if (wax != null) waxScale = wax.localScale;
        if (top != null) topBase = top.localPosition - Vector3.up * fullHeight;
        smoke = GetComponentInChildren<ParticleSystem>();
    }

    // left = what can still be spent, full = a fresh candle
    public void Set(int left, int full)
    {
        float now = full > 0 ? left / (float)full : 0f;
        if (now > want + 0.001f) flare = 1f;
        want = now;
        if (number != null) number.text = left.ToString();
    }

    public void Light(bool on)
    {
        if (lit && !on && smoke != null) smoke.Emit(14);
        lit = on;
        if (number != null) number.alpha = on ? 1f : 0.35f;
    }

    // the flame jumps: a fake burning, a strong card landing
    public void Startle() => flare = Mathf.Max(flare, 0.7f);

    // the colour of the spell that hangs over the table
    public void Tint(Color color) => wantTint = color;

    private void Update()
    {
        float dt = Time.deltaTime;
        shown = Mathf.Lerp(shown, want, 1f - Mathf.Exp(-speed * dt));
        burning = Mathf.MoveTowards(burning, lit ? 1f : 0f, dt * (lit ? 2.5f : 6f));
        flare = Mathf.Max(0f, flare - dt * 0.9f);
        tint = Color.Lerp(tint, wantTint, 1f - Mathf.Exp(-1.6f * dt));

        float tall = Mathf.Max(0.06f, shown);
        if (wax != null) wax.localScale = new Vector3(waxScale.x, waxScale.y * tall, waxScale.z);
        if (top != null) top.localPosition = topBase + Vector3.up * (fullHeight * tall);

        float t = Time.time * 7f;
        float wobble = (Mathf.PerlinNoise(seed, t) - 0.5f) * 2f;
        float strength = burning * (1f + flicker * wobble + flare * 1.3f);
        if (flame != null)
        {
            flame.enabled = burning > 0.02f;
            flame.transform.localScale = new Vector3(flameScale.x * (0.9f + 0.1f * strength), flameScale.y * strength, flameScale.z * (0.9f + 0.1f * strength));
            flame.transform.localRotation = Quaternion.Euler(wobble * 7f, 0f, (Mathf.PerlinNoise(seed + 5f, t * 0.8f) - 0.5f) * 14f);
            flame.GetPropertyBlock(block);
            block.SetColor(EmissionColor, flameColor * tint * (0.6f + 0.4f * strength));
            flame.SetPropertyBlock(block);
        }
        if (glow != null)
        {
            glow.enabled = burning > 0.02f;
            glow.intensity = brightness * strength;
            glow.color = new Color(1f, 0.62f, 0.3f) * tint;
        }
    }
}
