using UnityEngine;
public enum ItemType
{
    Common,
    Uncommon,
    Rare,
    Epic,
    Legendary
}
[ CreateAssetMenu(fileName = "Item" , menuName = "NewItem")]
public class ItemSO : ScriptableObject
{
    public string itemName;
    public Sprite icon;
    public ItemType type;
    public int maxStacksSize;
    public GameObject itemPrefab;
    public GameObject handItemPrefab;
    public AudioClip PickSound;

    [Header ("Can Be Hold With Hands")]
    public bool isFpsRealHandObject;
    public int HandNumber;
    public bool isAmmo;
    public int ammoGunNumber;
    
    [Header("Melee")]
    public bool isMeleeObject;

    [Header("Enemy Interaction")]
    public bool canBePickedByEnemy;
    
    
}
