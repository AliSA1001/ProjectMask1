using TMPro;
using UnityEngine;
using UnityEngine.UI;

// the screen over the cleaning bench: how clean it is, the time, the tools, and the tool as the cursor
[AddComponentMenu("Shop/Minigames/Cleaning UI")]
public class CleaningUI : MinigameScreen
{
    [Header("Cleaning")]
    [Tooltip("Filled image that shows how close the item is to spotless")]
    [SerializeField] private Image progressFill;
    [Tooltip("Text that shows the clean percent and what it does to the price, e.g. \"30% CLEAN  X1.3\"")]
    [SerializeField] private TMP_Text progressText;
    [Tooltip("one per tool, in the same order as the settings")]
    [SerializeField] private Image[] toolIcons;
    [Tooltip("One per tool, same order as Tool Icons: the tool's key number and name")]
    [SerializeField] private TMP_Text[] toolLabels;
    [Tooltip("follows the mouse, shows the tool in hand")]
    [SerializeField] private Image cursor;
    [Tooltip("what the tool in hand is for, under the tool column")]
    [SerializeField] private TMP_Text toolTip;
    [Tooltip("a thin ring on the item: the patch the tool works on, or where the spray lands")]
    [SerializeField] private Image footprint;

    [Header("Help card (first time at the bench, H any time)")]
    [Tooltip("The whole help card, shown and hidden as one")]
    [SerializeField] private GameObject helpRoot;
    [Tooltip("One per tool: the tool's picture on the help card. Its parent row is hidden when there is no tool for it")]
    [SerializeField] private Image[] helpIcons;
    [Tooltip("One per tool, same order as Help Icons: the tool's key number and name")]
    [SerializeField] private TMP_Text[] helpNames;
    [Tooltip("One per tool, same order as Help Icons: what the tool is for")]
    [SerializeField] private TMP_Text[] helpTexts;

    public bool HelpOpen => helpRoot != null && helpRoot.activeSelf;

    public void ShowHelp(CleaningSettingsSO.Tool[] tools)
    {
        if (helpRoot == null) return;
        helpRoot.SetActive(true);
        for (int i = 0; helpIcons != null && i < helpIcons.Length; i++)
        {
            bool has = tools != null && i < tools.Length && tools[i] != null;
            helpIcons[i].transform.parent.gameObject.SetActive(has);
            if (!has) continue;
            helpIcons[i].sprite = tools[i].icon;
            helpIcons[i].enabled = tools[i].icon != null;
            if (helpNames != null && i < helpNames.Length) helpNames[i].text = (i + 1) + "  " + tools[i].displayName.ToUpperInvariant();
            if (helpTexts != null && i < helpTexts.Length) helpTexts[i].text = tools[i].tip;
        }
    }

    public void HideHelp()
    {
        if (helpRoot != null) helpRoot.SetActive(false);
    }

    // screen = the aim in pixels, radius in pixels
    public void SetFootprint(Vector2 screen, float radius, bool visible)
    {
        if (footprint == null) return;
        bool show = visible && radius > 2f;
        if (footprint.gameObject.activeSelf != show) footprint.gameObject.SetActive(show);
        if (!show) return;
        Canvas c = footprint.canvas;
        float scale = c != null ? c.scaleFactor : 1f;
        footprint.rectTransform.position = screen;
        footprint.rectTransform.sizeDelta = Vector2.one * (radius * 2f / Mathf.Max(0.01f, scale));
    }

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
        if (toolTip != null) toolTip.text = tools != null && selected < tools.Length && tools[selected] != null ? tools[selected].tip : "";

        if (cursor != null && tools != null && selected < tools.Length)
        {
            cursor.sprite = tools[selected].icon;
            cursor.enabled = tools[selected].icon != null;
        }
    }

    // offset: the spray bottle is held back from where it aims, the brush and rag sit right on it.
    // lean: degrees the tool tips into the stroke; effort 0..1: how hard it is being worked (it presses down)
    public void MoveCursor(Vector2 screen, bool visible, bool scrubbing, Vector2 offset = default, float lean = 0f, float effort = 0f)
    {
        if (cursor == null) return;
        cursor.gameObject.SetActive(visible);
        bool held = offset.sqrMagnitude > 1f;
        // the bottle kicks a little with each spritz; a brush or rag tips into the way it is pushed and squashes
        // down onto the surface the harder it is worked
        float wobble = scrubbing && held ? Mathf.Sin(Time.unscaledTime * 18f) * 2.5f : 0f;
        cursorLean = Mathf.Lerp(cursorLean, held ? 0f : lean, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f));
        float press = scrubbing && !held ? effort : 0f;
        cursor.rectTransform.position = screen + offset + new Vector2(0f, -4f * press);
        cursor.rectTransform.localRotation = Quaternion.Euler(0f, 0f, (held ? 12f : -25f) + wobble + cursorLean);
        cursor.rectTransform.localScale = new Vector3(1f + 0.06f * press, 1f - 0.08f * press, 1f);
    }

    private float cursorLean;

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
        HideHelp();
        if (footprint != null) footprint.gameObject.SetActive(false);
        if (cursor != null) cursor.gameObject.SetActive(false);
        base.Hide();
    }
}
