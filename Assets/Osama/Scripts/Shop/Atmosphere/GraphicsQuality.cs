using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using VolumetricFogAndMist2;

// Graphics quality (High, Medium or Low), so the game still runs on a weaker PC.
// High keeps everything as it was made. Medium and Low draw the picture at a lower resolution and sharpen it back up
// with FSR, use fewer shadow cascades, swap SMAA for the cheaper FXAA and let the volumetric fog take fewer steps;
// Low also turns SSAO off.
// It makes itself when the game starts (a "Graphics Quality" object under DontDestroyOnLoad), nothing has to be
// placed in a scene. While playing you can switch the level on that object in the Inspector. From a menu button:
// GraphicsQuality.Set(GraphicsQuality.Level.Low). The first time the game runs it picks a level from the graphics
// card, after that it remembers the player's choice.
// The pipeline asset and the renderer are shared project files, so every change is put back when the game closes
// (in the editor: when Play stops), and the fog gets its own copy of its profile instead of changing the original.
[DisallowMultipleComponent]
public class GraphicsQuality : MonoBehaviour
{
    public enum Level
    {
        Low,
        Medium,
        High
    }

    [Tooltip("High = as the game was made. Medium and Low are lighter for weaker PCs. Can be switched while playing")]
    [SerializeField] private Level level = Level.High;

    private const string SaveKey = "GraphicsQuality";

    // what Low and Medium change (High keeps the project's own settings)
    private static readonly float[] RenderScale = { 0.7f, 0.85f };
    private static readonly int[] ShadowCascades = { 1, 2 };
    private static readonly int[] FogSteps = { 3, 4 };

    private static GraphicsQuality instance;

    // the project's own settings, kept before the first change so they can be put back
    private UniversalRenderPipelineAsset pipeline;
    private float ownScale;
    private int ownCascades;
    private UpscalingFilterSelection ownFilter;
    private readonly Dictionary<ScriptableRendererFeature, bool> ownAo = new Dictionary<ScriptableRendererFeature, bool>();
    private readonly Dictionary<UniversalAdditionalCameraData, AntialiasingMode> ownAa = new Dictionary<UniversalAdditionalCameraData, AntialiasingMode>();
    private readonly Dictionary<VolumetricFog, VolumetricFogProfile> ownFog = new Dictionary<VolumetricFog, VolumetricFogProfile>();

    public static Level Current => instance != null ? instance.level : Level.High;

    public static void Set(Level level)
    {
        if (instance == null) return;
        instance.level = level;
        instance.Apply();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        var go = new GameObject("Graphics Quality");
        DontDestroyOnLoad(go);
        go.AddComponent<GraphicsQuality>();
    }

    private void Awake()
    {
        if (instance != null)
        {
            Destroy(this);
            return;
        }
        instance = this;
        level = PlayerPrefs.HasKey(SaveKey) ? (Level)PlayerPrefs.GetInt(SaveKey) : Guess();

        pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (pipeline != null)
        {
            ownScale = pipeline.renderScale;
            ownCascades = pipeline.shadowCascadeCount;
            ownFilter = pipeline.upscalingFilter;
            foreach (ScriptableRendererData data in pipeline.rendererDataList)
            {
                if (data == null) continue;
                foreach (ScriptableRendererFeature feature in data.rendererFeatures)
                    if (feature is ScreenSpaceAmbientOcclusion) ownAo[feature] = feature.isActive;
            }
        }
        SceneManager.sceneLoaded += OnSceneLoaded;
        Apply();
    }

    private void OnDestroy()
    {
        if (instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        PutBack();
        instance = null;
    }

    // switching the level in the Inspector while playing
    private void OnValidate()
    {
        if (Application.isPlaying && instance == this) Apply();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyToScene();
    }

    private void Apply()
    {
        PlayerPrefs.SetInt(SaveKey, (int)level);
        bool full = level == Level.High;
        int i = (int)level;
        if (pipeline != null)
        {
            pipeline.renderScale = full ? ownScale : Mathf.Min(ownScale, RenderScale[i]);
            pipeline.upscalingFilter = full ? ownFilter : UpscalingFilterSelection.FSR;
            pipeline.shadowCascadeCount = full ? ownCascades : Mathf.Min(ownCascades, ShadowCascades[i]);
        }
        foreach (KeyValuePair<ScriptableRendererFeature, bool> ao in ownAo)
            ao.Key.SetActive(level == Level.Low ? false : ao.Value);
        ApplyToScene();
    }

    // the cameras and fog volumes of the scenes that are open
    private void ApplyToScene()
    {
        bool full = level == Level.High;
        int i = (int)level;

        foreach (UniversalAdditionalCameraData cam in FindObjectsByType<UniversalAdditionalCameraData>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!ownAa.TryGetValue(cam, out AntialiasingMode own))
            {
                own = cam.antialiasing;
                ownAa[cam] = own;
            }
            bool smaa = own == AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cam.antialiasing = full || !smaa ? own : AntialiasingMode.FastApproximateAntialiasing;
        }

        foreach (VolumetricFog fog in FindObjectsByType<VolumetricFog>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (fog.profile == null) continue;
            if (!ownFog.TryGetValue(fog, out VolumetricFogProfile own))
            {
                own = fog.profile;
                ownFog[fog] = own;
            }
            if (fog.profile != own) Destroy(fog.profile); // the copy made for an earlier level
            if (full || own.raymarchQuality <= FogSteps[i])
            {
                fog.profile = own;
            }
            else
            {
                VolumetricFogProfile copy = Instantiate(own);
                copy.name = own.name + " (" + level + ")";
                copy.raymarchQuality = FogSteps[i];
                fog.profile = copy;
            }
            fog.UpdateMaterialProperties();
        }
    }

    // everything back as the project had it
    private void PutBack()
    {
        if (pipeline != null)
        {
            pipeline.renderScale = ownScale;
            pipeline.upscalingFilter = ownFilter;
            pipeline.shadowCascadeCount = ownCascades;
        }
        foreach (KeyValuePair<ScriptableRendererFeature, bool> ao in ownAo)
            if (ao.Key != null) ao.Key.SetActive(ao.Value);
        foreach (KeyValuePair<UniversalAdditionalCameraData, AntialiasingMode> aa in ownAa)
            if (aa.Key != null) aa.Key.antialiasing = aa.Value;
        foreach (KeyValuePair<VolumetricFog, VolumetricFogProfile> fog in ownFog)
        {
            if (fog.Key == null) continue;
            if (fog.Key.profile != fog.Value) Destroy(fog.Key.profile);
            fog.Key.profile = fog.Value;
        }
    }

    // a first guess from the graphics card: built into the processor or little memory = Low
    private static Level Guess()
    {
        string card = SystemInfo.graphicsDeviceName;
        int memory = SystemInfo.graphicsMemorySize; // in MB
        bool builtIn = card.Contains("Intel") && !card.Contains("Arc");
        if (builtIn || memory < 3000) return Level.Low;
        if (memory < 7000) return Level.Medium;
        return Level.High;
    }
}
