using System.Collections.Generic;
using UnityEngine;
using Yarn.Unity;


public class HUDFader : MonoBehaviour
{
    [Tooltip("The HUD pieces to hide: the bars, the wheel, the clock, the quest box, the crosshair, the prompt")]
    [SerializeField] private GameObject[] parts = new GameObject[0];

    [Header("Hide during")]
    [SerializeField] private bool dialogue = true;
    [SerializeField] private bool journal = true;
    [SerializeField] private bool cutscenes = true;
    [SerializeField] private bool dayTransition = true;
    [SerializeField] private bool pauseMenu = true;
    [Tooltip("Also hide while any of these is showing, like the inventory")]
    [SerializeField] private GameObject[] whileShowing = new GameObject[0];

    [SerializeField, Min(0.01f)] private float fadeTime = 0.2f;

    private CanvasGroup[] groups = new CanvasGroup[0];
    private DialogueRunner runner;
    private float nextSearch;
    private float shown = 1f;

    private void Awake()
    {
        List<CanvasGroup> found = new List<CanvasGroup>();
        foreach (GameObject part in parts)
        {
            if (part != null && part != gameObject) found.Add(GroupOn(part));
        }
        if (found.Count == 0) Debug.LogWarning("HUDFader: Parts is empty, there is nothing to hide");
        groups = found.ToArray();
    }

    private void OnDisable()
    {
        shown = 1f;
        Apply();
    }

    private void Update()
    {
        float target = ShouldHide() ? 0f : 1f;
        if (Mathf.Approximately(shown, target)) return;
        shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime / fadeTime);
        Apply();
    }

    private void Apply()
    {
        foreach (CanvasGroup group in groups)
        {
            if (group == null) continue;
            group.alpha = shown;
            group.blocksRaycasts = shown > 0.5f;
        }
    }

    private bool ShouldHide()
    {
        if (pauseMenu && PauseMenu.IsOpen) return true;
        if (journal && QuestJournal.IsOpen) return true;
        if (cutscenes && EventCutscene.IsAnyPlaying) return true;
        if (dayTransition && DayTransition.Instance != null && DayTransition.Instance.IsPlaying) return true;

        foreach (GameObject thing in whileShowing)
        {
            if (thing != null && thing.activeInHierarchy) return true;
        }

        if (dialogue)
        {
            if (runner == null && Time.unscaledTime >= nextSearch)
            {
                runner = FindFirstObjectByType<DialogueRunner>();
                nextSearch = Time.unscaledTime + 1f;
            }
            if (runner != null && runner.IsDialogueRunning) return true;
        }
        return false;
    }

    private static CanvasGroup GroupOn(GameObject target)
    {
        CanvasGroup group = target.GetComponent<CanvasGroup>();
        if (group == null) group = target.AddComponent<CanvasGroup>();
        return group;
    }
}