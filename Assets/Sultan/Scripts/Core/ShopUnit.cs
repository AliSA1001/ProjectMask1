using UnityEngine;

public readonly struct ShopUnit
{
    private ShopUnit(ShopProduct product, InventoryStack stock, int days = 0, ConditionSO wear = null, int cleaned = 0,
        Appraisal appraisal = Appraisal.None, bool fake = false, bool found = false)
    {
        Product = product;
        Stock = stock;
        Days = days;
        Wear = wear;
        Cleaned = cleaned;
        Appraisal = appraisal;
        Fake = fake;
        Found = found;
    }

    public ShopProduct Product { get; }
    public InventoryStack Stock { get; }
    public int Days { get; }
    public ConditionSO Wear { get; }
    public int Cleaned { get; }
    public Appraisal Appraisal { get; }
    public bool Fake { get; }
    public bool Found { get; }
    public bool IsEmpty => Product == null;
    public bool IsTracked => !Stock.IsEmpty;
    public bool IsSpotless => Cleaned >= 100 || Wear != null && !Wear.CanBeCleaned;
    public bool IsClean => Wear == null || IsSpotless || Wear.priceMultiplier >= 1f;
    public string Name => Product.DisplayName;

    public int Price
    {
        get
        {
            float state = (Wear != null ? Wear.priceMultiplier : 1f) * (1f + CleanFraction * ShopSettingsSO.CleanBonus);
            return Mathf.Max(1, Mathf.RoundToInt(Product.Price * (Found ? state : Mathf.Min(1f, state)) * AppraisalMultiplier));
        }
    }

    private float CleanFraction => IsSpotless ? 1f : Cleaned / 100f;

    private float AppraisalMultiplier =>
        Appraisal != Appraisal.None && ShopManager.instance != null && ShopManager.instance.Settings.appraisal != null
            ? ShopManager.instance.Settings.appraisal.PriceMultiplier(Appraisal)
            : 1f;

    public static ShopUnit Loose(ShopProduct product) => new ShopUnit(product, default);

    public static ShopUnit Tracked(ShopProduct product, InventoryStack stock) =>
        product == null || stock.IsEmpty ? default : new ShopUnit(product, stock.WithAmount(1));

    public static ShopUnit Of(ShopProduct product, InventoryStack stock, int days, ConditionSO wear, int cleaned, Appraisal appraisal, bool fake, bool found) =>
        product == null ? default : new ShopUnit(product, stock, days, wear, cleaned, appraisal, fake, found);

    public ShopUnit Aged(int days, ConditionSO wear) =>
        new ShopUnit(Product, Stock, days, wear, wear == Wear ? Cleaned : 0, Appraisal, Fake, Found);

    public bool StacksWith(ShopUnit other) =>
        Product == other.Product && Wear == other.Wear && Cleaned == other.Cleaned && Appraisal == other.Appraisal && Found == other.Found;

    public GameObject CreateDisplay(Transform parent)
    {
        GameObject display = Product.CreateDisplay(parent);
        if (Wear != null) Wear.ApplyTo(display, 1f - CleanFraction);
        return display;
    }
}
