using System;
using UnityEngine;

// what the appraisal desk decided about an item. None = nobody looked at it yet
public enum Appraisal
{
    None,
    Certified, // called genuine and it was
    Forgery,   // called fake and it was
    Doubtful,  // the call was wrong, the item is worth less now
}

// one actual item: what it is and what state it is in.
// two Old Jars can sell for different money because one is filthy and the other got cleaned up,
// so the shop passes these around instead of the bare ProductSO
[Serializable]
public struct ShopItem
{
    [Tooltip("what the item is (name, base price, model)")]
    public ProductSO product;
    [Tooltip("the state it was found in. Empty = the default condition in ShopSettings")]
    public ConditionSO condition;
    [Tooltip("hidden truth, only the appraisal desk shows it. The player never sees this flag directly")]
    public bool fake;
    [Tooltip("what the appraisal desk stamped on it. None = nobody looked at it yet")]
    public Appraisal appraisal;
    // every 10% adds a tenth of the clean bonus to the price (ShopSettings.GetSellPrice)
    [Tooltip("how much of its grime came off at the cleaning bench, 0 to 100 in steps of 10. 0 = never cleaned")]
    public int cleaned;

    public ShopItem(ProductSO product, ConditionSO condition, bool fake = false, Appraisal appraisal = Appraisal.None, int cleaned = 0)
    {
        this.product = product;
        this.condition = condition;
        this.fake = fake;
        this.appraisal = appraisal;
        this.cleaned = cleaned;
    }

    public static readonly ShopItem None = default;

    public bool IsValid => product != null;
    public RaritySO Rarity => product != null ? product.rarity : null;
    public string DisplayName => product != null ? product.DisplayName : "";
    public bool IsAppraised => appraisal != Appraisal.None;
    public bool IsCleaned => cleaned > 0;
    // the condition the shop prices it with: its own, or the shop's default when it never got one
    public ConditionSO Condition
    {
        get
        {
            if (condition != null) return condition;
            ShopManager shop = ShopManager.instance;
            return shop != null && shop.Settings != null ? shop.Settings.defaultCondition : null;
        }
    }
    // a pristine item came in without a speck on it: it counts as fully cleaned
    public bool IsSpotless
    {
        get
        {
            ConditionSO c = Condition;
            return cleaned >= 100 || (c != null && !c.CanBeCleaned);
        }
    }
    // 0..1, how much of the cleaning bonus this item has
    public float CleanFraction => IsSpotless ? 1f : Mathf.Clamp01(cleaned / 100f);

    public ShopItem WithCondition(ConditionSO newCondition)
    {
        ShopItem copy = this;
        copy.condition = newCondition;
        return copy;
    }

    public ShopItem WithCleaned(int percent)
    {
        ShopItem copy = this;
        copy.cleaned = Mathf.Clamp(percent, 0, 100);
        return copy;
    }

    // the condition's grime on a spawned model, minus whatever the bench already took off
    public void ApplyLook(GameObject model)
    {
        ConditionSO c = Condition;
        if (model != null && c != null) c.ApplyTo(model, 1f - CleanFraction);
    }

    public ShopItem WithAppraisal(Appraisal result)
    {
        ShopItem copy = this;
        copy.appraisal = result;
        return copy;
    }

    // same product, same condition, same appraisal stamp, cleaned as far. The hidden fake flag is left out on purpose:
    // if fakes refused to stack the player could spot them for free
    public bool StacksWith(ShopItem other)
    {
        return product != null && product == other.product && condition == other.condition && appraisal == other.appraisal
               && cleaned == other.cleaned;
    }

    // "Certified" / "Forgery" / "Doubtful", empty when not appraised
    public string AppraisalLabel
    {
        get
        {
            switch (appraisal)
            {
                case Appraisal.Certified: return "<color=#8fd18b>Certified</color>";
                case Appraisal.Forgery: return "<color=#d9795e>Forgery</color>";
                case Appraisal.Doubtful: return "<color=#c9a46a>Doubtful</color>";
                default: return "";
            }
        }
    }
}
