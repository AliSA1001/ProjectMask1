using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Yarn.Unity;

public class DayEventManager : MonoBehaviour
{
    public static DayEventManager Instance { get; private set; }

    public bool IsPlaying { get; private set; }

    private DayData today;
    private int dayRun;
    private HashSet<DayEvent> started = new HashSet<DayEvent>();
    private HashSet<DayEvent> finished = new HashSet<DayEvent>();
    private Queue<DayEvent> queue = new Queue<DayEvent>();
    private HashSet<string> dialoguesDone = new HashSet<string>();
    private List<GameObject> disabledToday = new List<GameObject>();
    private DialogueRunner runner;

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
        SceneManager.sceneLoaded += OnSceneLoaded;
        FindDialogueRunner();

        if (DayCycleManager.Instance == null) return;

        DayCycleManager.Instance.OnMorningStarted += OnMorningStarted;
        DayCycleManager.Instance.OnNightStarted += OnNightStarted;
        OnMorningStarted(DayCycleManager.Instance.Day);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;

        if (DayCycleManager.Instance != null)
        {
            DayCycleManager.Instance.OnMorningStarted -= OnMorningStarted;
            DayCycleManager.Instance.OnNightStarted -= OnNightStarted;
        }
    }

    private void OnMorningStarted(int day)
    {
        dayRun++;
        EnableDisabledThings();

        today = DayCycleManager.Instance.Today;
        started.Clear();
        finished.Clear();
        queue.Clear();
        dialoguesDone.Clear();

        if (today != null) Debug.Log("Special day: " + today.name);

        DisableThingsForToday();
        Trigger(EventStart.MorningStart, null);
    }

    private void OnNightStarted(int day)
    {
        queue.Clear();
        Trigger(EventStart.NightStart, null);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        FindDialogueRunner();
        DisableThingsForToday();
    }

    private void Update()
    {
        DayCycleManager dayCycle = DayCycleManager.Instance;
        if (today == null || dayCycle == null) return;

        foreach (DayEvent dayEvent in today.events)
        {
            if (started.Contains(dayEvent)) continue;

            bool timeReached = dayEvent.start == EventStart.AtTime && dayCycle.IsMorning
                && dayCycle.CurrentHour >= dayEvent.hour + dayEvent.minute / 60f;
            bool waitingForConditions = dayEvent.start == EventStart.WhenConditionsTrue;

            if ((timeReached || waitingForConditions) && ConditionsMet(dayEvent)) Begin(dayEvent);
        }

        if (!IsPlaying && queue.Count > 0 && !dayCycle.IsPaused)
        {
            StartCoroutine(Play(queue.Dequeue()));
        }
    }

    public bool HasMustHappenLeft
    {
        get
        {
            if (today == null) return false;

            foreach (DayEvent dayEvent in today.events)
            {
                if (dayEvent.mustHappen && dayEvent.start != EventStart.NightStart && !finished.Contains(dayEvent)) return true;
            }
            return false;
        }
    }

    public bool IsWaitingFor(string spotId, EventStart how)
    {
        if (today == null) return false;

        foreach (DayEvent dayEvent in today.events)
        {
            if (started.Contains(dayEvent)) continue;
            if (dayEvent.start == how && dayEvent.spotId == spotId && ConditionsMet(dayEvent)) return true;
        }
        return false;
    }

    public void SpotUsed(string spotId, EventStart how)
    {
        Trigger(how, spotId);
    }

    private void Trigger(EventStart how, string spotId)
    {
        if (today == null) return;

        foreach (DayEvent dayEvent in today.events)
        {
            if (started.Contains(dayEvent) || dayEvent.start != how) continue;
            if (spotId != null && dayEvent.spotId != spotId) continue;
            if (ConditionsMet(dayEvent)) Begin(dayEvent);
        }
    }

    private void Begin(DayEvent dayEvent)
    {
        started.Add(dayEvent);
        queue.Enqueue(dayEvent);
    }

    private IEnumerator Play(DayEvent dayEvent)
    {
        IsPlaying = true;
        int run = dayRun;
        Debug.Log("Day event: " + dayEvent.name);

        if (DayCycleManager.Instance != null) DayCycleManager.Instance.Pause();

        foreach (EventAction action in dayEvent.actions)
        {
            if (action.type == EventActionType.PlayCutscene) yield return PlayCutscene(action.id);
            else DoAction(action);
        }

        if (run == dayRun) finished.Add(dayEvent);

        if (DayCycleManager.Instance != null) DayCycleManager.Instance.Resume();
        IsPlaying = false;
    }

    private IEnumerator PlayCutscene(string id)
    {
        EventTarget target = EventTarget.Find(id);
        if (target == null) yield break;

        EventCutscene cutscene = target.GetComponent<EventCutscene>();
        if (cutscene == null)
        {
            Debug.LogWarning("'" + id + "' has no EventCutscene on it", target);
            yield break;
        }

        cutscene.Play();
        while (cutscene != null && cutscene.IsPlaying) yield return null;
    }

    private void DoAction(EventAction action)
    {
        QuestManager quests = QuestManager.Instance;
        DayCycleManager dayCycle = DayCycleManager.Instance;
        int amount = Mathf.Max(1, action.amount);

        switch (action.type)
        {
            case EventActionType.Show:
                SetShown(action.id, true);
                break;
            case EventActionType.Hide:
                SetShown(action.id, false);
                break;
            case EventActionType.StartQuest:
                if (quests != null) quests.StartQuest(action.id);
                break;
            case EventActionType.CompleteQuest:
                if (quests != null) quests.CompleteQuest(action.id);
                break;
            case EventActionType.FailQuest:
                if (quests != null) quests.FailQuest(action.id);
                break;
            case EventActionType.GiveItem:
                if (quests != null) quests.AddItem(action.id, amount);
                break;
            case EventActionType.TakeItem:
                if (quests != null) quests.RemoveItem(action.id, amount);
                break;
            case EventActionType.GiveGold:
                Wallet.Add(amount);
                break;
            case EventActionType.TakeGold:
                Wallet.Take(amount);
                break;
            case EventActionType.EndMorning:
                if (dayCycle != null) dayCycle.EndMorning();
                break;
            case EventActionType.EndNight:
                if (dayCycle != null) dayCycle.EndNight();
                break;
        }
    }

    private bool ConditionsMet(DayEvent dayEvent)
    {
        foreach (EventCondition condition in dayEvent.conditions)
        {
            if (!IsTrue(condition)) return false;
        }
        return true;
    }

    private bool IsTrue(EventCondition condition)
    {
        QuestManager quests = QuestManager.Instance;

        switch (condition.type)
        {
            case EventConditionType.QuestStatus:
                return quests != null && quests.GetStatus(condition.id) == condition.questStatus;
            case EventConditionType.HasItem:
                return quests != null && quests.GetItemCount(condition.id) >= Mathf.Max(1, condition.amount);
            case EventConditionType.EventDone:
                foreach (DayEvent done in finished)
                {
                    if (done.name == condition.id) return true;
                }
                return false;
            case EventConditionType.DialogueDone:
                return dialoguesDone.Contains(condition.id);
        }
        return false;
    }

    private void SetShown(string id, bool show)
    {
        EventTarget target = EventTarget.Find(id);
        if (target != null) target.gameObject.SetActive(show);
    }

    private void DisableThingsForToday()
    {
        if (today == null) return;

        foreach (string id in today.disabledThings)
        {
            EventTarget target = EventTarget.Find(id, false);
            if (target == null || !target.gameObject.activeSelf) continue;

            target.gameObject.SetActive(false);
            disabledToday.Add(target.gameObject);
        }
    }

    private void EnableDisabledThings()
    {
        foreach (GameObject thing in disabledToday)
        {
            if (thing != null) thing.SetActive(true);
        }
        disabledToday.Clear();
    }

    private void FindDialogueRunner()
    {
        DialogueRunner found = FindFirstObjectByType<DialogueRunner>();
        if (found == runner) return;

        if (runner != null) runner.onNodeComplete.RemoveListener(OnNodeComplete);
        runner = found;
        if (runner != null) runner.onNodeComplete.AddListener(OnNodeComplete);
    }

    private void OnNodeComplete(string node)
    {
        dialoguesDone.Add(node);
    }
}