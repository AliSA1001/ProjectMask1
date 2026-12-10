using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// put one in a scene and the whole scene wears that look: it switches the look's keyword on, sends its numbers to the
// shaders and adds its full screen pass to the cameras. Leaving the scene puts everything back the way it was.
// In a scene whose materials are still plain URP Lit (the shop), it can also paint them over while playing: every
// object gets a Lampblack copy of its material, also the ones that turn up later. The material files stay as they are
[ExecuteAlways]
[DisallowMultipleComponent]
[AddComponentMenu("Lampblack/Lampblack Look")]
public class LampblackLook : MonoBehaviour
{
    [Tooltip("Which look this scene wears (Data/Lampblack)")]
    [SerializeField] private LampblackLookSO look;
    [Tooltip("The LampblackPost shader. Without it the look still works, only the full screen part is missing")]
    [SerializeField] private Shader postShader;

    [Header("Paint the whole scene")]
    [Tooltip("While playing, put every URP Lit material of the scene on the Lampblack shader (as copies, the files stay as they are). For scenes like the shop that were not converted")]
    [SerializeField] private bool paintTheScene;
    [Tooltip("The Lampblack Lit shader, used for those copies")]
    [SerializeField] private Shader paintShader;

    // every look in the open scenes. Normally just one, with more the newest wins
    private static readonly List<LampblackLook> looks = new List<LampblackLook>();
    private static readonly LampblackGlobals globals = new LampblackGlobals();
    private static string keyword;

    private Material postMaterial;
    private LampblackPostPass postPass;

    // the copy of each URP Lit material, and what every painted renderer had before
    private readonly Dictionary<Material, Material> painted = new Dictionary<Material, Material>();
    private readonly Dictionary<Renderer, Material[]> before = new Dictionary<Renderer, Material[]>();
    private float nextLook;

    private static LampblackLook Current => looks.Count > 0 ? looks[looks.Count - 1] : null;

    private void OnEnable()
    {
        if (postShader != null)
        {
            postMaterial = CoreUtils.CreateEngineMaterial(postShader);
            postPass = new LampblackPostPass(postMaterial);
        }
        looks.Add(this);
        RenderPipelineManager.beginCameraRendering += AddPost;
        Refresh();
        MarkMasks();
    }

    // face masks get far less of the patterns and stay out of the filter. Unity drops that mark from the material file
    // when it saves it (URP's Lit inspector cleans what it doesn't know), so it is put back here every time
    private static void MarkMasks()
    {
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null || !m.name.Contains("Mask") || !m.HasProperty("_LampblackMask")) continue;
                m.SetFloat("_LampblackMask", 1f);
                m.EnableKeyword("_LAMPBLACK_MASK");
            }
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= AddPost;
        looks.Remove(this);
        Refresh();
        CoreUtils.Destroy(postMaterial);
        postMaterial = null;
        postPass = null;
        Unpaint();
    }

    // ---------------------------------------------------------------- painting a scene over

    private void Update()
    {
        if (!paintTheScene || paintShader == null || !Application.isPlaying) return;
        // twice a second is enough to catch customers and goods that came in since
        if (Time.unscaledTime < nextLook) return;
        nextLook = Time.unscaledTime + 0.5f;

        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            Material[] mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material copy = PaintedCopy(mats[i]);
                if (copy == mats[i]) continue;
                mats[i] = copy;
                changed = true;
            }
            if (!changed) continue;
            if (!before.ContainsKey(r)) before[r] = r.sharedMaterials;
            r.sharedMaterials = mats;
        }
    }

    private Material PaintedCopy(Material m)
    {
        if (m == null || m.shader == null || m.shader.name != "Universal Render Pipeline/Lit") return m;
        // made while playing (a dirt layer being cleaned, a hit flash): its own script keeps changing it, leave it alone
        if (m.GetInstanceID() < 0) return m;

        if (!painted.TryGetValue(m, out Material copy))
        {
            copy = new Material(paintShader) { name = m.name };
            // same property names as URP Lit, so everything comes over: textures, colours, see-through or not
            copy.CopyPropertiesFromMaterial(m);
            copy.SetOverrideTag("RenderType", m.GetTag("RenderType", false));
            bool mask = m.name.Contains("Mask");
            copy.SetFloat("_LampblackMask", mask ? 1f : 0f);
            if (mask) copy.EnableKeyword("_LAMPBLACK_MASK");
            painted[m] = copy;
        }
        return copy;
    }

    private void Unpaint()
    {
        foreach (KeyValuePair<Renderer, Material[]> b in before)
            if (b.Key != null) b.Key.sharedMaterials = b.Value;
        before.Clear();
        foreach (Material copy in painted.Values) CoreUtils.Destroy(copy);
        painted.Clear();
    }

    private void OnValidate()
    {
        if (looks.Contains(this)) Refresh();
    }

    // everything back to how it was first, then the current look on top (if there still is one)
    public static void Refresh()
    {
        if (keyword != null) Shader.DisableKeyword(keyword);
        keyword = null;
        globals.PutBack();

        LampblackLookSO data = Current != null ? Current.look : null;
        if (data == null) return;
        data.Send(globals);
        keyword = data.Keyword;
        Shader.EnableKeyword(keyword);
    }

    // called for every camera just before it draws
    private void AddPost(ScriptableRenderContext context, Camera cam)
    {
        if (this != Current || look == null || postPass == null) return;
        // a painted-over scene only gets painted while playing, the filter alone on a plain scene would only confuse
        if (paintTheScene && !Application.isPlaying) return;
        if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView) return;

        ScriptableRenderer renderer = null;
        if (cam.TryGetComponent(out UniversalAdditionalCameraData data)) renderer = data.scriptableRenderer;
        else if (UniversalRenderPipeline.asset != null) renderer = UniversalRenderPipeline.asset.scriptableRenderer;
        if (renderer == null) return;

        postPass.shaderPass = look.PostPass;
        renderer.EnqueuePass(postPass);
    }
}
