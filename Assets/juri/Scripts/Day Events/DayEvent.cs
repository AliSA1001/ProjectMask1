using System;
using System.Collections.Generic;
using UnityEngine;

public enum EventStart
{
    MorningStart,
    NightStart,
    AtTime,
    WhenConditionsTrue,
    EnterPlace,
    PressThing
}

public enum EventConditionType
{
    QuestStatus,
    HasItem,
    EventDone,
    DialogueDone
}

public enum EventActionType
{
    PlayCutscene,
    Show,
    Hide,
    StartQuest,
    CompleteQuest,
    FailQuest,
    GiveItem,
    TakeItem,
    GiveGold,
    TakeGold,
    EndMorning,
    EndNight
}

[Serializable]
public class EventCondition
{
    public EventConditionType type;
    public string id;
    public QuestStatus questStatus = QuestStatus.Completed;
    [Min(1)] public int amount = 1;
}

[Serializable]
public class EventAction
{
    public EventActionType type;
    public string id;
    [Min(1)] public int amount = 1;
}

[Serializable]
public class DayEvent
{
    public string name;

    [Header("When")]
    public EventStart start;
    [Range(0, 23)] public int hour = 12;
    [Range(0, 59)] public int minute;
    public string spotId;
    public bool mustHappen;

    [Header("Only if")]
    public List<EventCondition> conditions = new List<EventCondition>();

    [Header("Do")]
    public List<EventAction> actions = new List<EventAction>();
}