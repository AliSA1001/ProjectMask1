using TMPro;
using UnityEngine;
using UnityEngine.UI;

// the screen over the cleaning bench: how clean it is, the time, the tools, and the tool as the cursor
public class CleaningUI : MinigameScreen
{
    [Header("Cleaning")]
    [SerializeField] private Image progressFill;
    [SerializeField] private TMP_Text progressText;
    [Tooltip("one per tool, in the same order as the settings")]
    [SerializeField] private Image[] toolIcons;
    [SerializeField] private TMP_Text[] toolLabels;
    [Tooltip("follows the mouse, shows the tool in hand")]
    [SerializeField] private Image cursor;

    // share = how far towards spotless (fills the bar), percent = the 10% step the price uses, worth = "x1.3"
    private int shownPercent = -1;
    private float pop;

    public void SetProgress(float share, int percent, string worth)
    {
        if (percent > shownPercent && shownPercent >= 0) pop = 1f;
        if (percent < shownPercent || shownPercent < 0) pop = 0f;
        shownPercent = percent;
        if (progressFill != null)
        {
            progressFill.fillAmount = Mathf.Clamp01(share);
            progressFill.color = Color.Lerp(new Color(0.62f, 0.5f, 0.3f), new Color(0.36f, 0.55f, 0.3f), Mathf.Clamp01(share));
        }
        if (progressText != null) progressText.text = percent + "% CLEAN    " + (worth ?? "").ToUpperInvariant();
    }

    public void SetTools(CleaningSettingsSO.Tool[] tools, int selected)
    {
        if (toolIcons == null) return;
        for (int i = 0; i < toolIcons.Length; i++)
        {
            bool has = tools != null && i < tools.Length && tools[i] != null;
            toolIcons[i].transform.parent.gameObject.SetActive(has);
            if (!has) continue;

            toolIcons[i].sprite = tools[i].icon;
            toolIcons[i].enabled = tools[i].icon != null;
            toolIcons[i].transform.parent.localScale = Vector3.one * (i == selected ? 1.12f : 0.92f);
            Image frame = toolIcons[i].transform.parent.GetComponent<Image>();
            if (frame != null) frame.color = i == selected ? Color.white : new Color(1f, 1f, 1f, 0.55f);

            if (toolLabels != null && i < toolLabels.Length && toolLabels[i] != null)
                toolLabels[i].text = (i + 1) + "  " + tools[i].displayName.ToUpperInvariant();
        }

        if (cursor != null && tools != null && selected < tools.Length)
        {
            cursor.sprite = tools[selected].icon;
            cursor.enabled = tools[selected].icon != null;
        }
    }

    public void MoveCursor(Vector2 screen, bool visible, bool scrubbing)
    {
        if (cursor == null) return;
        cursor.gameObject.SetActive(visible);
        cursor.rectTransform.position = screen;
        // a little wobble while scrubbing so it feels like elbow grease
        float wobble = scrubbing ? Mathf.Sin(Time.unscaledTime * 38f) * 6f : 0f;
        cursor.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -25f + wobble);
    }

    private void Update()
    {
        if (progressText == null) return;
        if (pop > 0f) pop = Mathf.Max(0f, pop - Time.unscaledDeltaTime * 3.5f);
        progressText.rectTransform.localScale = Vector3.one * (1f + 0.28f * pop * pop);
    }

    public override void Show(string title, string info, string hint)
    {
        shownPercent = -1;
        pop = 0f;
        base.Show(title, info, hint);
    }

    public override void Hide()
    {
        if (cursor != null) cursor.gameObject.SetActive(false);
        base.Hide();
    }
}
