using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class RadioScreen : MonoBehaviour
{
    [Tooltip("What flickers, shakes and squeezes: the text and the marker")]
    [SerializeField] private RectTransform content;

    [Header("Static")]
    [Tooltip("How much static there is when nothing is happening")]
    [SerializeField, Range(0f, 1f)] private float idleStatic = 0.035f;
    [SerializeField] private Color staticColor = new Color(1f, 0.92f, 0.78f);
    [SerializeField, Range(1f, 8f)] private float grainSize = 2f;
    [Tooltip("How many times a second the static changes")]
    [SerializeField, Range(1f, 60f)] private float staticSpeed = 24f;
    [Tooltip("How long a burst of static takes to calm down")]
    [SerializeField, Min(0.05f)] private float burstFade = 0.5f;

    [Header("Lines")]
    [SerializeField, Range(0f, 1f)] private float lineStrength = 0.2f;
    [SerializeField, Range(2f, 12f)] private float lineSpacing = 4f;
    [SerializeField] private float lineScroll = 8f;
    [Tooltip("The soft bright band that rolls down the screen")]
    [SerializeField, Range(0f, 0.3f)] private float bandStrength = 0.05f;
    [SerializeField] private float bandSpeed = 0.12f;

    [Header("Flicker and shake")]
    [SerializeField, Range(0f, 0.3f)] private float flicker = 0.04f;
    [Tooltip("How far the text jumps sideways during static, in pixels")]
    [SerializeField, Min(0f)] private float shake = 5f;
    [Tooltip("Small signal drops by themselves, on average per second")]
    [SerializeField, Range(0f, 1f)] private float glitchesPerSecond = 0.12f;

    [Header("Turning on and off")]
    [SerializeField, Min(0.01f)] private float turnOnTime = 0.25f;
    [SerializeField, Min(0.01f)] private float turnOffTime = 0.18f;

    private static Texture2D noiseTexture, lineTexture, bandTexture;

    private RectTransform rect;
    private RawImage noise, lines, band;
    private CanvasGroup contentGroup;
    private Vector2 contentHome;
    private float burst;
    private float nextGrain;
    private float flickerNow = 1f;
    private float lineOffset, bandOffset;
    private float glitchUntil;
    private Coroutine turning;
    private Action whenDone;

    private void Awake()
    {
        rect = (RectTransform)transform;
        noise = Layer("Static", NoiseTexture());
        lines = Layer("Lines", LineTexture());
        band = Layer("Band", BandTexture());

        if (content != null)
        {
            contentHome = content.anchoredPosition;
            contentGroup = content.GetComponent<CanvasGroup>();
            if (contentGroup == null) contentGroup = content.gameObject.AddComponent<CanvasGroup>();
        }
    }

    private void OnDisable()
    {
        if (turning != null) StopCoroutine(turning);
        turning = null;
        burst = 0f;
        glitchUntil = 0f;
        if (content != null)
        {
            content.localScale = Vector3.one;
            content.anchoredPosition = contentHome;
        }
        if (contentGroup != null) contentGroup.alpha = 1f;

        Action done = whenDone;
        whenDone = null;
        done?.Invoke();
    }

    private void Update()
    {
        float step = Time.unscaledDeltaTime;
        float now = Time.unscaledTime;

        burst = Mathf.MoveTowards(burst, 0f, step / burstFade);
        if (now >= glitchUntil && UnityEngine.Random.value < glitchesPerSecond * step)
        {
            glitchUntil = now + UnityEngine.Random.Range(0.06f, 0.18f);
        }
        float level = Mathf.Max(burst, now < glitchUntil ? 0.3f : 0f);

        if (now >= nextGrain)
        {
            nextGrain = now + 1f / staticSpeed;
            Vector2 size = rect.rect.size / (noiseTexture.width * grainSize);
            noise.uvRect = new Rect(UnityEngine.Random.value, UnityEngine.Random.value, size.x, size.y);
            flickerNow = 1f - UnityEngine.Random.value * flicker;
            if (content != null) content.anchoredPosition = contentHome + new Vector2(UnityEngine.Random.Range(-1f, 1f) * shake * level, 0f);
        }
        noise.color = new Color(staticColor.r, staticColor.g, staticColor.b, Mathf.Lerp(idleStatic, 1f, level * level));

        lineOffset = Mathf.Repeat(lineOffset + step * lineScroll / lineSpacing, 1f);
        lines.uvRect = new Rect(0f, lineOffset, 1f, rect.rect.height / lineSpacing);
        lines.color = new Color(0f, 0f, 0f, lineStrength);

        bandOffset = Mathf.Repeat(bandOffset + step * bandSpeed, 1f);
        band.uvRect = new Rect(0f, bandOffset, 1f, 1f);
        band.color = new Color(staticColor.r, staticColor.g, staticColor.b, bandStrength);

        if (contentGroup != null) contentGroup.alpha = flickerNow * (1f - level * level * 0.6f);
    }

   
    public void Burst(float amount)
    {
        burst = Mathf.Max(burst, Mathf.Clamp01(amount));
    }

    public void TurnOn(Action done = null)
    {
        Turn(true, done);
    }

    public void TurnOff(Action done = null)
    {
        Turn(false, done);
    }

    private void Turn(bool on, Action done)
    {
        if (!isActiveAndEnabled)
        {
            done?.Invoke();
            return;
        }

        if (turning != null) StopCoroutine(turning);
        Action before = whenDone;
        whenDone = done;
        before?.Invoke();
        turning = StartCoroutine(Turning(on));
    }

    private IEnumerator Turning(bool on)
    {
        float length = on ? turnOnTime : turnOffTime;
        burst = 1f;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / length)
        {
            Squeeze(on ? t : 1f - t);
            yield return null;
        }
        Squeeze(on ? 1f : 0f);
        turning = null;

        Action done = whenDone;
        whenDone = null;
        done?.Invoke();
    }

   
    private void Squeeze(float open)
    {
        if (content == null) return;
        float eased = 1f - (1f - open) * (1f - open);
        content.localScale = new Vector3(Mathf.Lerp(1.15f, 1f, eased), Mathf.Lerp(0.02f, 1f, eased), 1f);
    }

    private RawImage Layer(string layerName, Texture2D texture)
    {
        GameObject holder = new GameObject(layerName, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        RectTransform layerRect = (RectTransform)holder.transform;
        layerRect.SetParent(transform, false);
        layerRect.anchorMin = Vector2.zero;
        layerRect.anchorMax = Vector2.one;
        layerRect.offsetMin = Vector2.zero;
        layerRect.offsetMax = Vector2.zero;
        layerRect.SetAsLastSibling();

        RawImage image = holder.GetComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        return image;
    }

    private static Texture2D NoiseTexture()
    {
        if (noiseTexture != null) return noiseTexture;

        const int size = 256;
        noiseTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        noiseTexture.filterMode = FilterMode.Point;
        noiseTexture.wrapMode = TextureWrapMode.Repeat;
        Color32[] pixels = new Color32[size * size];
        System.Random random = new System.Random(11);
        for (int i = 0; i < pixels.Length; i++)
        {
            float value = (float)random.NextDouble();
            pixels[i] = new Color32(255, 255, 255, (byte)(Mathf.Pow(value, 1.6f) * 255f));
        }
        noiseTexture.SetPixels32(pixels);
        noiseTexture.Apply(false, true);
        return noiseTexture;
    }

    private static Texture2D LineTexture()
    {
        if (lineTexture != null) return lineTexture;

        lineTexture = new Texture2D(1, 4, TextureFormat.RGBA32, false);
        lineTexture.filterMode = FilterMode.Point;
        lineTexture.wrapMode = TextureWrapMode.Repeat;
        lineTexture.SetPixels32(new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 0), new Color32(255, 255, 255, 0), new Color32(255, 255, 255, 0) });
        lineTexture.Apply(false, true);
        return lineTexture;
    }

    private static Texture2D BandTexture()
    {
        if (bandTexture != null) return bandTexture;

        const int height = 64;
        bandTexture = new Texture2D(1, height, TextureFormat.RGBA32, false);
        bandTexture.filterMode = FilterMode.Bilinear;
        bandTexture.wrapMode = TextureWrapMode.Repeat;
        Color32[] pixels = new Color32[height];
        for (int y = 0; y < height; y++)
        {
            float d = (y / (height - 1f) - 0.5f) / 0.12f;
            pixels[y] = new Color32(255, 255, 255, (byte)(Mathf.Exp(-d * d) * 255f));
        }
        bandTexture.SetPixels32(pixels);
        bandTexture.Apply(false, true);
        return bandTexture;
    }
}