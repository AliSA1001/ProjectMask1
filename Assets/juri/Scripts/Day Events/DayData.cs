using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Day", menuName = "Days/Day")]
public class DayData : ScriptableObject
{
    [Min(1)] public int dayNumber = 1;

    [Header("Time")]
    [Min(0)] public float morningLength;
    public bool clockRuns = true;

    [Header("Scenes")]
    public string morningScene;
    public string nightScene;
    public bool skipNight;

    [Header("Rules")]
    public bool noTalking;
    public List<string> disabledThings = new List<string>();

    [Header("Events")]
    public List<DayEvent> events = new List<DayEvent>();
}