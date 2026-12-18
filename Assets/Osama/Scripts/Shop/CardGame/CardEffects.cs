using TMPro;
using UnityEngine;

// the small things that make the table feel alive: dust when a card lands, sparks when a power wakes up, a ring of
// light over the felt, and a number that floats up when a card gets stronger or weaker. There is one of each and it
// is used again and again, so all of it costs next to nothing
[AddComponentMenu("Shop/Cards/Card Effects")]
public class CardEffects : MonoBehaviour
{
    [Header("Parts")]
    [Tooltip("Soft dust, puffed out from under a card that lands")]
    [SerializeField] private ParticleSystem dust;
    [Tooltip("Small glowing sparks. Their colour says what happened")]
    [SerializeField] private ParticleSystem sparks;
    [Tooltip("A flat ring of light that runs out over the table")]
    [SerializeField] private Renderer ring;
    [Tooltip("A short flash of light that goes with the ring. Casts no shadows")]
    [SerializeField] private Light flash;
    [Tooltip("Numbers that float up over a card: +2, -3. Used in turn")]
    [SerializeField] private TMP_Text[] numbers = new TMP_Text[0];
    [Tooltip("What the lens shows under a mask, written in the glass under the seal")]
    [SerializeField] private TMP_Text glimpse;
    [Tooltip("The seal or the forger's mark seen through the lens")]
    [SerializeField] private SpriteRenderer glimpseMark;
    [Tooltip("How big that mark is in the glass, in metres")]
    [SerializeField, Min(0.005f)] private float markSize = 0.04f;

    [Header("Colours")]
    [Tooltip("A card gets stronger, a power wakes up")]
    [ColorUsage(false, true)] public Color gold = new Color(2.2f, 1.35f, 0.45f);
    [Tooltip("A card gets hurt, a fake is caught")]
    [ColorUsage(false, true)] public Color harm = new Color(2.6f, 0.28f, 0.1f);
    [Tooltip("A side is shielded")]
    [ColorUsage(false, true)] public Color ward = new Color(0.6f, 1.6f, 1.3f);
    [Tooltip("The blood moon")]
    [ColorUsage(false, true)] public Color moon = new Color(2.4f, 0.15f, 0.08f);
    [Tooltip("The black fog")]
    [ColorUsage(false, true)] public Color fog = new Color(0.35f, 0.42f, 0.5f);

    [Header("Timing")]
    [Tooltip("How long a floating number stays, in seconds")]
    [SerializeField, Min(0.2f)] private float numberSeconds = 1.4f;
    [Tooltip("How long the ring runs over the table, in seconds")]
    [SerializeField, Min(0.1f)] private float ringSeconds = 0.7f;

    private static readonly int ColorId = Shader.PropertyToID("_BaseColor");

    private MaterialPropertyBlock block;
    private float ringAge = 1f, ringSize;
    private Color ringColor;
    private float flashBright, flashAge = 1f;
    private float[] numberAge;
    private Vector3[] numberFrom;
    private Color[] numberColor;
    private Vector3[] numberSize;
    private int nextNumber;
    private float glimpseAlpha, glimpseWant;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        if (ring != null) ring.enabled = false;
        if (flash != null)
        {
            flashBright = flash.intensity;
            flash.enabled = false;
        }
        numberAge = new float[numbers.Length];
        numberFrom = new Vector3[numbers.Length];
        numberColor = new Color[numbers.Length];
        numberSize = new Vector3[numbers.Length];
        for (int i = 0; i < numbers.Length; i++)
        {
            numberAge[i] = numberSeconds;
            if (numbers[i] == null) continue;
            numberSize[i] = numbers[i].transform.localScale;
            numbers[i].gameObject.SetActive(false);
        }
        if (glimpse != null) glimpse.gameObject.SetActive(false);
        if (glimpseMark != null) glimpseMark.gameObject.SetActive(false);
    }

    // ---------------------------------------------------------------- what the board asks for

    // a card lands: a little dust is pushed out from under it. size = its size in metres
    public void Land(Vector3 at, Vector2 size, float strength = 1f)
    {
        if (dust == null) return;
        int n = Mathf.RoundToInt(10f * strength);
        var p = new ParticleSystem.EmitParams();
        for (int i = 0; i < n; i++)
        {
            float a = i * (Mathf.PI * 2f / n) + Random.Range(-0.2f, 0.2f);
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            p.position = at + new Vector3(dir.x * size.x * 0.5f, 0.004f, dir.z * size.y * 0.5f);
            p.velocity = dir * Random.Range(0.06f, 0.14f) * strength + Vector3.up * Random.Range(0.005f, 0.02f);
            p.startSize = Random.Range(0.025f, 0.05f);
            p.startLifetime = Random.Range(0.6f, 1.1f);
            p.rotation = Random.Range(0f, 360f);
            dust.Emit(p, 1);
        }
    }

    // a handful of sparks over a spot. up = how fast they rise, a hurt card's sparks fall instead
    public void Sparks(Vector3 at, Color color, int count, float spread = 0.05f, float up = 0.25f)
    {
        if (sparks == null) return;
        // a particle cannot be brighter than white, the material makes it glow
        Color c = color / Mathf.Max(1f, color.maxColorComponent);
        c.a = 1f;
        var p = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            Vector2 r = Random.insideUnitCircle * spread;
            p.position = at + new Vector3(r.x, Random.Range(0f, 0.02f), r.y);
            p.velocity = new Vector3(Random.Range(-0.06f, 0.06f), up * Random.Range(0.5f, 1.2f), Random.Range(-0.06f, 0.06f));
            p.startColor = c;
            p.startSize = Random.Range(0.003f, 0.007f);
            p.startLifetime = Random.Range(0.5f, 1.1f);
            sparks.Emit(p, 1);
        }
    }

    // a ring of light runs out over the table from this spot, with a short flash. size = widest, in metres
    public void Pulse(Vector3 at, Color color, float size)
    {
        if (ring != null)
        {
            ring.transform.position = at + Vector3.up * 0.003f;
            ring.enabled = true;
            ringAge = 0f;
            ringSize = size;
            ringColor = color;
        }
        if (flash != null)
        {
            flash.transform.position = at + Vector3.up * 0.18f;
            float most = Mathf.Max(0.001f, color.maxColorComponent);
            flash.color = new Color(color.r / most, color.g / most, color.b / most);
            flash.enabled = true;
            flashAge = 0f;
        }
    }

    // +3 or -2 floats up over a card and fades
    public void Number(Vector3 at, int amount, Color color)
    {
        if (numbers.Length == 0 || amount == 0) return;
        int i = nextNumber;
        nextNumber = (nextNumber + 1) % numbers.Length;
        if (numbers[i] == null) return;
        numbers[i].text = (amount > 0 ? "+" : "-") + Mathf.Abs(amount);
        numbers[i].gameObject.SetActive(true);
        numberAge[i] = 0f;
        numberFrom[i] = at + Vector3.up * 0.03f;
        numberColor[i] = color;
    }

    // the hidden mark seen through the lens, or a word when there is no picture. Neither = they fade away again
    public void Glimpse(string text, Sprite mark, Vector3 at, Quaternion facing)
    {
        if (glimpse == null) return;
        glimpseWant = string.IsNullOrEmpty(text) && mark == null ? 0f : 1f;
        if (glimpseWant <= 0f) return;
        Vector3 up = facing * Vector3.up;
        glimpse.text = text;
        glimpse.transform.SetPositionAndRotation(mark != null ? at - up * markSize * 0.75f : at, facing);
        glimpse.gameObject.SetActive(true);
        if (glimpseMark == null) return;
        glimpseMark.sprite = mark;
        glimpseMark.gameObject.SetActive(mark != null);
        if (mark == null) return;
        glimpseMark.transform.SetPositionAndRotation(at + up * markSize * 0.12f, facing);
        Vector3 size = mark.bounds.size;
        glimpseMark.transform.localScale = Vector3.one * (markSize / Mathf.Max(0.0001f, Mathf.Max(size.x, size.y)));
    }

    // ---------------------------------------------------------------- every frame

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        Camera eyes = ViewCamera.Current;

        if (ring != null && ring.enabled)
        {
            ringAge += dt / ringSeconds;
            float k = 1f - (1f - ringAge) * (1f - ringAge);
            ring.transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 1f, k) * ringSize;
            block.SetColor(ColorId, ringColor * Mathf.Clamp01(1f - ringAge) * Mathf.Clamp01(ringAge * 8f));
            ring.SetPropertyBlock(block);
            if (ringAge >= 1f) ring.enabled = false;
        }

        if (flash != null && flash.enabled)
        {
            flashAge += dt / 0.45f;
            flash.intensity = flashBright * Mathf.Clamp01(1f - flashAge) * Mathf.Clamp01(flashAge * 12f);
            if (flashAge >= 1f) flash.enabled = false;
        }

        for (int i = 0; i < numbers.Length; i++)
        {
            if (numbers[i] == null || numberAge[i] >= numberSeconds) continue;
            numberAge[i] += dt;
            float t = Mathf.Clamp01(numberAge[i] / numberSeconds);
            Transform n = numbers[i].transform;
            n.position = numberFrom[i] + Vector3.up * (0.09f * (1f - (1f - t) * (1f - t)));
            if (eyes != null) n.rotation = Quaternion.LookRotation(n.position - eyes.transform.position, eyes.transform.up);
            float pop = t < 0.12f ? Mathf.Lerp(0.6f, 1.15f, t / 0.12f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((t - 0.12f) / 0.2f));
            n.localScale = numberSize[i] * pop;
            Color c = numberColor[i];
            float most = Mathf.Max(1f, c.maxColorComponent);
            numbers[i].color = new Color(c.r / most, c.g / most, c.b / most, Mathf.Clamp01((1f - t) * 3f));
            if (numberAge[i] >= numberSeconds) numbers[i].gameObject.SetActive(false);
        }

        if (glimpse != null && glimpse.gameObject.activeSelf)
        {
            glimpseAlpha = Mathf.MoveTowards(glimpseAlpha, glimpseWant, dt * 2.5f);
            glimpse.alpha = glimpseAlpha;
            if (glimpseMark != null) glimpseMark.color = new Color(1f, 1f, 1f, glimpseAlpha);
            if (glimpseAlpha <= 0f && glimpseWant <= 0f)
            {
                glimpse.gameObject.SetActive(false);
                if (glimpseMark != null) glimpseMark.gameObject.SetActive(false);
            }
        }
    }

    // a match broken off: nothing may hang in the air
    public void Clear()
    {
        if (ring != null) ring.enabled = false;
        if (flash != null) flash.enabled = false;
        for (int i = 0; i < numbers.Length; i++)
        {
            numberAge[i] = numberSeconds;
            if (numbers[i] != null) numbers[i].gameObject.SetActive(false);
        }
        glimpseAlpha = glimpseWant = 0f;
        if (glimpse != null) glimpse.gameObject.SetActive(false);
        if (glimpseMark != null) glimpseMark.gameObject.SetActive(false);
        if (dust != null) dust.Clear();
        if (sparks != null) sparks.Clear();
    }
}
