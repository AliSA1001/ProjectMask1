using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// the screen over the appraisal desk: the reference card, the notes of what the lens found, the lens itself
// and the two verdict buttons
[AddComponentMenu("Shop/Minigames/Appraisal UI")]
public class AppraisalUI : MinigameScreen
{
    [Header("Reference card")]
    [Tooltip("Picture of the real maker's mark the item should carry")]
    [SerializeField] private Image referenceImage;
    [Tooltip("Text for the maker's name on the card")]
    [SerializeField] private TMP_Text referenceName;
    [Tooltip("Text for the short note under the card on what the real mark looks like")]
    [SerializeField] private TMP_Text referenceNote;

    [Header("Notes (one slot per mark)")]
    [Tooltip("One per slot: the picture of a mark the lens found. Its parent object is the slot, hidden when the item has fewer marks")]
    [SerializeField] private Image[] noteImages;
    [Tooltip("One per slot, same order as Note Images: the mark's name, then REAL or FAKE after the call")]
    [SerializeField] private TMP_Text[] noteLabels;

    [Header("Lens")]
    [Tooltip("The lens circle that follows the mouse")]
    [SerializeField] private RectTransform lens;
    [Tooltip("The picture inside the lens that shows the zoomed view. Its width also sets how big the lens is when looking for marks")]
    [SerializeField] private RawImage lensView;

    [Header("Verdict")]
    [Tooltip("Button that calls the item genuine, same as the G key")]
    [SerializeField] private Button genuineButton;
    [Tooltip("Button that calls the item fake, same as the F key")]
    [SerializeField] private Button fakeButton;

    public event Action<bool> OnVerdict; // true = called it fake

    protected override void Awake()
    {
        base.Awake();
        // a mark's name can be longer than the space under its picture: shrink it rather than spill over the next
        if (noteLabels != null)
            foreach (TMP_Text label in noteLabels)
            {
                if (label == null) continue;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                // one size for every name, so MAKER'S MARK does not come out smaller than INITIALS
                label.fontSizeMax = Mathf.Min(label.fontSize, 17f);
                label.fontSizeMin = Mathf.Min(label.fontSize, 12f);
                label.enableAutoSizing = true;
            }
        if (genuineButton != null) genuineButton.onClick.AddListener(() => OnVerdict?.Invoke(false));
        if (fakeButton != null) fakeButton.onClick.AddListener(() => OnVerdict?.Invoke(true));
    }

    public void ShowReference(HallmarkSO hallmark)
    {
        if (referenceImage != null)
        {
            referenceImage.sprite = hallmark != null ? hallmark.genuine : null;
            referenceImage.enabled = referenceImage.sprite != null;
        }
        Set(referenceName, hallmark != null ? hallmark.DisplayName.ToUpperInvariant() : "");
        Set(referenceNote, hallmark != null ? hallmark.note : "");
    }

    public void ResetNotes(int count)
    {
        if (noteImages == null) return;
        for (int i = 0; i < noteImages.Length; i++)
        {
            bool used = i < count;
            noteImages[i].transform.parent.gameObject.SetActive(used);
            noteImages[i].enabled = false;
            if (noteLabels != null && i < noteLabels.Length && noteLabels[i] != null)
            {
                noteLabels[i].text = "?";
                noteLabels[i].color = new Color(0.42f, 0.33f, 0.24f);
            }
        }
    }

    // a mark the lens found: its picture in the slot and what it is under it (DATE LETTER, MAKER'S MARK, GLUE...)
    public void RevealNote(int index, Sprite mark, string markName = "")
    {
        if (noteImages == null || index < 0 || index >= noteImages.Length) return;
        noteImages[index].sprite = mark;
        noteImages[index].enabled = mark != null;
        if (noteLabels != null && index < noteLabels.Length && noteLabels[index] != null)
        {
            noteLabels[index].text = markName ?? "";
            noteLabels[index].color = new Color(0.3f, 0.22f, 0.15f);
        }
        if (mark != null)
        {
            if (pops == null || pops.Length != noteImages.Length) pops = new float[noteImages.Length];
            pops[index] = 1f;
        }
    }

    private float[] pops;

    private void Update()
    {
        if (pops == null || noteImages == null) return;
        for (int i = 0; i < pops.Length && i < noteImages.Length; i++)
        {
            if (noteImages[i] == null) continue;
            if (pops[i] > 0f) pops[i] = Mathf.Max(0f, pops[i] - Time.unscaledDeltaTime * 3f);
            // overshoots, then settles: 1.35 -> 0.95 -> 1
            float t = 1f - pops[i];
            float s = pops[i] > 0f ? 1f + 0.35f * Mathf.Cos(t * Mathf.PI * 1.5f) * pops[i] : 1f;
            noteImages[i].transform.parent.localScale = Vector3.one * s;
        }
    }

    // after the verdict: which marks were honest and which gave the forgery away
    public void JudgeNote(int index, bool tell)
    {
        if (noteLabels == null || index < 0 || index >= noteLabels.Length || noteLabels[index] == null) return;
        noteLabels[index].text = tell ? "FAKE" : "REAL";
        noteLabels[index].color = tell ? new Color(0.66f, 0.17f, 0.11f) : new Color(0.25f, 0.45f, 0.22f);
    }

    public void SetLens(Texture texture, Vector2 screen, bool visible)
    {
        if (lens == null) return;
        lens.gameObject.SetActive(visible);
        lens.position = screen;
        if (lensView != null && lensView.texture != texture) lensView.texture = texture;
    }

    // the lens's radius in screen pixels, so the desk knows what is under it
    public float LensRadiusPixels
    {
        get
        {
            if (lensView == null) return 120f;
            Vector3[] corners = new Vector3[4];
            lensView.rectTransform.GetWorldCorners(corners);
            return Mathf.Abs(corners[2].x - corners[0].x) * 0.5f;
        }
    }

    public void SetButtons(bool on)
    {
        if (genuineButton != null) genuineButton.interactable = on;
        if (fakeButton != null) fakeButton.interactable = on;
    }
}
