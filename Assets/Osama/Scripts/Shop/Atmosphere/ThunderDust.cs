using UnityEngine;

// dust the thunder shakes out of the ceiling boards: a few thin streams that pour down where the clap loosened
// the boards, and a haze that spreads under the cracks and hangs in the lamplight for a while. Only a strike
// close enough does it. Needs a ShopInterior in the scene (that is where the ceiling is). One in the scene,
// the scene builder adds it
[AddComponentMenu("Shop/Atmosphere/Thunder Dust")]
[DisallowMultipleComponent]
public class ThunderDust : MonoBehaviour
{
    [Tooltip("Soft dot particle material that takes the lamps' light (URP Particles/Simple Lit). No dust shows if empty")]
    [SerializeField] private Material dustMaterial;
    [Tooltip("Colour of the dust")]
    [SerializeField] private Color dustColor = new Color(0.66f, 0.6f, 0.52f, 0.85f);
    [Tooltip("A strike has to be at least this close to shake dust loose. 0 = every thunder, 1 = only one right overhead")]
    [Range(0f, 1f)] [SerializeField] private float threshold = 0.3f;
    [Tooltip("How many trickles a strike right overhead shakes loose")]
    [SerializeField, Min(0)] private int trickles = 6;
    [Tooltip("Specks in one trickle")]
    [SerializeField, Min(1)] private int specksEach = 140;

    // grains fall fast like fine sand, the haze hangs in the air and sinks slowly: two systems, two airs
    private ParticleSystem grains, haze;

    private void Awake()
    {
        if (dustMaterial == null) return;
        grains = Make("Ceiling dust grains", 0.22f, 1.5f, 0.03f);
        haze = Make("Ceiling dust haze", 0.004f, 0.12f, 0.08f);
        // falling grains drawn out along their fall: a stream reads as a stream, not as loose dots
        ParticleSystemRenderer streaks = grains.GetComponent<ParticleSystemRenderer>();
        streaks.renderMode = ParticleSystemRenderMode.Stretch;
        streaks.velocityScale = 0.05f;
        streaks.lengthScale = 1.2f;
    }

    private ParticleSystem Make(string name, float gravity, float maxSpeed, float wander)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = 0f;
        main.startColor = dustColor;
        main.gravityModifier = gravity;
        main.maxParticles = 3000;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;

        // the air holds them back: grains reach a steady fall, the haze barely sinks
        ParticleSystem.LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.limit = maxSpeed;
        drag.dampen = 0.12f;

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = wander;
        noise.frequency = 0.8f;
        noise.scrollSpeed = 0.25f;

        ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
        fade.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.06f), new GradientAlphaKey(0.75f, 0.7f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;

        ParticleSystemRenderer view = go.GetComponent<ParticleSystemRenderer>();
        view.sharedMaterial = dustMaterial;
        view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        view.receiveShadows = false;
        ps.Play();
        return ps;
    }

    private void OnEnable()
    {
        Weather.Thundered += Shake;
    }

    private void OnDisable()
    {
        Weather.Thundered -= Shake;
    }

    // a strike for trying it out, at full strength
    public void ShakeNow()
    {
        Shake(1f);
    }

    private void Shake(float near)
    {
        if (grains == null || near < threshold) return;
        int count = Mathf.Max(1, Mathf.RoundToInt(trickles * Mathf.InverseLerp(threshold, 1f, near)));
        for (int i = 0; i < count; i++)
        {
            if (!ShopInterior.RandomCeilingPoint(out Vector3 from)) return;
            Trickle(from, Mathf.RoundToInt(specksEach * Random.Range(0.6f, 1.2f)));
        }
    }

    // one crack in the boards lets go: a thin stream pours for a second, the first grains fastest, and a puff of
    // haze spreads under the crack and hangs there
    private void Trickle(Vector3 from, int specks)
    {
        Vector3 along = Quaternion.Euler(0f, Random.Range(0f, 180f), 0f) * Vector3.right;
        float crack = Random.Range(0.04f, 0.14f);
        ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
        for (int i = 0; i < specks; i++)
        {
            // some come loose with a push, most just drop: the fast ones run ahead and the stream draws out behind
            float late = Random.value;
            p.position = from + along * Random.Range(-crack, crack) + Random.insideUnitSphere * 0.008f;
            p.velocity = new Vector3(Random.Range(-0.02f, 0.02f), -Mathf.Lerp(1.1f, 0.05f, late), Random.Range(-0.02f, 0.02f));
            p.startLifetime = Random.Range(1.6f, 2.6f);
            p.startSize = Random.Range(0.008f, 0.016f);
            grains.Emit(p, 1);
        }
        for (int i = 0; i < specks / 3; i++)
        {
            p.position = from + along * Random.Range(-crack, crack) * 1.5f + Random.insideUnitSphere * 0.12f + Vector3.down * Random.Range(0.05f, 0.5f);
            p.velocity = new Vector3(Random.Range(-0.04f, 0.04f), Random.Range(-0.06f, 0f), Random.Range(-0.04f, 0.04f));
            p.startLifetime = Random.Range(4f, 7f);
            p.startSize = Random.Range(0.05f, 0.12f);
            p.startColor = new Color(dustColor.r, dustColor.g, dustColor.b, dustColor.a * 0.14f);
            haze.Emit(p, 1);
        }
    }
}
