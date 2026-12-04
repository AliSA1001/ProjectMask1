using System.Collections;
using UnityEngine;

// one cup on the table. It knows how to lift itself, drop back down, slide to another spot
// and light up while the arrow points at it. The table decides when, a cup never decides anything
[AddComponentMenu("Shop/Minigames/Cup")]
public class Cup : MonoBehaviour
{
    [Tooltip("The part that moves. Defaults to this object")]
    [SerializeField] private Transform body;
    [Tooltip("How high the cup lifts to show what is under it, in metres")]
    [SerializeField, Min(0f)] private float liftHeight = 0.4f;
    [Tooltip("Gets tinted while the player is pointing at this cup. Found automatically if empty")]
    [SerializeField] private Renderer tintRenderer;
    [Tooltip("Tint the cup gets while the pointer is on it")]
    [SerializeField] private Color highlightColor = new Color(1f, 0.82f, 0.35f);

    // where the cup is standing right now, swapping moves it from one spot to another
    public Vector3 Spot { get; private set; }
    public Vector3 Position => body.position;
    public bool IsLifted { get; private set; }

    private MaterialPropertyBlock block;
    private Color baseColor = Color.white;

    private void Awake()
    {
        if (body == null) body = transform;
        if (tintRenderer == null) tintRenderer = GetComponentInChildren<Renderer>();
        if (tintRenderer != null && tintRenderer.sharedMaterial != null) baseColor = tintRenderer.sharedMaterial.color;

        Spot = body.position;
    }

    // puts the cup down on a spot without any animation, used when the table resets itself
    public void SnapTo(Vector3 spot)
    {
        Spot = spot;
        body.position = spot;
        IsLifted = false;
    }

    public IEnumerator LiftRoutine(float time)
    {
        if (IsLifted) yield break;
        IsLifted = true;
        yield return MoveRoutine(body.position, Spot + Vector3.up * liftHeight, time, 0f);
    }

    public IEnumerator DropRoutine(float time)
    {
        if (!IsLifted) yield break;
        IsLifted = false;
        yield return MoveRoutine(body.position, Spot, time, 0f);
    }

    // slides over to another spot. side is -1 or 1 so two cups swapping go around each other
    // instead of straight through each other
    public IEnumerator SwapRoutine(Vector3 target, float time, float arc, float side)
    {
        Vector3 from = Spot;
        Spot = target;
        yield return MoveRoutine(from, target, time, arc * side);
    }

    // one curved move. arc 0 = a straight line
    private IEnumerator MoveRoutine(Vector3 from, Vector3 to, float time, float arc)
    {
        if (time <= 0f)
        {
            body.position = to;
            yield break;
        }

        Vector3 middle = (from + to) * 0.5f;
        if (!Mathf.Approximately(arc, 0f))
        {
            Vector3 side = Vector3.Cross(Vector3.up, to - from).normalized;
            middle += side * arc;
        }

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / time;
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

            // bezier through the middle point, with arc 0 this is just a straight lerp
            Vector3 a = Vector3.Lerp(from, middle, e);
            Vector3 b = Vector3.Lerp(middle, to, e);
            body.position = Vector3.Lerp(a, b, e);
            yield return null;
        }

        body.position = to;
    }

    public void SetHighlight(bool on)
    {
        if (tintRenderer == null) return;

        if (block == null) block = new MaterialPropertyBlock();
        tintRenderer.GetPropertyBlock(block);

        Color color = on ? highlightColor : baseColor;
        block.SetColor("_BaseColor", color); // URP
        block.SetColor("_Color", color);     // built in
        tintRenderer.SetPropertyBlock(block);
    }
}
