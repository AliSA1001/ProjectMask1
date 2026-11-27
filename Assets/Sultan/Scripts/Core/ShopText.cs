using System;
using System.Globalization;
using UnityEngine;

public static class ShopText
{
    public static string Money(long amount) => "$" + amount.ToString("N0", CultureInfo.InvariantCulture);
    public static string Clock(float hours) => TimeSpan.FromHours(hours).ToString(@"hh\:mm");
    public static string Percent(float fraction) => $"{fraction * 100f:0}%";
    public static string Colored(string text, Color color) => $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{text}</color>";

    public static string Condition(InventoryStack stack) =>
        $"Condition {stack.Durability:0}" + (stack.Ammo > 0 ? $"   Ammo {stack.Ammo}" : string.Empty);
}
