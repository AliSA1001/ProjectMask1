using System.Collections.Generic;
using UnityEngine;

// keeps the shop from staying clean forever: every new day dust settles again and cobwebs come back,
// and customers walking in now and then leave mud or leaves by the door. One in the scene
[AddComponentMenu("Shop/Mess/Mess Keeper")]
[DisallowMultipleComponent]
public class MessKeeper : MonoBehaviour
{
    public static MessKeeper instance { get; private set; }

    [Tooltip("Mess settings asset: how much dirt comes back each new day and how often customers bring mud in. Nothing gets dirty again if empty")]
    [SerializeField] private MessSettingsSO settings;

    private readonly List<MessSpot> picks = new List<MessSpot>();

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(this);
            return;
        }
        instance = this;
    }

    private void Start()
    {
        if (DayManager.instance != null) DayManager.instance.OnDayChanged += NewDay;
    }

    private void OnDestroy()
    {
        if (DayManager.instance != null) DayManager.instance.OnDayChanged -= NewDay;
        if (instance == this) instance = null;
    }

    private void NewDay(int day)
    {
        if (settings == null) return;

        foreach (MessSpot spot in MessSpot.All)
        {
            if (!spot.Regrows) continue;
            MessSettingsSO.Kind kind = settings.Get(spot.Kind);
            if (kind == null) continue;
            spot.AddDirt(Random.Range(kind.regrowPerDay.x, kind.regrowPerDay.y));
        }
    }

    // somebody came through the door
    public static void Traffic()
    {
        if (instance == null || instance.settings == null) return;
        if (Random.value > instance.settings.trafficChance) return;

        instance.picks.Clear();
        foreach (MessSpot spot in MessSpot.All)
            if (spot.Traffic && spot.Dirt < 1f) instance.picks.Add(spot);
        if (instance.picks.Count == 0) return;

        instance.picks[Random.Range(0, instance.picks.Count)].AddDirt(instance.settings.trafficAmount);
    }

    // new boards, new walls or new panes: whatever dirt was on that surface inside the area goes with the old one
    public static void Clear(Bounds area, MessSurface surface)
    {
        if (surface == MessSurface.None) return;

        foreach (MessSpot spot in MessSpot.All)
        {
            if (spot.Surface != surface || spot.IsClean) continue;
            if (!area.Contains(spot.transform.position)) continue;
            spot.SetDirt(0f);
            WorldFx.Dust(spot.transform.position, new Color(0.6f, 0.55f, 0.48f, 0.5f), 6, 0.3f, 0.3f);
        }
    }
}
