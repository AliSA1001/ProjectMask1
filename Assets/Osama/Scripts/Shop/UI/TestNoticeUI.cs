using System.Collections;
using TMPro;
using UnityEngine;

// the "this is only a test" line that flashes in the player's face when the scene starts.
// It repeats a few times and gets a bit bigger every time. When the real game is ready, delete the object
[AddComponentMenu("Shop/UI/Test Notice UI")]
public class TestNoticeUI : MonoBehaviour
{
    [Header("Parts (set up by the Tools > Shop builders)")]
    [Tooltip("Text that flashes the message. Found automatically in the children if empty")]
    [SerializeField] private TMP_Text text;
    [Header("Message")]
    [Tooltip("The line that flashes on screen")]
    [SerializeField, TextArea] private string message = "This is only a test";
    [Tooltip("Tick for Arabic or other right to left text: the letters get joined up and the line runs right to left")]
    [SerializeField] private bool rightToLeft = true;

    [Header("When")]
    [Tooltip("Shows up when the player starts a round at this table. Empty = right when the scene starts")]
    [SerializeField] private CupGameTable table;
    [Tooltip("Only the first time, after that he has read it")]
    [SerializeField] private bool onlyOnce = true;

    [Header("Timing")]
    [Tooltip("Seconds to wait before the first flash")]
    [SerializeField, Min(0f)] private float startDelay = 0.4f;
    [Tooltip("How many times the line flashes")]
    [SerializeField, Min(1)] private int repeats = 4;
    [Tooltip("Seconds the line stays on screen on each flash")]
    [SerializeField, Min(0f)] private float onTime = 0.8f;
    [Tooltip("Seconds the line is hidden between two flashes")]
    [SerializeField, Min(0f)] private float offTime = 0.22f;

    [Header("Look")]
    [Tooltip("Colour of the text")]
    [SerializeField] private Color color = new Color(0.9f, 0.12f, 0.12f);
    [Tooltip("Font size of the first flash")]
    [SerializeField, Min(1f)] private float startSize = 46f;
    [Tooltip("How much bigger the font gets on every repeat, in font size points")]
    [SerializeField] private float sizeStep = 16f;

    private void Start()
    {
        if (text == null) text = GetComponentInChildren<TMP_Text>(true);
        if (text == null)
        {
            enabled = false;
            return;
        }

        // arabic has to be joined up by hand, TextMeshPro only flips the order
        text.text = rightToLeft ? ArabicText.Shape(message) : message;
        text.color = color;
        text.isRightToLeftText = rightToLeft;
        text.gameObject.SetActive(false);

        if (table != null) table.OnStateChanged += HandleGameState;
        else StartCoroutine(FlashRoutine());
    }

    private void OnDestroy()
    {
        if (table != null) table.OnStateChanged -= HandleGameState;
    }

    // the moment he puts his money down
    private void HandleGameState(CupGameState state)
    {
        if (state != CupGameState.Showing) return;

        if (onlyOnce) table.OnStateChanged -= HandleGameState;
        StartCoroutine(FlashRoutine());
    }

    private IEnumerator FlashRoutine()
    {
        yield return new WaitForSeconds(startDelay);

        for (int i = 0; i < repeats; i++)
        {
            text.fontSize = startSize + sizeStep * i;

            text.gameObject.SetActive(true);
            yield return new WaitForSeconds(onTime);

            text.gameObject.SetActive(false);
            yield return new WaitForSeconds(offTime);
        }
    }
}
