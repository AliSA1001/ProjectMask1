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

[CreateAssetMenu(fileName = "Product", menuName = "Shop/Product")]
public class ProductSO : ScriptableObject
{
    public string productName;
    public ProductCategory category;
    [Tooltip("drag in Common, Rare, Epic or Legendary from Data/Rarities. Empty counts as the default in ShopSettings")]
    public RaritySO rarity;
    [Min(0)] public int basePrice = 10;
    public Sprite icon;

    [Tooltip("Visual only. Gets spawned on the ground, on the shelf and in the customer's hand")]
    public GameObject displayPrefab;

    // NOTE: when the inventory (ItemSO) gets merged this is where the two get linked,
    // either add an ItemSO reference here or make ProductSO inherit from ItemSO

    public string DisplayName => string.IsNullOrEmpty(productName) ? name : productName;
}
