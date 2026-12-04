using UnityEngine;

// the broom or the rag that shows up while the player cleans. Sits on the player, the MessSpot being cleaned
// calls Work every frame and the tool follows the spot he is looking at: the broom's bristles sweep left and
// right over it with the handle leaning back towards his hands, the rag rubs small circles on it.
// also plays the loop sound of the job (brush strokes, a squeaky rag)
[AddComponentMenu("Shop/Mess/Cleaning Hands")]
public class CleaningHands : MonoBehaviour
{
    private static CleaningHands instance;

    [Header("Parts (set up by the Tools > Shop builders)")]
    [Tooltip("Broom model shown while sweeping floor dirt. No broom shows if empty")]
    [SerializeField] private GameObject broomModel;
    [Tooltip("Rag model shown while wiping windows, cobwebs and the like. No rag shows if empty")]
    [SerializeField] private GameObject ragModel;

    [Header("Tuning")]
    [Tooltip("sweeps per second, one sweep = left and back again. The rag circles at the same speed")]
    [SerializeField, Min(0f)] private float strokesPerSecond = 1.4f;
    [Tooltip("how far the bristles travel to each side, in metres")]
    [SerializeField, Min(0f)] private float sweepWidth = 0.2f;
    [Tooltip("where the hands hold the broom, from the camera, in metres: x = right, y = up (negative = down), z = forward")]
    [SerializeField] private Vector3 handsOffset = new Vector3(0.18f, -0.42f, 0.3f);

    private Camera cam;
    private GameObject broom;
    private GameObject rag;
    private AudioSource loop;

    private MessSpot current;
    private CleaningTool tool;
    private Vector3 target;
    private float lastWork = -10f;
    private float phase;
    private float show;

    public static void Work(MessSpot spot, CleaningTool tool, AudioClip clip, float volume, Vector3 at)
    {
        if (instance == null) return;
        instance.current = spot;
        instance.tool = tool;
        instance.target = at;
        instance.lastWork = Time.time;

        if (clip != null && instance.loop.clip != clip)
        {
            instance.loop.clip = clip;
            instance.loop.Play();
        }
        else if (clip != null && !instance.loop.isPlaying)
        {
            instance.loop.Play();
        }
        instance.loopVolume = volume;
    }

    public static void Stop(MessSpot spot)
    {
        if (instance == null || instance.current != spot) return;
        instance.lastWork = -10f;
    }

    private float loopVolume = 0.6f;

    private void Awake()
    {
        instance = this;

        PlayerInteraction interaction = GetComponentInParent<PlayerInteraction>();
        if (interaction == null) interaction = GetComponentInChildren<PlayerInteraction>();
        cam = interaction != null && interaction.Camera != null ? interaction.Camera : GetComponentInChildren<Camera>();

        broom = Spawn(broomModel, "Held Broom");
        rag = Spawn(ragModel, "Held Rag");

        loop = gameObject.AddComponent<AudioSource>();
        loop.playOnAwake = false;
        loop.loop = true;
        loop.spatialBlend = 0f;
        loop.volume = 0f;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (broom != null) Destroy(broom);
        if (rag != null) Destroy(rag);
    }

    private GameObject Spawn(GameObject model, string label)
    {
        if (model == null) return null;
        // lives in the world, not under the camera, so it can sit on the floor where the player looks
        GameObject go = Instantiate(model);
        go.name = label;
        foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.SetActive(false);
        return go;
    }

    private void Update()
    {
        bool active = current != null && Time.time - lastWork < 0.15f;
        show = Mathf.MoveTowards(show, active ? 1f : 0f, Time.deltaTime * (active ? 6f : 4f));

        loop.volume = Mathf.MoveTowards(loop.volume, active ? loopVolume : 0f, Time.deltaTime * 3f);
        if (loop.volume <= 0.001f && loop.isPlaying && !active) loop.Stop();

        if (active) phase += Time.deltaTime * strokesPerSecond * Mathf.PI * 2f;

        bool useBroom = tool == CleaningTool.Broom && broom != null;
        bool useRag = tool == CleaningTool.Rag && rag != null;
        SetVisible(broom, useBroom && show > 0.01f);
        SetVisible(rag, useRag && show > 0.01f);

        if (cam == null || show <= 0.01f) return;
        if (useBroom) PoseBroom();
        if (useRag) PoseRag();
    }

    private static void SetVisible(GameObject go, bool visible)
    {
        if (go != null && go.activeSelf != visible) go.SetActive(visible);
    }

    private Vector3 SurfaceNormal
    {
        get
        {
            PlayerInteraction p = PlayerInteraction.instance;
            Vector3 n = p != null ? p.HitNormal : Vector3.up;
            return n.sqrMagnitude > 0.01f ? n.normalized : Vector3.up;
        }
    }

    private void PoseBroom()
    {
        Transform c = cam.transform;
        Vector3 normal = SurfaceNormal;

        // sideways along the surface, as seen from the player
        Vector3 side = Vector3.ProjectOnPlane(c.right, normal).normalized;
        if (side.sqrMagnitude < 0.01f) side = c.right;

        Vector3 bristles = target + side * Mathf.Sin(phase) * sweepWidth * show + normal * 0.01f;
        // slides in from below the view when it appears
        bristles -= normal * (1f - show) * 0.3f;

        Vector3 hands = c.position + c.right * handsOffset.x + c.up * handsOffset.y + c.forward * handsOffset.z;
        Vector3 along = (hands - bristles).normalized;

        // the flat of the bristles faces the way it sweeps
        Vector3 face = Vector3.Cross(side, along);
        if (face.sqrMagnitude < 0.001f) face = c.forward;
        broom.transform.SetPositionAndRotation(bristles, Quaternion.LookRotation(face, along));
    }

    private void PoseRag()
    {
        Vector3 normal = SurfaceNormal;
        Vector3 a = Vector3.Cross(normal, Vector3.up);
        if (a.sqrMagnitude < 0.01f) a = Vector3.Cross(normal, Vector3.forward);
        a.Normalize();
        Vector3 b = Vector3.Cross(normal, a);

        // small circles, the way you rub a window clean
        Vector3 rub = (a * Mathf.Cos(phase) + b * Mathf.Sin(phase)) * 0.07f;
        Vector3 at = target + normal * (0.03f + (1f - show) * 0.25f) + rub;
        rag.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-normal, b) * Quaternion.Euler(0f, 0f, phase * 8f));
    }
}
