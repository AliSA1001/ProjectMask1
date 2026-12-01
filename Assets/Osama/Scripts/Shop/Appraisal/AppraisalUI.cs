using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// the screen over the appraisal desk: the reference card, the notes of what the lens found, the lens itself
// and the two verdict buttons
public class AppraisalUI : MinigameScreen
{
    [Header("Reference card")]
    [SerializeField] private Image referenceImage;
    [SerializeField] private TMP_Text referenceName;
    [SerializeField] private TMP_Text referenceNote;

    [Header("Notes (one slot per mark)")]
    [SerializeField] private Image[] noteImages;
    [SerializeField] private TMP_Text[] noteLabels;

    [Header("Lens")]
    [SerializeField] private RectTransform lens;
    [SerializeField] private RawImage lensView;

    [Header("Verdict")]
    [SerializeField] private Button genuineButton;
    [SerializeField] private Button fakeButton;

    public event Action<bool> OnVerdict; // true = called it fake

    protected override void Awake()
    {
        base.Awake();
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

    public void RevealNote(int index, Sprite mark)
    {
        if (noteImages == null || index < 0 || index >= noteImages.Length) return;
        noteImages[index].sprite = mark;
        noteImages[index].enabled = mark != null;
        if (noteLabels != null && index < noteLabels.Length && noteLabels[index] != null) noteLabels[index].text = "";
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
