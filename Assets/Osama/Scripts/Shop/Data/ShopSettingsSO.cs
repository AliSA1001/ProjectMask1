using UnityEngine;

// global shop tuning. One asset for the whole game so nobody has to dig through scene objects
[CreateAssetMenu(fileName = "ShopSettings", menuName = "Shop/Shop Settings")]
public class ShopSettingsSO : ScriptableObject
{
    [Tooltip("written in front of every price and amount of money, $ -> $25")]
    public string currencySymbol = "$";
    [Tooltip("coins the player has when the game starts")]
    [Min(0)] public int startingMoney = 0;

    [Header("Used when a product or an item has nothing set")]
    [Tooltip("rarity for any product with no Rarity of its own")]
    public RaritySO defaultRarity;
    [Tooltip("condition for any item that has none set, for example loot from a Loot Table with no conditions listed")]
    public ConditionSO defaultCondition;

    [Header("Appraisal desk")]
    [Tooltip("how much a Certified / Forgery / Doubtful stamp changes the price. Empty = appraisal does not touch prices")]
    public AppraisalSettingsSO appraisal;

    [Header("Sound")]
    [Tooltip("pick up / carry / put down sounds per kind of item. Empty = silent")]
    public ItemSoundsSO itemSounds;

    [Header("Cleaning")]
    [Tooltip("what a spotless item adds to its price. 1 = double. Every 10% cleaned at the bench adds a tenth of it")]
    [Min(0f)] public float cleanBonus = 1f;

    public RaritySO RarityOf(ProductSO product)
    {
        return product != null && product.rarity != null ? product.rarity : defaultRarity;
    }

    public ConditionSO ConditionOf(ShopItem item)
    {
        return item.condition != null ? item.condition : defaultCondition;
    }

    // what a customer pays: base price, times how rare it is, times the state it was found in,
    // times the cleaning bonus, times the appraisal stamp.
    // the multipliers live on the Rarity and Condition assets, the cleaning one is CleanBonus below
    public int GetSellPrice(ShopItem item)
    {
        if (item.product == null) return 0;

        RaritySO rarity = RarityOf(item.product);
        ConditionSO condition = ConditionOf(item);

        float multiplier = (rarity != null ? rarity.priceMultiplier : 1f) * (condition != null ? condition.priceMultiplier : 1f);
        multiplier *= CleanMultiplier(item, cleanBonus);
        // only what the player found out counts. An unchecked fake sells like the real thing
        if (appraisal != null) multiplier *= appraisal.PriceMultiplier(item.appraisal);
        return Mathf.Max(1, Mathf.RoundToInt(item.product.basePrice * multiplier));
    }

    // a product in the default condition
    public int GetSellPrice(ProductSO product)
    {
        return GetSellPrice(new ShopItem(product, null));
    }

    // every 10% of grime scrubbed off adds a tenth of the bonus: with 1, 30% -> x1.3 and spotless -> x2.
    // A pristine find counts as spotless already
    public static float CleanBonus =>
        ShopManager.instance != null && ShopManager.instance.Settings != null ? ShopManager.instance.Settings.cleanBonus : 1f;

    public static float CleanMultiplier(ShopItem item) => CleanMultiplier(item, CleanBonus);

    public static float CleanMultiplier(ShopItem item, float bonus)
    {
        if (item.product == null) return 1f;
        return 1f + item.CleanFraction * bonus;
    }

    // "Cleaned 30% x1.3", "Spotless x2", or nothing for an item the bench never saw
    public static string CleanLabel(ShopItem item, bool rich = true)
    {
        if (!item.IsCleaned) return "";
        string text = item.cleaned >= 100
            ? "Spotless x" + CleanMultiplier(item).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
            : "Cleaned " + item.cleaned + "% x" + CleanMultiplier(item).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        return rich ? "<color=#a9c98f>" + text + "</color>" : text;
    }

    public string FormatMoney(int amount)
    {
        return currencySymbol + amount;
    }
}
