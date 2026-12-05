using System;
using System.Collections.Generic;
using UnityEngine;

public class DayCycleManager : MonoBehaviour
{
    public static DayCycleManager Instance { get; private set; }

    [Header("Morning")]
    [SerializeField] private float morningLength = 600f;
    [SerializeField] private int morningStartHour = 6;
    [SerializeField] private int morningEndHour = 18;

    [Header("Special Days")]
    [SerializeField] private List<DayData> specialDays = new List<DayData>();

    [Header("Talking")]
    [SerializeField] private float noTalkingLastSeconds = 120f;

    [Header("Testing")]
    [SerializeField] private float testSpeed = 1f;
    [SerializeField, Min(1)] private int testStartDay = 1;

    public int Day { get; private set; } = 1;
    public DayData Today { get; private set; }
    public bool IsNight { get; private set; }
    public bool IsMorning => !IsNight;
    public float MorningTimer { get; private set; }

    public float MorningLength
    {
        get
        {
            if (Today != null && Today.morningLength > 0f) return Today.morningLength;
            return Mathf.Max(1f, morningLength);
        }
    }

    public bool ClockRuns => Today == null || Today.clockRuns;

    public float CurrentHour => morningStartHour + Mathf.Clamp01(MorningTimer / MorningLength) * (morningEndHour - morningStartHour);

    public event Action<int> OnMorningStarted;
    public event Action<int> OnNightStarted;

    private int pauseCount;
    public bool IsPaused => pauseCount > 0;

    public bool IsTooLateToTalk => IsMorning && MorningLength - MorningTimer <= noTalkingLastSeconds;
    public bool CanTalkToCharacters => IsMorning && !IsTooLateToTalk && (Today == null || !Today.noTalking);

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
        Day = testStartDay;
        StartMorning();
    }

    private void Update()
    {
        if (IsNight || IsPaused || !ClockRuns) return;

        MorningTimer = Mathf.Min(MorningLength, MorningTimer + Time.deltaTime * testSpeed);
        if (MorningTimer < MorningLength) return;

        if (DayEventManager.Instance != null && DayEventManager.Instance.HasMustHappenLeft) return;

        EndMorning();
    }

    public void EndMorning()
    {
        if (IsNight) return;

        if (Today != null && Today.skipNight)
        {
            Day++;
            StartMorning();
            return;
        }

        IsNight = true;
        OnNightStarted?.Invoke(Day);
    }

    public void EndNight()
    {
        if (IsMorning) return;
        Day++;
        StartMorning();
    }

    private void StartMorning()
    {
        IsNight = false;
        MorningTimer = 0f;
        Today = FindSpecialDay(Day);
        OnMorningStarted?.Invoke(Day);
    }

    private DayData FindSpecialDay(int day)
    {
        foreach (DayData data in specialDays)
        {
            if (data != null && data.dayNumber == day) return data;
        }
        return null;
    }

    public void LoadDay(int day)
    {
        Day = day;
        StartMorning();
    }

    public void Pause()
    {
        pauseCount++;
    }

    public void Resume()
    {
        pauseCount = Mathf.Max(0, pauseCount - 1);
    }

    public string GetClockText()
    {
        if (IsNight) return "Night";

        float hours = CurrentHour;
        int hour = Mathf.FloorToInt(hours);
        int minute = Mathf.FloorToInt((hours - hour) * 60f);
        return hour.ToString("00") + ":" + minute.ToString("00");
    }

    [ContextMenu("End Morning")]
    private void TestEndMorning()
    {
        EndMorning();
    }

    [ContextMenu("End Night")]
    private void TestEndNight()
    {
        EndNight();
    }
}