using System;
using UnityEngine;
using Yarn.Unity;

public sealed class ShopHours : MonoBehaviour, IShopPersistent
{
    [SerializeField] private DialogueRunner dialogue;
    [SerializeField, Min(30f)] private float dayLengthSeconds = 240f;
    [SerializeField, Range(0f, 23f)] private float openingHour = 8f;
    [SerializeField, Range(1f, 24f)] private float closingHour = 17f;

    private bool wasTalking;

    public event Action<ShopHours> DayStarted;
    public event Action<ShopHours> Opened;
    public event Action<ShopHours> Closing;
    public event Action<ShopHours> Closed;

    public int Day { get; private set; }
    public float Hour { get; private set; }
    public bool IsOpen { get; private set; }
    public bool IsDayOver => Hour >= closingHour;
    public float Progress => Mathf.InverseLerp(openingHour, closingHour, Hour);
    public float Now => Day * 24f + Hour;
    public float Tomorrow => (Day + 1) * 24f + openingHour;

    private void Awake() => Hour = openingHour;

    private void Update()
    {
        if (!IsOpen || ShopStationPause.Active) return;

        Hour = Mathf.Min(closingHour, Hour + Time.deltaTime * (closingHour - openingHour) / dayLengthSeconds);
        bool talking = dialogue.IsDialogueRunning;
        if (IsDayOver && !talking && !wasTalking) Close();
        wasTalking = talking;
    }

    public void Open()
    {
        if (IsOpen) return;

        if (IsDayOver)
        {
            Day++;
            Hour = openingHour;
            DayStarted?.Invoke(this);
        }

        IsOpen = true;
        Opened?.Invoke(this);
    }

    public void Close()
    {
        if (!IsOpen) return;

        IsOpen = false;
        Closing?.Invoke(this);
        Closed?.Invoke(this);
    }

    public void Capture(ShopSnapshot snapshot)
    {
        snapshot.Day = Day;
        snapshot.Hour = Hour;
    }

    public void Restore(ShopSnapshot snapshot)
    {
        Day = snapshot.Day;
        Hour = snapshot.Hour;
    }
}
