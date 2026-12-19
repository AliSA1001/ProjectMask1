using UnityEngine;

public enum CardFamily { Villager, Monster, Mask, Antique, Weapon, Event }

// what a card does. It only works when the card is played face up, a masked card keeps its power asleep
public enum CardPower
{
    None,
    Pack,        // + amount for each other card of the same family on your side
    HelpWeakest, // your weakest card gets + amount
    Strike,      // the other side's strongest card loses amount
    StrikeAll,   // every card on the other side loses amount
    Draw,        // draw amount cards
    SeeHand,     // look at amount cards in the other hand
    Spy,         // lies down on the other side, you draw amount cards
    DigUp,       // your strongest discarded card comes back to your hand
    TakeBack,    // your strongest other card goes back to your hand and your candle gets amount
    Unmask,      // turns up one hidden card of the other side
    UnmaskAll,   // turns up all of them
    Mirror,      // becomes as strong as the other side's strongest card
    Shield,      // your side can not be hurt this round
    Stays,       // stays on the table for the next round and gets + amount
    Trap,        // accused while masked it gets + amount on top
    Charge,      // your candle burns higher by amount
    Douse,       // the other side's candle loses amount
    Keepsake,    // win the round with it on the table and you draw amount more
    BloodMoon,   // event: every monster gets + amount, every villager loses 1
    BlackFog     // event: no card is worth more than amount this round
}

// one card of the village's game. Right click > Create > Shop > Cards > Card
[CreateAssetMenu(fileName = "Card", menuName = "Shop/Cards/Card")]
public class CardSO : ScriptableObject
{
    [Tooltip("Never change this once players have the card, the saved collection remembers cards by it")]
    public string id;
    [Tooltip("Name on the card")]
    public string displayName;
    [Tooltip("What the card does, in one short sentence. Printed on the card")]
    [TextArea(2, 3)] public string rules;
    [Tooltip("A line of village talk under the rules. Can stay empty")]
    [TextArea(1, 3)] public string flavour;

    [Header("Arabic")]
    [Tooltip("Name on the card when the cards are in Arabic (Card Rules > Arabic)")]
    public string arabicName;
    [Tooltip("What the card does, in Arabic")]
    [TextArea(2, 3)] public string arabicRules;
    [Tooltip("The line of village talk, in Arabic. Can stay empty")]
    [TextArea(1, 3)] public string arabicFlavour;

    [Header("Game")]
    [Tooltip("The kind of card. Some powers count or hurt one family only")]
    public CardFamily family;
    [Tooltip("How much it is worth on the table")]
    [Min(0)] public int strength = 4;
    [Tooltip("What it costs to play: that much of the player's candle burns away")]
    [Min(0)] public int cost = 4;
    [Tooltip("A forgery: strong, but it can only be played masked, and it burns when somebody turns it over")]
    public bool fake;
    [Tooltip("What it does when played face up")]
    public CardPower power;
    [Tooltip("The number that goes with the power")]
    [Min(0)] public int amount;
    [Tooltip("The same rarities the shop uses. Only says how hard the card is to come by, not how good it is")]
    public RaritySO rarity;

    [Header("Look")]
    [Tooltip("Material of the card's face: paper, frame and picture. Name, number and text are written on top by the game")]
    public Material face;

    public bool IsEvent => family == CardFamily.Event;

    // what is written on the card, in the language of the table. A card without an arabic name stays english
    public bool InArabic => CardRulesSO.Arabic && !string.IsNullOrEmpty(arabicName);
    public string Title => InArabic ? arabicName : displayName;
    public string Rules => InArabic ? arabicRules : rules;
    public string Flavour => InArabic ? arabicFlavour : flavour;
}
