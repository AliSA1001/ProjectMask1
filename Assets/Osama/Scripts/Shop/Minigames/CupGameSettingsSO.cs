using UnityEngine;

// tuning for the cup game: the bet, what a win pays and how fast the dealer shuffles.
// One asset for every table in the game so the numbers stay in one place
[CreateAssetMenu(fileName = "CupGameSettings", menuName = "Shop/Minigames/Cup Game Settings")]
public class CupGameSettingsSO : ScriptableObject
{
    [Header("Money")]
    [Tooltip("Coins the player puts down for one round, taken when the round starts")]
    [Min(0)] public int bet = 10;
    [Tooltip("What a win pays, the bet included. 2 = you get your bet back twice")]
    [Min(1f)] public float payoutMultiplier = 2f;

    [Header("Round")]
    [Tooltip("Seconds the ball stays visible before the cups go down")]
    [Min(0f)] public float showTime = 1.2f;
    [Tooltip("Seconds for lifting and dropping a cup")]
    [Min(0f)] public float liftTime = 0.3f;
    [Tooltip("How many times the dealer swaps two cups on the first round")]
    [Min(1)] public int swaps = 6;
    [Tooltip("Extra swaps for every win in a row, the game gets harder the longer you keep winning")]
    [Min(0)] public int extraSwapsPerWin = 2;
    [Tooltip("Most extra swaps a win streak can add")]
    [Min(0)] public int maxExtraSwaps = 8;

    [Header("Speed")]
    [Tooltip("Seconds for one swap on the first round")]
    [Min(0f)] public float swapTime = 0.3f;
    [Tooltip("The swap time gets multiplied by this for every win in a row")]
    [Range(0.5f, 1f)] public float swapSpeedUpPerWin = 0.85f;
    [Tooltip("Fastest a swap can get, in seconds, however long the win streak")]
    [Min(0f)] public float minSwapTime = 0.1f;
    [Tooltip("Little pause between two swaps, in seconds")]
    [Min(0f)] public float pauseBetweenSwaps = 0.05f;
    [Tooltip("How wide the cups swing around each other while swapping. The curve only reaches half of " +
             "this, so two cups passing each other end up this far apart - keep it over a cup width")]
    public float swapArc = 0.5f;
    [Tooltip("Seconds the player has to pick a cup. Out of time = the bet is lost. 0 = the player can think as long as he wants")]
    [Min(0f)] public float pickTimeLimit = 6f;
    [Tooltip("Pause before the chosen cup goes up, in seconds")]
    [Min(0f)] public float revealDelay = 0.4f;
    [Tooltip("Seconds the result stays on screen before the player gets control back")]
    [Min(0f)] public float resultTime = 1.8f;

    [Header("Dealer lines")]
    [Tooltip("What the dealer says while showing the ball")]
    public string lineStart = "Keep your eyes on the ball";
    [Tooltip("What the dealer says while shuffling")]
    public string lineShuffle = "...";
    [Tooltip("What the dealer says when it is the player's turn to pick")]
    public string linePick = "Where is it?";
    [Tooltip("What the dealer says after a win")]
    public string lineWin = "Lucky one. Again?";
    [Tooltip("What the dealer says after a wrong pick")]
    public string lineLose = "Better luck next time";
    [Tooltip("What the dealer says when the pick timer runs out")]
    public string lineTimeUp = "Too slow, the money is mine";
    [Tooltip("What the dealer says when the player can't afford the bet")]
    public string lineNoMoney = "Come back when you have money";

    // more wins in a row = more swaps
    public int GetSwaps(int winStreak)
    {
        return swaps + Mathf.Min(extraSwapsPerWin * winStreak, maxExtraSwaps);
    }

    // ... and faster ones, down to minSwapTime
    public float GetSwapTime(int winStreak)
    {
        return Mathf.Max(minSwapTime, swapTime * Mathf.Pow(swapSpeedUpPerWin, winStreak));
    }

    public int GetPayout()
    {
        return Mathf.RoundToInt(bet * payoutMultiplier);
    }
}
