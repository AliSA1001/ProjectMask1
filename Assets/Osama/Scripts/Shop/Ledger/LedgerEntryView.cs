using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// one line on the left page of the ledger. LedgerUI copies a hidden template of this for every entry
[AddComponentMenu("Shop/Ledger/Ledger Entry View")]
public class LedgerEntryView : MonoBehaviour
{
    [Header("Parts (set up by the Tools > Shop builders)")]
    [Tooltip("Button that selects this line when clicked")]
    [SerializeField] private Button button;
    [Tooltip("Line background, swaps between the normal and selected sprite")]
    [SerializeField] private Image background;
    [Tooltip("Small picture of the shelf or upgrade. Hidden when there is none")]
    [SerializeField] private Image icon;
    [Tooltip("Child text that shows the entry name")]
    [SerializeField] private TMP_Text nameText;
    [Tooltip("Child text that shows the price")]
    [SerializeField] private TMP_Text priceText;

    [Header("Look")]
    [Tooltip("Background when the line is not selected. Empty = no background")]
    [SerializeField] private Sprite normalSprite;
    [Tooltip("Background when the line is selected")]
    [SerializeField] private Sprite selectedSprite;
    [Tooltip("Text colour for a line you can still buy")]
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
