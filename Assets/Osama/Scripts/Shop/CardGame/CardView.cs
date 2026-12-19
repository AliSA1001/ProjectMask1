using System.Collections.Generic;
using TMPro;
using UnityEngine;

// one card you can see and pick up: a thin slab of paper with a picture on one side and the mask on the other.
// The table tells it where to lie (Rest), and it gets there by itself, in an arc when it is played (Fly).
// The front looks along -Z of this object, its top is +Y
[AddComponentMenu("Shop/Cards/Card View")]
public class CardView : MonoBehaviour
{
    [Header("Parts")]
    [Tooltip("The slab of paper. Its materials in this order: face, back, edge. The face is swapped for the card's own")]
    [SerializeField] private Renderer paper;
    [Tooltip("Name of the card")]
    [SerializeField] private TMP_Text nameText;
    [Tooltip("What it is worth right now")]
    [SerializeField] private TMP_Text strengthText;
    [Tooltip("What it costs: how much of the candle burns away")]
    [SerializeField] private TMP_Text costText;
    [Tooltip("What it does")]
    [SerializeField] private TMP_Text rulesText;
    [Tooltip("The line of village talk")]
    [SerializeField] private TMP_Text flavourText;
    [Tooltip("The big seal with the number. Only there while the card lies on the table, so it can be read from the chair")]
    [SerializeField] private Transform seal;
    [Tooltip("The number on the seal")]
    [SerializeField] private TMP_Text sealText;
    [Tooltip("Chalk on the back: what the lens showed under the mask")]
    [SerializeField] private TMP_Text chalkText;

    [Header("Look")]
    [Tooltip("Colour of the number when the card is worth what is printed on it")]
    [SerializeField] private Color plainInk = new Color(0.09f, 0.06f, 0.04f);
    [Tooltip("Colour of the number when something made the card stronger")]
    [SerializeField] private Color strongInk = new Color(0.1f, 0.3f, 0.12f);
    [Tooltip("Colour of the number when something hurt the card")]
    [SerializeField] private Color hurtInk = new Color(0.6f, 0.04f, 0.03f);
    [Tooltip("Glow of a card the player points at")]
    [ColorUsage(false, true)] [SerializeField] private Color pointed = new Color(0.45f, 0.36f, 0.22f);
    [Tooltip("Glow of a masked card the player is about to accuse or look under")]
    [ColorUsage(false, true)] [SerializeField] private Color suspected = new Color(0.9f, 0.1f, 0.05f);

    public static readonly Vector2 Size = new Vector2(0.108f, 0.158f);

    public CardSO Card { get; private set; }
    public bool IsMoving => flight < 1f;
    public float Burnt => burn;

    private static readonly int GlowId = Shader.PropertyToID("_Glow");
    private static readonly int BurnId = Shader.PropertyToID("_Burn");

    private MaterialPropertyBlock block;
    private Vector3 restPosition, fromPosition;
    private Quaternion restRotation = Quaternion.identity, fromRotation = Quaternion.identity;
    private float flight = 1f, flightSeconds = 1f, arc, wait;
    private float burn, burnSpeed;
    private Color glow, wantGlow;
    private float shake;
    private Vector3 flavourHome, sealSize;
    private bool sealedUp;
    private float sealScale = 1f;
    private float size = 1f;
    private bool sized;
    private readonly Dictionary<TMP_Text, (TMP_FontAsset font, Material look, float size, float most, Vector4 margin, FontStyles style)> english = new Dictionary<TMP_Text, (TMP_FontAsset, Material, float, float, Vector4, FontStyles)>();

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        if (flavourText != null) flavourHome = flavourText.transform.localPosition;
        Chalk(null);
        if (seal == null) return;
        sealSize = seal.localScale;
        seal.gameObject.SetActive(false);
    }

    // null = nobody may know what this is: both sides show the mask
    public void Show(CardSO card)
    {
        Card = card;
        bool known = card != null;
        if (paper != null)
        {
            Material[] sides = paper.sharedMaterials;
            sides[0] = known && card.face != null ? card.face : sides[1];
            paper.sharedMaterials = sides;
        }
        Write(nameText, known ? card.Title : "", true);
        Write(rulesText, known ? card.Rules : "");
        // a card without rules has the line of village talk in the middle of the box
        if (flavourText != null && rulesText != null) flavourText.transform.localPosition = known && string.IsNullOrEmpty(card.Rules) ? (rulesText.transform.localPosition + flavourHome) * 0.5f : flavourHome;
        Write(flavourText, known ? card.Flavour : "");
        Write(costText, known ? card.cost.ToString() : "");
        if (known && !card.IsEvent) SetValue(card.strength);
        else Write(strengthText, "");
        gameObject.name = known ? "Card " + card.displayName : "Card (hidden)";
    }

    public void SetValue(int value)
    {
        if (Card == null || Card.IsEvent || strengthText == null) return;
        Write(strengthText, value.ToString());
        strengthText.color = value > Card.strength ? strongInk : value < Card.strength ? hurtInk : plainInk;
        if (sealText == null) return;
        sealText.text = strengthText.text;
        sealText.color = strengthText.color;
    }

    // an open card in a row shows its number on a seal. The far row needs a bigger one
    public void Seal(bool on, float big = 1f)
    {
        sealScale = big;
        if (seal == null || sealedUp == on) return;
        sealedUp = on;
        seal.localScale = Vector3.zero;
        seal.gameObject.SetActive(on);
    }

    // a few words in chalk on the back, for a masked card somebody has looked under. null = wiped off
    public void Chalk(string text) => Write(chalkText, text, true);

    // ---------------------------------------------------------------- moving

    // how big it is from now on, 1 = as printed. It grows or shrinks there by itself
    public void Grow(float to)
    {
        size = to;
        sized = true;
    }

    // where it belongs from now on. It eases over by itself
    public void Rest(Vector3 position, Quaternion rotation)
    {
        restPosition = position;
        restRotation = rotation;
    }

    public void Jump(Vector3 position, Quaternion rotation)
    {
        Rest(position, rotation);
        flight = 1f;
        transform.SetPositionAndRotation(position, rotation);
    }

    // travels to its rest place in the given time, 'height' up in the middle of the way
    public void Fly(float seconds, float height = 0f, float delay = 0f)
    {
        fromPosition = transform.position;
        fromRotation = transform.rotation;
        flightSeconds = Mathf.Max(0.01f, seconds);
        arc = height;
        wait = delay;
        flight = 0f;
    }

    // a short nervous shiver, for a card that got hurt or refused
    public void Shake() => shake = 1f;

    private void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);

        if (wait > 0f) wait -= dt;
        else if (flight < 1f)
        {
            flight = Mathf.Min(1f, flight + dt / flightSeconds);
            float k = flight * flight * (3f - 2f * flight);
            Vector3 p = Vector3.Lerp(fromPosition, restPosition, k);
            p.y += Mathf.Sin(k * Mathf.PI) * arc;
            transform.SetPositionAndRotation(p, Quaternion.Slerp(fromRotation, restRotation, k));
        }
        else
        {
            float k = 1f - Mathf.Exp(-14f * dt);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, restPosition, k), Quaternion.Slerp(transform.rotation, restRotation, k));
        }

        if (shake > 0f)
        {
            shake = Mathf.Max(0f, shake - dt * 2.5f);
            transform.position += transform.right * (Mathf.Sin(shake * 38f) * 0.004f * shake);
        }

        if (sized)
        {
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * size, 1f - Mathf.Exp(-12f * dt));
            sized = Mathf.Abs(transform.localScale.x - size) > 0.0005f;
            if (!sized) transform.localScale = Vector3.one * size;
        }

        if (sealedUp && !IsMoving) seal.localScale = Vector3.Lerp(seal.localScale, sealSize * sealScale, 1f - Mathf.Exp(-12f * dt));
        Paint(dt);
    }

    // ---------------------------------------------------------------- light and fire

    public void Point(bool on, bool suspicious = false) => wantGlow = !on ? Color.clear : suspicious ? suspected : pointed;

    // one quick flash of light over the card
    public void Flash(Color color) => glow = color;

    public void Burn(float seconds)
    {
        burnSpeed = 1f / Mathf.Max(0.05f, seconds);
    }

    private void Paint(float dt)
    {
        if (burnSpeed > 0f)
        {
            burn = Mathf.Min(1f, burn + burnSpeed * dt);
            foreach (TMP_Text t in new[] { nameText, strengthText, costText, rulesText, flavourText, chalkText })
                if (t != null) t.alpha = 1f - Mathf.Clamp01(burn * 3f); // the ink goes before the paper
        }
        glow = Color.Lerp(glow, wantGlow, 1f - Mathf.Exp(-9f * dt));
        bool plain = burn <= 0f && glow.maxColorComponent < 0.004f;
        if (paper == null) return;
        if (plain)
        {
            if (paper.HasPropertyBlock()) paper.SetPropertyBlock(null);
            return;
        }
        paper.GetPropertyBlock(block);
        block.SetColor(GlowId, glow);
        block.SetFloat(BurnId, burn);
        paper.SetPropertyBlock(block);
    }

    // ---------------------------------------------------------------- pointing at it

    // does the line of sight go through the paper? No colliders: nothing on the table ever pushes or blocks the player
    // below = so much longer at the lower edge: a raised card must not slip away from under the mouse
    public bool Hit(Ray ray, out float distance, float below = 0f)
    {
        distance = 0f;
        Vector3 from = transform.InverseTransformPoint(ray.origin);
        Vector3 along = transform.InverseTransformVector(ray.direction);
        if (Mathf.Abs(along.z) < 1e-5f) return false;
        float t = -from.z / along.z;
        if (t <= 0f) return false;
        Vector3 p = from + along * t;
        distance = t;
        return Mathf.Abs(p.x) <= Size.x * 0.5f && p.y <= Size.y * 0.5f && p.y >= -Size.y * 0.5f - below;
    }

    // arabic words get the arabic font of the table and are laid down from the right. The font keeps the look of
    // the english one (ink, outline), only its letters change. Anything else goes back to the english font
    private void Write(TMP_Text text, string value, bool title = false)
    {
        if (text == null) return;
        if (!english.ContainsKey(text)) english[text] = (text.font, text.fontSharedMaterial, text.fontSize, text.fontSizeMax, text.margin, text.fontStyle);
        CardRulesSO table = CardRulesSO.Current;
        TMP_FontAsset arabic = table == null ? null : title && table.arabicTitleFont != null ? table.arabicTitleFont : table.arabicTextFont;
        bool right = arabic != null && ArabicText.HasArabic(value);
        (TMP_FontAsset font, Material look, float size, float most, Vector4 margin, FontStyles style) was = english[text];
        if (right)
        {
            if (text.font != arabic)
            {
                text.font = arabic;
                text.fontSharedMaterial = TMP_MaterialManager.GetFallbackMaterial(was.look, arabic.material);
            }
        }
        else if (text.font != was.font)
        {
            text.font = was.font;
            text.fontSharedMaterial = was.look;
        }
        float bigger = right && !title ? table.arabicTextSize : 1f;
        text.fontSize = was.size * bigger;
        text.fontSizeMax = was.most * bigger;
        // an arabic line runs to the very ends of the box, where the frame of the card is drawn over the paper
        float side = right && !title ? text.rectTransform.rect.width * 0.05f : 0f;
        text.margin = was.margin + new Vector4(side, 0f, side, 0f);
        // the arabic pen is thin next to the english capitals: names are written heavier
        text.fontStyle = right && title ? was.style | FontStyles.Bold : was.style;
        text.isRightToLeftText = right;
        text.text = right ? ArabicText.RightToLeft(value) : value ?? "";
        text.gameObject.SetActive(!string.IsNullOrEmpty(value));
    }
}
