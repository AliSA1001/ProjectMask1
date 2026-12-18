using System;
using System.Collections.Generic;
using UnityEngine;

// every moment somebody at the table can say something about
public enum CardMoment
{
    Greet, Sit, NoMoney, Start, RoundTwo, RoundLast,
    PlayerStrong, PlayerWeak, PlayerMasks, PlayerAbility,
    SelfStrong, SelfMasks, SelfAbility,
    Accuse, AccuseRight, AccuseWrong, Caught, NotCaught,
    LensPlayer, LensSelf, Hurry, PassSelf, PassPlayer,
    RoundWon, RoundLost, MatchWon, MatchLost, Again, Leave, Forfeit
}

// what an opponent says and when. Several lines per moment, he never says the same one twice in a row
[CreateAssetMenu(fileName = "CardVoice", menuName = "Shop/Cards/Voice")]
public class CardVoiceSO : ScriptableObject
{
    [Serializable]
    public class Line
    {
        [Tooltip("When he says it")]
        public CardMoment moment;
        [Tooltip("The subtitle")]
        [TextArea(1, 2)] public string text;
        [Tooltip("The recording. Empty = only the subtitle shows")]
        public AudioClip clip;
    }

    [Tooltip("All lines, in any order")]
    public Line[] lines;

    private readonly Dictionary<CardMoment, Line> last = new Dictionary<CardMoment, Line>();

    public Line Pick(CardMoment moment)
    {
        if (lines == null) return null;
        last.TryGetValue(moment, out Line before);
        Line pick = null;
        int seen = 0;
        foreach (Line l in lines)
        {
            if (l.moment != moment || l == before) continue;
            seen++;
            if (UnityEngine.Random.Range(0, seen) == 0) pick = l;
        }
        if (pick == null) pick = before;
        if (pick != null) last[moment] = pick;
        return pick;
    }
}
