using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Put this on a button or on the dialogue option prefab to give it sounds.
// The names are sounds from the AudioManager list.
public class UISound : MonoBehaviour, IPointerClickHandler, ISubmitHandler, IPointerEnterHandler, ISelectHandler
{
    [SerializeField] private string clickSound = "Click";
    [Tooltip("Plays when the mouse goes over it or the keyboard moves to it. Leave empty for none.")]
    [SerializeField] private string hoverSound = "";

    private Selectable selectable;
    private float lastHover = -1f;

    private void Awake()
    {
        selectable = GetComponent<Selectable>();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) Click();
    }

    public void OnSubmit(BaseEventData eventData)
    {
        Click();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        Hover();
    }

    public void OnSelect(BaseEventData eventData)
    {
        Hover();
    }

    private void Click()
    {
        if (!string.IsNullOrEmpty(clickSound) && Usable()) AudioManager.Play(clickSound);
    }

    private void Hover()
    {
        // The mouse can select an option as it goes over it, so both events come together. Play once.
        if (string.IsNullOrEmpty(hoverSound) || !Usable() || Time.unscaledTime - lastHover < 0.1f) return;
        lastHover = Time.unscaledTime;
        AudioManager.Play(hoverSound);
    }

    private bool Usable()
    {
        return selectable == null || selectable.IsInteractable();
    }
}