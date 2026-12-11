using UnityEngine;

// a customer who comes in out of the rain breathes out little clouds for a while: they come from under the bottom
// edge of the mask, one with every breath (in time with CustomerBody's slow breathing), and get fainter as the
// customer warms up. Takes the light of the lamps, so they glow warm in the shop
[RequireComponent(typeof(Customer))]
[AddComponentMenu("Shop/Customers/Customer Breath")]
public class CustomerBreath : MonoBehaviour
{
    [Tooltip("Soft dot particle material that takes the lamps' light (URP Particles/Simple Lit). No breath shows if empty")]
    [SerializeField] private Material breathMaterial;
    [Tooltip("Colour of the breath")]
    [SerializeField] private Color breathColor = new Color(0.93f, 0.95f, 0.98f, 0.26f);
    [Tooltip("How long the breath shows after coming in out of the rain, seconds (a random time between the two)")]
    [SerializeField] private Vector2 seconds = new Vector2(8f, 10f);
    [Tooltip("How hard it has to be raining (0..1) for the customer to come in cold")]
    [Range(0f, 1f)] [SerializeField] private float coldFromRain = 0.2f;

    // the same breathing as CustomerBody: Sin(time * 1.6 + id)
    private const float BreathSpeed = 1.6f;

    private CustomerBody body;
    private ParticleSystem puffs;
    private Transform head;
    private Renderer headRenderer;
    private int maskSlot = -1;
    private bool wasInside = true;
    private float coldLeft, coldTotal;
    private float lastPhase;

    private void Awake()
    {
        body = GetComponent<CustomerBody>();
    }

    private void Start()
    {
        // a customer who spawns inside the shop was never out in the rain
        wasInside = ShopInterior.Contains(transform.position);
    }

    private void Update()
    {
        bool inside = ShopInterior.Contains(transform.position);
        if (inside && !wasInside && Weather.Rain >= coldFromRain)
        {
            coldTotal = coldLeft = Random.Range(seconds.x, seconds.y);
        }
        wasInside = inside;
        if (coldLeft <= 0f || breathMaterial == null) return;
        coldLeft -= Time.deltaTime;

        if (!FindMask()) return;
        if (puffs == null) puffs = MakePuffs();

        // breathe out on the way down of CustomerBody's breath: from the top of the sine to the bottom
        float id = body != null ? body.GetInstanceID() : GetInstanceID();
        float phase = Mathf.Repeat(Time.time * BreathSpeed + id - Mathf.PI * 0.5f, Mathf.PI * 2f);
        if (phase < lastPhase) Puff();
        lastPhase = phase;
    }

    // the Head part has the hood and the mask as two materials. The one called Mask is the mask
    private bool FindMask()
    {
        if (head != null && headRenderer != null) return true;
        head = Deep(transform, "Head");
        if (head == null) return false;
        headRenderer = head.GetComponent<Renderer>();
        if (headRenderer == null) return false;
        Material[] mats = headRenderer.sharedMaterials;
        maskSlot = mats.Length - 1;
        for (int i = 0; i < mats.Length; i++)
            if (mats[i] != null && mats[i].name.Contains("Mask")) maskSlot = i;
        return true;
    }

    // just under the middle of the mask's bottom edge, a little in front of the face
    private Vector3 MouthPoint()
    {
        Bounds local = MaskBounds();
        Transform t = head;
        Vector3 forward = transform.forward;
        Vector3 centre = t.TransformPoint(local.center);
        float low = float.MaxValue, front = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            Vector3 w = t.TransformPoint(corner);
            low = Mathf.Min(low, w.y);
            front = Mathf.Max(front, Vector3.Dot(w - centre, forward));
        }
        Vector3 at = centre + forward * (front * 0.75f);
        at.y = low + 0.01f;
        return at;
    }

    private Bounds MaskBounds()
    {
        MeshFilter mf = headRenderer.GetComponent<MeshFilter>();
        Mesh mesh = mf != null ? mf.sharedMesh : null;
        if (mesh == null) return new Bounds(Vector3.zero, Vector3.one * 0.2f);
        if (maskSlot >= 0 && maskSlot < mesh.subMeshCount) return mesh.GetSubMesh(maskSlot).bounds;
        return mesh.bounds;
    }

    // one breath: a short soft stream that rolls forward, spreads and fades
    private void Puff()
    {
        float warm = coldTotal > 0f ? Mathf.Clamp01(coldLeft / coldTotal) : 0f;
        if (warm <= 0f) return;
        Vector3 at = MouthPoint();
        Vector3 forward = transform.forward;
        ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
        int count = Mathf.RoundToInt(Mathf.Lerp(8f, 22f, warm));
        for (int i = 0; i < count; i++)
        {
            float k = i / (float)count;
            // the later ones come out slower: the end of the breath
            p.position = at + Random.insideUnitSphere * 0.012f;
            p.velocity = (forward * Mathf.Lerp(0.45f, 0.14f, k) + Vector3.down * Mathf.Lerp(0.12f, 0.03f, k)) * Random.Range(0.8f, 1.15f)
                         + Random.insideUnitSphere * 0.05f;
            p.startLifetime = Random.Range(1.4f, 2.2f);
            p.startSize = Random.Range(0.018f, 0.035f);
            p.rotation = Random.Range(0f, 360f);
            p.startColor = new Color(breathColor.r, breathColor.g, breathColor.b, breathColor.a * Mathf.Lerp(0.35f, 1f, warm));
            puffs.Emit(p, 1);
        }
    }

    private ParticleSystem MakePuffs()
    {
        GameObject go = new GameObject("Breath");
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = 0f;
        // it hangs in the cold air where it was breathed out and thins away, it does not climb
        main.gravityModifier = 0f;
        main.maxParticles = 300;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;

        ParticleSystem.LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.limit = 0.5f;
        drag.dampen = 0.06f;

        ParticleSystem.SizeOverLifetimeModule grow = ps.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.4f, 3.5f), new Keyframe(1f, 6f)));

        ParticleSystem.RotationOverLifetimeModule spin = ps.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        // little curls as it slows: breath is never a round ball
        noise.strength = 0.09f;
        noise.frequency = 2.4f;
        noise.scrollSpeed = 0.6f;

        ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
        fade.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.45f, 0.5f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;

        ParticleSystemRenderer view = go.GetComponent<ParticleSystemRenderer>();
        view.sharedMaterial = breathMaterial;
        view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        view.receiveShadows = false;
        view.sortingFudge = -2f;
        ps.Play();
        return ps;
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
