using UnityEngine;

// global shop tuning. One asset for the whole game so nobody has to dig through scene objects
[CreateAssetMenu(fileName = "ShopSettings", menuName = "Shop/Shop Settings")]
public class ShopSettingsSO : ScriptableObject
{
    public string currencySymbol = "$";
    [Min(0)] public int startingMoney = 0;

    [Header("Used when a product or an item has nothing set")]
    public RaritySO defaultRarity;
    public ConditionSO defaultCondition;

    [Header("Appraisal desk")]
    [Tooltip("how much a Certified / Forgery / Doubtful stamp changes the price. Empty = appraisal does not touch prices")]
    public AppraisalSettingsSO appraisal;

    public RaritySO RarityOf(ProductSO product)
    {
        return product != null && product.rarity != null ? product.rarity : defaultRarity;
    }

    public ConditionSO ConditionOf(ShopItem item)
    {
        return item.condition != null ? item.condition : defaultCondition;
    }

    // what a customer pays: base price, times how rare it is, times how clean it is, times the appraisal stamp.
    // the multipliers live on the Rarity and Condition assets, not in here
    public int GetSellPrice(ShopItem item)
    {
        if (item.product == null) return 0;

        RaritySO rarity = RarityOf(item.product);
        ConditionSO condition = ConditionOf(item);

        float multiplier = (rarity != null ? rarity.priceMultiplier : 1f) * (condition != null ? condition.priceMultiplier : 1f);
        // only what the player found out counts. An unchecked fake sells like the real thing
        if (appraisal != null) multiplier *= appraisal.PriceMultiplier(item.appraisal);
        return Mathf.Max(1, Mathf.RoundToInt(item.product.basePrice * multiplier));
    }

    // a product in the default condition
    public int GetSellPrice(ProductSO product)
    {
        return GetSellPrice(new ShopItem(product, null));
    }

    public string FormatMoney(int amount)
    {
        return currencySymbol + amount;
    }
}
