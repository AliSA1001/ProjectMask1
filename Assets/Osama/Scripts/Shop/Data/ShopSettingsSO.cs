using UnityEngine;

// global shop tuning. One asset for the whole game so nobody has to dig through scene objects
[CreateAssetMenu(fileName = "ShopSettings", menuName = "Shop/Shop Settings")]
public class ShopSettingsSO : ScriptableObject
{
    [Tooltip("written in front of every price and amount of money, $ -> $25")]
    public string currencySymbol = "$";
    [Tooltip("coins the player has when the game starts")]
    [Min(0)] public int startingMoney = 0;

    [Header("Used when an item has nothing set")]
    [Tooltip("condition for any found item that has none set, for example loot from a Loot Table with no conditions listed")]
    public ConditionSO defaultCondition;

    [Header("Appraisal desk")]
    [Tooltip("the appraisal desk's marks, lens and sounds")]
    public AppraisalSettingsSO appraisal;

    [Header("Sound")]
    [Tooltip("pick up / carry / put down sounds per kind of item. Empty = silent")]
    public ItemSoundsSO itemSounds;

    public static ConditionSO DefaultCondition =>
        ShopManager.instance != null && ShopManager.instance.Settings != null ? ShopManager.instance.Settings.defaultCondition : null;

    public string FormatMoney(int amount)
    {
        return currencySymbol + amount;
    }
}
