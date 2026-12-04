using System.Collections.Generic;
using UnityEngine;

// plays the world's sound bed from AmbienceSounds: the outside loops fade from morning to day to evening to night
// with the clock, step inside the shop and they go quiet and muffled behind the walls while the room tone comes
// up. Odd sounds (crows, an owl, creaks, mice) turn up on their own timers. One in the scene
[AddComponentMenu("Shop/Ambience/Ambience Audio")]
public class AmbienceAudio : MonoBehaviour
{
    [Tooltip("Ambience sounds asset: the morning / day / evening / night loops, the room tone and the odd sounds. Silent (switches itself off) if empty")]
    [SerializeField] private AmbienceSoundsSO sounds;

    private AudioSource morning, day, evening, night, inside;
    private AudioLowPassFilter[] walls;
    private float indoor;
    private bool crowed;
    private float[] timers;

    private void Start()
    {
        if (sounds == null)
        {
            enabled = false;
            return;
        }

        // each outside loop on its own child, so each can have its own low pass for the walls
        morning = Loop("Morning", sounds.morning, true);
        day = Loop("Day", sounds.day, true);
        evening = Loop("Evening", sounds.evening, true);
        night = Loop("Night", sounds.night, true);
        inside = Loop("Inside", sounds.inside, false);

        List<AudioLowPassFilter> filters = new List<AudioLowPassFilter>();
        foreach (AudioSource s in new[] { morning, day, evening, night })
            if (s != null) filters.Add(s.GetComponent<AudioLowPassFilter>());
        walls = filters.ToArray();

        timers = new float[sounds.spots != null ? sounds.spots.Length : 0];
        for (int i = 0; i < timers.Length; i++)
            timers[i] = sounds.spots[i] != null ? Random.Range(sounds.spots[i].every.x * 0.3f, sounds.spots[i].every.y) : 999f;
    }

    private AudioSource Loop(string label, AudioClip clip, bool outside)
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

        if (outside)
        {
            AudioLowPassFilter lp = go.AddComponent<AudioLowPassFilter>();
            lp.cutoffFrequency = 22000f;
        }
        return s;
    }

    private void Update()
    {
        Camera cam = ViewCamera.Current;
        bool isInside = cam != null && ShopInterior.Contains(cam.transform.position);
        indoor = Mathf.MoveTowards(indoor, isInside ? 1f : 0f, Time.deltaTime * 1.5f);

        float hour = DayManager.instance != null ? DayManager.instance.Hour : 10f;
        DaySettingsSO day0 = DayManager.instance != null ? DayManager.instance.Settings : null;

        float m, d, e, n;
        Weights(hour, day0, out m, out d, out e, out n);

        float outside = sounds.outsideVolume * Mathf.Lerp(1f, sounds.outsideThroughWalls, indoor);
        Set(morning, m * outside);
        Set(day, d * outside);
        Set(evening, e * outside);
        Set(night, n * outside);
        Set(inside, sounds.insideVolume * indoor);

        float cutoff = Mathf.Lerp(22000f, sounds.wallCutoff, indoor);
        foreach (AudioLowPassFilter lp in walls)
            if (lp != null) lp.cutoffFrequency = cutoff;

        Spots(hour, day0, isInside, cam);
        Dawn(hour, isInside, cam);
    }

    // once a morning: one rooster, then another farther off answering it
    private void Dawn(float hour, bool isInside, Camera cam)
    {
        if (sounds.dawnCall == null) return;
        if (hour < sounds.dawnHour - 0.5f || hour > sounds.dawnHour + 2f)
        {
            crowed = false;
            return;
        }
        if (crowed || hour < sounds.dawnHour) return;
        crowed = true;

        Vector3 centre = cam != null ? cam.transform.position : transform.position;
        float volume = sounds.dawnVolume * (isInside ? sounds.outsideThroughWalls : 1f);
        Vector2 a = Random.insideUnitCircle.normalized;
        Sfx.PlayAt(sounds.dawnCall, centre + new Vector3(a.x, 0.1f, a.y) * 30f, volume, Random.Range(0.97f, 1.03f), 90f);
        Vector2 b = -a + Random.insideUnitCircle * 0.6f;
        Sfx.PlayAt(sounds.dawnCall, centre + new Vector3(b.x, 0.1f, b.y).normalized * 55f, volume * 0.55f, Random.Range(0.9f, 0.96f), 120f, Random.Range(2.5f, 4f));
    }

    private static void Set(AudioSource s, float volume)
    {
        if (s != null) s.volume = Mathf.Clamp01(volume);
    }

    // how much of each part of the day is playing, with soft fades at the borders
    private void Weights(float hour, DaySettingsSO s, out float m, out float d, out float e, out float n)
    {
        float morningStart = s != null ? s.morningStart : 6f;
        float dayStart = s != null ? s.dayStart : 10f;
        float eveningStart = s != null ? s.eveningStart : 17f;
        float nightStart = s != null ? s.nightStart : 20f;
        float f = Mathf.Max(0.05f, sounds.crossfadeHours);

        m = Window(hour, morningStart, dayStart, f);
        d = Window(hour, dayStart, eveningStart, f);
        e = Window(hour, eveningStart, nightStart, f);
        n = Mathf.Max(Window(hour, nightStart, 24f + morningStart, f), Window(hour + 24f, nightStart, 24f + morningStart, f));

        float sum = m + d + e + n;
        if (sum <= 0.001f) return;
        m /= sum; d /= sum; e /= sum; n /= sum;
    }

    // 1 inside [from, to], fading over `fade` hours on both edges
    private static float Window(float hour, float from, float to, float fade)
    {
        float up = Mathf.Clamp01((hour - from) / fade + 0.5f);
        float down = Mathf.Clamp01((to - hour) / fade + 0.5f);
        return Mathf.Min(up, down);
    }

    private void Spots(float hour, DaySettingsSO s, bool isInside, Camera cam)
    {
        if (sounds.spots == null) return;
        DayPhase phase = s != null ? s.GetPhase(hour) : DayPhase.Day;

        for (int i = 0; i < sounds.spots.Length; i++)
        {
            AmbienceSoundsSO.Spot spot = sounds.spots[i];
            if (spot == null) continue;

            timers[i] -= Time.deltaTime;
            if (timers[i] > 0f) continue;
            timers[i] = Random.Range(spot.every.x, Mathf.Max(spot.every.x, spot.every.y));

            if (!Allowed(spot, phase, isInside)) continue;
            if (spot.onlyWhenDirtierThan > 0f && MessSpot.Dirtiness < spot.onlyWhenDirtierThan) continue;

            AudioClip clip = Sfx.Pick(spot.clips);
            if (clip == null) continue;

            Vector3 at;
            if (spot.fromInsideTheShop)
            {
                if (!ShopInterior.RandomFloorPoint(out at)) continue;
            }
            else
            {
                Vector3 centre = cam != null ? cam.transform.position : transform.position;
                Vector2 ring = Random.insideUnitCircle.normalized * spot.distance * Random.Range(0.7f, 1.2f);
                at = centre + new Vector3(ring.x, Random.Range(2f, 8f), ring.y);
            }

            // outside sounds heard from indoors come through the walls
            float volume = spot.volume;
            if (!spot.fromInsideTheShop && isInside) volume *= sounds.outsideThroughWalls;
            Sfx.PlayAt(clip, at, volume, Random.Range(0.94f, 1.06f), spot.distance * 2.5f);
        }
    }

    private static bool Allowed(AmbienceSoundsSO.Spot spot, DayPhase phase, bool isInside)
    {
        if (isInside && !spot.whenInside) return false;
        if (!isInside && !spot.whenOutside) return false;
        switch (phase)
        {
            case DayPhase.Morning: return spot.morning;
            case DayPhase.Day: return spot.day;
            case DayPhase.Evening: return spot.evening;
            default: return spot.night;
        }
    }
}
