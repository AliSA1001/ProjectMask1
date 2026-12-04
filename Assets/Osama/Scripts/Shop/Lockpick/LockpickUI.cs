using TMPro;
using UnityEngine;
using UnityEngine.UI;

// the screen over a lockbox: which pins are set, picks left, how close the pick is to snapping
[AddComponentMenu("Shop/Minigames/Lockpick UI")]
public class LockpickUI : MinigameScreen
{
    [Header("Lockpick")]
    [Tooltip("One dot per pin, lit up as each pin sets. Dots past the lock's pin count are hidden")]
    [SerializeField] private Image[] pinDots;
    [Tooltip("Text that shows how many lock picks are left")]
    [SerializeField] private TMP_Text picksText;
    [Tooltip("Filled image that shows how close the pick is to snapping")]
    [SerializeField] private Image strainFill;
    [Header("Colours")]
    [Tooltip("Colour of a pin dot that is not set yet")]
    [SerializeField] private Color pinOpen = new Color(0.35f, 0.28f, 0.2f, 0.45f);
    [Tooltip("Colour of a pin dot that is set")]
    [SerializeField] private Color pinDone = new Color(0.86f, 0.66f, 0.3f);

    public void SetPins(int total, int set)
    {
        if (pinDots == null) return;
        for (int i = 0; i < pinDots.Length; i++)
        {
            pinDots[i].gameObject.SetActive(i < total);
            pinDots[i].color = i < set ? pinDone : pinOpen;
        }
    }

    public void SetPicks(int picks)
    {
        if (picksText != null) picksText.text = picks == 1 ? "1 PICK" : picks + " PICKS";
    }

    public void SetStrain(float strain)
    {
        if (strainFill == null) return;
        strainFill.fillAmount = Mathf.Clamp01(strain);
        strainFill.color = Color.Lerp(new Color(0.55f, 0.45f, 0.3f), new Color(0.75f, 0.18f, 0.1f), strain);
    }
}
