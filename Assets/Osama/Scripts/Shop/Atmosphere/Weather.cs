using UnityEngine;

// rain and thunderstorms. The rain falls around the camera and stops where the shop's roof is, it is loud outside and
// a muffled drumming on the roof inside. When it storms, lightning flashes now and then and the thunder follows, the
// further away it struck the later and the softer. One in the scene, the scene builder wires it.
//
// other scripts read Weather.Rain (0 dry .. 1 pouring) and Weather.Flash (how bright the lightning is right now),
// and listen to Weather.Thundered (the clap reaching the shop, 0 far .. 1 overhead) to rattle and shake things.
// A flash comes in two quick pulses, and a cold light behind one of the windows throws the window's frame
// across the floor for that moment. The rain on the panes (RainOnGlass) reads _ShopRain and _ShopFlash
[AddComponentMenu("Shop/Atmosphere/Weather")]
[DisallowMultipleComponent]
public class Weather : MonoBehaviour
{
    public static float Rain => instance != null ? instance.rain : 0f;
    public static float Flash => instance != null ? instance.flash : 0f;
    public static event System.Action<float> Thundered;

    private static Weather instance;

    [Header("When")]
    [Tooltip("Chance that a new day is a rainy one, 0..1. On a rainy day it storms once it gets dark")]
    [Range(0f, 1f)] [SerializeField] private float rainyDays = 0.35f;
    [Tooltip("Rain and thunder all the time, whatever the day rolled. For trying it out and for filming")]
    [SerializeField] private bool alwaysStorm;

    [Header("Rain")]
    [Tooltip("Particle material of one drop: a thin streak, see-through (Fx_Rain)")]
    [SerializeField] private Material rainMaterial;
    [Tooltip("Drops per second at full rain. More = heavier rain, and more work for the computer")]
    [SerializeField, Min(0f)] private float dropsPerSecond = 3400f;
    [Tooltip("How fast the drops fall, metres per second")]
    [SerializeField, Min(0f)] private float fallSpeed = 13f;
    [Tooltip("Wind: how far the rain slants, metres per second sideways")]
    [SerializeField] private Vector2 wind = new Vector2(1.2f, 0.6f);
    [Tooltip("Size of the square of rain around the camera, in metres")]
    [SerializeField, Min(1f)] private float area = 22f;
    [Tooltip("Where it stays dry: the shop with its roof and porch. Drops that get in here are gone")]
    [SerializeField] private Bounds shelter = new Bounds(new Vector3(0f, 3.7f, 2.25f), new Vector3(13.4f, 8f, 16.8f));
    [Tooltip("How long the rain takes to start or stop, in seconds")]
    [SerializeField, Min(0.1f)] private float fadeSeconds = 8f;

    [Header("Rain sound")]
    [Tooltip("Rain outside, loops")]
    [SerializeField] private AudioClip rainOutside;
    [Tooltip("Rain drumming on the roof, heard inside, loops")]
    [SerializeField] private AudioClip rainOnRoof;
    [Tooltip("Rain on the window panes, heard inside under the roof sound, loops. Optional")]
    [SerializeField] private AudioClip rainOnGlass;
    [Tooltip("Volume of the rain at full rain, 0..1")]
    [Range(0f, 1f)] [SerializeField] private float rainVolume = 0.55f;

    [Header("Lightning")]
    [Tooltip("Directional light that flashes. Off between flashes")]
    [SerializeField] private Light lightning;
    [Tooltip("How bright a flash is")]
    [SerializeField, Min(0f)] private float flashStrength = 3.5f;
    [Tooltip("Seconds between two strikes in a storm, the shortest and the longest wait")]
    [SerializeField] private Vector2 everySeconds = new Vector2(14f, 40f);
    [Tooltip("Thunder of a strike close by (under a kilometre)")]
    [SerializeField] private AudioClip[] thunderNear;
    [Tooltip("Thunder of a strike far away")]
    [SerializeField] private AudioClip[] thunderFar;
    [Tooltip("Thunder volume, 0..1")]
    [Range(0f, 1f)] [SerializeField] private float thunderVolume = 0.9f;
    [Tooltip("How bright a flash is over its short life (seconds across, 0..1 up): a pulse, a dip, a second pulse, gone")]
    [SerializeField] private AnimationCurve flashShape = DoublePulse();
    [Tooltip("Colour of the lightning")]
    [SerializeField] private Color flashColor = new Color(0.722f, 0.831f, 1f);
    [Tooltip("Seconds from the flash to its thunder: for a strike right overhead, and for the furthest one")]
    [SerializeField] private Vector2 thunderDelay = new Vector2(1.5f, 3f);

    [Header("Lightning through the windows")]
    [Tooltip("Window panes the lightning can come in through. A strike picks one and a cold light behind it throws the window's frame across the floor")]
    [SerializeField] private Renderer[] windows;
    [Tooltip("How bright that light through the window is")]
    [SerializeField, Min(0f)] private float windowFlash = 200f;
    [Tooltip("How far into the room it reaches, metres")]
    [SerializeField, Min(1f)] private float windowReach = 13f;

    private float rain;
    private float flash;
    private bool rainyToday;
    private float indoor;
    private float hush = 1f; // a roof over the head: the rain is quieter
    private float nextStrike;

    private ParticleSystem drops;
    private ParticleSystem.Particle[] alive;
    private AudioSource outside, roof, glass;
    private AudioLowPassFilter outsideWalls;

    // the flash: a few quick bright pulses and then a slower fade
    private float flashTime = -1f;
    private float flashSize;
    private Light throughWindow;
    private static readonly int RainId = Shader.PropertyToID("_ShopRain");
    private static readonly int FlashId = Shader.PropertyToID("_ShopFlash");

    // 0 -> 1.0 -> 0.2 -> 0.85 -> 0 in 0.35 seconds: the double flicker of a real strike
    private static AnimationCurve DoublePulse()
    {
        return new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.035f, 1f), new Keyframe(0.11f, 0.2f),
            new Keyframe(0.17f, 0.85f), new Keyframe(0.35f, 0f));
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(this);
            return;
        }
        instance = this;

        BuildRain();
        outside = Loop("Rain outside", rainOutside);
        roof = Loop("Rain on the roof", rainOnRoof);
        glass = Loop("Rain on the glass", rainOnGlass);
        if (outside != null) outsideWalls = outside.gameObject.AddComponent<AudioLowPassFilter>();

        if (lightning != null)
        {
            lightning.enabled = false;
            lightning.shadows = LightShadows.None;
            lightning.color = flashColor;
        }
        if (windows != null && windows.Length > 0)
        {
            // a spot outside the window: in the shop's lighting only spots (not a second sun) can throw shadows
            throughWindow = new GameObject("Lightning through the window").AddComponent<Light>();
            throughWindow.transform.SetParent(transform, false);
            throughWindow.type = LightType.Spot;
            throughWindow.color = flashColor;
            throughWindow.range = windowReach;
            throughWindow.spotAngle = 95f;
            throughWindow.innerSpotAngle = 40f;
            throughWindow.shadows = LightShadows.Hard;
            throughWindow.shadowStrength = 1f;
            throughWindow.shadowNearPlane = 0.5f;
            throughWindow.enabled = false;
        }
        nextStrike = Time.time + Random.Range(3f, 8f);
    }

    // in Start, the DayManager is there by then
    private void Start()
    {
        if (DayManager.instance != null) DayManager.instance.OnDayChanged += NewDay;
        NewDay(0);
    }

    private void OnDestroy()
    {
        if (DayManager.instance != null) DayManager.instance.OnDayChanged -= NewDay;
        if (instance == this) instance = null;
    }

    private void NewDay(int day)
    {
        rainyToday = Random.value < rainyDays;
    }

    private void Update()
    {
        bool storm = alwaysStorm || (rainyToday && WorldLighting.Darkness > 0.5f);
        bool raining = alwaysStorm || rainyToday;
        rain = Mathf.MoveTowards(rain, raining ? 1f : 0f, Time.deltaTime / fadeSeconds);

        Camera cam = ViewCamera.Current;
        bool isInside = cam != null && ShopInterior.Contains(cam.transform.position);
        indoor = Mathf.MoveTowards(indoor, isInside ? 1f : 0f, Time.deltaTime * 1.5f);
        hush = Mathf.MoveTowards(hush, cam != null ? RainShelter.Volume(cam.transform.position) : 1f, Time.deltaTime);

        UpdateRain(cam);
        UpdateSound();
        UpdateLightning(storm && rain > 0.6f);
        Shader.SetGlobalFloat(RainId, rain);
        Shader.SetGlobalFloat(FlashId, flash);
    }

    private void OnDisable()
    {
        Shader.SetGlobalFloat(RainId, 0f);
        Shader.SetGlobalFloat(FlashId, 0f);
    }

    // ---------------------------------------------------------------- rain

    private void BuildRain()
    {
        if (rainMaterial == null) return;

        GameObject go = new GameObject("Rain");
        go.transform.SetParent(transform, false);
        drops = go.AddComponent<ParticleSystem>();
        drops.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = drops.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = 1.6f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.028f);
        main.startColor = Color.white;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Mathf.CeilToInt(dropsPerSecond * 1.7f);

        ParticleSystem.EmissionModule emission = drops.emission;
        emission.rateOverTime = 0f;

        // a flat square high above the camera, the drops start there
        ParticleSystem.ShapeModule shape = drops.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(area, 0f, area);

        ParticleSystem.VelocityOverLifetimeModule velocity = drops.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(wind.x * 0.8f, wind.x * 1.2f);
        velocity.y = new ParticleSystem.MinMaxCurve(-fallSpeed * 1.1f, -fallSpeed * 0.9f);
        velocity.z = new ParticleSystem.MinMaxCurve(wind.y * 0.8f, wind.y * 1.2f);

        // drawn as streaks along the way they fall
        ParticleSystemRenderer view = go.GetComponent<ParticleSystemRenderer>();
        view.renderMode = ParticleSystemRenderMode.Stretch;
        view.lengthScale = 1f;
        view.velocityScale = 0.04f;
        view.sharedMaterial = rainMaterial;
        view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        view.receiveShadows = false;

        alive = new ParticleSystem.Particle[main.maxParticles];
        drops.Play();
    }

    private void UpdateRain(Camera cam)
    {
        if (drops == null) return;

        if (cam != null) drops.transform.position = cam.transform.position + Vector3.up * 14f;
        ParticleSystem.EmissionModule emission = drops.emission;
        emission.rateOverTime = dropsPerSecond * rain;

        // no drops under the roof: the ones that got in are gone. Cheaper than letting every drop hit the roof
        int n = drops.GetParticles(alive);
        bool changed = false;
        for (int i = 0; i < n; i++)
        {
            if (!shelter.Contains(alive[i].position) && !RainShelter.Covers(alive[i].position)) continue;
            alive[i].remainingLifetime = 0f;
            changed = true;
        }
        if (changed) drops.SetParticles(alive, n);
    }

    // ---------------------------------------------------------------- sound

    private AudioSource Loop(string label, AudioClip clip)
    {
        if (clip == null) return null;

        GameObject go = new GameObject(label);
        go.transform.SetParent(transform, false);
        AudioSource s = go.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = true;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.volume = 0f;
        s.time = Random.Range(0f, clip.length * 0.9f);
        s.Play();
        return s;
    }

    private void UpdateSound()
    {
        float v = rainVolume * rain * hush;
        if (outside != null) outside.volume = v * Mathf.Lerp(1f, 0.35f, indoor);
        // behind the walls the rain outside loses its hiss
        if (outsideWalls != null) outsideWalls.cutoffFrequency = Mathf.Lerp(22000f, 1200f, indoor);
        if (roof != null) roof.volume = v * indoor;
        if (glass != null) glass.volume = v * 0.5f * indoor;
    }

    // ---------------------------------------------------------------- lightning

    private void UpdateLightning(bool storm)
    {
        if (storm && Time.time >= nextStrike)
        {
            Strike();
            nextStrike = Time.time + Random.Range(everySeconds.x, everySeconds.y);
        }

        flash = 0f;
        if (flashTime >= 0f)
        {
            float t = Time.time - flashTime;
            flash = Mathf.Max(0f, flashShape.Evaluate(t)) * flashSize;
            float end = flashShape.length > 0 ? flashShape[flashShape.length - 1].time : 0.35f;
            if (t > end) flashTime = -1f;
        }

        if (throughWindow != null)
        {
            // its shadows only cost anything while it is on, a few frames a strike
            throughWindow.enabled = flash > 0.01f;
            throughWindow.intensity = windowFlash * flash;
        }

        if (lightning == null) return;
        lightning.enabled = flash > 0.01f;
        // inside, the flash only gets in through the windows (the light behind one of them does that), the rest
        // is a faint glow off the walls
        lightning.intensity = flashStrength * flash * Mathf.Lerp(1f, throughWindow != null ? 0.1f : 0.3f, indoor);
    }

    // a strike now, whatever the weather. For cutscenes and for trying it out
    public void StrikeNow()
    {
        Strike();
    }

    // the light goes behind a random window, high up and a few metres out, and shines down into the room
    private void AimThroughWindow()
    {
        if (throughWindow == null || windows == null || windows.Length == 0) return;
        Renderer pane = windows[Random.Range(0, windows.Length)];
        if (pane == null || !pane.gameObject.activeInHierarchy) return;
        Bounds b = pane.bounds;
        // the pane's thin side is the way through it, pointing away from the middle of the building
        Vector3 across = b.size.x < b.size.z ? Vector3.right : Vector3.forward;
        if (Vector3.Dot(b.center - shelter.center, across) < 0f) across = -across;
        Vector3 side = Vector3.Cross(Vector3.up, across);
        Vector3 from = b.center + across * Random.Range(3f, 4.5f) + Vector3.up * Random.Range(1.6f, 2.6f) + side * Random.Range(-1.2f, 1.2f);
        Vector3 floor = b.center - across * 2.2f + Vector3.down * b.center.y;
        throughWindow.transform.SetPositionAndRotation(from, Quaternion.LookRotation(floor - from, Vector3.up));
    }

    private void Strike()
    {
        // somewhere around, between 0.3 and 3.5 km away. Close strikes are brighter and louder
        float distance = Random.Range(300f, 3500f);
        float near = Mathf.InverseLerp(3500f, 300f, distance);
        flashTime = Time.time;
        flashSize = Mathf.Lerp(0.35f, 1f, near);
        AimThroughWindow();

        if (lightning != null)
        {
            float azimuth = Random.Range(0f, 360f);
            lightning.transform.rotation = Quaternion.Euler(Random.Range(40f, 70f), azimuth, 0f);
        }

        // the further away it struck the later the thunder, kept short enough that the two still belong together
        AudioClip[] set = distance < 1000f && thunderNear != null && thunderNear.Length > 0 ? thunderNear : thunderFar;
        AudioClip clip = set != null && set.Length > 0 ? set[Random.Range(0, set.Length)] : null;
        float delay = Mathf.Lerp(thunderDelay.x, thunderDelay.y, 1f - near) + Random.Range(-0.15f, 0.15f);
        StartCoroutine(Thunder(clip, Mathf.Max(0.2f, delay), thunderVolume * Mathf.Lerp(0.45f, 1f, near), near));
    }

    private System.Collections.IEnumerator Thunder(AudioClip clip, float delay, float volume, float near)
    {
        yield return new WaitForSeconds(delay);
        // the clap shakes the house: lamps swing, frames knock, dust comes down from the boards
        Thundered?.Invoke(near);
        if (clip == null) yield break;

        GameObject go = new GameObject("Thunder");
        go.transform.SetParent(transform, false);
        AudioSource s = go.AddComponent<AudioSource>();
        s.clip = clip;
        s.spatialBlend = 0f;
        s.pitch = Random.Range(0.9f, 1.05f);
        s.volume = volume * Mathf.Lerp(1f, 0.7f, indoor);
        if (indoor > 0.5f) go.AddComponent<AudioLowPassFilter>().cutoffFrequency = 2500f;
        s.Play();
        Destroy(go, clip.length / s.pitch + 0.2f);
    }
}
