using UnityEngine;
using UnityEngine.Rendering.Universal;

// the camera the player is looking through right now. Most of the time that is the player's own (Camera.main),
// but at the bench, the appraisal desk, the lockbox or the cup table the player's camera is off and the station's
// draws the screen. The lighting, the indoor sound and the colour grading ask here, so a mini-game looks and
// sounds like the room it stands in
public static class ViewCamera
{
    private static Camera[] buffer = new Camera[16];
    private static Camera cached;
    private static int cachedFrame = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cached = null;
        cachedFrame = -1;
    }

    public static Camera Current
    {
        get
        {
            if (cachedFrame == Time.frameCount && cached != null) return cached;
            cachedFrame = Time.frameCount;
            cached = Find();
            return cached;
        }
    }

    private static Camera Find()
    {
        // Camera.main only ever gives back a camera that is on. It can be an overlay though (the arms and gun
        // camera stacked on the player's), which draws nothing of the world by itself
        Camera main = Camera.main;
        if (main != null && IsBase(main)) return main;

        if (Camera.allCamerasCount > buffer.Length) buffer = new Camera[Camera.allCamerasCount * 2];
        int count = Camera.GetAllCameras(buffer);
        Camera best = null;
        for (int i = 0; i < count; i++)
        {
            Camera c = buffer[i];
            if (c == null || c.targetTexture != null || !IsBase(c)) continue; // the lens and other cameras that draw into a picture
            if (best == null || c.depth > best.depth) best = c;
        }
        return best != null ? best : main;
    }

    private static bool IsBase(Camera cam)
    {
        UniversalAdditionalCameraData data = cam.GetComponent<UniversalAdditionalCameraData>();
        return data == null || data.renderType == CameraRenderType.Base;
    }

    // a station camera made by the builder draws the world raw: no grading, no exposure, no bloom, so a
    // lit room comes out washed white. Give it the same look the player's camera has before it goes on
    public static void MatchLook(Camera cam, Camera like)
    {
        if (cam == null || like == null || cam == like) return;
        UniversalAdditionalCameraData from = like.GetUniversalAdditionalCameraData();
        UniversalAdditionalCameraData to = cam.GetUniversalAdditionalCameraData();
        if (from == null || to == null) return;

        to.renderPostProcessing = from.renderPostProcessing;
        to.antialiasing = from.antialiasing;
        to.antialiasingQuality = from.antialiasingQuality;
        to.dithering = from.dithering;
        to.stopNaN = from.stopNaN;
        to.volumeLayerMask = from.volumeLayerMask;
        to.renderShadows = from.renderShadows;
        cam.allowHDR = like.allowHDR;
    }
}
