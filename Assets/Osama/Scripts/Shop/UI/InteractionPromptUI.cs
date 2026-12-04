using TMPro;
using UnityEngine;
using UnityEngine.UI;

// shows the "[E] Pick up" text near the middle of the screen, and a ring that fills while a
// hold-to-clean spot is being worked on
[AddComponentMenu("Shop/UI/Interaction Prompt UI")]
public class InteractionPromptUI : MonoBehaviour
{
    [Header("Parts (set up by the Tools > Shop builders)")]
    [Tooltip("The player's PlayerInteraction this prompt listens to. Found automatically if empty")]
    [SerializeField] private PlayerInteraction interaction;
    [Tooltip("Shown while the player looks at something he can use. Empty = the prompt text object itself is toggled")]
    [SerializeField] private GameObject panel; // gets toggled, falls back to the text object
    [Tooltip("Text that shows the prompt, e.g. \"[E] Pick up\"")]
    [SerializeField] private TMP_Text promptText;
    [Header("Setup")]
    [Tooltip("Key name put in front of every action line: E shows as [E]. Only the text, it does not change the real key")]
    [SerializeField] private string keyHint = "E";

    [Header("Hold ring (optional)")]
    [Tooltip("a radial Filled image, shown while looking at something you hold the key on")]
    [SerializeField] private Image holdRing;
    [Tooltip("the faint full circle behind the fill")]
    [SerializeField] private Image holdRingBack;

    private void Start()
    {
        if (interaction == null) interaction = FindFirstObjectByType<PlayerInteraction>();
        if (interaction != null) interaction.OnTargetChanged += HandleTargetChanged;

        HandleTargetChanged(null, null);
    }

    private void OnDestroy()
    {
        if (interaction != null) interaction.OnTargetChanged -= HandleTargetChanged;
    }

    private void Update()
    {
        if (holdRing == null) return;

        float progress = -1f;
        if (interaction != null && interaction.Current is IHoldInteractable hold && !(hold is Component c && c == null) && hold.WantsHold)
            progress = hold.HoldProgress;

        bool show = progress >= 0f;
        if (holdRing.gameObject.activeSelf != show) holdRing.gameObject.SetActive(show);
        if (holdRingBack != null && holdRingBack.gameObject.activeSelf != show) holdRingBack.gameObject.SetActive(show);
        if (!show) return;

        // eases towards the real value so it does not jump in steps
        holdRing.fillAmount = Mathf.MoveTowards(holdRing.fillAmount, Mathf.Clamp01(progress), Time.deltaTime * 3f);
    }

    private void HandleTargetChanged(IInteractable target, string prompt)
    {
        bool show = !string.IsNullOrEmpty(prompt);

        GameObject toggle = panel != null ? panel : (promptText != null ? promptText.gameObject : null);
        if (toggle != null) toggle.SetActive(show);

        if (holdRing != null && target is IHoldInteractable h && !(h is Component c && c == null))
            holdRing.fillAmount = Mathf.Clamp01(h.HoldProgress);

        if (!show || promptText == null) return;

        // lines starting with '>' are actions, they get the key in front
        string[] lines = prompt.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].StartsWith(">"))
                lines[i] = $"[{keyHint}] " + lines[i].Substring(1);
        }
        promptText.text = string.Join("\n", lines);
    }
}
