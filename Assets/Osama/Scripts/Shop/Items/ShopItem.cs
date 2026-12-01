using System;

// one actual item: what it is and what state it is in.
// two Old Jars can sell for different money because one is filthy and the other got cleaned up,
// so the shop passes these around instead of the bare ProductSO
[Serializable]
public struct ShopItem
{
    public ProductSO product;
    public ConditionSO condition;

    public ShopItem(ProductSO product, ConditionSO condition)
    {
        this.product = product;
        this.condition = condition;
    }

    public static readonly ShopItem None = default;

    public bool IsValid => product != null;
    public RaritySO Rarity => product != null ? product.rarity : null;
    public string DisplayName => product != null ? product.DisplayName : "";

    // only the exact same product in the exact same condition shares a shelf slot
    public bool StacksWith(ShopItem other)
    {
        return product != null && product == other.product && condition == other.condition;
    }
}
