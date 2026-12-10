using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// the full screen part of a look: the finished picture goes through one pass of LampblackPost.shader, right before
// URP's own post processing (bloom, grading, vignette). LampblackLook adds it to the cameras, so the project's
// renderer asset stays as it is
public class LampblackPostPass : ScriptableRenderPass
{
    // what the GPU side needs, render graph wants it in a class of its own
    private class PassData
    {
        public TextureHandle picture;
        public Material material;
        public int shaderPass;
    }

    private const int MasksPass = 0;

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

        using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Lampblack Post", out PassData data))
        {
            data.picture = picture;
            data.material = material;
            data.shaderPass = shaderPass;
            builder.UseTexture(picture);
            builder.SetRenderAttachment(painted, 0);
            // the stencil in it knows where the face masks are
            builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
            builder.SetRenderFunc(static (PassData d, RasterGraphContext context) =>
            {
                Vector4 wholePicture = new Vector4(1f, 1f, 0f, 0f);
                Blitter.BlitTexture(context.cmd, d.picture, wholePicture, d.material, d.shaderPass);
                Blitter.BlitTexture(context.cmd, d.picture, wholePicture, d.material, MasksPass);
            });
        }
        // the rest of the frame goes on with our picture
        resources.cameraColor = painted;
    }
}
