using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// the parts every mini-game screen has: a title card, a hint line, a timer and the big result stamp.
// each mini-game's own screen builds on this. Every field is optional
[AddComponentMenu("Shop/Stations/Minigame Screen")]
public class MinigameScreen : MonoBehaviour
{
    [Header("Parts (set up by the Tools > Shop builders)")]
    [Tooltip("everything that shows while the game runs")]
    [SerializeField] protected GameObject root;
    [Tooltip("Text for the big title at the top (CLEANING, APPRAISAL, LOCKPICKING...)")]
    [SerializeField] protected TMP_Text titleText;
    [Tooltip("Text for the line under the title, usually the item's name")]
    [SerializeField] protected TMP_Text infoText;
    [Tooltip("Text for the controls line along the bottom")]
    [SerializeField] protected TMP_Text hintText;
    [Tooltip("Filled image for the time left. Its parent object is hidden when the game has no timer")]
    [SerializeField] protected Image timerFill;
    [Tooltip("Text that shows the seconds left")]
    [SerializeField] protected TMP_Text timerText;
    [Tooltip("the stamp that slams down at the end: CLEAN, CERTIFIED, OPEN...")]
    [SerializeField] protected TMP_Text resultText;

    private Coroutine stampRoutine;

    public bool IsShown => root != null && root.activeSelf;

    protected virtual void Awake()
    {
        if (root != null) root.SetActive(false);
    }

    public virtual void Show(string title, string info, string hint)
    {
        if (root != null) root.SetActive(true);
        Set(titleText, title);
        Set(infoText, info);
        Set(hintText, hint);
        if (resultText != null) resultText.gameObject.SetActive(false);
        SetTimer(-1f, 1f);
    }

    public virtual void Hide()
    {
        if (stampRoutine != null) StopCoroutine(stampRoutine);
        stampRoutine = null;
        if (root != null) root.SetActive(false);
    }

    public void SetInfo(string info) => Set(infoText, info);
    public void SetHint(string hint) => Set(hintText, hint);

    // left < 0 hides the timer
    public void SetTimer(float left, float total)
    {
        bool on = left >= 0f;
        if (timerFill != null)
        {
            timerFill.transform.parent.gameObject.SetActive(on);
            timerFill.fillAmount = on ? Mathf.Clamp01(left / Mathf.Max(0.01f, total)) : 0f;
            timerFill.color = left < total * 0.25f ? new Color(0.72f, 0.2f, 0.14f) : new Color(0.35f, 0.24f, 0.13f);
        }
        if (timerText != null)
        {
            timerText.gameObject.SetActive(on);
            if (on) timerText.text = Mathf.CeilToInt(Mathf.Max(0f, left)).ToString();
        }
    }

    // slams a word onto the screen: big, a bit crooked, settles in
    public void Stamp(string word, Color color)
    {
        if (resultText == null) return;
        if (stampRoutine != null) StopCoroutine(stampRoutine);
        stampRoutine = StartCoroutine(StampRoutine(word, color));
    }

    private IEnumerator StampRoutine(string word, Color color)
    {
        resultText.gameObject.SetActive(true);
        resultText.text = word;
        resultText.color = color;
        RectTransform rt = resultText.rectTransform;
        float angle = Random.Range(-9f, -4f);

        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.18f)
        {
            float k = 1f - (1f - t) * (1f - t);
            rt.localScale = Vector3.one * Mathf.Lerp(2.4f, 1f, k);
            rt.localRotation = Quaternion.Euler(0f, 0f, angle);
            Color c = color;
            c.a = Mathf.Lerp(0f, 1f, k);
            resultText.color = c;
            yield return null;
        }

        rt.localScale = Vector3.one;
        resultText.color = color;
        stampRoutine = null;
    }

    protected static void Set(TMP_Text text, string value)
    {
        if (text == null) return;
        text.gameObject.SetActive(!string.IsNullOrEmpty(value));
        text.text = value;
    }
}
