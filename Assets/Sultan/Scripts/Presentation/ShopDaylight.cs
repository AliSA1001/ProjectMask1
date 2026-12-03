using System;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class ShopDaylight : MonoBehaviour
{
    private const float Morning = 0.08f;
    private const float Dusk = 0.8f;
    private const float Night = 0.93f;
    private static readonly int ExposureId = Shader.PropertyToID("_Exposure");
    private static readonly int TintId = Shader.PropertyToID("_SkyTint");

    [SerializeField] private ShopHours hours;
    [SerializeField] private Light sun;
    [SerializeField] private float sunYaw = 200f;
    [SerializeField, Range(5f, 85f)] private float noonPitch = 55f;
    [SerializeField, Range(5f, 85f)] private float moonPitch = 38f;
    [SerializeField] private Gradient sunColor = new Gradient();
    [SerializeField] private AnimationCurve sunIntensity = AnimationCurve.Linear(0f, 1f, 1f, 1f);
    [SerializeField] private Gradient skyAmbient = new Gradient();
    [SerializeField] private Gradient horizonAmbient = new Gradient();
    [SerializeField] private Gradient groundAmbient = new Gradient();
    [SerializeField] private Gradient skyTint = new Gradient();
    [SerializeField] private AnimationCurve skyExposure = AnimationCurve.Linear(0f, 1f, 1f, 1f);
    [SerializeField] private Light[] lamps = Array.Empty<Light>();
    [SerializeField] private AnimationCurve lampStrength = AnimationCurve.Linear(0f, 1f, 1f, 1f);
    [SerializeField, Min(0.05f)] private float blendDaysPerSecond = 0.25f;

    private float[] lampBase;
    private Material sky;
    private float shown;

    private void Awake()
    {
        lampBase = Array.ConvertAll(lamps, lamp => lamp.intensity);
        RenderSettings.skybox = sky = new Material(RenderSettings.skybox);
        RenderSettings.ambientMode = AmbientMode.Trilight;
    }

    private void Start() => shown = TimeOfDay();
    private void OnDestroy() => Destroy(sky);

    private void LateUpdate()
    {
        shown = Mathf.MoveTowards(shown, TimeOfDay(), blendDaysPerSecond * Time.deltaTime);
        Apply(shown - Mathf.Floor(shown));
    }

    private float TimeOfDay() => hours.Day + (hours.IsDayOver ? Night : Mathf.Lerp(Morning, Dusk, hours.Progress));

    private void Apply(float time)
    {
        bool lit = time < Night - 0.02f;
        float arc = Mathf.InverseLerp(0f, Night - 0.02f, time);
        float pitch = lit ? Mathf.Lerp(4f, noonPitch, Mathf.Sin(arc * Mathf.PI)) : moonPitch;
        float yaw = lit ? sunYaw + (arc - 0.5f) * 140f : sunYaw + 180f;
        sun.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        sun.color = sunColor.Evaluate(time);
        sun.intensity = sunIntensity.Evaluate(time);

        RenderSettings.ambientSkyColor = skyAmbient.Evaluate(time);
        RenderSettings.fogColor = RenderSettings.ambientEquatorColor = horizonAmbient.Evaluate(time);
        RenderSettings.ambientGroundColor = groundAmbient.Evaluate(time);
        sky.SetFloat(ExposureId, skyExposure.Evaluate(time));
        sky.SetColor(TintId, skyTint.Evaluate(time));

        float strength = lampStrength.Evaluate(time);
        for (int i = 0; i < lamps.Length; i++)
            lamps[i].intensity = lampBase[i] * strength;
    }
}
