using UnityEngine;

// something the thunder moves. A hanging lamp or the chandelier swings a little on its chain and settles,
// a picture frame or a board knocks once against the wall. Hangs off Weather.Thundered, so it only moves when
// the clap actually reaches the shop, and a close strike moves it more than a far one.
// The motion is worked out from the time since the clap, so it looks the same at any frame rate
[AddComponentMenu("Shop/Atmosphere/Thunder Shake")]
public class ThunderShake : MonoBehaviour
{
    public enum Kind
    {
        Swing,
        Knock
    }

    [Tooltip("Swing = hangs from its top and sways (lamps, the chandelier). Knock = a short rattle in place (frames, boards)")]
    [SerializeField] private Kind kind = Kind.Swing;
    [Tooltip("How far it moves for a strike right overhead, in degrees")]
    [SerializeField, Min(0f)] private float strength = 2.5f;
    [Tooltip("Swings (or rattles) per second")]
    [SerializeField, Min(0.1f)] private float frequency = 0.9f;
    [Tooltip("How quickly it comes to rest. Higher = sooner")]
    [SerializeField, Min(0.1f)] private float settle = 0.8f;
    [Tooltip("A strike has to be at least this close to move it. 0 = every thunder, 1 = only one right overhead")]
    [Range(0f, 1f)] [SerializeField] private float threshold = 0.15f;

    private Quaternion rest;
    private Vector3 axis = Vector3.right;
    private float size;
    private float since = -1f;

    private void Awake()
    {
        rest = transform.localRotation;
    }

    private void OnEnable()
    {
        Weather.Thundered += Hit;
    }

    private void OnDisable()
    {
        Weather.Thundered -= Hit;
        transform.localRotation = rest;
        since = -1f;
    }

    private void Hit(float near)
    {
        if (near < threshold) return;
        size = strength * Mathf.Lerp(0.35f, 1f, near) * Random.Range(0.8f, 1.15f);
        since = 0f;
        if (kind == Kind.Swing)
        {
            // sways in some direction across the room, never twice the same
            float a = Random.Range(0f, Mathf.PI * 2f);
            axis = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        }
        else
        {
            // a frame turns in its own plane: about the axis that comes out of the wall, its thinnest side
            axis = Thin();
        }
        // the turn is worked out in the parent's directions, whatever way the model was imported
        if (transform.parent != null) axis = transform.parent.InverseTransformDirection(axis);
    }

    private Vector3 Thin()
    {
        Renderer[] rs = GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return Vector3.forward;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b.size.x < b.size.z ? Vector3.right : Vector3.forward;
    }

    private void LateUpdate()
    {
        if (since < 0f) return;
        since += Time.deltaTime;

        // a swing is a pendulum given a push: out, back, dying away. A knock is one quick jolt and a couple of
        // fast shivers, all over in a fraction of a second
        bool swing = kind == Kind.Swing;
        float left = size * Mathf.Exp(-settle * (swing ? 1f : 6f) * since);
        float angle = left * Mathf.Sin(2f * Mathf.PI * frequency * (swing ? 1f : 14f) * since);

        transform.localRotation = Quaternion.AngleAxis(angle, axis) * rest;
        if (left < 0.01f)
        {
            transform.localRotation = rest;
            since = -1f;
        }
    }
}
