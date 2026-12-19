using System.Collections.Generic;
using TMPro;
using UnityEngine;

// the numbers of the card game, shared by every table
[CreateAssetMenu(fileName = "CardRules", menuName = "Shop/Cards/Rules")]
public class CardRulesSO : ScriptableObject
{
    [Header("Cards")]
    [Tooltip("The cards the player owns at the start, and his first deck. The same card can be in it twice")]
    public CardSO[] starterDeck;
    [Tooltip("Cards in the hand at the start")]
    [Min(1)] public int startHand = 8;
    [Tooltip("Cards both draw before the second and the third round")]
    [Min(0)] public int drawBetweenRounds = 1;
    [Tooltip("How many cards fit on one side of the table")]
    [Range(3, 9)] public int rowSize = 8;

    [Header("Candles")]
    [Tooltip("How much each player's candle holds at the start of a round. Every card costs a part of it")]
    [Min(1)] public int candle = 16;
    [Tooltip("The most a candle can be charged up to")]
    [Min(1)] public int candleMost = 24;
    [Tooltip("What it costs to call a masked card a fake")]
    [Min(0)] public int accuseCost = 2;

    [Header("Masks")]
    [Tooltip("How many masked cards one side can have on the table at once")]
    [Min(0)] public int maxMasked = 2;
    [Tooltip("Points for the one who catches a fake")]
    [Min(0)] public int catchBonus = 2;
    [Tooltip("Points for an honest card that was called a fake")]
    [Min(0)] public int honestBonus = 4;

    [Header("Lens")]
    [Tooltip("What one look under a mask costs of the candle. It does not cost the turn")]
    [Min(0)] public int lensCost = 3;
    [Tooltip("The card maker's stamp under the mask of every honest card. The same stamps as the appraisal desk in the shop")]
    public HallmarkSO seal;
    [Tooltip("What a forgery shows under the lens instead, as well as the near copies of the seal: glue, a mould seam, REPLICA")]
    public Sprite[] fakeTells;

    [Header("Your deck")]
    [Tooltip("Fewest cards a deck may have")]
    [Min(1)] public int deckLeast = 12;
    [Tooltip("Most cards a deck may have")]
    [Min(1)] public int deckMost = 20;
    [Tooltip("How many copies of one card the player can own, and so put in his deck")]
    [Min(1)] public int copiesMost = 2;

    [Header("Language")]
    [Tooltip("The cards, and the box that explains what the mouse is on, are written in Arabic")]
    public bool arabic = true;
    [Tooltip("Arabic font for the names on the cards and the chalk on their backs")]
    public TMP_FontAsset arabicTitleFont;
    [Tooltip("Arabic font for what the cards do, the village talk and the box")]
    public TMP_FontAsset arabicTextFont;
    [Tooltip("How much bigger what the cards do and their small story are written in Arabic than in English. Its letters are smaller at the same size")]
    [Range(1f, 1.6f)] public float arabicTextSize = 1.25f;

    // the rules of the table that is in the scene. The cards ask it which language to write in
    public static CardRulesSO Current { get; private set; }
    public static bool Arabic => Current != null && Current.arabic && Current.arabicTextFont != null;

    public void Use() => Current = this;

    // what the lens finds under the mask of this card: the true seal, or on a forgery always the same forger's mark
    public Sprite MarkUnder(CardSO card)
    {
        if (card == null || seal == null) return null;
        if (!card.fake) return seal.genuine;
        var marks = new List<Sprite>();
        if (seal.fakes != null) foreach (Sprite s in seal.fakes) if (s != null) marks.Add(s);
        if (fakeTells != null) foreach (Sprite s in fakeTells) if (s != null) marks.Add(s);
        if (marks.Count == 0) return null;
        int hash = 0;
        foreach (char ch in card.id ?? "") hash = hash * 31 + ch;
        return marks[(hash & 0x7fffffff) % marks.Count];
    }
}
