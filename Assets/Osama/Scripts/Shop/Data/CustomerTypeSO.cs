using UnityEngine;

// one asset per kind of customer. Normal villagers are random shoppers,
// special ones (nurse, kid, old man...) can come in looking for specific items
[CreateAssetMenu(fileName = "CustomerType", menuName = "Shop/Customers/Customer Type")]
public class CustomerTypeSO : ScriptableObject
{
    [Tooltip("Name shown in the prompts, the haggle screen and the coin flip. Also names the customer in the Hierarchy")]
    public string displayName = "Villager";
    [Tooltip("Story NPCs. Nothing special happens yet, this is the hook for dialogue/quests")]
    public bool isSpecial;

    [Header("Spawning")]
    [Tooltip("How often this type turns up compared to the others. 2 = twice as often as a type with 1, 0 = never")]
    [Min(0f)] public float spawnWeight = 1f;

    [Header("Behaviour")]
    [Tooltip("Walking speed in metres per second")]
    [Min(0.1f)] public float moveSpeed = 2.5f;
    [Tooltip("Fewest items they come in to buy")]
    [Min(1)] public int minItems = 1;
    [Tooltip("Most items they come in to buy, rolled between Min Items and this")]
    [Min(1)] public int maxItems = 2;
    [Tooltip("Seconds spent standing at the shelf before grabbing the product")]
    [Min(0f)] public float pickDelay = 1f;
    [Tooltip("Seconds they wait in the checkout line before giving up. 0 = wait forever")]
    [Min(0f)] public float patience = 60f;

    [Header("Haggling at the till")]
    [Tooltip("chance this customer wants to haggle instead of paying the shelf price")]
    [Range(0f, 1f)] public float haggleChance = 0.4f;
    [Tooltip("the most they will pay, as a part of the shelf price, rolled between x and y. Above 1 = pays over the shelf")]
    public Vector2 maxPay = new Vector2(0.95f, 1.3f);
    [Tooltip("extra refusals they put up with, on top of Patience in HaggleSettings. Minus = a shorter fuse")]
    public int hagglePatienceBonus;

    [Header("What they want")]
    [Tooltip("Leave empty for 'anything on the shelves'. Fill it for quest items etc")]
    public ShopProduct[] wantedProducts;

    [Header("Sound")]
    [Tooltip("soft shoes instead of heavy boots on the floorboards")]
    public bool lightFootsteps;
    [Tooltip("1 = as recorded. Lower for a deep old voice, higher for a young one")]
    [Range(0.7f, 1.4f)] public float voicePitch = 1f;

    [Header("Look (placeholder until we get real characters)")]
    [Tooltip("Optional. Replaces the capsule on the customer prefab. A child named HandPoint is where they hold the goods")]
    public GameObject visualPrefab;
    [Tooltip("Colour of the placeholder capsule body. Not used when Visual Prefab is set")]
    public Color bodyColor = Color.gray;
    [Tooltip("Colour of the placeholder mask. Not used when Visual Prefab is set")]
    public Color maskColor = Color.white;

    public int RollItemCount()
    {
        return Random.Range(minItems, Mathf.Max(minItems, maxItems) + 1);
    }

    public bool Wants(ShopProduct product)
    {
        if (wantedProducts == null || wantedProducts.Length == 0) return true;
        return System.Array.IndexOf(wantedProducts, product) >= 0;
    }
}
