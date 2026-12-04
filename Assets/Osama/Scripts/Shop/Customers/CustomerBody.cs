using UnityEngine;

// brings a customer model to life without a rig: the legs swing, the arms swing the other way, the body rises and
// sinks with each step and sways a little, the head breathes when they stand and turns to look at the player who
// comes close. The model just needs parts called Body, Head, ArmL, ArmR, LegL, LegR with their pivots at the joints.
// The steps line up with CustomerAudio's footsteps (same stride)
[RequireComponent(typeof(Customer))]
[AddComponentMenu("Shop/Customers/Customer Body")]
public class CustomerBody : MonoBehaviour
{
    [Header("Tuning")]
    [Tooltip("How far the legs swing forward and back while walking, in degrees")]
    [SerializeField] private float legSwing = 22f;
    [Tooltip("How far the arms swing while walking, in degrees")]
    [SerializeField] private float armSwing = 14f;
    [Tooltip("How much the body rises and sinks with each step, in metres")]
    [SerializeField] private float bob = 0.024f;
    [Tooltip("how far away the player can be for the head to turn after him, in metres")]
    [SerializeField, Min(0f)] private float lookDistance = 4f;

    private Customer customer;
    private CustomerAudio voice;
    private Transform body, head, armL, armR, legL, legR;
    private Quaternion bodyRest, headRest, armLRest, armRRest, legLRest, legRRest;
    private Vector3 bodyPos;
    private bool found;
    private float travelled;
    private Vector3 last;
    private float walk;
    private Quaternion lookOffset = Quaternion.identity;

    private void Awake()
    {
        customer = GetComponent<Customer>();
        voice = GetComponent<CustomerAudio>();
        last = transform.position;
    }

    // the model is swapped in after spawn, so look for its parts until they are there
    private bool FindParts()
    {
        if (found && body != null && legL != null) return true;
        found = false;
        // start from the legs: only the real model has them (the placeholder capsule also has a "Body",
        // and it lingers until the end of the frame it was replaced in)
        legL = Deep(transform, "LegL");
        if (legL == null || legL.parent == null) return false;
        Transform model = legL.parent;
        legR = Deep(model, "LegR");
        body = Deep(model, "Body");
        if (body == null || legR == null) return false;
        head = Deep(model, "Head");
        armL = Deep(model, "ArmL");
        armR = Deep(model, "ArmR");
        // the models come with every part straight under the root (nested parts do not survive the FBX export),
        // so the head and arms are hung back on the body here, and the hand point and head top on their parts
        Attach(head, body);
        Attach(armL, body);
        Attach(armR, body);
        Attach(Deep(model, "HandPoint"), armR);
        Attach(Deep(model, "HeadTop"), head);
        bodyRest = body.localRotation;
        bodyPos = body.localPosition;
        legLRest = legL.localRotation;
        legRRest = legR.localRotation;
        if (head != null) headRest = head.localRotation;
        if (armL != null) armLRest = armL.localRotation;
        if (armR != null) armRRest = armR.localRotation;
        found = true;
        return true;
    }

    private void LateUpdate()
    {
        if (!FindParts()) return;
        float dt = Mathf.Max(Time.deltaTime, 1e-5f);

        Vector3 p = transform.position;
        Vector3 d = p - last;
        d.y = 0f;
        last = p;
        float step = d.magnitude;
        if (step > 0.5f) step = 0f; // a warp, not a walk
        travelled += step;
        walk = Mathf.MoveTowards(walk, Mathf.Clamp01(step / dt / 1.1f), dt * 4f);

        float stride = voice != null ? voice.Stride : 0.68f;
        // a footstep lands when the legs are furthest apart: there the sine is at its peak
        float phase = Mathf.PI * travelled / Mathf.Max(0.1f, stride) - Mathf.PI * 0.5f;
        float s = Mathf.Sin(phase);

        legL.localRotation = legLRest * Quaternion.Euler(s * legSwing * walk, 0f, 0f);
        legR.localRotation = legRRest * Quaternion.Euler(-s * legSwing * walk, 0f, 0f);
        if (armL != null) armL.localRotation = armLRest * Quaternion.Euler(-s * armSwing * walk, 0f, 0f);
        if (armR != null)
        {
            // carrying something: the right arm holds it out in front instead of swinging
            float carry = customer != null && customer.IsCarrying ? 1f : 0f;
            // forearm-out hold: the arm comes forward and a little in, so the goods sit in front of the body
            armR.localRotation = armRRest * Quaternion.Euler(Mathf.Lerp(s * armSwing * walk, -26f + s * 3f * walk, carry), 0f, Mathf.Lerp(0f, -12f, carry));
        }

        // lowest when the foot lands, highest as the other leg passes; a slight sway from side to side,
        // and standing still, a slow breath
        float lift = (1f - Mathf.Abs(s)) * bob * walk;
        float breath = Mathf.Sin(Time.time * 1.6f + GetInstanceID()) * 0.004f * (1f - walk);
        body.localPosition = bodyPos + new Vector3(0f, lift + breath, 0f);
        body.localRotation = bodyRest * Quaternion.Euler(0f, 0f, Mathf.Sin(phase * 0.5f) * 2.2f * walk);

        if (head != null) head.localRotation = headRest * Look(dt);

        // what they carry stays upright and faces out, whatever the arm does; it rocks a little with the step
        Transform held = customer != null ? customer.HandItem : null;
        if (held != null)
            held.rotation = transform.rotation * Quaternion.Euler(Mathf.Sin(phase) * 3f * walk, 180f, Mathf.Sin(phase * 0.5f) * 2f * walk);
    }

    // the masked head turns to follow a player who stands close. Slowly, and never further than a neck allows
    private Quaternion Look(float dt)
    {
        Quaternion want = Quaternion.identity;
        Camera cam = ViewCamera.Current;
        if (cam != null && head.parent != null)
        {
            Vector3 to = cam.transform.position - head.position;
            if (to.sqrMagnitude < lookDistance * lookDistance && to.sqrMagnitude > 0.04f)
            {
                Vector3 local = head.parent.InverseTransformDirection(to.normalized);
                float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -55f, 55f);
                float pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(local.y, -1f, 1f)) * Mathf.Rad2Deg, -18f, 18f);
                // behind them: they do not turn round, that would look broken
                if (Mathf.Abs(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg) < 110f) want = Quaternion.Euler(pitch, yaw, 0f);
            }
        }
        lookOffset = Quaternion.Slerp(lookOffset, want, 1f - Mathf.Exp(-dt * 2.5f));
        return lookOffset;
    }

    private static void Attach(Transform part, Transform parent)
    {
        if (part != null && parent != null && part.parent != parent) part.SetParent(parent, true);
    }

    private static Transform Deep(Transform t, string name)
    {
        foreach (Transform c in t)
        {
            if (c.name == name) return c;
            Transform f = Deep(c, name);
            if (f != null) return f;
        }
        return null;
    }
}
