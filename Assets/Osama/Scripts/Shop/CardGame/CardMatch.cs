using System;
using System.Collections.Generic;

public enum CardMoveType { Play, PlayMasked, Accuse, Pass }

// one decision. index = the card in the hand, or the masked card in the other row for Accuse.
// target = a card in your own row the played card works on (The Broken Mask: the one that goes back), -1 = its own choice
public struct CardMove
{
    public CardMoveType type;
    public int index;
    public int target;

    public CardMove(CardMoveType type, int index = 0, int target = -1)
    {
        this.type = type;
        this.index = index;
        this.target = target;
    }
}

// a card lying on the table
public class PlacedCard
{
    public CardSO card;
    public int owner;   // whose deck it came from
    public int side;    // in which row it lies (a spy lies in the other one)
    public bool masked;
    public bool settled; // its mask came off at the end of the round: it counts exactly what it counted hidden
    public int change;  // what strikes, help and bonuses did to it
    public bool[] lensed = new bool[2]; // who has looked under the mask
}

public enum CardEventType
{
    Draw, Play, Mask, Reveal, Burn, Change, ToHand, Moon, Fog, Shield, Candle, SeeHand, Look, Accuse, Pass, Bonus, RoundEnd, Discard, RoundStart, MatchEnd
}

// what just happened, in order. The table shows these one after the other
public struct CardEvent
{
    public CardEventType type;
    public int side;          // who did it, or who it happened to
    public PlacedCard placed;
    public CardSO card;
    public int amount;
    public bool flag;         // Accuse: it was a fake. Candle: the other side did it

    // how the table stood right after it. The match itself is already further on when the table shows this
    public CardCount[] counts;
    public int mine;          // the player's total, his own masked cards included
    public int theirs;        // the opponent's total, masked cards left out
    public int theirMasks;
    public int myCandle, theirCandle;
}

public struct CardCount
{
    public PlacedCard placed;
    public int value;
}

// the rules of UNDER THE MASK and nothing else: no Unity objects, no pictures, no waiting. The table asks it what is
// allowed, tells it what was done and shows the events it gives back. Side 0 is the player, side 1 the opponent
public class CardMatch
{
    public const int Player = 0;
    public const int Opponent = 1;
    public const int RoundsToWin = 2;

    public readonly CardRulesSO rules;
    public readonly List<CardSO>[] deck = { new List<CardSO>(), new List<CardSO>() };
    public readonly List<CardSO>[] hand = { new List<CardSO>(), new List<CardSO>() };
    public readonly List<CardSO>[] discard = { new List<CardSO>(), new List<CardSO>() };
    public readonly List<PlacedCard>[] row = { new List<PlacedCard>(), new List<PlacedCard>() };
    public readonly int[] bonus = new int[2];
    public readonly int[] candle = new int[2]; // what is left to spend this round
    public readonly int[] wins = new int[2];
    public readonly bool[] passed = new bool[2];
    public readonly bool[] shielded = new bool[2];
    public readonly List<CardSO>[] seenInHand = { new List<CardSO>(), new List<CardSO>() }; // what side i saw in the other hand

    public int Round { get; private set; }  // 0, 1, 2
    public int Turn { get; private set; }
    public int Winner { get; private set; } = -1;
    public int LastRoundWinner { get; private set; } = -1;
    public bool BloodMoon { get; private set; }
    public int MoonAmount { get; private set; }
    public int FogLimit { get; private set; } = -1; // -1 = no fog
    public bool IsOver => Winner >= 0;

    private readonly Random random;
    private readonly List<CardEvent> events = new List<CardEvent>();
    private int firstToPass = -1;

    public CardMatch(CardRulesSO rules, IList<CardSO> playerDeck, IList<CardSO> opponentDeck, int seed)
    {
        this.rules = rules;
        random = new Random(seed);
        deck[0].AddRange(playerDeck);
        deck[1].AddRange(opponentDeck);
        for (int side = 0; side < 2; side++)
        {
            Shuffle(deck[side]);
            candle[side] = rules.candle;
        }
        for (int i = 0; i < rules.startHand; i++)
        {
            DrawCard(0);
            DrawCard(1);
        }
        Turn = random.Next(2);
        Add(CardEventType.RoundStart, Turn);
    }

    // everything that happened since the last call
    public List<CardEvent> TakeEvents()
    {
        var list = new List<CardEvent>(events);
        events.Clear();
        return list;
    }

    // ---------------------------------------------------------------- counting

    public int Value(PlacedCard p)
    {
        int v = p.card.strength + p.change;
        if (p.masked || p.settled) return Math.Max(0, v); // nothing on the table reaches a masked card

        if (p.card.power == CardPower.Pack)
            foreach (PlacedCard other in row[p.side])
                if (other != p && !other.masked && !other.settled && other.card.family == p.card.family) v += p.card.amount;

        if (BloodMoon && p.card.family == CardFamily.Monster) v += MoonAmount;
        if (BloodMoon && p.card.family == CardFamily.Villager && !shielded[p.side]) v -= 1;
        if (FogLimit >= 0 && !shielded[p.side]) v = Math.Min(v, FogLimit);
        return Math.Max(0, v);
    }

    public int Total(int side)
    {
        int sum = bonus[side];
        foreach (PlacedCard p in row[side]) sum += Value(p);
        return sum;
    }

    // what everybody at the table can count: the masked cards are left out
    public int OpenTotal(int side)
    {
        int sum = bonus[side];
        foreach (PlacedCard p in row[side])
            if (!p.masked) sum += Value(p);
        return sum;
    }

    public int MaskedCount(int side)
    {
        int n = 0;
        foreach (PlacedCard p in row[side])
            if (p.masked) n++;
        return n;
    }

    // ---------------------------------------------------------------- moves

    public bool CanDo(int side, CardMove move)
    {
        if (IsOver || Turn != side || passed[side]) return false;
        switch (move.type)
        {
            case CardMoveType.Pass:
                return true;
            case CardMoveType.Accuse:
                return candle[side] >= rules.accuseCost && InRange(move.index, row[1 - side].Count) && row[1 - side][move.index].masked
                    && row[1 - side][move.index].owner != side;
            case CardMoveType.Play:
                if (!InRange(move.index, hand[side].Count)) return false;
                CardSO open = hand[side][move.index];
                return !open.fake && open.cost <= candle[side] && (open.IsEvent || HasRoom(open.power == CardPower.Spy ? 1 - side : side));
            default:
                if (!InRange(move.index, hand[side].Count)) return false;
                CardSO hidden = hand[side][move.index];
                return !hidden.IsEvent && hidden.cost <= candle[side] && HasRoom(side) && MaskedCount(side) < rules.maxMasked;
        }
    }

    // nothing left but to pass
    public bool MustPass(int side)
    {
        for (int i = 0; i < hand[side].Count; i++)
            if (CanDo(side, new CardMove(CardMoveType.Play, i)) || CanDo(side, new CardMove(CardMoveType.PlayMasked, i))) return false;
        for (int i = 0; i < row[1 - side].Count; i++)
            if (CanDo(side, new CardMove(CardMoveType.Accuse, i))) return false;
        return true;
    }

    public bool CanLook(int side, int index)
    {
        return !IsOver && Turn == side && !passed[side] && candle[side] >= rules.lensCost && InRange(index, row[1 - side].Count)
            && row[1 - side][index].masked && !row[1 - side][index].lensed[side];
    }

    // the lens shows the seal under a mask: the true one, or a forger's mark. It costs candle, not the turn
    public bool Look(int side, int index)
    {
        if (!CanLook(side, index)) return false;
        candle[side] -= rules.lensCost;
        PlacedCard p = row[1 - side][index];
        p.lensed[side] = true;
        Add(CardEventType.Look, side, p);
        return true;
    }

    public bool Do(int side, CardMove move)
    {
        if (!CanDo(side, move)) return false;

        if (move.type == CardMoveType.Pass)
        {
            passed[side] = true;
            if (firstToPass < 0) firstToPass = side;
            Add(CardEventType.Pass, side);
        }
        else if (move.type == CardMoveType.Accuse) Accuse(side, row[1 - side][move.index]);
        else Play(side, move.index, move.type == CardMoveType.PlayMasked, move.target);

        if (passed[0] && passed[1]) EndRound();
        else if (!passed[1 - side]) Turn = 1 - side;
        return true;
    }

    // a card of your own that can go back to your hand: open, and from your deck (not a spy of his)
    public bool CanTakeBack(int side, int index)
    {
        return InRange(index, row[side].Count) && !row[side][index].masked && row[side][index].owner == side;
    }

    private void Play(int side, int index, bool masked, int target)
    {
        CardSO card = hand[side][index];
        hand[side].RemoveAt(index);
        seenInHand[1 - side].Remove(card);
        candle[side] -= card.cost;

        var p = new PlacedCard { card = card, owner = side, side = side, masked = masked };
        if (card.IsEvent)
        {
            Add(CardEventType.Play, side, p);
            discard[side].Add(card);
            if (card.power == CardPower.BloodMoon)
            {
                BloodMoon = true;
                MoonAmount = card.amount;
                Add(CardEventType.Moon, side, p);
            }
            else if (card.power == CardPower.BlackFog)
            {
                FogLimit = card.amount;
                Add(CardEventType.Fog, side, p);
            }
            DrawCard(side); // an event leaves nothing on the table, so it gives a card back
            return;
        }

        if (!masked && card.power == CardPower.Spy) p.side = 1 - side;
        row[p.side].Add(p);
        Add(masked ? CardEventType.Mask : CardEventType.Play, side, p);
        if (!masked) UsePower(side, p, target);
    }

    private void UsePower(int side, PlacedCard p, int target)
    {
        int other = 1 - side;
        int n = p.card.amount;
        switch (p.card.power)
        {
            case CardPower.HelpWeakest:
                Change(Pick(row[side], p, false), n);
                break;
            case CardPower.Strike:
                if (!shielded[other]) Change(Pick(row[other], p, true), -n);
                break;
            case CardPower.StrikeAll:
                if (shielded[other]) break;
                foreach (PlacedCard q in row[other])
                    if (!q.masked && q != p) Change(q, -n);
                break;
            case CardPower.Draw:
            case CardPower.Spy:
                for (int i = 0; i < n; i++) DrawCard(side);
                break;
            case CardPower.SeeHand:
                SeeHand(side, n);
                break;
            case CardPower.DigUp:
                CardSO best = null;
                foreach (CardSO c in discard[side])
                    if (!c.fake && !c.IsEvent && (best == null || c.strength > best.strength)) best = c;
                if (best == null) break;
                discard[side].Remove(best);
                hand[side].Add(best);
                Add(CardEventType.Draw, side, null, best);
                break;
            case CardPower.TakeBack:
                // the one the player picked, or else the strongest
                PlacedCard back = target >= 0 && CanTakeBack(side, target) && row[side][target] != p ? row[side][target] : Pick(row[side], p, true, side);
                if (back == null) break;
                row[side].Remove(back);
                hand[side].Add(back.card);
                if (!seenInHand[other].Contains(back.card)) seenInHand[other].Add(back.card);
                Add(CardEventType.ToHand, side, back, back.card);
                Burn(side, side, n);
                break;
            case CardPower.Unmask:
            case CardPower.UnmaskAll:
                for (int i = row[other].Count - 1; i >= 0; i--)
                {
                    if (!row[other][i].masked) continue;
                    TurnUp(side, row[other][i]);
                    if (p.card.power == CardPower.Unmask) break;
                }
                break;
            case CardPower.Mirror:
                PlacedCard strongest = Pick(row[other], p, true);
                if (strongest != null) Change(p, Value(strongest) - p.card.strength);
                break;
            case CardPower.Charge:
                Burn(side, side, n);
                break;
            case CardPower.Douse:
                if (!shielded[other]) Burn(side, other, -n);
                break;
            case CardPower.Shield:
                shielded[side] = true;
                Add(CardEventType.Shield, side, p);
                break;
        }
    }

    // a candle burns higher or lower
    private void Burn(int by, int side, int amount)
    {
        int before = candle[side];
        candle[side] = Math.Max(0, Math.Min(rules.candleMost, before + amount));
        if (candle[side] != before) Add(CardEventType.Candle, side, null, null, candle[side] - before, by != side);
    }

    private void SeeHand(int side, int count)
    {
        var unseen = new List<CardSO>(hand[1 - side]);
        foreach (CardSO c in seenInHand[side]) unseen.Remove(c);
        for (int i = 0; i < count && unseen.Count > 0; i++)
        {
            CardSO c = unseen[random.Next(unseen.Count)];
            unseen.Remove(c);
            seenInHand[side].Add(c);
            Add(CardEventType.SeeHand, side, null, c);
        }
    }

    private void Accuse(int side, PlacedCard p)
    {
        bool fake = p.card.fake;
        candle[side] -= rules.accuseCost;
        Add(CardEventType.Accuse, side, p, p.card, 0, fake);
        TurnUp(side, p);
        if (fake)
        {
            bonus[side] += rules.catchBonus;
            Add(CardEventType.Bonus, side, null, null, rules.catchBonus);
        }
        else Change(p, rules.honestBonus + (p.card.power == CardPower.Trap ? p.card.amount : 0));
    }

    // somebody else turns a masked card over: a fake burns, an honest one just lies open from now on
    private void TurnUp(int by, PlacedCard p)
    {
        p.masked = false;
        Add(CardEventType.Reveal, by, p, p.card);
        if (!p.card.fake) return;
        row[p.side].Remove(p);
        discard[p.owner].Add(p.card);
        Add(CardEventType.Burn, by, p, p.card);
    }

    private void EndRound()
    {
        // all masks come off. A fake nobody caught counts in full
        for (int side = 0; side < 2; side++)
            foreach (PlacedCard p in row[side])
            {
                if (!p.masked) continue;
                p.masked = false;
                p.settled = true;
                Add(CardEventType.Reveal, side, p, p.card);
            }

        int a = Total(0), b = Total(1);
        int winner = a > b ? 0 : b > a ? 1 : firstToPass; // a tie goes to whoever had the nerve to pass first
        wins[winner]++;
        LastRoundWinner = winner;
        Add(CardEventType.RoundEnd, winner, null, null, Math.Abs(a - b));

        int keepsakes = 0;
        foreach (PlacedCard p in row[winner])
            if (p.owner == winner && p.card.power == CardPower.Keepsake) keepsakes += p.card.amount;

        if (wins[winner] >= RoundsToWin)
        {
            Winner = winner;
            Add(CardEventType.MatchEnd, winner);
            return;
        }

        for (int side = 0; side < 2; side++)
        {
            for (int i = row[side].Count - 1; i >= 0; i--)
            {
                PlacedCard p = row[side][i];
                if (p.card.power == CardPower.Stays)
                {
                    p.change = Math.Max(0, p.change) + p.card.amount;
                    p.settled = false;
                    p.lensed[0] = p.lensed[1] = false;
                    continue;
                }
                row[side].RemoveAt(i);
                discard[p.owner].Add(p.card);
                Add(CardEventType.Discard, side, p, p.card);
            }
            bonus[side] = 0;
            candle[side] = rules.candle;
            passed[side] = false;
            shielded[side] = false;
        }
        BloodMoon = false;
        FogLimit = -1;
        firstToPass = -1;

        Round++;
        for (int i = 0; i < rules.drawBetweenRounds; i++)
        {
            DrawCard(0);
            DrawCard(1);
        }
        for (int i = 0; i < keepsakes; i++) DrawCard(winner);
        Turn = winner; // the winner of a round opens the next one
        Add(CardEventType.RoundStart, Turn);
    }

    // ---------------------------------------------------------------- small things

    private bool HasRoom(int side) => row[side].Count < rules.rowSize;
    private static bool InRange(int i, int count) => i >= 0 && i < count;

    private void DrawCard(int side)
    {
        if (deck[side].Count == 0) return;
        CardSO c = deck[side][deck[side].Count - 1];
        deck[side].RemoveAt(deck[side].Count - 1);
        hand[side].Add(c);
        Add(CardEventType.Draw, side, null, c);
    }

    // the strongest (or weakest) open card of a row, not counting one of them
    private PlacedCard Pick(List<PlacedCard> cards, PlacedCard except, bool strongest, int owner = -1)
    {
        PlacedCard best = null;
        foreach (PlacedCard p in cards)
        {
            if (p == except || p.masked || (owner >= 0 && p.owner != owner)) continue;
            if (best == null || (strongest ? Value(p) > Value(best) : Value(p) < Value(best))) best = p;
        }
        return best;
    }

    private void Change(PlacedCard p, int by)
    {
        if (p == null || by == 0) return;
        p.change += by;
        if (p.card.strength + p.change < 0) p.change = -p.card.strength;
        Add(CardEventType.Change, p.side, p, p.card, by);
    }

    private void Shuffle(List<CardSO> cards)
    {
        for (int i = cards.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (cards[i], cards[j]) = (cards[j], cards[i]);
        }
    }

    private void Add(CardEventType type, int side, PlacedCard placed = null, CardSO card = null, int amount = 0, bool flag = false)
    {
        var counts = new CardCount[row[0].Count + row[1].Count];
        int n = 0;
        for (int s = 0; s < 2; s++)
            foreach (PlacedCard p in row[s]) counts[n++] = new CardCount { placed = p, value = Value(p) };
        events.Add(new CardEvent
        {
            type = type, side = side, placed = placed, card = card, amount = amount, flag = flag,
            counts = counts, mine = Total(Player), theirs = OpenTotal(Opponent), theirMasks = MaskedCount(Opponent),
            myCandle = candle[Player], theirCandle = candle[Opponent]
        });
    }
}
