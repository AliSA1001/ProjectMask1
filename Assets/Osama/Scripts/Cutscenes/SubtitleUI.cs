using TMPro;
using UnityEngine;

// the subtitle box. The Subtitle track in the Timeline drives it, you don't call this yourself
[AddComponentMenu("Cutscenes/Subtitle UI")]
public class SubtitleUI : MonoBehaviour
{
    [Header("Parts (set up by Tools > Cutscenes > Add Cutscene UI To Scene)")]
    [Tooltip("Faded in and out to show or hide the subtitle box. Found automatically if empty")]
    [SerializeField] private CanvasGroup group;
    [Tooltip("Text that shows who is talking. Hidden when the line has no speaker")]
    [SerializeField] private TMP_Text speakerText;
    [Tooltip("Text that shows the spoken line")]
    [SerializeField] private TMP_Text bodyText;

    private void Awake()
    {
        if (group == null) group = GetComponent<CanvasGroup>();
        Hide();
    }

    // alpha lets the clip's ease in / out fade the box
    public void Show(string speaker, string text, float alpha)
    {
        if (speakerText != null)
        {
            bool hasSpeaker = !string.IsNullOrEmpty(speaker);
            speakerText.gameObject.SetActive(hasSpeaker);
            speakerText.text = speaker;
        }
        if (bodyText != null) bodyText.text = text;
        if (group != null) group.alpha = Mathf.Clamp01(alpha);
    }

    public void Hide()
    {
        if (group != null) group.alpha = 0f;
    }
}
