using UnityEngine;

// tuning for the cup game: the bet, what a win pays and how fast the dealer shuffles.
// One asset for every table in the game so the numbers stay in one place
[CreateAssetMenu(fileName = "CupGameSettings", menuName = "Shop/Cup Game Settings")]
public class CupGameSettingsSO : ScriptableObject
{
    [Header("Money")]
    [Min(0)] public int bet = 10;
    [Tooltip("What a win pays, the bet included. 2 = you get your bet back twice")]
    [Min(1f)] public float payoutMultiplier = 2f;

    [Header("Round")]
    [Tooltip("How long the ball stays visible before the cups go down")]
    public float showTime = 1.2f;
    [Tooltip("Lifting and dropping a cup")]
    public float liftTime = 0.3f;
    [Min(1)] public int swaps = 6;
    [Tooltip("Extra swaps for every win in a row, the game gets harder the longer you keep winning")]
    [Min(0)] public int extraSwapsPerWin = 2;
    [Min(0)] public int maxExtraSwaps = 8;

    [Header("Speed")]
    [Tooltip("Seconds for one swap on the first round")]
    public float swapTime = 0.3f;
    [Tooltip("The swap time gets multiplied by this for every win in a row")]
    [Range(0.5f, 1f)] public float swapSpeedUpPerWin = 0.85f;
    public float minSwapTime = 0.1f;
    [Tooltip("Little pause between two swaps")]
    public float pauseBetweenSwaps = 0.05f;
    [Tooltip("How wide the cups swing around each other while swapping. The curve only reaches half of " +
             "this, so two cups passing each other end up this far apart - keep it over a cup width")]
    public float swapArc = 0.5f;
    [Tooltip("0 = the player can think as long as he wants")]
    public float pickTimeLimit = 6f;
    [Tooltip("Pause before the chosen cup goes up")]
    public float revealDelay = 0.4f;
    [Tooltip("How long the result stays on screen before the player gets control back")]
    public float resultTime = 1.8f;

    [Header("Dealer lines")]
    public string lineStart = "Keep your eyes on the ball";
    public string lineShuffle = "...";
    public string linePick = "Where is it?";
    public string lineWin = "Lucky one. Again?";
    public string lineLose = "Better luck next time";
    public string lineTimeUp = "Too slow, the money is mine";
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
