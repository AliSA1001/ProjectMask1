using UnityEngine;

// every number the double or nothing coin uses. One asset so we can tune it without opening code
[CreateAssetMenu(fileName = "CoinFlipSettings", menuName = "Shop/Minigames/Coin Flip Settings")]
public class CoinFlipSettingsSO : ScriptableObject
{
    [Header("Who offers")]
    [Tooltip("chance a customer turns up wanting to gamble, 0..1")]
    [Range(0f, 1f)] public float offerChance = 0.25f;
    [Tooltip("smallest basket total, in coins, a customer will gamble over. Nobody bets over pocket change")]
    [Min(0)] public int minBasketForOffer = 15;

    [Header("Odds")]
    [Tooltip("the player's chance to win one flip against an honest customer, 0..1. 0.5 = a fair coin")]
    [Range(0f, 1f)] public float baseWinChance = 0.5f;
    [Tooltip("every extra round is a little meaner, so pushing forever is a bad idea")]
    [Range(0f, 0.3f)] public float penaltyPerRound = 0.05f;
    [Tooltip("most flips in one go. Every win doubles the pot, after this many wins it gets paid out")]
    [Min(1)] public int maxRounds = 3;

    [Header("Cheaters")]
    [Tooltip("some customers bring their own coin. The tell shows on the mask")]
    [Range(0f, 1f)] public float cheaterChance = 0.25f;
    [Tooltip("the player's chance to win one flip against a cheater's coin, 0..1")]
    [Range(0f, 1f)] public float cheaterWinChance = 0.25f;

    [Header("Mercy, the player never sees this")]
    [Tooltip("losses in a row before we quietly start helping")]
    [Min(0)] public int mercyAfterLosses = 2;
    [Tooltip("added to the win chance for every loss in a row past Mercy After Losses")]
    [Range(0f, 0.5f)] public float mercyPerExtraLoss = 0.15f;
    [Tooltip("the win chance never goes above this, mercy included (and never below 0.05)")]
    [Range(0f, 1f)] public float maxWinChance = 0.85f;

    // round is 1 for the first flip of a session
    public float GetWinChance(int round, bool cheater, int lossStreak)
    {
        float chance = cheater ? cheaterWinChance : baseWinChance;
        chance -= penaltyPerRound * (round - 1);

        int extraLosses = lossStreak - mercyAfterLosses;
        if (extraLosses > 0) chance += mercyPerExtraLoss * extraLosses;

        return Mathf.Clamp(chance, 0.05f, maxWinChance);
    }
}
