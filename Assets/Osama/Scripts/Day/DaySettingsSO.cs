using UnityEngine;

public enum DayPhase
{
    Morning,
    Day,
    Evening,
    Night
}

// all the numbers for the clock. One asset, referenced by the DayManager
[CreateAssetMenu(fileName = "DaySettings", menuName = "Shop/Shop World/Day Settings")]
public class DaySettingsSO : ScriptableObject
{
    [Header("Clock")]
    [Tooltip("Real seconds for one in-game hour. 60 = a full day takes 24 real minutes. Higher = slower days")]
    [Min(1f)] public float realSecondsPerHour = 60f;
    [Tooltip("The day number a new game starts on")]
    [Min(1)] public int startDay = 1;
    [Tooltip("Hour of the day (0..24) the clock shows when the game starts. 8 = 8:00 in the morning, 21 = 9 at night")]
    [Range(0f, 24f)] public float startHour = 21f;
    [Tooltip("Where the clock lands after sleeping through the night, hour of the day (0..24)")]
    [Range(0f, 24f)] public float wakeUpHour = 8f;

    [Header("When each phase starts (hour of the day). The day counter goes up at morningStart, not at midnight")]
    [Tooltip("Hour the night ends and the morning starts. The day counter goes up here and the shop opens again")]
    [Range(0f, 24f)] public float morningStart = 6f;
    [Tooltip("Hour the morning ends and the afternoon starts (HUD name, sky colour, ambience loop)")]
    [Range(0f, 24f)] public float dayStart = 10f;
    [Tooltip("Hour the evening starts (HUD name, sky colour, ambience loop)")]
    [Range(0f, 24f)] public float eveningStart = 17f;
    [Tooltip("Hour the night starts. The shop closes (no new customers) and the bed offers to sleep until morning")]
    [Range(0f, 24f)] public float nightStart = 20f;

    [Header("HUD sky colour per phase")]
    [Tooltip("Tint of the little sky window on the HUD clock in the morning")]
    public Color morningSky = new Color(0.95f, 0.75f, 0.55f);
    [Tooltip("Tint of the little sky window on the HUD clock in the afternoon")]
    public Color daySky = new Color(0.45f, 0.70f, 0.95f);
    [Tooltip("Tint of the little sky window on the HUD clock in the evening")]
    public Color eveningSky = new Color(0.85f, 0.45f, 0.35f);
    [Tooltip("Tint of the little sky window on the HUD clock at night")]
    public Color nightSky = new Color(0.08f, 0.10f, 0.20f);

    public DayPhase GetPhase(float hour)
    {
        if (hour >= nightStart || hour < morningStart) return DayPhase.Night;
        if (hour >= eveningStart) return DayPhase.Evening;
        if (hour >= dayStart) return DayPhase.Day;
        return DayPhase.Morning;
    }

    public Color GetSkyColor(DayPhase phase)
    {
        switch (phase)
        {
            case DayPhase.Morning: return morningSky;
            case DayPhase.Evening: return eveningSky;
            case DayPhase.Night: return nightSky;
            default: return daySky;
        }
    }

    // 0 at sunrise, 1 at nightfall. Negative while it's night
    public float GetDaylightProgress(float hour)
    {
        if (GetPhase(hour) == DayPhase.Night) return -1f;
        return Mathf.InverseLerp(morningStart, nightStart, hour);
    }

    // 0 at nightfall, 1 at sunrise. Negative while it's day
    public float GetNightProgress(float hour)
    {
        if (GetPhase(hour) != DayPhase.Night) return -1f;

        float nightLength = 24f - nightStart + morningStart;
        float sinceNightfall = hour >= nightStart ? hour - nightStart : hour + 24f - nightStart;
        return Mathf.Clamp01(sinceNightfall / nightLength);
    }
}
