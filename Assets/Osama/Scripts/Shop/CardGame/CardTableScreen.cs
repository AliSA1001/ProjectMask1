using TMPro;
using UnityEngine;

// what is written over the card table: his subtitles, short notes, the page with the rules, and the keys along the
// bottom. The scores and candles are not here, they stand on the table
[AddComponentMenu("Shop/Cards/Card Table Screen")]
public class CardTableScreen : MinigameScreen
{
    [Header("Card table")]
    [Tooltip("What the opponent says")]
    [SerializeField] private TMP_Text subtitleText;
    [Tooltip("Dark strip behind the subtitle, hidden with it")]
    [SerializeField] private GameObject subtitleStrip;
    [Tooltip("Short notes: why a card cannot be played, what the lens shows")]
    [SerializeField] private TMP_Text noteText;
    [Tooltip("The page with the rules")]
    [SerializeField] private GameObject rulesPage;
    [Tooltip("The box that explains the card under the mouse. It grows downwards with its text")]
    [SerializeField] private RectTransform cardBox;
    [Tooltip("The text in that box")]
    [SerializeField] private TMP_Text cardText;

    public bool RulesOpen => rulesPage != null && rulesPage.activeSelf;

    private float noteUntil;
    private TMP_FontAsset boxFont;
    private Material boxLook;
    private HorizontalAlignmentOptions boxAlign;

    public override void Show(string title, string info, string hint)
    {
        base.Show(title, info, hint);
        Subtitle(null, null);
        Note(null);
        ShowRules(false);
        Info(null);
    }

    // explains the card under the mouse. null = hidden
    public void Info(string text)
    {
        if (cardBox == null || cardText == null) return;
        bool on = !string.IsNullOrEmpty(text);
        cardBox.gameObject.SetActive(on);
        if (!on) return;
        bool arabic = ArabicText.HasArabic(text) && CardRulesSO.Current != null && CardRulesSO.Current.arabicTextFont != null;
        if (arabic) text = ArabicText.RightToLeft(text);
        if (cardText.text != text)
        {
            Language(arabic);
            cardText.text = text;
            // the box grows with the text
            Vector2 margin = cardBox.sizeDelta - cardText.rectTransform.rect.size;
            float height = cardText.GetPreferredValues(text, cardText.rectTransform.rect.width, 0f).y;
            cardBox.sizeDelta = new Vector2(cardBox.sizeDelta.x, height + margin.y);
        }
    }

    // arabic is laid down from the right and stands on the right of the box
    private void Language(bool arabic)
    {
        if (boxFont == null)
        {
            boxFont = cardText.font;
            boxLook = cardText.fontSharedMaterial;
            boxAlign = cardText.horizontalAlignment;
        }
        if (arabic == cardText.isRightToLeftText) return;
        TMP_FontAsset font = arabic ? CardRulesSO.Current.arabicTextFont : boxFont;
        cardText.font = font;
        cardText.fontSharedMaterial = arabic ? TMP_MaterialManager.GetFallbackMaterial(boxLook, font.material) : boxLook;
        cardText.isRightToLeftText = arabic;
        cardText.horizontalAlignment = arabic ? HorizontalAlignmentOptions.Right : boxAlign;
    }

    public void Subtitle(string speaker, string line)
    {
        bool on = !string.IsNullOrEmpty(line);
        if (subtitleStrip != null) subtitleStrip.SetActive(on);
        Set(subtitleText, on ? "<color=#B9893F>" + speaker + "</color>   " + line : "");
    }

    // seconds 0 = stays until the next note
    public void Note(string text, float seconds = 0f)
    {
        Set(noteText, text);
        noteUntil = seconds > 0f ? Time.unscaledTime + seconds : float.MaxValue;
        if (noteText != null) noteText.alpha = 1f;
    }

    public void ShowRules(bool show)
    {
        if (rulesPage != null) rulesPage.SetActive(show);
    }

    public void HideStamp()
    {
        if (resultText != null) resultText.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (noteText == null || !noteText.gameObject.activeSelf) return;
        float left = noteUntil - Time.unscaledTime;
        if (left <= 0f) Set(noteText, "");
        else noteText.alpha = Mathf.Clamp01(left / 0.4f);
    }
}
