using UnityEngine;

// one asset per rarity: Common, Rare, Epic, Legendary.
// everything about a tier lives in here, the price it adds and every bit of art that shows it.
// want a fifth tier one day? make another asset, no code
[CreateAssetMenu(fileName = "Rarity", menuName = "Shop/Items/Rarity")]
public class RaritySO : ScriptableObject
{
    [Tooltip("name of the tier as the player reads it, written in the tier colour. Empty = the asset's file name")]
    public string displayName = "Common";
    [Tooltip("0 for the most common one. Only used to sort and compare tiers")]
    [Min(0)] public int tier;
    [Tooltip("forgers bother with this rarity: such items can come in fake, and only these go to the appraisal desk. "
             + "Nobody forges an old jar, so Common and Uncommon are always genuine")]
    public bool forgeries;
    [Tooltip("the tier colour, for names in menus and the glow on the shelf")]
    public Color color = Color.white;
    [Tooltip("how much this tier multiplies the base price")]
    [Min(0f)] public float priceMultiplier = 1f;

    [Header("Art")]
    [Tooltip("frame around the item picture in menus")]
    public Sprite frame;
    [Tooltip("the little gem that marks the tier")]
    public Sprite badge;
    [Tooltip("price tag hanging under the item on the shelf")]
    public Sprite shelfTag;
    [Tooltip("colour of the price written on that tag")]
    public Color tagTextColor = new Color(0.16f, 0.11f, 0.07f);
    [Tooltip("material for the face of the little price card on the shelf (the tag art on card stock)")]
    public Material priceCardMaterial;

    [Header("Finding one")]
    [Tooltip("plays on top of the normal pick up sound. Empty for the everyday rarities")]
    public AudioClip pickupSting;
    [Tooltip("volume of that sting, 0..1")]
    [Range(0f, 1f)] public float stingVolume = 0.8f;
    [Tooltip("a burst of glitter in the rarity colour when picked up")]
    public bool sparkle;

    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;

    // for TMP rich text, "<color=" + ColorTag + ">Rare</color>"
    public string ColorTag => "#" + ColorUtility.ToHtmlStringRGB(color);

    public string Coloured(string text) => "<color=" + ColorTag + ">" + text + "</color>";
}
