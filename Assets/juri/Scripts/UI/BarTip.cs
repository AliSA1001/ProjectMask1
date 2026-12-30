using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class BarTip : MonoBehaviour
{
    [SerializeField] private Image fill;
    [Tooltip("Hide the tip when the bar is below this much (0 to 1)")]
    [SerializeField, Range(0f, 0.2f)] private float hideBelow = 0.02f;

    private Image tip;
    private RectTransform rect;

    private void Awake()
    {
        tip = GetComponent<Image>();
        rect = (RectTransform)transform;
    }

    private void LateUpdate()
    {
        if (fill == null) return;

        RectTransform fillRect = fill.rectTransform;
        Rect area = fillRect.rect;

        // a Filled picture keeps its size and cuts itself, a Simple one gets shorter
        float amount = fill.type == Image.Type.Filled ? fill.fillAmount : 1f;
        float full = fill.type == Image.Type.Filled ? amount : Mathf.Clamp01(fillRect.anchorMax.x);

        bool show = full >= hideBelow && fill.isActiveAndEnabled;
        if (tip.enabled != show) tip.enabled = show;
        if (!show) return;

        float half = rect.rect.width * 0.5f * rect.lossyScale.x / Mathf.Max(0.0001f, fillRect.lossyScale.x);
        float end = area.xMin + area.width * amount;
        end = Mathf.Clamp(end, area.xMin + half, Mathf.Max(area.xMin + half, area.xMax - half));

        Vector3 world = fillRect.TransformPoint(new Vector3(end, area.center.y, 0f));
        Vector3 local = rect.parent != null ? rect.parent.InverseTransformPoint(world) : world;
        Vector2 offset = new Vector2((rect.pivot.x - 0.5f) * rect.rect.width, (rect.pivot.y - 0.5f) * rect.rect.height);
        rect.localPosition = new Vector3(local.x + offset.x, local.y + offset.y, rect.localPosition.z);
    }
}
