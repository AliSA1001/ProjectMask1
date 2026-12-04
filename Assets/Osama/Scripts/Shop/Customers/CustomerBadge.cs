using UnityEngine;
using UnityEngine.UI;

// a small sign over a customer's head, so the player can read the shop at a glance:
//   at the till, ready to pay    -> a gilt medallion with coins, and a ring that empties as their patience runs out
//   found nothing they want      -> a thought bubble with what they came for (or a question mark)
// Faces the camera, only shows within a few metres. Builds its own little world-space canvas
[RequireComponent(typeof(Customer))]
[AddComponentMenu("Shop/Customers/Customer Badge")]
public class CustomerBadge : MonoBehaviour
{
    [Header("Sprites (set up by the Tools > Shop builders)")]
    [Tooltip("Medallion behind the coins, shown while the customer waits to pay. No badge at all if this and Bubble are both empty")]
    [SerializeField] private Sprite disc;
    [Tooltip("Coins drawn on the pay medallion")]
    [SerializeField] private Sprite coins;
    [Tooltip("Ring around the medallion that empties as the customer's patience runs out")]
    [SerializeField] private Sprite ring;
    [Tooltip("Thought bubble shown when the customer found nothing they want")]
    [SerializeField] private Sprite bubble;
    [Tooltip("Shown in the bubble when the customer has no shopping list (or the product has no icon)")]
    [SerializeField] private Sprite question;

    [Header("Tuning")]
    [Tooltip("height over the customer's feet in metres, used when the model has no HeadTop point")]
    [SerializeField] private float height = 2.1f;
    [Tooltip("Width of the badge in the world, in metres")]
    [SerializeField, Min(0f)] private float size = 0.24f;
    [Tooltip("The badge only shows when the camera is closer than this, in metres")]
    [SerializeField, Min(0f)] private float showWithin = 11f;

    private Customer customer;
    private Transform headTop;
    private Transform root;
    private CanvasGroup group;
    private GameObject payBadge;
    private GameObject wishBadge;
    private Image patienceRing;
    private Image wishIcon;
    private float shown;
    private float pop;
    private bool wasPay;
    private bool wasWish;

    private void Start()
    {
        customer = GetComponent<Customer>();
        if (disc == null && bubble == null) return;
        Build();
    }

    private void Build()
    {
        GameObject canvasGo = new GameObject("Badge", typeof(Canvas), typeof(CanvasGroup));
        root = canvasGo.transform;
        root.SetParent(transform, false);
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 5;
        RectTransform rt = (RectTransform)root;
        rt.sizeDelta = new Vector2(100f, 100f);
        root.localScale = Vector3.one * (size / 100f);
        group = canvasGo.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        payBadge = Layer("Pay");
        Picture(payBadge.transform, "Disc", disc, Vector2.zero, 100f);
        patienceRing = Picture(payBadge.transform, "Patience", ring, Vector2.zero, 112f);
        if (patienceRing != null)
        {
            patienceRing.type = Image.Type.Filled;
            patienceRing.fillMethod = Image.FillMethod.Radial360;
            patienceRing.fillOrigin = (int)Image.Origin360.Top;
            patienceRing.fillClockwise = false;
        }
        Picture(payBadge.transform, "Coins", coins, new Vector2(2f, 2f), 70f);

        wishBadge = Layer("Wish");
        Picture(wishBadge.transform, "Bubble", bubble, Vector2.zero, 120f);
        wishIcon = Picture(wishBadge.transform, "What", question, new Vector2(4f, 14f), 62f);
    }

    private GameObject Layer(string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(root, false);
        ((RectTransform)go.transform).sizeDelta = new Vector2(100f, 100f);
        go.SetActive(false);
        return go;
    }

    private static Image Picture(Transform parent, string name, Sprite sprite, Vector2 at, float px)
    {
        if (sprite == null) return null;
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchoredPosition = at;
        rt.sizeDelta = new Vector2(px, px);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        return img;
    }

    private void LateUpdate()
    {
        if (root == null || customer == null) return;
        if (headTop == null) headTop = FindDeep(transform, "HeadTop");

        bool pay = customer.IsWaitingForCheckout;
        bool wish = !pay && customer.CurrentState == Customer.State.Browsing;
        if (pay != wasPay || wish != wasWish) pop = 1f;
        wasPay = pay;
        wasWish = wish;
        if (payBadge.activeSelf != pay) payBadge.SetActive(pay);
        if (wishBadge.activeSelf != wish) wishBadge.SetActive(wish);

        if (pay && patienceRing != null)
        {
            float left = customer.PatienceLeft01;
            patienceRing.fillAmount = left;
            // calm gold, then amber, then red as they run out of patience
            patienceRing.color = left > 0.5f ? Color.Lerp(new Color(0.95f, 0.66f, 0.2f), new Color(0.98f, 0.86f, 0.5f), (left - 0.5f) * 2f)
                                             : Color.Lerp(new Color(0.85f, 0.2f, 0.12f), new Color(0.95f, 0.66f, 0.2f), left * 2f);
        }
        if (wish && wishIcon != null)
        {
            Sprite want = customer.WantedIcon;
            wishIcon.sprite = want != null ? want : question;
        }

        Camera cam = ViewCamera.Current;
        Vector3 at = headTop != null ? headTop.position + Vector3.up * 0.08f : transform.position + Vector3.up * height;
        root.position = at + Vector3.up * Mathf.Sin(Time.time * 2.2f) * 0.012f;
        bool near = cam != null && (cam.transform.position - at).sqrMagnitude < showWithin * showWithin;
        if (cam != null) root.rotation = Quaternion.LookRotation(root.position - cam.transform.position, Vector3.up);

        float target = (pay || wish) && near ? 1f : 0f;
        shown = Mathf.MoveTowards(shown, target, Time.deltaTime * 4f);
        group.alpha = shown;
        pop = Mathf.Max(0f, pop - Time.deltaTime * 3f);
        root.localScale = Vector3.one * (size / 100f) * (1f + 0.25f * pop * pop);
    }

    private static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            Transform f = FindDeep(c, name);
            if (f != null) return f;
        }
        return null;
    }
}
