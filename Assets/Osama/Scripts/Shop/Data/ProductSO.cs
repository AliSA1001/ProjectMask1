using UnityEngine;

public enum ProductCategory
{
    Junk,
    Medicine,
    Ammo,
    Weapon,
    Material,
    Relic
}

// one asset per product the shop can sell
[CreateAssetMenu(fileName = "Product", menuName = "Shop/Items/Product")]
public class ProductSO : ScriptableObject
{
    [Tooltip("name shown in prompts, menus and on the screens of the minigames. Empty = the asset's file name")]
    public string productName;
    [Tooltip("what kind of thing it is. Only a label for now, nothing in the game reads it yet")]
    public ProductCategory category;
    [Tooltip("drag in Common, Uncommon, Rare, Epic or Legendary from Data/Rarities. Empty counts as the default in ShopSettings")]
    public RaritySO rarity;
    [Tooltip("price in coins before the rarity, condition, cleaning and appraisal multipliers")]
    [Min(0)] public int basePrice = 10;
    [Tooltip("small picture of it, shown in the thought bubble of a customer who came in for it")]
    public Sprite icon;

    [Tooltip("Visual only. Gets spawned on the ground, on the shelf and in the customer's hand")]
    public GameObject displayPrefab;

    [Header("Appraisal")]
    [Tooltip("the maker's stamp the appraisal desk shows as reference. Empty = the default in AppraisalSettings")]
    public HallmarkSO hallmark;
    [Tooltip("chance that a looted one is a forgery. Only counts when its rarity has Forgeries on")]
    [Range(0f, 1f)] public float fakeChance = 0.2f;

    // worth forging: a rarity forgers bother with and a chance above zero. Everything else is always genuine
    public bool CanBeFake => fakeChance > 0f && rarity != null && rarity.forgeries;

    [Header("Sound")]
    [Tooltip("what it sounds like when picked up, carried and put down (ItemSounds in ShopSettings)")]
    public ItemSoundKind soundKind = ItemSoundKind.Generic;
    [Tooltip("there is a little liquid inside, it sloshes in your hands while you walk")]
    public bool sloshes;

    // NOTE: when the inventory (ItemSO) gets merged this is where the two get linked,
    // either add an ItemSO reference here or make ProductSO inherit from ItemSO

    public string DisplayName => string.IsNullOrEmpty(productName) ? name : productName;
}
