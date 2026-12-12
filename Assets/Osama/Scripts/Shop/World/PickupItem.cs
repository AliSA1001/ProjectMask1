using UnityEngine;

// a product lying around in the world. Look at it to see what it is, press interact to grab it
[RequireComponent(typeof(BoxCollider))]
[AddComponentMenu("Shop/World/Pickup Item")]
public class PickupItem : MonoBehaviour, IInteractable, IInteractionPrompt
{
    [Header("Item")]
    [Tooltip("Which product this is (name, price, model). The model is spawned from it")]
    [SerializeField] private ProductSO product;
    [Tooltip("how dirty it is when found. Empty = the default condition from ShopSettings")]
    [SerializeField] private ConditionSO condition;
    [Tooltip("a forgery. Nobody can tell until the appraisal desk")]
    [SerializeField] private bool fake;
    [Tooltip("ignore the box above and roll it from the product's fake chance when the game starts")]
    [SerializeField] private bool rollFake = true;
    [Tooltip("Result of the appraisal desk. None = not checked yet (the normal value for a found item)")]
    [SerializeField] private Appraisal appraisal;
    [Tooltip("how much of its grime the cleaning bench took off, 0-100")]
    [SerializeField, Range(0, 100)] private int cleaned;

    [Header("Look")]
    [Tooltip("Optional. If empty the model gets spawned from product.displayPrefab on Start")]
    [SerializeField] private Transform visual;
    [Tooltip("Smallest size of the grab box in metres on each side, so tiny items are still easy to aim at")]
    [SerializeField, Min(0f)] private float minColliderSize = 0.35f; // small stuff is a pain to aim at otherwise

    public ProductSO Product => product;
    public ShopItem Item => new ShopItem(product, condition, fake, appraisal, cleaned);

    private bool rolled;

    private void Awake()
    {
        if (rollFake && !rolled && product != null) fake = product.CanBeFake && Random.value < product.fakeChance;
        rolled = true;
    }

    // drops an item on the floor, used by loot boxes and by customers who storm out
    public static PickupItem Spawn(ShopItem item, Vector3 position, Quaternion rotation)
    {
        GameObject go = new GameObject(item.DisplayName);
        go.transform.SetPositionAndRotation(position, rotation);
        go.AddComponent<BoxCollider>();
        PickupItem pickup = go.AddComponent<PickupItem>();
        pickup.rolled = true; // the item already knows if it is fake
        pickup.SetItem(item);
        return pickup;
    }

    private void Start()
    {
        if (visual == null) BuildVisual();
        else FitCollider();
    }

    public void SetItem(ShopItem item)
    {
        product = item.product;
        condition = item.condition;
        fake = item.fake;
        appraisal = item.appraisal;
        cleaned = item.cleaned;
        rolled = true;
        BuildVisual();
    }

    // spawns the model and fits the box collider around it. The editor scene builder calls this too
    public void BuildVisual()
    {
        if (visual != null)
        {
            if (Application.isPlaying) Destroy(visual.gameObject);
            else DestroyImmediate(visual.gameObject);
            visual = null;
        }

        if (product == null || product.displayPrefab == null) return;

        GameObject go = Instantiate(product.displayPrefab, transform);
        go.name = "Visual";
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        visual = go.transform;

        // the model's own colliders would block the raycast / fight with ours
        foreach (Collider c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
        Item.ApplyLook(go);

        FitCollider();
    }

    private void FitCollider()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

        Vector3 s = transform.lossyScale;
        Vector3 size = new Vector3(
            Mathf.Max(minColliderSize, b.size.x / Mathf.Max(0.0001f, Mathf.Abs(s.x))),
            Mathf.Max(minColliderSize, b.size.y / Mathf.Max(0.0001f, Mathf.Abs(s.y))),
            Mathf.Max(minColliderSize, b.size.z / Mathf.Max(0.0001f, Mathf.Abs(s.z))));

        BoxCollider box = GetComponent<BoxCollider>();
        box.center = transform.InverseTransformPoint(b.center);
        box.size = size;
    }

    public string GetPrompt()
    {
        if (product == null) return null;

        ShopSettingsSO settings = ShopManager.instance != null ? ShopManager.instance.Settings : null;
        RaritySO rarity = settings != null ? settings.RarityOf(product) : product.rarity;
        ConditionSO shown = settings != null ? settings.ConditionOf(Item) : condition;
        int price = ShopManager.instance != null ? ShopManager.instance.GetSellPrice(Item) : product.basePrice;

        string info = product.DisplayName;
        if (rarity != null) info += "  " + rarity.Coloured(rarity.DisplayName);
        if (shown != null) info += "  " + shown.DisplayName;
        string clean = ShopSettingsSO.CleanLabel(Item);
        if (clean.Length > 0) info += "  " + clean;
        if (appraisal != Appraisal.None) info += "  " + Item.AppraisalLabel;
        info += "  " + ShopManager.FormatMoney(price);

        PlayerCarry carry = PlayerCarry.instance;
        if (carry != null && carry.IsFull) return info + "\nHands full";

        return info + "\n>Pick up";
    }

    public void Interact()
    {
        PlayerCarry carry = PlayerCarry.instance;
        if (carry == null || product == null) return;

        ShopItem item = Item;
        if (carry.TryAdd(item))
        {
            ItemAudio.Pickup(item, transform.position);
            Destroy(gameObject);
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (product != null)
            UnityEditor.Handles.Label(transform.position + Vector3.up * 0.5f, product.DisplayName);
    }
#endif
}
