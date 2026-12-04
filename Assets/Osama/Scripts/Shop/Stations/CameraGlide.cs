using System;
using UnityEngine;

// a stand-in camera that eases the view from one spot to another, so pressing E on the bench, the appraisal desk
// or the ledger glides the view over instead of cutting. The end it flies to may move on the way (a station framing
// its item, the player looking around), the stand-in follows it and lands exactly there.
// Made and destroyed at runtime, nothing to set up in the scene
[AddComponentMenu("")]
public class CameraGlide : MonoBehaviour
{
    public const float Seconds = 0.5f;

    private Camera cam;
    private Vector3 fromPosition;
    private Quaternion fromRotation;
    private float fromFov;
    private Transform to;
    private float toFov;
    private float time;
    private bool stay;
    private Action landed;

    // starts where 'from' looks right now. Switch 'from' off after calling this, the stand-in draws instead.
    // 'landed' runs once on arrival (switch the real camera on there). With stay the stand-in keeps drawing
    // at the end until FlyTo sends it somewhere else
    public static CameraGlide Fly(Camera from, Transform to, float toFov, Action landed, bool stay = false)
    {
        GameObject go = new GameObject("Camera Glide");
        Camera cam = go.AddComponent<Camera>();
        cam.CopyFrom(from); // lens, clipping, what it draws and where it stands
        cam.targetTexture = null;
        ViewCamera.MatchLook(cam, from);
        go.tag = "MainCamera"; // it is the one on screen now

        CameraGlide glide = go.AddComponent<CameraGlide>();
        glide.cam = cam;
        glide.FlyTo(to, toFov, landed, stay);
        return glide;
    }

    // from wherever the stand-in is now to a new end. The old landing is dropped
    public void FlyTo(Transform target, float fov, Action onLanded, bool keep = false)
    {
        fromPosition = transform.position;
        fromRotation = transform.rotation;
        fromFov = cam.fieldOfView;
        to = target;
        toFov = fov;
        time = 0f;
        stay = keep;
        landed = onLanded;
    }

    // LateUpdate so a station that moved its camera this frame is already where it wants to be
    private void LateUpdate()
    {
        if (to == null)
        {
            Land();
            return;
        }

        // unscaled so a slowed game does not slow the view, capped so a hitch does not skip the glide
        time += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float k = Mathf.Clamp01(time / Seconds);
        float s = k * k * (3f - 2f * k); // eases out of the start and into the end

        transform.SetPositionAndRotation(Vector3.Lerp(fromPosition, to.position, s), Quaternion.Slerp(fromRotation, to.rotation, s));
        cam.fieldOfView = Mathf.Lerp(fromFov, toFov, s);

        if (k >= 1f) Land();
    }

    private void Land()
    {
        Action done = landed;
        landed = null;
        done?.Invoke();
        if (!stay) Destroy(gameObject);
    }

    // destroyed before it landed (the scene closing): the landing still runs so nothing stays locked or dark
    private void OnDestroy()
    {
        Action done = landed;
        landed = null;
        done?.Invoke();
    }
}
