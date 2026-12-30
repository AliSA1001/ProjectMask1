using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class QuestTracker : MonoBehaviour
{
    [Header("Texts")]
    [SerializeField] private TMP_Text titleText;
    [Tooltip("Shows the first line of the quest's description")]
    [SerializeField] private TMP_Text objectiveText;
    [Tooltip("Optional. Shows the days left on quests with a deadline")]
    [SerializeField] private TMP_Text daysText;

    [Header("Words")]
    [SerializeField] private string completedWord = "Completed";
    [SerializeField] private string failedWord = "Failed";
    [SerializeField] private string lastDayWord = "Last day";
    [SerializeField] private string daysLeftWord = "days left";
    [SerializeField] private Color completedColor = new Color(0.85f, 0.75f, 0.5f);
    [SerializeField] private Color failedColor = new Color(0.75f, 0.25f, 0.2f);

    [Header("Timing")]
    [SerializeField, Min(0.01f)] private float fadeTime = 0.3f;
    [Tooltip("How long Completed or Failed stays before the next quest shows")]
    [SerializeField, Min(0f)] private float resultTime = 2.5f;

    [Header("When there is no quest")]
    [Tooltip("Shown when there is no quest. Leave both empty to hide the quest part instead")]
    [SerializeField] private string idleTitle = "Free Time";
    [SerializeField] private string idleObjective = "Explore the village.";

    [Header("Which quest")]
    [Tooltip("Story quests are shown before the others. If off, the newest quest is shown")]
    [SerializeField] private bool storyFirst = true;

    private readonly List<QuestData> active = new List<QuestData>();
    private CanvasGroup group;
    private QuestData shown;
    private QuestData target;
    private Color objectiveColor = Color.white;
    private Coroutine running;
    private bool showingResult;
    private int shownDay = -1;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
        if (objectiveText != null) objectiveColor = objectiveText.color;
    }

    private void Start()
    {
        QuestManager quests = QuestManager.Instance;
        if (quests != null)
        {
            quests.OnQuestStatusChanged += OnQuestChanged;
            CollectActive();
        }
        Refresh();
    }

    private void OnDestroy()
    {
        if (QuestManager.Instance != null) QuestManager.Instance.OnQuestStatusChanged -= OnQuestChanged;
    }

    private void OnDisable()
    {
        if (running != null) StopCoroutine(running);
        running = null;
        showingResult = false;
        shown = null;
        target = null;
        if (group != null) group.alpha = 0f;
    }

    private void OnEnable()
    {
        if (group != null) Refresh();
    }

    private void Update()
    {
        QuestManager quests = QuestManager.Instance;
        if (quests == null || showingResult || running != null) return;

       
        if (shown != null && quests.GetStatus(shown.id) != QuestStatus.Active)
        {
            active.RemoveAll(q => q == null || quests.GetStatus(q.id) != QuestStatus.Active);
            Refresh();
            return;
        }

        int day = DayCycleManager.Instance != null ? DayCycleManager.Instance.Day : 1;
        if (day != shownDay)
        {
            shownDay = day;
            ShowDays();
        }
    }

    private void OnQuestChanged(QuestData quest, QuestStatus status)
    {
        if (quest == null) return;

        if (status == QuestStatus.Active)
        {
            if (!active.Contains(quest)) active.Add(quest);
            Refresh();
            return;
        }

        active.Remove(quest);
        if (status != QuestStatus.Completed && status != QuestStatus.Failed) return;

        if (quest == shown && isActiveAndEnabled)
        {
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(ShowResult(status == QuestStatus.Completed));
        }
        else
        {
            Refresh();
        }
    }

    private void CollectActive()
    {
        QuestManager quests = QuestManager.Instance;
        List<QuestData> found = new List<QuestData>();
        foreach (QuestData quest in Resources.FindObjectsOfTypeAll<QuestData>())
        {
            if (quest == null || string.IsNullOrEmpty(quest.id) || active.Contains(quest)) continue;
            if (quests.GetStatus(quest.id) == QuestStatus.Active) found.Add(quest);
        }
        found.Sort((a, b) => a.startDay != b.startDay ? a.startDay.CompareTo(b.startDay) : string.CompareOrdinal(a.id, b.id));
        active.InsertRange(0, found);
    }

    private QuestData Pick()
    {
        if (active.Count == 0) return null;
        if (storyFirst)
        {
            foreach (QuestData quest in active)
            {
                if (quest.type == QuestType.Story) return quest;
            }
        }
        return active[active.Count - 1];
    }

    private void Refresh()
    {
        if (!isActiveAndEnabled || showingResult) return;

        QuestData next = Pick();
        if (running != null)
        {
            if (next == target) return;
            StopCoroutine(running);
        }
        else if (next == shown)
        {
            if (shown != null) Fill(shown);
            else if (HasIdle && group.alpha < 1f)
            {
                target = null;
                running = StartCoroutine(SwitchTo(null));
            }
            else if (HasIdle) FillIdle();
            return;
        }

        target = next;
        running = StartCoroutine(SwitchTo(next));
    }

    private IEnumerator SwitchTo(QuestData next)
    {
        yield return Fade(0f);
        shown = next;
        if (next != null) Fill(next);
        else if (HasIdle) FillIdle();
        if (next != null || HasIdle) yield return Fade(1f);
        running = null;
    }

    private IEnumerator ShowResult(bool completed)
    {
        showingResult = true;
        if (objectiveText != null)
        {
            objectiveText.text = completed ? completedWord : failedWord;
            objectiveText.color = completed ? completedColor : failedColor;
        }
        if (daysText != null) daysText.text = "";
        if (group.alpha < 1f) yield return Fade(1f);

        yield return new WaitForSecondsRealtime(resultTime);

        showingResult = false;
        running = null;
        Refresh();
    }

    private IEnumerator Fade(float goal)
    {
        while (!Mathf.Approximately(group.alpha, goal))
        {
            group.alpha = Mathf.MoveTowards(group.alpha, goal, Time.unscaledDeltaTime / fadeTime);
            yield return null;
        }
    }

    private void Fill(QuestData quest)
    {
        if (titleText != null) titleText.text = quest.title;
        if (objectiveText != null)
        {
            objectiveText.text = FirstLine(quest.description);
            objectiveText.color = objectiveColor;
        }
        ShowDays();
    }

    private bool HasIdle => !string.IsNullOrEmpty(idleTitle) || !string.IsNullOrEmpty(idleObjective);

    private void FillIdle()
    {
        if (titleText != null) titleText.text = idleTitle;
        if (objectiveText != null)
        {
            objectiveText.text = idleObjective;
            objectiveText.color = objectiveColor;
        }
        if (daysText != null) daysText.text = "";
    }

    private void ShowDays()
    {
        if (daysText == null || shown == null || showingResult || QuestManager.Instance == null) return;

        int days = QuestManager.Instance.DaysLeft(shown.id);
        if (days < 0) daysText.text = "";
        else if (days <= 1) daysText.text = lastDayWord;
        else daysText.text = days + " " + daysLeftWord;
    }

    private static string FirstLine(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        int end = text.IndexOf('\n');
        return (end >= 0 ? text.Substring(0, end) : text).Trim();
    }
}