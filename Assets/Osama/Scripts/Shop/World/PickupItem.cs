using UnityEngine;

// a product lying around in the world. Look at it to see what it is, press interact to grab it
[RequireComponent(typeof(BoxCollider))]
[AddComponentMenu("Shop/World/Pickup Item")]
public class PickupItem : MonoBehaviour, IInteractable, IInteractionPrompt
{
    [Header("Item")]
    [Tooltip("Which product this is (name, price, model). The model is spawned from it")]
    [SerializeField] private ShopProduct product;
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

    public ShopProduct Product => product;
    public ShopUnit Item => !carried.IsEmpty ? carried : ShopUnit.Of(product, default, 0, condition != null ? condition : ShopSettingsSO.DefaultCondition, cleaned, appraisal, fake);

    private ShopUnit carried;
    private bool rolled;

    private void Awake()
    {
        if (rollFake && !rolled && product != null) fake = product.CanBeFake && Random.value < product.FakeChance;
        rolled = true;
    }

    // drops an item on the floor, used by loot boxes and by customers who storm out
    public static PickupItem Spawn(ShopUnit item, Vector3 position, Quaternion rotation)
    {
        GameObject go = new GameObject(item.Name);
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

    public void SetItem(ShopUnit item)
    {
        carried = item;
        product = item.Product;
        condition = item.Wear;
        fake = item.Fake;
        appraisal = item.Appraisal;
        cleaned = item.Cleaned;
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

        if (product == null || product.DisplayPrefab == null) return;

        GameObject go = Instantiate(product.DisplayPrefab, transform);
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

        ShopUnit item = Item;
        RaritySO rarity = item.Rarity;
        string info = item.Name;
        if (rarity != null) info += "  " + rarity.Coloured(rarity.DisplayName);
        if (item.Wear != null) info += "  " + item.Wear.DisplayName;
        string clean = ShopText.Cleaned(item);
        if (clean.Length > 0) info += "  " + clean;
        if (item.IsAppraised) info += "  " + ShopText.Stamp(item.Appraisal);
        info += "  " + ShopManager.FormatMoney(item.Price);

        PlayerCarry carry = PlayerCarry.instance;
        if (carry != null && carry.IsFull) return info + "\nHands full";

        return info + "\n>Pick up";
    }

    public void Interact()
    {
        PlayerCarry carry = PlayerCarry.instance;
        if (carry == null || product == null) return;

        ShopUnit item = Item;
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
