using UnityEngine;

// little bursts in the world: a puff of dust when something gets swept, a golden glitter when a legendary
// gets picked up. One particle system per look, made at start, everything else just calls the static helpers.
// put one in the scene with the two materials (the scene builder does that)
[AddComponentMenu("Shop/Atmosphere/World Fx")]
public class WorldFx : MonoBehaviour
{
    public static WorldFx instance { get; private set; }

    [Tooltip("soft round dot, alpha blended (Particles/Unlit, transparent). Used for dust puffs, no dust shows if empty")]
    [SerializeField] private Material dustMaterial;
    [Tooltip("soft round dot, additive, for glints and sparkles")]
    [SerializeField] private Material glowMaterial;

    private ParticleSystem dust;
    private ParticleSystem glow;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(this);
            return;
        }
        instance = this;

        dust = Make("Dust", dustMaterial, 1.8f, -0.03f);
        glow = Make("Glow", glowMaterial, 1.2f, -0.05f);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    // a soft grey cloud that rises a little and thins out
    public static void Dust(Vector3 position, Color color, int count = 8, float spread = 0.25f, float size = 0.3f)
    {
        if (instance == null || instance.dust == null) return;
        Emit(instance.dust, position, color, count, spread, size, 0.12f, 1.2f, 2.2f);
    }

    // quick bright specks that pop out and fade, for treasure
    public static void Sparkle(Vector3 position, Color color, int count = 24, float spread = 0.3f, float size = 0.06f)
    {
        if (instance == null || instance.glow == null) return;
        Emit(instance.glow, position, color, count, spread, size, 0.6f, 0.6f, 1.4f);
    }

    private static void Emit(ParticleSystem system, Vector3 position, Color color, int count, float spread, float size,
        float speed, float minLife, float maxLife)
    {
        ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            p.position = position + Random.insideUnitSphere * spread;
            Vector3 v = Random.insideUnitSphere * speed;
            v.y = Mathf.Abs(v.y) * 0.6f + speed * 0.3f;
            p.velocity = v;
            p.startSize = size * Random.Range(0.6f, 1.4f);
            p.startLifetime = Random.Range(minLife, maxLife);
            Color c = color;
            c.a *= Random.Range(0.55f, 1f);
            p.startColor = c;
            p.rotation = Random.Range(0f, 360f);
            system.Emit(p, 1);
        }
    }

    private ParticleSystem Make(string label, Material material, float lifetime, float gravity)
    {
        GameObject go = new GameObject(label);
        go.transform.SetParent(transform, false);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = lifetime;
        main.startSpeed = 0f;
        main.maxParticles = 600;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = gravity;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;

        // grow a little while fading out
        ParticleSystem.SizeOverLifetimeModule growth = ps.sizeOverLifetime;
        growth.enabled = true;
        growth.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.6f));

        ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
        fade.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;

        // drifts like dust in still air
        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.08f;
        noise.frequency = 0.6f;

        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sortMode = ParticleSystemSortMode.Distance;
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        ps.Play();
        return ps;
    }
}
