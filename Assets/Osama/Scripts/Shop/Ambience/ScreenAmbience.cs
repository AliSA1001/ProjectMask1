using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// the one object that draws the area looks. put it as a child of the HUD canvas (Screen Space - Overlay)
// and keep it first in the list so the HUD text stays above it.
// it builds a full screen Image per profile by itself and makes its own global Volume for the post fx,
// so there is nothing to wire up here, only the AmbienceZone boxes out in the scene.
[AddComponentMenu("Shop/Ambience/Screen Ambience")]
public class ScreenAmbience : MonoBehaviour
{
    public static ScreenAmbience instance;

    [Header("Overlay")]
    [Tooltip("Where the overlay images get made. Empty = this object, and then it has to be under a Canvas")]
    [SerializeField] private RectTransform overlayParent;
    [Tooltip("Multiplies every profile alpha. Drop it if the overlays feel heavy in play")]
    [Range(0f, 1f)] [SerializeField] private float globalAlpha = 1f;

    [Header("Post fx")]
    [Tooltip("Unticked = no Volume at all, only the overlay images")]
    [SerializeField] private bool postFx = true;
    [Tooltip("Higher than the scene Global Volume so the area look wins over it")]
    [SerializeField] private float volumePriority = 100f;

    [Header("Testing")]
    [Tooltip("Drop a profile here in play mode to see it without walking into the zone. Empty it to go back")]
    [SerializeField] private AmbienceProfileSO preview;

    private readonly List<AmbienceZone> inside = new List<AmbienceZone>();
    private readonly List<Layer> layers = new List<Layer>();

    private AmbienceProfileSO current;   // what he is standing in right now, null when outside everything
    private AmbienceProfileSO lastPost;  // kept after he leaves so the post fx has something to fade out from
    private AmbienceProfileSO forced;    // from ShowProfile or the preview field
    private AmbienceProfileSO lastPreview;

    private Volume volume;
    private VolumeProfile volumeProfile;
    private Vignette vignette;
    private ColorAdjustments grading;

    private class Layer
    {
        public AmbienceProfileSO profile;
        public RectTransform rect;
        public Image image;
        public float weight;  // where the fade is now, 0..1
        public float target;  // where it is heading, 0 or 1
        public float phase;   // so two overlays don't sway in lockstep
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(this);
            return;
        }
        instance = this;

        if (overlayParent == null) overlayParent = transform as RectTransform;
        if (overlayParent == null)
            Debug.LogWarning("ScreenAmbience: no Overlay Parent and this object is not on a Canvas, the overlays won't show");

        if (postFx) BuildVolume();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (volumeProfile != null) Destroy(volumeProfile);
    }

    // ---------- zones ----------

    public void Enter(AmbienceZone zone)
    {
        if (zone == null || zone.Profile == null || inside.Contains(zone)) return;

        inside.Add(zone);
        Refresh();
    }

    public void Exit(AmbienceZone zone)
    {
        if (zone == null || !inside.Remove(zone)) return;

        Refresh();
    }

    // for a cutscene or any other script that wants the look without a trigger box
    public void ShowProfile(AmbienceProfileSO profile)
    {
        forced = profile;
        Refresh();
    }

    public void HideProfile(AmbienceProfileSO profile)
    {
        if (forced != profile) return;

        forced = null;
        Refresh();
    }

    private void Refresh()
    {
        AmbienceProfileSO win = forced;

        if (win == null)
        {
            int best = int.MinValue;
            for (int i = 0; i < inside.Count; i++)
            {
                AmbienceZone zone = inside[i];
                if (zone == null || zone.Profile == null) continue;

                // >= so the zone he walked into last wins when the priorities are equal
                if (zone.Priority >= best)
                {
                    best = zone.Priority;
                    win = zone.Profile;
                }
            }
        }

        current = win;
        if (current != null)
        {
            lastPost = current;
            GetLayer(current);
        }

        for (int i = 0; i < layers.Count; i++)
            layers[i].target = layers[i].profile == current ? 1f : 0f;
    }

    // ---------- every frame ----------

    private void Update()
    {
        if (preview != lastPreview)
        {
            lastPreview = preview;
            forced = preview;
            Refresh();
        }

        float dt = Time.unscaledDeltaTime;

        for (int i = 0; i < layers.Count; i++)
        {
            Layer layer = layers[i];
            AmbienceProfileSO p = layer.profile;
            if (p == null) continue;

            float seconds = layer.target > layer.weight ? p.fadeIn : p.fadeOut;
            layer.weight = Mathf.MoveTowards(layer.weight, layer.target, dt / Mathf.Max(0.01f, seconds));

            DrawLayer(layer);
        }

        DrawPostFx();
    }

    private void DrawLayer(Layer layer)
    {
        if (layer.image == null) return;

        AmbienceProfileSO p = layer.profile;
        float t = Time.time;

        float alpha = p.overlayAlpha * p.overlayTint.a * layer.weight * globalAlpha;
        if (p.pulse > 0f)
        {
            float breath = 0.5f + 0.5f * Mathf.Sin((t * Mathf.Max(0.01f, p.swaySpeed) * 1.7f + layer.phase) * Mathf.PI * 2f);
            alpha *= Mathf.Lerp(1f - p.pulse, 1f, breath);
        }

        Color c = p.overlayTint;
        c.a = Mathf.Clamp01(alpha);
        layer.image.color = c;

        bool show = c.a > 0.002f;
        if (layer.image.enabled != show) layer.image.enabled = show;
        if (!show) return;

        float speed = Mathf.Max(0.001f, p.swaySpeed);
        float x = Mathf.Sin((t * speed + layer.phase) * Mathf.PI * 2f) * p.swayX;
        float y = Mathf.Sin((t * speed * 0.73f + layer.phase + 0.25f) * Mathf.PI * 2f) * p.swayY;
        layer.rect.anchoredPosition = new Vector2(x, y) * layer.weight;

        if (p.breathScale > 0f)
        {
            float zoom = 1f + p.breathScale * 0.5f * (1f + Mathf.Sin((t * speed * 0.5f + layer.phase) * Mathf.PI * 2f)) * layer.weight;
            layer.rect.localScale = new Vector3(zoom, zoom, 1f);
        }
    }

    private void DrawPostFx()
    {
        if (!postFx || vignette == null || grading == null) return;

        AmbienceProfileSO p = lastPost;
        float w = p != null && p.usePostFx ? WeightOf(p) : 0f;

        if (p == null || w <= 0f)
        {
            vignette.intensity.value = 0f;
            grading.saturation.value = 0f;
            grading.contrast.value = 0f;
            grading.postExposure.value = 0f;
            grading.colorFilter.value = Color.white;
            return;
        }

        vignette.intensity.value = Mathf.Lerp(0f, p.vignette, w);
        vignette.smoothness.value = p.vignetteSmoothness;
        vignette.color.value = p.vignetteColor;

        grading.saturation.value = Mathf.Lerp(0f, p.saturation, w);
        grading.contrast.value = Mathf.Lerp(0f, p.contrast, w);
        grading.postExposure.value = Mathf.Lerp(0f, p.exposure, w);
        grading.colorFilter.value = Color.Lerp(Color.white, p.colorFilter, w);
    }

    private float WeightOf(AmbienceProfileSO profile)
    {
        for (int i = 0; i < layers.Count; i++)
            if (layers[i].profile == profile) return layers[i].weight;

        return 0f;
    }

    // ---------- setup ----------

    private Layer GetLayer(AmbienceProfileSO profile)
    {
        for (int i = 0; i < layers.Count; i++)
            if (layers[i].profile == profile) return layers[i];

        Layer layer = new Layer
        {
            profile = profile,
            phase = layers.Count * 0.37f
        };

        if (profile.overlay != null && overlayParent != null)
        {
            GameObject go = new GameObject("Overlay_" + (string.IsNullOrEmpty(profile.displayName) ? profile.name : profile.displayName));
            layer.rect = go.AddComponent<RectTransform>();
            layer.rect.SetParent(overlayParent, false);

            // stretched over the whole canvas, and a bit bigger than it so the sway never shows an edge
            layer.rect.anchorMin = Vector2.zero;
            layer.rect.anchorMax = Vector2.one;
            layer.rect.pivot = new Vector2(0.5f, 0.5f);
            float padX = Mathf.Abs(profile.swayX) + 8f;
            float padY = Mathf.Abs(profile.swayY) + 8f;
            layer.rect.sizeDelta = new Vector2(padX * 2f, padY * 2f);
            layer.rect.anchoredPosition = Vector2.zero;

            layer.image = go.AddComponent<Image>();
            layer.image.sprite = profile.overlay;
            layer.image.type = Image.Type.Simple;
            layer.image.preserveAspect = false;
            layer.image.raycastTarget = false;
            layer.image.enabled = false;

            Color c = profile.overlayTint;
            c.a = 0f;
            layer.image.color = c;
        }

        layers.Add(layer);
        return layer;
    }

    // a global Volume made in code, so there are no Volume Profile assets to keep in sync with the profiles
    private void BuildVolume()
    {
        volumeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        volumeProfile.name = "ScreenAmbience (runtime)";

        vignette = volumeProfile.Add<Vignette>(true);
        vignette.intensity.overrideState = true;
        vignette.smoothness.overrideState = true;
        vignette.color.overrideState = true;
        vignette.intensity.value = 0f;

        grading = volumeProfile.Add<ColorAdjustments>(true);
        grading.postExposure.overrideState = true;
        grading.contrast.overrideState = true;
        grading.saturation.overrideState = true;
        grading.colorFilter.overrideState = true;

        volume = gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = volumePriority;
        volume.weight = 1f;
        volume.profile = volumeProfile;
    }
}
