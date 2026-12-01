using UnityEngine;

// a candle, an oil lamp, a stove: a light that breathes a little, a glowing flame and an optional quiet hiss.
// Indoor ones burn all the time, outdoor ones (porch, the sign's lanterns) only once it gets dark
public class LampFixture : MonoBehaviour
{
    public enum When
    {
        Always,
        WhenDark
    }

    [SerializeField] private Light lamp;
    [Tooltip("flame meshes, their emission follows the flicker")]
    [SerializeField] private Renderer[] flames;
    [ColorUsage(false, true)] [SerializeField] private Color flameColor = new Color(5f, 2.6f, 0.9f);
    [SerializeField] private When when = When.Always;
    [Tooltip("how much the light wavers, 0 = steady")]
    [Range(0f, 0.5f)] [SerializeField] private float flicker = 0.1f;
    [SerializeField] private float flickerSpeed = 6f;

    [Header("Sound (optional)")]
    [SerializeField] private AudioClip loop;
    [Range(0f, 1f)] [SerializeField] private float loopVolume = 0.25f;
    [SerializeField] private float loopRange = 4f;

    private float baseIntensity;
    private float seed;
    private float lit;
    private AudioSource source;
    private MaterialPropertyBlock block;

    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

    private void Awake()
    {
        if (lamp == null) lamp = GetComponentInChildren<Light>();
        baseIntensity = lamp != null ? lamp.intensity : 1f;
        seed = Random.Range(0f, 100f);
        block = new MaterialPropertyBlock();
        lit = when == When.Always ? 1f : 0f;

        if (loop != null)
        {
            source = gameObject.AddComponent<AudioSource>();
            source.clip = loop;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 0.5f;
            source.maxDistance = loopRange;
            source.dopplerLevel = 0f;
            source.volume = 0f;
            // start somewhere in the loop so two lamps never hiss in step
            source.time = Random.Range(0f, loop.length);
            source.Play();
        }
    }

    private void OnEnable()
    {
        if (source != null && !source.isPlaying) source.Play();
    }

    private void Update()
    {
        float target = when == When.Always || WorldLighting.Darkness > 0.45f ? 1f : 0f;
        lit = Mathf.MoveTowards(lit, target, Time.deltaTime * 1.2f);

        float time = Time.time * flickerSpeed;
        float wobble = (Mathf.PerlinNoise(seed, time) - 0.5f) * 1.6f + (Mathf.PerlinNoise(seed + 7.3f, time * 2.7f) - 0.5f) * 0.6f;
        float f = Mathf.Max(0f, 1f + flicker * wobble) * lit;

        if (lamp != null)
        {
            lamp.enabled = f > 0.01f;
            lamp.intensity = baseIntensity * f;
        }

        if (flames != null)
        {
            foreach (Renderer r in flames)
            {
                if (r == null) continue;
                r.enabled = lit > 0.02f;
                r.GetPropertyBlock(block);
                block.SetColor(EmissionColor, flameColor * f);
                r.SetPropertyBlock(block);
            }
        }

        if (source != null) source.volume = loopVolume * lit;
    }
}
