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

    public void SetProgress(float clean, float needed)
    {
        if (progressFill != null)
        {
            progressFill.fillAmount = Mathf.Clamp01(clean);
            progressFill.color = clean >= needed ? new Color(0.36f, 0.55f, 0.3f) : new Color(0.62f, 0.5f, 0.3f);
        }
        if (progressText != null) progressText.text = Mathf.FloorToInt(Mathf.Clamp01(clean) * 100f) + "% CLEAN";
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

    public override void Hide()
    {
        if (cursor != null) cursor.gameObject.SetActive(false);
        base.Hide();
    }
}
