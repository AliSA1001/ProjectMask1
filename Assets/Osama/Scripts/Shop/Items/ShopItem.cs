using System;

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
    public ProductSO product;
    public ConditionSO condition;
    // hidden truth, only the appraisal desk shows it. The player never sees this flag directly
    public bool fake;
    public Appraisal appraisal;

    public ShopItem(ProductSO product, ConditionSO condition, bool fake = false, Appraisal appraisal = Appraisal.None)
    {
        this.product = product;
        this.condition = condition;
        this.fake = fake;
        this.appraisal = appraisal;
    }

    public static readonly ShopItem None = default;

    public bool IsValid => product != null;
    public RaritySO Rarity => product != null ? product.rarity : null;
    public string DisplayName => product != null ? product.DisplayName : "";
    public bool IsAppraised => appraisal != Appraisal.None;

    public ShopItem WithCondition(ConditionSO newCondition)
    {
        ShopItem copy = this;
        copy.condition = newCondition;
        return copy;
    }

    public ShopItem WithAppraisal(Appraisal result)
    {
        ShopItem copy = this;
        copy.appraisal = result;
        return copy;
    }

    // same product, same condition, same appraisal stamp. The hidden fake flag is left out on purpose:
    // if fakes refused to stack the player could spot them for free
    public bool StacksWith(ShopItem other)
    {
        return product != null && product == other.product && condition == other.condition && appraisal == other.appraisal;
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
