using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Yarn.Unity;

public class QuestJournal : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    [Header("Timing")]
    [SerializeField, Min(0.05f)] private float openTime = 0.25f;
    [SerializeField, Min(0.1f)] private float flipTime = 0.5f;

    [Header("Tabs")]
    [SerializeField] private float tabSlide = 70f;
    [SerializeField, Min(1f)] private float tabSpeed = 14f;
    [SerializeField] private Color tabIdle = new Color(0.78f, 0.78f, 0.78f);

    [Header("Page turn")]
    [SerializeField, Range(0f, 0.2f)] private float pageLift = 0.04f;
    [SerializeField] private Color pageShade = new Color(0.6f, 0.55f, 0.5f);

    [Header("Ink")]
    [SerializeField] private Color softInk = new Color(0.42f, 0.33f, 0.25f);
    [SerializeField] private Color redInk = new Color(0.55f, 0.1f, 0.06f);
    [SerializeField] private Color greenInk = new Color(0.22f, 0.36f, 0.2f);
    [SerializeField] private string emptyText = "Nothing written here yet.";

    private static readonly string[] TabNames = { "Story", "People", "World", "Done" };
    private static readonly QuestType[] TabTypes = { QuestType.Story, QuestType.Character, QuestType.World };

    private CanvasGroup group;
    private RectTransform book;
    private readonly RectTransform[] tabs = new RectTransform[4];
    private readonly Image[] tabImages = new Image[4];
    private readonly float[] tabHomeX = new float[4];
    private RectTransform sheetLeft, sheetRight, flipLeft, flipRight;
    private readonly List<QuestData> known = new List<QuestData>();
    private readonly List<QuestData> shown = new List<QuestData>();
    private int tab;
    private int spread;
    private bool open;
    private bool ready;
    private bool clockPaused;
    private float oldTimeScale = 1f;
    private CursorLockMode oldLock;
    private bool oldCursorVisible;
    private DialogueRunner runner;
    private Coroutine fading;
    private Coroutine flipping;

    public int Tab => tab;
    public int Spread => spread;
    public bool IsTurning => flipping != null;

    private int LastSpread => Mathf.Max(0, (shown.Count - 1) / 2);

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();

        book = Part("Book");
        sheetLeft = Part("Book/Sheet Left");
        sheetRight = Part("Book/Sheet Right");
        ready = book != null && sheetLeft != null && sheetRight != null;

        for (int i = 0; i < tabs.Length; i++)
        {
            tabs[i] = Part("Book/Tabs/Tab " + TabNames[i]);
            if (tabs[i] == null) { ready = false; continue; }
            tabImages[i] = tabs[i].GetComponent<Image>();
            tabHomeX[i] = tabs[i].anchoredPosition.x;
            TMP_Text label = tabs[i].GetComponentInChildren<TMP_Text>();
            if (label != null) label.text = TabNames[i];
            int index = i;
            MakeButton(tabs[i]).onClick.AddListener(() => SelectTab(index));
        }

        if (ready)
        {
            flipRight = MakeFlipper(sheetRight, "Flip Right", new Vector2(0f, 0.5f));
            flipLeft = MakeFlipper(sheetLeft, "Flip Left", new Vector2(1f, 0.5f));
            MakeButton(sheetLeft).onClick.AddListener(() => TurnPage(-1));
            MakeButton(sheetRight).onClick.AddListener(() => TurnPage(1));
            SlideTabs(1f);
        }

        group.blocksRaycasts = false;
        group.interactable = false;
        SetShown(0f);
    }

    private void Start()
    {
        runner = FindFirstObjectByType<DialogueRunner>();
        if (QuestManager.Instance != null) QuestManager.Instance.OnQuestStatusChanged += OnQuestChanged;
    }

    private void OnDestroy()
    {
        if (QuestManager.Instance != null) QuestManager.Instance.OnQuestStatusChanged -= OnQuestChanged;
    }

    private void OnQuestChanged(QuestData quest, QuestStatus status)
    {
        if (quest != null && !known.Contains(quest)) known.Add(quest);
        if (open && flipping == null) ShowSpread();
    }

    private void OnDisable()
    {
        if (open) Close();
        StopFlip();
        if (fading != null) { StopCoroutine(fading); fading = null; }
        SetShown(0f);
    }

    private void Update()
    {
        if (!ready) return;

        Keyboard keys = Keyboard.current;
        if (keys != null)
        {
            if (keys.jKey.wasPressedThisFrame)
            {
                if (open) Close(); else Open();
            }
            else if (open)
            {
                if (keys.escapeKey.wasPressedThisFrame) Close();
                else if (keys.dKey.wasPressedThisFrame || keys.rightArrowKey.wasPressedThisFrame) TurnPage(1);
                else if (keys.aKey.wasPressedThisFrame || keys.leftArrowKey.wasPressedThisFrame) TurnPage(-1);
                else if (keys.sKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame) SelectTab((tab + 1) % tabs.Length);
                else if (keys.wKey.wasPressedThisFrame || keys.upArrowKey.wasPressedThisFrame) SelectTab((tab + tabs.Length - 1) % tabs.Length);
            }
        }

        SlideTabs(1f - Mathf.Exp(-tabSpeed * Time.unscaledDeltaTime));
    }

    public void Open()
    {
        if (!ready || open || Blocked()) return;
        open = true;
        IsOpen = true;

        oldLock = Cursor.lockState;
        oldCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        oldTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        if (DayCycleManager.Instance != null && !clockPaused)
        {
            DayCycleManager.Instance.Pause();
            clockPaused = true;
        }

        Collect();
        ShowSpread();
        group.blocksRaycasts = true;
        group.interactable = true;
        Fade(1f);
        AudioManager.Play("BookOpen");
    }

    public void Close()
    {
        if (!open) return;
        open = false;
        IsOpen = false;
        StopFlip();

        Cursor.lockState = oldLock;
        Cursor.visible = oldCursorVisible;
        Time.timeScale = oldTimeScale;
        if (clockPaused)
        {
            clockPaused = false;
            if (DayCycleManager.Instance != null) DayCycleManager.Instance.Resume();
        }

        group.blocksRaycasts = false;
        group.interactable = false;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        Fade(0f);
        if (isActiveAndEnabled) AudioManager.Play("BookClose");
    }

    public void SelectTab(int index)
    {
        if (!open) return;
        StopFlip();
        int oldTab = tab;
        int oldSpread = spread;
        tab = Mathf.Clamp(index, 0, tabs.Length - 1);
        spread = 0;
        ShowSpread();
        if (tab != oldTab || oldSpread != 0) AudioManager.Play("PageTurn");
    }

    public void TurnPage(int direction)
    {
        if (!open || flipping != null || direction == 0) return;
        BuildShown();
        int next = Mathf.Clamp(spread + direction, 0, LastSpread);
        if (next == spread) return;
        flipping = StartCoroutine(Flip(direction > 0, next));
        AudioManager.Play("PageTurn");
    }

    private bool Blocked()
    {
        if (runner == null) runner = FindFirstObjectByType<DialogueRunner>();
        if (runner != null && runner.IsDialogueRunning) return true;
        if (EventCutscene.IsAnyPlaying) return true;
        if (DayTransition.Instance != null && DayTransition.Instance.IsPlaying) return true;
        return false;
    }

    private void Collect()
    {
        QuestManager quests = QuestManager.Instance;
        if (quests == null) return;

        List<QuestData> found = new List<QuestData>();
        foreach (QuestData quest in Resources.FindObjectsOfTypeAll<QuestData>())
        {
            if (quest == null || string.IsNullOrEmpty(quest.id) || known.Contains(quest)) continue;
            if (quests.GetStatus(quest.id) != QuestStatus.NotStarted) found.Add(quest);
        }
        found.Sort((a, b) => a.startDay != b.startDay ? a.startDay.CompareTo(b.startDay) : string.CompareOrdinal(a.id, b.id));
        known.AddRange(found);
    }

    private void BuildShown()
    {
        shown.Clear();
        QuestManager quests = QuestManager.Instance;
        if (quests == null) return;

        foreach (QuestData quest in known)
        {
            if (quest == null) continue;
            QuestStatus status = quests.GetStatus(quest.id);
            bool fits = tab == 3
                ? status == QuestStatus.Completed || status == QuestStatus.Failed
                : status == QuestStatus.Active && quest.type == TabTypes[tab];
            if (fits) shown.Add(quest);
        }
    }

    private void ShowSpread()
    {
        BuildShown();
        spread = Mathf.Clamp(spread, 0, LastSpread);
        FillPage(sheetLeft, spread * 2);
        FillPage(sheetRight, spread * 2 + 1);
    }

    private IEnumerator Flip(bool forward, int next)
    {
        RectTransform front = forward ? flipRight : flipLeft;
        RectTransform back = forward ? flipLeft : flipRight;
        FillPage(front, forward ? spread * 2 + 1 : spread * 2);
        FillPage(back, forward ? next * 2 : next * 2 + 1);
        FillPage(forward ? sheetRight : sheetLeft, forward ? next * 2 + 1 : next * 2);

        float half = flipTime * 0.5f;
        Bend(front, 1f);
        front.gameObject.SetActive(true);
        for (float t = 0f; t < half; t += Time.unscaledDeltaTime)
        {
            float k = t / half;
            Bend(front, 1f - k * k);
            yield return null;
        }
        front.gameObject.SetActive(false);

        Bend(back, 0f);
        back.gameObject.SetActive(true);
        for (float t = 0f; t < half; t += Time.unscaledDeltaTime)
        {
            float k = 1f - t / half;
            Bend(back, 1f - k * k);
            yield return null;
        }
        back.gameObject.SetActive(false);

        spread = next;
        flipping = null;
        ShowSpread();
    }

    private void StopFlip()
    {
        if (flipping == null) return;
        StopCoroutine(flipping);
        flipping = null;
        flipLeft.gameObject.SetActive(false);
        flipRight.gameObject.SetActive(false);
        ShowSpread();
    }

    private void Bend(RectTransform page, float amount)
    {
        page.localScale = new Vector3(amount, 1f + pageLift * (1f - amount), 1f);
        Image paper = page.GetComponent<Image>();
        if (paper != null) paper.color = Color.Lerp(pageShade, Color.white, amount);
    }

    private void SlideTabs(float k)
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            if (tabs[i] == null) continue;
            Vector2 position = tabs[i].anchoredPosition;
            position.x = Mathf.Lerp(position.x, tabHomeX[i] + (i == tab ? tabSlide : 0f), k);
            tabs[i].anchoredPosition = position;
            if (tabImages[i] != null) tabImages[i].color = Color.Lerp(tabImages[i].color, i == tab ? Color.white : tabIdle, k);
        }
    }

    private void Fade(float to)
    {
        if (fading != null) StopCoroutine(fading);
        fading = null;
        if (!isActiveAndEnabled) { SetShown(to); return; }
        fading = StartCoroutine(FadeRoutine(to));
    }

    private IEnumerator FadeRoutine(float to)
    {
        float from = group.alpha;
        for (float t = 0f; t < openTime; t += Time.unscaledDeltaTime)
        {
            SetShown(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / openTime)));
            yield return null;
        }
        SetShown(to);
        fading = null;
    }

    private void SetShown(float alpha)
    {
        group.alpha = alpha;
        if (book != null) book.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, alpha);
    }

    private void FillPage(RectTransform page, int index)
    {
        string title = "", details = "", number = "";
        if (index < shown.Count)
        {
            title = TitleOf(shown[index]);
            details = DetailsOf(shown[index]);
            number = (index + 1).ToString();
        }
        else if (index == 0)
        {
            title = TabNames[tab];
            details = "<i>" + emptyText + "</i>";
        }
        SetText(page, "Title", title);
        SetText(page, "Details", details);
        SetText(page, "Page Number", number);
    }

    private string TitleOf(QuestData quest)
    {
        string title = string.IsNullOrEmpty(quest.title) ? Pretty(quest.id) : quest.title;
        if (QuestManager.Instance.GetStatus(quest.id) == QuestStatus.Failed) title = "<s>" + title + "</s>";
        return title;
    }

    private string DetailsOf(QuestData quest)
    {
        QuestManager quests = QuestManager.Instance;
        QuestStatus status = quests.GetStatus(quest.id);
        StringBuilder text = new StringBuilder();

        if (!string.IsNullOrEmpty(quest.giver)) text.Append(Ink("Given by " + quest.giver, softInk)).Append("\n\n");
        if (!string.IsNullOrEmpty(quest.description)) text.Append(quest.description.Trim()).Append("\n\n");

        if (!string.IsNullOrEmpty(quest.requiredItem))
        {
            text.Append("<smallcaps>Bring</smallcaps>  ").Append(Pretty(quest.requiredItem));
            if (status == QuestStatus.Active)
            {
                int have = Mathf.Min(quests.GetItemCount(quest.requiredItem), quest.requiredAmount);
                text.Append("  ").Append(have).Append(" / ").Append(quest.requiredAmount);
            }
            else if (quest.requiredAmount > 1) text.Append(" x").Append(quest.requiredAmount);
            text.Append('\n');
        }

        if (status == QuestStatus.Active && quest.hasDeadline)
        {
            int left = quests.DaysLeft(quest.id);
            text.Append(Ink(left <= 1 ? "<smallcaps>Last day</smallcaps>" : "<smallcaps>" + left + " days left</smallcaps>", redInk)).Append('\n');
        }

        string reward = RewardOf(quest);
        if (reward.Length > 0) text.Append("<smallcaps>Reward</smallcaps>  ").Append(reward).Append('\n');

        if (status == QuestStatus.Completed) text.Append('\n').Append(Ink("<smallcaps>Done</smallcaps>", greenInk));
        else if (status == QuestStatus.Failed) text.Append('\n').Append(Ink("<smallcaps>Failed</smallcaps>", redInk));

        return text.ToString().TrimEnd();
    }

    private static string RewardOf(QuestData quest)
    {
        List<string> parts = new List<string>();
        if (quest.rewardGold > 0) parts.Add(quest.rewardGold + " gold");
        if (!string.IsNullOrEmpty(quest.rewardItem))
        {
            string item = Pretty(quest.rewardItem);
            parts.Add(quest.rewardItemAmount > 1 ? quest.rewardItemAmount + " " + item : item);
        }
        return string.Join(", ", parts);
    }

    private static string Pretty(string id)
    {
        string words = id.Trim().Replace('_', ' ').ToLowerInvariant();
        return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(words);
    }

    private static string Ink(string text, Color color)
    {
        return "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + text + "</color>";
    }

    private static void SetText(Transform page, string child, string text)
    {
        Transform found = page.Find(child);
        TMP_Text label = found != null ? found.GetComponent<TMP_Text>() : null;
        if (label != null) label.text = text;
    }

    private RectTransform Part(string path)
    {
        Transform found = transform.Find(path);
        if (found == null) Debug.LogWarning("QuestJournal: can't find '" + path + "' under " + name);
        return found as RectTransform;
    }

    private static RectTransform MakeFlipper(RectTransform sheet, string flipName, Vector2 pivot)
    {
        RectTransform flip = Instantiate(sheet, sheet.parent);
        flip.name = flipName;
        flip.SetSiblingIndex(sheet.GetSiblingIndex() + 1);
        Vector2 size = flip.rect.size;
        Vector2 shift = pivot - flip.pivot;
        flip.pivot = pivot;
        flip.anchoredPosition += new Vector2(shift.x * size.x, shift.y * size.y);
        flip.gameObject.SetActive(false);
        return flip;
    }

    private static Button MakeButton(Component target)
    {
        Button button = target.GetComponent<Button>();
        if (button == null) button = target.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        Navigation navigation = button.navigation;
        navigation.mode = Navigation.Mode.None;
        button.navigation = navigation;
        return button;
    }

    [ContextMenu("Test: start every quest")]
    private void TestStartEveryQuest()
    {
        if (QuestManager.Instance == null) return;
        foreach (QuestData quest in Resources.FindObjectsOfTypeAll<QuestData>())
        {
            if (!string.IsNullOrEmpty(quest.id)) QuestManager.Instance.StartQuest(quest.id);
        }
    }
}