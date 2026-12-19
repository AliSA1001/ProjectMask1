using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ClockFace : MonoBehaviour
{
    [Header("Clock")]
    [SerializeField] private RectTransform hourHand;
    [SerializeField] private RectTransform minuteHand;

    [Header("Texts")]
    [SerializeField] private TMP_Text[] dayTexts;
    [SerializeField] private TMP_Text[] moneyTexts;

    [Header("Sky")]
    [SerializeField] private Image skyImage;
    [SerializeField] private Sprite sun;
    [SerializeField] private Sprite sunset;
    [SerializeField] private Sprite moon;

    private void Update()
    {
        DayCycleManager dayCycle = DayCycleManager.Instance;
        if (dayCycle == null) return;

        float hour = dayCycle.CurrentHour;
        hourHand.localEulerAngles = new Vector3(0f, 0f, -(hour % 12f) * 30f);
        minuteHand.localEulerAngles = new Vector3(0f, 0f, -(hour % 1f) * 360f);

        foreach (TMP_Text dayText in dayTexts) dayText.text = "Day " + dayCycle.Day;
        foreach (TMP_Text moneyText in moneyTexts) moneyText.text = Wallet.Gold + "g";

        if (dayCycle.IsNight) skyImage.sprite = moon;
        else if (dayCycle.IsTooLateToTalk) skyImage.sprite = sunset;
        else skyImage.sprite = sun;
    }
}