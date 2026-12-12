using System.Collections;
using UnityEngine;

// the tall clock you can buy for the shop. Its hands follow the game clock, the pendulum swings, it ticks, and
// on the full hour it strikes (once per hour on the dial, 1 to 12)
[AddComponentMenu("Shop/Decor/Grandfather Clock")]
public class GrandfatherClock : MonoBehaviour
{
    [Header("Parts (set up by the Tools > Shop builders)")]
    [Tooltip("Child pendulum that swings. Optional")]
    [SerializeField] private Transform pendulum;
    [Tooltip("Child hour hand, follows the game clock")]
    [SerializeField] private Transform hourHand;
    [Tooltip("Child minute hand, follows the game clock")]
    [SerializeField] private Transform minuteHand;

    [Header("Motion")]
    [Tooltip("axis the hands and the pendulum turn around, in their parent's space (the dial's facing)")]
    [SerializeField] private Vector3 axis = Vector3.forward;
    [Tooltip("flip if the hands run backwards")]
    [SerializeField] private bool clockwise = true;
    [Tooltip("How far the pendulum swings to each side, in degrees")]
    [SerializeField] private float swingAngle = 6f;
    [Tooltip("seconds for one full swing there and back")]
    [SerializeField] private float swingPeriod = 2f;

    [Header("Sound")]
    [Tooltip("Ticking loop, plays all the time. Optional")]
    [SerializeField] private AudioClip tickLoop;
    [Tooltip("Ticking volume, 0..1. Only read when the game starts")]
    [Range(0f, 1f)] [SerializeField] private float tickVolume = 0.35f;
    [Tooltip("Chime played on the full hour, once per hour on the dial (3:00 = 3 strikes). No striking if empty")]
    [SerializeField] private AudioClip strike;
    [Tooltip("Chime volume, 0..1")]
    [Range(0f, 1f)] [SerializeField] private float strikeVolume = 0.55f;
    [Tooltip("Seconds between two strikes of the same hour")]
    [SerializeField, Min(0f)] private float strikeGap = 2.2f;

    private Quaternion pendulumRest, hourRest, minuteRest;
    private int lastHour = -1;
    private AudioSource tick;

    private void Awake()
    {
        if (pendulum != null) pendulumRest = pendulum.localRotation;
        if (hourHand != null) hourRest = hourHand.localRotation;
        if (minuteHand != null) minuteRest = minuteHand.localRotation;

        if (tickLoop != null)
        {
            tick = gameObject.AddComponent<AudioSource>();
            tick.clip = tickLoop;
            tick.loop = true;
            tick.spatialBlend = 1f;
            tick.rolloffMode = AudioRolloffMode.Linear;
            tick.minDistance = 0.6f;
            tick.maxDistance = 7f;
            tick.volume = tickVolume;
            tick.dopplerLevel = 0f;
            tick.Play();
        }
    }

    private void OnEnable()
    {
        if (tick != null && !tick.isPlaying) tick.Play();
        lastHour = -1;
    }

    private void Update()
    {
        if (pendulum != null)
            pendulum.localRotation = Quaternion.AngleAxis(Mathf.Sin(Time.time * Mathf.PI * 2f / swingPeriod) * swingAngle, axis) * pendulumRest;

        float hour = DayManager.instance != null ? DayManager.instance.Hour : 10f;
        float sign = clockwise ? -1f : 1f;
        if (hourHand != null) hourHand.localRotation = Quaternion.AngleAxis(sign * (hour % 12f) / 12f * 360f, axis) * hourRest;
        if (minuteHand != null) minuteHand.localRotation = Quaternion.AngleAxis(sign * (hour % 1f) * 360f, axis) * minuteRest;

        int whole = Mathf.FloorToInt(hour);
        if (lastHour >= 0 && whole != lastHour && strike != null) StartCoroutine(Strike(whole));
        lastHour = whole;
    }

    private IEnumerator Strike(int hour)
    {
        int times = hour % 12 == 0 ? 12 : hour % 12;
        for (int i = 0; i < times; i++)
        {
            Sfx.PlayAt(strike, transform.position + Vector3.up * 1.6f, strikeVolume, 1f, 22f);
            yield return new WaitForSeconds(strikeGap);
        }
    }
}
