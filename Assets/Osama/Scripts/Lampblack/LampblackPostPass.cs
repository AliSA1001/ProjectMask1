using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

// the full screen part of a look: the finished picture goes through one pass of LampblackPost.shader, right before
// URP's own post processing (bloom, grading, vignette). LampblackLook adds it to the cameras, so the project's
// renderer asset stays as it is
public class LampblackPostPass : ScriptableRenderPass
{
    private readonly Material material;
    public int shaderPass;

    public LampblackPostPass(Material material)
    {
        this.material = material;
        renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
        // we read the picture, so it can't be drawn straight to the screen
        requiresIntermediateTexture = true;
    }

    public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
    {
        UniversalCameraData cam = frame.Get<UniversalCameraData>();
        UniversalResourceData resources = frame.Get<UniversalResourceData>();
        // a camera with post processing switched off doesn't want this either
        if (material == null || !cam.postProcessEnabled || resources.isActiveTargetBackBuffer) return;

        TextureHandle picture = resources.activeColorTexture;
        TextureDesc desc = graph.GetTextureDesc(picture);
        desc.name = "Lampblack Post";
        desc.clearBuffer = false;
        TextureHandle painted = graph.CreateTexture(desc);

        graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(picture, painted, material, shaderPass), "Lampblack Post");
        // the rest of the frame goes on with our picture
        resources.cameraColor = painted;
    }
}
