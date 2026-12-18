using UnityEngine;

// who sits on the other side of the table: his cards, how he thinks and what is at stake.
// Another villager who plays = another one of these, no code
[CreateAssetMenu(fileName = "CardOpponent", menuName = "Shop/Cards/Opponent")]
public class CardOpponentSO : ScriptableObject
{
    [Tooltip("Never change this once the game is out, the save remembers who was beaten by it")]
    public string id = "keeper";
    [Tooltip("Name the player sees")]
    public string displayName = "The Card Keeper";
    [Tooltip("His deck. The same card can be in it more than once")]
    public CardSO[] deck;
    [Tooltip("Everything he says, with the subtitles")]
    public CardVoiceSO voice;

    [Header("How he plays")]
    [Tooltip("How often he hides an honest card under a mask to make you doubt. 0 = only his fakes are masked")]
    [Range(0f, 1f)] public float bluff = 0.35f;
    [Tooltip("How quickly he calls your masked cards fakes")]
    [Range(0f, 1f)] public float suspicion = 0.5f;
    [Tooltip("How happy he is to give a round away and keep his cards for the next one")]
    [Range(0f, 1f)] public float patience = 0.5f;
    [Tooltip("How often he does not see the best move. 0 = never wrong")]
    [Range(0f, 1f)] public float mistakes = 0.22f;
    [Tooltip("Seconds he thinks about an easy move, and about a hard one")]
    public Vector2 thinkTime = new Vector2(1.1f, 3.4f);

    [Header("Stakes")]
    [Tooltip("What the player puts on the table to sit down")]
    [Min(0)] public int stake = 15;
    [Tooltip("What the player gets back for winning, his own stake included. Only for the first wins of the day, see below")]
    [Min(0)] public int prize = 35;
    [Tooltip("How many wins a day pay out. After that he only plays for the stake itself, so nobody gets rich here")]
    [Min(0)] public int paidWinsPerDay = 1;
    [Tooltip("Cards the player can win from him. Every win gives one he does not have yet, the rare ones less often. Once he has them all, a second copy")]
    public CardSO[] cardPrizes;
}
