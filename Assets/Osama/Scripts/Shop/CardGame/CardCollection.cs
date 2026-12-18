using System.Collections.Generic;
using UnityEngine;

// which cards the player owns, how many of each, which ones he put in his deck, and how often he was paid today.
// Cards and deck are saved on this computer, the day's count is not: a new game starts again at day one.
// The starter cards are always his. Only the cards he won are written down, one id per copy
public static class CardCollection
{
    private const string OwnedKey = "cards.owned";
    private const string DeckKey = "cards.deck";
    private const string RulesKey = "cards.knowsRules";

    private static readonly Dictionary<string, int> paidWins = new Dictionary<string, int>(); // opponent + day -> wins

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => paidWins.Clear();

    // ---------------------------------------------------------------- owning

    // every card the player can ever own at this table, each once: the starter cards, then his prizes
    public static List<CardSO> Catalogue(CardRulesSO rules, CardOpponentSO opponent)
    {
        var all = new List<CardSO>();
        if (rules.starterDeck != null)
            foreach (CardSO c in rules.starterDeck)
                if (c != null && !all.Contains(c)) all.Add(c);
        if (opponent.cardPrizes != null)
            foreach (CardSO c in opponent.cardPrizes)
                if (c != null && !all.Contains(c)) all.Add(c);
        return all;
    }

    public static int Owned(CardSO card, CardRulesSO rules)
    {
        if (card == null) return 0;
        int n = 0;
        if (rules.starterDeck != null)
            foreach (CardSO c in rules.starterDeck)
                if (c == card) n++;
        foreach (string id in Ids(OwnedKey))
            if (id == card.id) n++;
        return Mathf.Min(n, Mathf.Max(rules.copiesMost, Starter(card, rules)));
    }

    public static void Add(CardSO card)
    {
        if (card == null) return;
        string owned = PlayerPrefs.GetString(OwnedKey);
        PlayerPrefs.SetString(OwnedKey, owned.Length == 0 ? card.id : owned + "," + card.id);
        PlayerPrefs.Save();
    }

    // what he gets for a win: a card he has never seen, the common ones more often than the rare ones.
    // Once he has them all, another copy of one. null = he owns everything as often as he may
    public static CardSO NextPrize(CardRulesSO rules, CardOpponentSO opponent)
    {
        var fresh = new List<CardSO>();
        var more = new List<CardSO>();
        foreach (CardSO c in Catalogue(rules, opponent))
        {
            int n = Owned(c, rules);
            if (n == 0) fresh.Add(c);
            else if (n < rules.copiesMost) more.Add(c);
        }
        return Pick(fresh.Count > 0 ? fresh : more);
    }

    private static CardSO Pick(List<CardSO> cards)
    {
        if (cards.Count == 0) return null;
        float sum = 0f;
        foreach (CardSO c in cards) sum += Weight(c);
        float roll = Random.value * sum;
        foreach (CardSO c in cards)
        {
            roll -= Weight(c);
            if (roll <= 0f) return c;
        }
        return cards[cards.Count - 1];
    }

    // a tier rarer = half as likely
    private static float Weight(CardSO c) => c.rarity != null ? Mathf.Pow(0.5f, c.rarity.tier) : 1f;

    private static int Starter(CardSO card, CardRulesSO rules)
    {
        int n = 0;
        if (rules.starterDeck != null)
            foreach (CardSO c in rules.starterDeck)
                if (c == card) n++;
        return n;
    }

    // ---------------------------------------------------------------- the deck

    // the deck he chose in his card book. Never chosen, or no longer right = the starter deck
    public static List<CardSO> Deck(CardRulesSO rules, CardOpponentSO opponent)
    {
        var deck = new List<CardSO>();
        List<CardSO> all = Catalogue(rules, opponent);
        foreach (string id in Ids(DeckKey))
        {
            CardSO c = all.Find(x => x.id == id);
            if (c != null) deck.Add(c);
        }
        if (IsRight(deck, rules)) return deck;

        deck.Clear();
        if (rules.starterDeck != null)
            foreach (CardSO c in rules.starterDeck)
                if (c != null) deck.Add(c);
        return deck;
    }

    // null = the deck is fine
    public static string Wrong(List<CardSO> deck, CardRulesSO rules)
    {
        if (deck.Count < rules.deckLeast) return "A deck needs at least " + rules.deckLeast + " cards.";
        if (deck.Count > rules.deckMost) return "A deck can have " + rules.deckMost + " cards at most.";
        foreach (CardSO c in deck)
            if (Count(deck, c) > Owned(c, rules)) return "You do not own " + c.displayName + " that often.";
        return null;
    }

    public static bool IsRight(List<CardSO> deck, CardRulesSO rules) => Wrong(deck, rules) == null;

    public static void SaveDeck(List<CardSO> deck)
    {
        var ids = new List<string>();
        foreach (CardSO c in deck) ids.Add(c.id);
        PlayerPrefs.SetString(DeckKey, string.Join(",", ids));
        PlayerPrefs.Save();
    }

    public static int Count(List<CardSO> deck, CardSO card)
    {
        int n = 0;
        foreach (CardSO c in deck)
            if (c == card) n++;
        return n;
    }

    // ---------------------------------------------------------------- money and the first visit

    public static bool PaysToday(CardOpponentSO opponent)
    {
        paidWins.TryGetValue(Key(opponent), out int wins);
        return wins < opponent.paidWinsPerDay;
    }

    public static void CountWin(CardOpponentSO opponent)
    {
        paidWins.TryGetValue(Key(opponent), out int wins);
        paidWins[Key(opponent)] = wins + 1;
    }

    public static bool KnowsRules
    {
        get => PlayerPrefs.GetInt(RulesKey, 0) == 1;
        set => PlayerPrefs.SetInt(RulesKey, value ? 1 : 0);
    }

    private static string Key(CardOpponentSO opponent) => opponent.id + (DayManager.instance != null ? DayManager.instance.Day : 0);

    private static string[] Ids(string key)
    {
        string list = PlayerPrefs.GetString(key);
        return list.Length == 0 ? new string[0] : list.Split(',');
    }
}
