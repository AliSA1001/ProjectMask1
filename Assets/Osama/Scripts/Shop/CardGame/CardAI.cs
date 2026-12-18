using System;
using System.Collections.Generic;

// what one player can honestly know: his own cards, everything that lies open, how many cards the other one holds and
// what the lens showed. The opponent's head only ever gets one of these, so he cannot peek at your hand
public class CardSight
{
    public class Hidden
    {
        public int index;            // where it lies in the other row
        public bool looked;
        public bool fake;            // only means something after a look
    }

    public CardRulesSO rules;
    public int side;
    public List<CardSO> hand;
    public int round, myWins, theirWins;
    public int myTotal;          // my own masked cards count, I know them
    public int theirOpenTotal;
    public int myMasked, theirHand, myRowCount, theirRowCount, candle, theirCandle;
    public bool theyPassed, iAmShielded, theyAreShielded;
    public int myStrongestOpen, theirStrongestOpen, myOpenCards, theirOpenCards, myMonsters, theirMonsters, myVillagers, theirVillagers;
    public int fogLoss, theirFogLoss;   // what a black fog would take from each side
    public List<Hidden> hidden = new List<Hidden>();
    public List<CardSO> knownInTheirHand;
    public int bestInMyDiscard;
    public readonly Dictionary<CardFamily, int> myFamilies = new Dictionary<CardFamily, int>();

    public static CardSight Of(CardMatch m, int side)
    {
        int other = 1 - side;
        var s = new CardSight
        {
            rules = m.rules, side = side, hand = new List<CardSO>(m.hand[side]), round = m.Round,
            myWins = m.wins[side], theirWins = m.wins[other], myTotal = m.Total(side), theirOpenTotal = m.OpenTotal(other),
            myMasked = m.MaskedCount(side), theirHand = m.hand[other].Count, myRowCount = m.row[side].Count, theirRowCount = m.row[other].Count, candle = m.candle[side], theirCandle = m.candle[other],
            theyPassed = m.passed[other], iAmShielded = m.shielded[side], theyAreShielded = m.shielded[other],
            knownInTheirHand = new List<CardSO>(m.seenInHand[side])
        };
        const int fog = 4;
        foreach (PlacedCard p in m.row[side])
        {
            if (p.masked) continue;
            int v = m.Value(p);
            s.myOpenCards++;
            s.myStrongestOpen = Math.Max(s.myStrongestOpen, v);
            s.fogLoss += Math.Max(0, v - fog);
            s.myFamilies.TryGetValue(p.card.family, out int n);
            s.myFamilies[p.card.family] = n + 1;
            if (p.card.family == CardFamily.Monster) s.myMonsters++;
            if (p.card.family == CardFamily.Villager) s.myVillagers++;
        }
        for (int i = 0; i < m.row[other].Count; i++)
        {
            PlacedCard p = m.row[other][i];
            if (p.masked)
            {
                var h = new Hidden { index = i, looked = p.lensed[side] };
                if (h.looked) h.fake = p.card.fake;
                s.hidden.Add(h);
                continue;
            }
            int v = m.Value(p);
            s.theirOpenCards++;
            s.theirStrongestOpen = Math.Max(s.theirStrongestOpen, v);
            s.theirFogLoss += Math.Max(0, v - fog);
            if (p.card.family == CardFamily.Monster) s.theirMonsters++;
            if (p.card.family == CardFamily.Villager) s.theirVillagers++;
        }
        foreach (CardSO c in m.discard[side])
            if (!c.fake && !c.IsEvent) s.bestInMyDiscard = Math.Max(s.bestInMyDiscard, c.strength);
        return s;
    }
}

// the opponent's head. It weighs what every move wins now against what the card would be worth later, and how badly
// the round is needed. The four numbers in CardOpponentSO give him his character
public class CardAI
{
    private readonly CardOpponentSO who;
    private readonly Random random;

    // how hard the last decision was, 0..1. The body uses it to hesitate
    public float Doubt { get; private set; }

    public CardAI(CardOpponentSO who, int seed)
    {
        this.who = who;
        random = new Random(seed);
    }

    // which masked card to look at with the lens before moving, -1 = none. A look costs candle, so only when the
    // round is close enough for one card to matter, and only with enough candle left to call a fake afterwards
    public int WantsLook(CardSight s)
    {
        if (s.hidden.Count == 0 || s.candle < s.rules.lensCost + s.rules.accuseCost) return -1;
        float theirs = s.theirOpenTotal;
        foreach (CardSight.Hidden h in s.hidden) theirs += Worth(h);
        bool close = Math.Abs(s.myTotal - theirs) < 9f;
        float want = (s.theyPassed || s.round == 2 ? 0.7f : 0.15f) + 0.35f * who.suspicion;
        if (!close) want *= 0.3f;
        foreach (CardSight.Hidden h in s.hidden)
            if (!h.looked && random.NextDouble() < want) return h.index;
        return -1;
    }

    public CardMove Decide(CardSight s)
    {
        float theirs = s.theirOpenTotal;
        foreach (CardSight.Hidden h in s.hidden) theirs += Worth(h);
        float lead = s.myTotal - theirs;
        bool mustWin = s.theirWins == CardMatch.RoundsToWin - 1;

        // every move with what it is worth right now and what it costs later
        var moves = new List<(CardMove move, float gain, float cost)>();
        for (int i = 0; i < s.hand.Count; i++)
        {
            CardSO c = s.hand[i];
            if (c.cost > s.candle) continue;
            if (!c.fake && (c.IsEvent || (c.power == CardPower.Spy ? s.theirRowCount : s.myRowCount) < s.rules.rowSize)) moves.Add((new CardMove(CardMoveType.Play, i), Gain(s, c), Keep(s, c)));
            if (!c.IsEvent && s.myRowCount < s.rules.rowSize && s.myMasked < s.rules.maxMasked && (c.fake || WantsToBluff(c)))
                moves.Add((new CardMove(CardMoveType.PlayMasked, i), c.strength - (c.fake ? 1.2f : 0f), c.strength * 0.75f));
        }
        if (s.candle >= s.rules.accuseCost) foreach (CardSight.Hidden h in s.hidden)
        {
            float fake = FakeChance(h);
            float gain = fake * (Worth(h) + s.rules.catchBonus) - (1f - fake) * (s.rules.honestBonus + 0.5f);
            gain += (who.suspicion - 0.5f) * 3f;
            if (gain > 0f) moves.Add((new CardMove(CardMoveType.Accuse, h.index), gain, 0f));
        }

        Doubt = 0.3f;
        if (s.theyPassed) return AnswerPass(s, moves, lead, mustWin);
        if (WantsToPass(s, lead, mustWin) || moves.Count == 0) return new CardMove(CardMoveType.Pass);

        // the round still runs: the best bargain, not simply the strongest card
        float need = mustWin ? 0.45f : s.round == 0 ? 0.8f : 0.62f;
        CardMove best = new CardMove(CardMoveType.Pass);
        float bestScore = float.MinValue, second = float.MinValue;
        foreach ((CardMove move, float gain, float cost) in moves)
        {
            // what is left of the candle has to last for the other cards too
            int wax = move.type == CardMoveType.Accuse ? s.rules.accuseCost : s.hand[move.index].cost;
            float score = gain - cost * need - wax * (s.candle < 9 ? 0.3f : 0.15f) + (float)random.NextDouble() * 1.2f;
            if (random.NextDouble() < who.mistakes) score += (float)random.NextDouble() * 7f - 2f;
            if (score > bestScore)
            {
                second = bestScore;
                bestScore = score;
                best = move;
            }
            else if (score > second) second = score;
        }
        Doubt = Clamp01(1f - (bestScore - second) / 3f);
        return best;
    }

    // the other one is done: win as cheaply as possible, or let it go
    private CardMove AnswerPass(CardSight s, List<(CardMove move, float gain, float cost)> moves, float lead, bool mustWin)
    {
        // he passed first, so a tie is his. Hidden cards are a guess, so keep a little on top
        float safe = s.hidden.Count > 0 ? 2.5f : 0.5f;
        if (lead >= safe) return new CardMove(CardMoveType.Pass);

        CardMove cheapest = new CardMove(CardMoveType.Pass);
        float cheapestCost = float.MaxValue;
        CardMove biggest = cheapest;
        float biggestGain = 0f;
        float reach = 0f;
        var gains = new List<float>();
        foreach ((CardMove move, float gain, float cost) in moves)
        {
            if (move.type != CardMoveType.Accuse) gains.Add(gain);
            if (lead + gain >= safe && cost < cheapestCost)
            {
                cheapestCost = cost;
                cheapest = move;
            }
            if (gain > biggestGain)
            {
                biggestGain = gain;
                biggest = move;
            }
        }
        if (cheapestCost < float.MaxValue) return cheapest;

        // no single move does it. How many would it take?
        gains.Sort((a, b) => b.CompareTo(a));
        while (gains.Count > 1 + s.candle / 4) gains.RemoveAt(gains.Count - 1); // the candle does not last for more
        int count = 0;
        while (count < gains.Count && lead + reach < safe) reach += Math.Max(0f, gains[count++]);
        int willing = mustWin ? 99 : 1 + (int)Math.Round(2f * (1f - who.patience));
        Doubt = 0.8f;
        if (lead + reach >= safe && count <= willing && biggestGain > 0f) return biggest;
        if (mustWin && biggestGain > 0f) return biggest; // nothing to lose any more
        return new CardMove(CardMoveType.Pass);
    }

    private bool WantsToPass(CardSight s, float lead, bool mustWin)
    {
        if (s.hand.Count == 0) return s.hidden.Count == 0 || lead > 0f;
        // the deciding round for both: stop only when they cannot catch up any more
        float theyCan = Math.Min(s.theirHand * 5f, s.theirCandle * 1.45f);
        if (mustWin) return lead > theyCan + 1f;
        if (s.myWins == 1 && lead > theyCan) return true;

        int ahead = s.hand.Count - s.theirHand;
        float enough = 11f - 5f * who.patience - Math.Min(3, ahead) * 0.8f;
        if (lead >= enough && s.myRowCount >= 3) return true;                       // far ahead: they need two cards to answer
        float hopeless = -(13f - 5f * who.patience);
        if (lead <= hopeless && s.hand.Count > 2) return true;                      // too far behind: keep the cards
        return s.round == 0 && s.hand.Count <= 4 && lead > -2f && lead < 5f && random.NextDouble() < 0.35f + 0.3f * who.patience;
    }

    private bool WantsToBluff(CardSO c)
    {
        double chance = who.bluff * (c.power == CardPower.None ? 1f : c.power == CardPower.Trap ? 1.6f : 0.15f);
        return random.NextDouble() < chance;
    }

    // what playing it open does to the difference between both sides, now
    private static float Gain(CardSight s, CardSO c)
    {
        s.myFamilies.TryGetValue(c.family, out int same);
        switch (c.power)
        {
            case CardPower.Charge: return c.strength + (s.candle - c.cost < 10 && s.hand.Count > 2 ? c.amount * 0.6f : 0.5f);
            case CardPower.Douse: return c.strength + (s.theyPassed ? 0f : Math.Min(c.amount, s.theirCandle) * 0.7f);
            case CardPower.Pack: return c.strength + same * c.amount;
            case CardPower.HelpWeakest: return c.strength + (s.myOpenCards > 0 ? c.amount : 0);
            case CardPower.Strike: return c.strength + (s.theyAreShielded ? 0 : Math.Min(c.amount, s.theirStrongestOpen));
            case CardPower.StrikeAll: return c.strength + (s.theyAreShielded ? 0 : c.amount * s.theirOpenCards);
            case CardPower.Draw: return c.strength + 3.5f * c.amount;
            case CardPower.SeeHand: return c.strength + 1f;
            case CardPower.Spy: return -c.strength + 4.5f * c.amount;
            case CardPower.DigUp: return c.strength + s.bestInMyDiscard * 0.7f;
            case CardPower.TakeBack: return c.strength - 1f;
            case CardPower.Unmask: return c.strength + (s.hidden.Count > 0 ? 3f : 0f);
            case CardPower.UnmaskAll: return c.strength + s.hidden.Count * 3f;
            case CardPower.Mirror: return s.theirStrongestOpen;
            case CardPower.Shield: return c.strength + 0.8f;
            case CardPower.Stays: return c.strength + (s.round < 2 ? c.strength * 0.8f : 0f);
            case CardPower.Keepsake: return c.strength + 1.5f;
            case CardPower.BloodMoon: return 2.5f + (s.myMonsters - s.theirMonsters) * c.amount + (s.theirVillagers - s.myVillagers);
            case CardPower.BlackFog: return 2.5f + (s.theyAreShielded ? 0 : s.theirFogLoss) - (s.iAmShielded ? 0 : s.fogLoss);
            default: return c.strength;
        }
    }

    // what the card could still do later
    private static float Keep(CardSight s, CardSO c)
    {
        switch (c.power)
        {
            case CardPower.Strike: return c.strength + c.amount;
            case CardPower.StrikeAll: return c.strength + c.amount * 4;
            case CardPower.Spy: return 1f;
            case CardPower.Draw: return c.strength;
            case CardPower.Charge:
            case CardPower.Douse: return c.strength + 2f;
            case CardPower.Mirror: return 6.5f;
            case CardPower.BloodMoon:
            case CardPower.BlackFog: return 6f;
            case CardPower.Unmask:
            case CardPower.UnmaskAll: return c.strength + 1.5f;
            case CardPower.DigUp: return s.round == 0 ? c.strength + 5f : c.strength;
            default: return c.strength;
        }
    }

    // a guess. A fake is strong, an honest card under a mask is mostly a plain one
    private static float Worth(CardSight.Hidden h)
    {
        if (!h.looked) return 6f;
        return h.fake ? 8f : 4.5f;
    }

    // the lens says it for sure
    private static float FakeChance(CardSight.Hidden h)
    {
        if (!h.looked) return 0.45f;
        return h.fake ? 1f : 0f;
    }

    private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
}
