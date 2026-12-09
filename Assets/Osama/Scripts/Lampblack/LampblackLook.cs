using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// put one in a scene and the whole scene wears that look: it switches the look's keyword on, sends its numbers to the
// shaders and adds its full screen pass to the cameras. Leaving the scene puts everything back the way it was
[ExecuteAlways]
[DisallowMultipleComponent]
[AddComponentMenu("Lampblack/Lampblack Look")]
public class LampblackLook : MonoBehaviour
{
    [Tooltip("Which look this scene wears (Data/Lampblack)")]
    [SerializeField] private LampblackLookSO look;
    [Tooltip("The LampblackPost shader. Without it the look still works, only the full screen part is missing")]
    [SerializeField] private Shader postShader;

    // every look in the open scenes. Normally just one, with more the newest wins
    private static readonly List<LampblackLook> looks = new List<LampblackLook>();
    private static readonly LampblackGlobals globals = new LampblackGlobals();
    private static string keyword;

    private Material postMaterial;
    private LampblackPostPass postPass;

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
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= AddPost;
        looks.Remove(this);
        Refresh();
        CoreUtils.Destroy(postMaterial);
        postMaterial = null;
        postPass = null;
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
        if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView) return;

        ScriptableRenderer renderer = null;
        if (cam.TryGetComponent(out UniversalAdditionalCameraData data)) renderer = data.scriptableRenderer;
        else if (UniversalRenderPipeline.asset != null) renderer = UniversalRenderPipeline.asset.scriptableRenderer;
        if (renderer == null) return;

        postPass.shaderPass = look.PostPass;
        renderer.EnqueuePass(postPass);
    }
}
