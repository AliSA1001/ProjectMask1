using UnityEngine;

// the bench, the appraisal desk and the lockbox all work the same way: freeze the player,
// look through the station's own camera, give everything back when done. This is that part
public class StationView
{
    private readonly PlayerLock playerLock = new PlayerLock();
    private Camera playerCamera;
    private Camera stationCamera;
    private Vector3 homePosition;
    private Quaternion homeRotation;

    public bool IsActive { get; private set; }
    public Camera Camera => stationCamera;

    // how many stations are open right now. The shop HUD steps aside while one is
    public static int OpenCount { get; private set; }
    public static bool AnyOpen => OpenCount > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => OpenCount = 0;

    public void Enter(Camera station, bool freeCursor = true)
    {
        if (IsActive) return;
        IsActive = true;
        OpenCount++;

        playerLock.Lock(freeCursor, true);

        stationCamera = station;
        playerCamera = FindPlayerCamera();
        if (stationCamera == null) return;
        homePosition = stationCamera.transform.localPosition;
        homeRotation = stationCamera.transform.localRotation;

        ViewCamera.MatchLook(stationCamera, playerCamera);
        if (playerCamera != null && playerCamera != stationCamera) playerCamera.enabled = false;
        stationCamera.enabled = true;
    }

    public void Exit()
    {
        if (!IsActive) return;
        IsActive = false;
        OpenCount = Mathf.Max(0, OpenCount - 1);

        if (stationCamera != null)
        {
            stationCamera.enabled = false;
            stationCamera.transform.localPosition = homePosition;
            stationCamera.transform.localRotation = homeRotation;
        }
        if (playerCamera != null) playerCamera.enabled = true;
        stationCamera = null;
        playerCamera = null;

        playerLock.Release();
    }

    private static Camera FindPlayerCamera()
    {
        if (Movement.instance != null)
        {
            // the player can carry two: the world camera and an overlay for the arms. Switching the world one off
            // is what hands the screen over (the overlay draws nothing without it)
            Camera first = null;
            foreach (Camera cam in Movement.instance.GetComponentsInChildren<Camera>())
            {
                if (!cam.enabled) continue;
                if (first == null) first = cam;
                var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                if (data == null || data.renderType == UnityEngine.Rendering.Universal.CameraRenderType.Base) return cam;
            }
            if (first != null) return first;
        }
        return Camera.main;
    }

    // moves a station camera along its own line of sight until the item fills about 'fill' of the frame height.
    // a tall mirror and a small vial both end up nicely in view
    public static void Frame(Camera cam, Bounds item, float fill, float minDistance = 0.25f, float maxDistance = 2f)
    {
        if (cam == null) return;
        Vector3 center = item.center;
        Vector3 dir = cam.transform.position - center;
        if (dir.sqrMagnitude < 1e-6f) dir = -cam.transform.forward;
        dir.Normalize();
        float radius = Mathf.Max(0.03f, item.extents.magnitude);
        float distance = radius / (Mathf.Max(0.1f, fill) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
        cam.transform.position = center + dir * Mathf.Clamp(distance, minDistance, maxDistance);
        cam.transform.rotation = Quaternion.LookRotation(center - cam.transform.position, Vector3.up);
    }

    // aims a station camera from its point at a target, used when the model only gives a position
    public static void Aim(Camera cam, Vector3 target)
    {
        if (cam == null) return;
        cam.transform.rotation = Quaternion.LookRotation(target - cam.transform.position, Vector3.up);
    }
}
