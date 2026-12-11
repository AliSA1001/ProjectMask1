using UnityEngine;
using UnityEngine.UI;

public sealed class ShopCustomerBadge : MonoBehaviour
{
    [SerializeField] private ShopCustomer customer;
    [SerializeField] private Canvas canvas;
    [SerializeField] private Image ring;
    [SerializeField] private Image icon;
    [SerializeField] private Gradient patienceColors = new Gradient();
    [SerializeField, Min(1f)] private float visibleDistance = 12f;
    [SerializeField] private Vector3 offset = new Vector3(0f, 0.3f, 0f);

    private void LateUpdate()
    {
        if (Camera.main == null) return;

        Transform viewer = Camera.main.transform;
        bool visible = customer.IsQueueing && Vector3.Distance(customer.transform.position, viewer.position) < visibleDistance;
        canvas.enabled = visible;
        if (!visible) return;

        transform.position = customer.BadgePoint.position + offset;
        transform.rotation = Quaternion.LookRotation(transform.position - viewer.position);
        ring.fillAmount = customer.Patience;
        ring.color = patienceColors.Evaluate(customer.Patience);
        icon.sprite = customer.Wanted.Icon;
    }
}
