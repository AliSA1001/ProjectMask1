using System;
using System.Globalization;
using UnityEngine;

public static class ShopText
{
    public static string Money(long amount) => "$" + amount.ToString("N0", CultureInfo.InvariantCulture);
    public static string Clock(float hours) => TimeSpan.FromHours(hours).ToString(@"hh\:mm");
    public static string Percent(float fraction) => $"{fraction * 100f:0}%";
    public static string Colored(string text, Color color) => $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{text}</color>";

    public static string Stamp(Appraisal appraisal) => appraisal switch
    {
        Appraisal.Certified => Colored("Certified", new Color(0.56f, 0.82f, 0.55f)),
        Appraisal.Forgery => Colored("Forgery", new Color(0.85f, 0.47f, 0.37f)),
        Appraisal.Doubtful => Colored("Doubtful", new Color(0.79f, 0.64f, 0.42f)),
        _ => string.Empty
    };

    public static string Label(ShopUnit unit)
    {
        string label = unit.Rarity != null ? unit.Rarity.Coloured(unit.Name) : unit.Name;
        if (unit.Cleaned > 0) label += " <size=80%>" + Cleaned(unit) + "</size>";
        if (unit.IsAppraised) label += " <size=80%>" + Stamp(unit.Appraisal) + "</size>";
        return label;
    }

    public static string Cleaned(ShopUnit unit) =>
        unit.Cleaned <= 0 ? string.Empty : Colored(unit.Cleaned >= 100 ? "Spotless" : $"Cleaned {unit.Cleaned}%", new Color(0.66f, 0.79f, 0.56f));

    public static string Condition(InventoryStack stack) =>
        $"Condition {stack.Durability:0}" + (stack.Ammo > 0 ? $"   Ammo {stack.Ammo}" : string.Empty);
}
