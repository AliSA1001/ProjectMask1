using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PointerDebug : MonoBehaviour
{
    private GameObject root;
    private RectTransform dot;

    private void Awake()
    {
        root = new GameObject("Pointer Debug", typeof(Canvas));
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;

        GameObject point = new GameObject("Dot", typeof(RectTransform), typeof(Image));
        dot = (RectTransform)point.transform;
        dot.SetParent(root.transform, false);
        dot.anchorMin = Vector2.zero;
        dot.anchorMax = Vector2.zero;
        dot.sizeDelta = new Vector2(10f, 10f);
        Image image = point.GetComponent<Image>();
        image.color = Color.red;
        image.raycastTarget = false;
    }

    private void OnDestroy()
    {
        if (root != null) Destroy(root);
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        Vector2 position = mouse.position.ReadValue();
        dot.position = position;

        if (!mouse.leftButton.wasPressedThisFrame || EventSystem.current == null) return;

        List<RaycastResult> hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, hits);

        StringBuilder text = new StringBuilder();
        text.Append("CLICK at ").Append(position).Append(" screen ").Append(Screen.width).Append('x').Append(Screen.height).Append(" -> ");
        if (hits.Count == 0) text.Append("nothing");
        for (int i = 0; i < hits.Count && i < 4; i++)
        {
            if (i > 0) text.Append("  |  ");
            text.Append(hits[i].gameObject.name);
        }
        Debug.Log(text.ToString());
    }
}
