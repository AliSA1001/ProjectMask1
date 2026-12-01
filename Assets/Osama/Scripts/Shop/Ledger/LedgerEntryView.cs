using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// one line on the left page of the ledger. LedgerUI copies a hidden template of this for every entry
public class LedgerEntryView : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image background;
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text priceText;

    [Header("Look")]
    [SerializeField] private Sprite normalSprite;
    [SerializeField] private Sprite selectedSprite;
    [SerializeField] private Color textColor = new Color(0.2f, 0.13f, 0.08f);
    [Tooltip("maxed out or too expensive, greyed so it reads as off")]
    [SerializeField] private Color dimTextColor = new Color(0.47f, 0.41f, 0.34f);

    private Action onClick;

    private void Awake()
    {
        if (button != null) button.onClick.AddListener(() => onClick?.Invoke());
    }

    public void Set(string title, string price, Sprite picture, bool lit, bool selected, Action clicked)
    {
        onClick = clicked;
        Color text = lit ? textColor : dimTextColor;

        if (nameText != null)
        {
            nameText.text = title;
            nameText.color = text;
        }

        if (priceText != null)
        {
            priceText.text = price;
            priceText.color = text;
        }

        if (icon != null)
        {
            icon.sprite = picture;
            icon.enabled = picture != null;
        }

        if (background != null)
        {
            Sprite look = selected ? selectedSprite : normalSprite;
            background.sprite = look;
            background.enabled = look != null;
        }
    }
}
