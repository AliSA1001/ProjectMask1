using UnityEngine;

public sealed class ShopClockHands : MonoBehaviour
{
    [SerializeField] private ShopHours hours;
    [SerializeField] private Transform hourHand;
    [SerializeField] private Transform minuteHand;
    [SerializeField] private Vector3 axis = Vector3.forward;

    private Quaternion hourRest;
    private Quaternion minuteRest;

    private void Awake()
    {
        hourRest = hourHand.localRotation;
        minuteRest = minuteHand.localRotation;
    }

    private void LateUpdate()
    {
        float hour = hours.Hour;
        hourHand.localRotation = hourRest * Quaternion.AngleAxis(hour % 12f * 30f, axis);
        minuteHand.localRotation = minuteRest * Quaternion.AngleAxis(hour % 1f * 360f, axis);
    }
}
