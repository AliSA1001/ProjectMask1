using UnityEngine;

[DefaultExecutionOrder(-99)]
public sealed class ShopDayLink : MonoBehaviour
{
    [SerializeField] private ShopHours hours;

    private bool wasRunning;

    private void Start()
    {
        wasRunning = DayManager.instance.RunClock;
        DayManager.instance.RunClock = false;
        LateUpdate();
    }

    private void OnDestroy()
    {
        if (DayManager.instance != null) DayManager.instance.RunClock = wasRunning;
    }

    private void LateUpdate()
    {
        DayManager day = DayManager.instance;
        DaySettingsSO settings = day.Settings;
        float shown = (day.Day - settings.startDay) * 24f + day.Hour + (day.Hour < settings.morningStart ? 24f : 0f);
        day.AdvanceHours(hours.Now - shown);
    }
}
