using UnityEngine;

public enum Appraisal
{
    None,
    Certified,
    Forgery,
    Doubtful
}

public readonly struct ShopUnit
{
    private ShopUnit(ShopProduct product, InventoryStack stock, int days = 0, ConditionSO wear = null, int cleaned = 0,
        Appraisal appraisal = Appraisal.None, bool fake = false)
    {
        Product = product;
        Stock = stock;
        Days = days;
        Wear = wear;
        Cleaned = cleaned;
        Appraisal = appraisal;
        Fake = fake;
    }

    public ShopProduct Product { get; }
    public InventoryStack Stock { get; }
    public int Days { get; }
    public ConditionSO Wear { get; }
    public int Cleaned { get; }
    public Appraisal Appraisal { get; }
    public bool Fake { get; }
    public bool IsEmpty => Product == null;
    public bool IsTracked => !Stock.IsEmpty;
    public bool IsAppraised => Appraisal != Appraisal.None;
    public bool IsSpotless => Cleaned >= 100 || Wear != null && !Wear.CanBeCleaned;
    public bool IsClean => Wear == null || IsSpotless || Wear.priceMultiplier >= 1f;
    public string Name => Product.DisplayName;
    public RaritySO Rarity => Product.Rarity;
    public float CleanFraction => Mathf.Clamp01(Cleaned / 100f);

    public int Price => Mathf.Max(1, Mathf.RoundToInt(Product.Price * GradePrice * CleaningMultiplier(Cleaned) * StampMultiplier));

    private float GradePrice => Wear == null ? 1f : Wear.CanBeCleaned ? Mathf.Lerp(Wear.priceMultiplier, 1f, CleanFraction) : Wear.priceMultiplier;

    private float StampMultiplier => ShopProductCatalog.Current != null ? ShopProductCatalog.Current.StampMultiplier(Product, Appraisal) : 1f;

    public static ShopUnit Loose(ShopProduct product) => new ShopUnit(product, default);

    public static ShopUnit Tracked(ShopProduct product, InventoryStack stock) =>
        product == null || stock.IsEmpty ? default : new ShopUnit(product, stock.WithAmount(1));

    public static ShopUnit Of(ShopProduct product, InventoryStack stock, int days, ConditionSO wear, int cleaned, Appraisal appraisal, bool fake) =>
        product == null ? default : new ShopUnit(product, stock, days, wear, cleaned, appraisal, fake);

    public float CleaningMultiplier(int percent) => 1f + Mathf.Clamp01(percent / 100f) * Product.CleaningBonus;

    public ShopUnit Aged(int days, ConditionSO wear) =>
        new ShopUnit(Product, Stock, days, wear, wear == Wear ? Cleaned : 0, Appraisal, Fake);

    public ShopUnit WithCleaned(int percent)
    {
        int cleaned = Mathf.Clamp(percent, 0, 100);
        bool spotless = cleaned >= 100 && Wear != null && Wear.CanBeCleaned;
        return new ShopUnit(Product, Stock, spotless ? 0 : Days, spotless ? null : Wear, cleaned, Appraisal, Fake);
    }

    public ShopUnit WithAppraisal(Appraisal result) => new ShopUnit(Product, Stock, Days, Wear, Cleaned, result, Fake);

    public bool StacksWith(ShopUnit other) =>
        Product == other.Product && Wear == other.Wear && Cleaned == other.Cleaned && Appraisal == other.Appraisal;

    public void ApplyLook(GameObject model)
    {
        if (Wear != null) Wear.ApplyTo(model, 1f - CleanFraction);
    }

    public GameObject CreateDisplay(Transform parent)
    {
        GameObject display = Product.CreateDisplay(parent);
        ApplyLook(display);
        return display;
    }
}
