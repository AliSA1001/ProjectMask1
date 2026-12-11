using System.Collections;
using UnityEngine;

// the storm over the main menu. the rain is two looping sounds and a shader, they need nothing from here.
// this does the lightning: every now and then one cold light jumps to full and dies away in two or three pulses,
// the shaders are told how bright it is (the rain and the cloths light up with it) and the thunder comes a bit late
[AddComponentMenu("Menu/Storm")]
public class Storm : MonoBehaviour
{
    [Header("Lightning")]
    [Tooltip("The cold light that flashes. The brightness it has in the scene is what the night keeps between flashes")]
    [SerializeField] private Light flashLight;
    [Tooltip("Brightness added at the peak of a flash")]
    [SerializeField, Min(0f)] private float flashIntensity = 1.5f;
    [Tooltip("Shortest and longest wait between two flashes, seconds")]
    [SerializeField] private Vector2 gap = new Vector2(6f, 14f);
    [Tooltip("Seconds before the first flash")]
    [SerializeField, Min(0f)] private float firstAfter = 3.2f;

    [Header("Thunder")]
    [SerializeField] private AudioSource thunder;
    [Tooltip("One of these is played after every flash. Put them from far to near, the last one is the close strike")]
    [SerializeField] private AudioClip[] thunderClips;
    [Tooltip("Shortest and longest wait between a flash and its thunder, seconds")]
    [SerializeField] private Vector2 thunderDelay = new Vector2(0.5f, 2f);

    private static readonly int LightningId = Shader.PropertyToID("_MenuLightning");
    private float night;
    private float wait;
    private Coroutine running;

    // 0 between flashes, up to 1 at the peak of one
    public float Flash { get; private set; }

    private void Start()
    {
        if (flashLight != null) night = flashLight.intensity;
        wait = firstAfter;
        Set(0f);
    }

    private void OnDisable()
    {
        Shader.SetGlobalFloat(LightningId, 0f);
    }

    private void Update()
    {
        wait -= Time.unscaledDeltaTime;
        if (wait <= 0f) Strike(false);
    }

    // one lightning strike, now. "close" = right overhead: the nearest thunder, almost at once
    public void Strike(bool close)
    {
        wait = Random.Range(gap.x, gap.y);
        if (running != null) StopCoroutine(running);
        running = StartCoroutine(Pulses());

        if (thunder == null || thunderClips == null || thunderClips.Length == 0) return;
        AudioClip clip = close ? thunderClips[thunderClips.Length - 1] : thunderClips[Random.Range(0, thunderClips.Length)];
        StartCoroutine(Thunder(clip, close ? 0.12f : Random.Range(thunderDelay.x, thunderDelay.y)));
    }

    private IEnumerator Pulses()
    {
        int pulses = Random.Range(2, 4);
        for (int i = 0; i < pulses; i++)
        {
            // the first pulse is the brightest, the last one takes the longest to die
            float peak = i == 0 ? 1f : Random.Range(0.35f, 0.8f);
            float life = i == pulses - 1 ? Random.Range(0.22f, 0.4f) : Random.Range(0.06f, 0.12f);
            float t = 0f;
            while (t < life)
            {
                float left = 1f - t / life;
                Set(peak * left * left);
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Set(0f);
            if (i < pulses - 1) yield return new WaitForSecondsRealtime(Random.Range(0.03f, 0.09f));
        }
        running = null;
    }

    private IEnumerator Thunder(AudioClip clip, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        thunder.PlayOneShot(clip);
    }

    private void Set(float value)
    {
        Flash = value;
        if (flashLight != null) flashLight.intensity = night + flashIntensity * value;
        Shader.SetGlobalFloat(LightningId, value);
    }
}
