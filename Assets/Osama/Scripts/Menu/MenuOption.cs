using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

// one line of the main menu. the mouse, the arrow keys or a pad pick it; then the word slides a little left and
// grows, the other words step back, and this option's cloth is pulled out from behind it.
// sits next to a Button (the Button does the click and the up/down moves, this does the look)
[AddComponentMenu("Menu/Menu Option")]
public class MenuOption : MonoBehaviour, IPointerEnterHandler, ISelectHandler
{
    [Header("Parts")]
    [Tooltip("The word")]
    [SerializeField] private TMP_Text label;
    [Tooltip("The cloth pulled out behind the word")]
    [SerializeField] private FabricStrip fabric;

    [Header("Picked")]
    [Tooltip("How far the word slides left when picked, canvas pixels")]
    [SerializeField] private float slide = 26f;
    [Tooltip("Size of the word when picked (1 = no change)")]
    [SerializeField] private float grow = 1.08f;
    [Tooltip("Extra space between the letters when picked")]
    [SerializeField] private float spread = 4f;
    [Tooltip("Seconds between the word moving and its cloth starting to come out")]
    [SerializeField, Min(0f)] private float clothDelay = 0.06f;

    [Header("Colours")]
    [Tooltip("Colour of the picked word")]
    [SerializeField] private Color picked = new Color(0.95f, 0.89f, 0.76f, 1f);
    [Tooltip("Colour while nothing is picked")]
    [SerializeField] private Color normal = new Color(0.80f, 0.74f, 0.64f, 0.85f);
    [Tooltip("Colour while another word is picked")]
    [SerializeField] private Color stepBack = new Color(0.58f, 0.55f, 0.50f, 0.34f);

    private MainMenu menu;
    private Vector2 home;
    private float baseSpacing;
    private float pick, pickVel, back, backVel;
    private float nudge, nudgeVel;
    private int state;          // 1 picked, 0 nothing picked yet, -1 another word is picked

    public FabricStrip Fabric => fabric;

    private void Awake()
    {
        menu = GetComponentInParent<MainMenu>();
        if (label != null)
        {
            home = label.rectTransform.anchoredPosition;
            baseSpacing = label.characterSpacing;
            label.color = normal;
        }
    }

    private void Start()
    {
        if (label == null || fabric == null) return;
        // measure the word as it is written now, so a renamed option still gets a cloth that fits
        label.ForceMeshUpdate();
        Bounds b = label.textBounds;
        Vector3 left = label.transform.TransformPoint(new Vector3(b.min.x, b.center.y, 0f));
        Vector3 right = label.transform.TransformPoint(new Vector3(b.max.x, b.center.y, 0f));
        float slideWorld = slide * label.transform.lossyScale.x;
        float slideInParent = fabric.transform.parent != null ? slideWorld / fabric.transform.parent.lossyScale.x : slide;
        fabric.Fit(left, right, slideInParent);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(gameObject);
    }

    public void OnSelect(BaseEventData eventData)
    {
        if (menu != null) menu.Pick(this);
    }

    public void SetState(int newState)
    {
        if (newState == state) return;
        bool wasPicked = state == 1;
        state = newState;
        if (fabric == null) return;
        if (state == 1) fabric.Show(true, clothDelay);
        else if (wasPicked) fabric.Show(false, 0f);
    }

    // pressed: the word jumps a touch further left with the cloth's tug
    public void Press()
    {
        nudgeVel -= 200f;
        if (fabric != null) fabric.Tug();
    }

    private void Update()
    {
        if (label == null) return;
        float dt = Time.unscaledDeltaTime;

        float wantPick = state == 1 ? 1f : 0f;
        float wantBack = state == -1 ? 1f : 0f;
        // in fast, out a little slower; the step back is the slowest so the eye goes to the new word first
        pick = Mathf.SmoothDamp(pick, wantPick, ref pickVel, wantPick > pick ? 0.13f : 0.2f, Mathf.Infinity, dt);
        back = Mathf.SmoothDamp(back, wantBack, ref backVel, 0.24f, Mathf.Infinity, dt);

        // the nudge spring runs in small steps, one big slow frame would make it fly off
        float left = Mathf.Min(dt, 0.1f);
        while (left > 0f)
        {
            float h = Mathf.Min(left, 1f / 120f);
            nudgeVel += (22f * 22f * -nudge - 2f * 0.7f * 22f * nudgeVel) * h;
            nudge += nudgeVel * h;
            left -= h;
        }

        label.rectTransform.anchoredPosition = home + new Vector2(-slide * pick + nudge, 0f);
        float size = Mathf.Lerp(1f, grow, pick) * Mathf.Lerp(1f, 0.97f, back);
        label.rectTransform.localScale = new Vector3(size, size, 1f);

        Color c = Color.Lerp(Color.Lerp(normal, stepBack, back), picked, pick);
        if (c != label.color) label.color = c;
        float spacing = baseSpacing + spread * pick;
        if (Mathf.Abs(spacing - label.characterSpacing) > 0.01f) label.characterSpacing = spacing;
    }
}
