using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// everything that lies on the table: cards, decks, antiques, coins, candles, the lens and the bell. It knows nothing
// about the rules. The table hands it what happened in the match (CardEvent) and it shows that, one thing after another
[AddComponentMenu("Shop/Cards/Card Board")]
public class CardBoard : MonoBehaviour
{
    [Header("Parts")]
    [Tooltip("One card, copied for every card in play")]
    [SerializeField] private CardView cardPrefab;
    [Tooltip("The opponent, he puts his cards down himself")]
    [SerializeField] private CardOpponentBody opponent;
    [Tooltip("Light and weather of the table")]
    [SerializeField] private CardMood mood;
    [Tooltip("Sounds of the table")]
    [SerializeField] private CardSoundsSO sounds;
    [Tooltip("Dust, sparks and floating numbers. Optional")]
    [SerializeField] private CardEffects effects;

    [Header("Places, the player's first, then the opponent's")]
    [Tooltip("Middle of each side's row of cards")]
    [SerializeField] private Transform[] rows = new Transform[2];
    [Tooltip("Where each deck lies")]
    [SerializeField] private Transform[] decks = new Transform[2];
    [Tooltip("Where each side's used cards go")]
    [SerializeField] private Transform[] discards = new Transform[2];
    [Tooltip("The candles")]
    [SerializeField] private CardCandle[] candles = new CardCandle[2];
    [Tooltip("The numbers with the strength of each side")]
    [SerializeField] private TMP_Text[] totals = new TMP_Text[2];
    [Tooltip("Small line under each number: masked cards, passed")]
    [SerializeField] private TMP_Text[] notes = new TMP_Text[2];
    [Tooltip("Middle of the table. Event cards are held up over it")]
    [SerializeField] private Transform showSpot;

    [Header("Antiques")]
    [Tooltip("The three things they play for, in the order of the rounds")]
    [SerializeField] private Transform[] antiques = new Transform[3];
    [Tooltip("Where the antiques go that a side has won, two for the player and then two for the opponent")]
    [SerializeField] private Transform[] wonSpots = new Transform[4];

    [Header("Coins")]
    [Tooltip("The coins on the table")]
    [SerializeField] private Transform[] coins = new Transform[0];
    [Tooltip("Where the pot lies")]
    [SerializeField] private Transform pot;
    [Tooltip("Where each side's coins come from and go to")]
    [SerializeField] private Transform[] purses = new Transform[2];

    [Header("Lens and bell")]
    [Tooltip("The player's magnifying glass")]
    [SerializeField] private Transform lens;
    [Tooltip("The opponent's own magnifying glass, by his free hand")]
    [SerializeField] private Transform hisLens;
    [Tooltip("The bell that is rung to pass")]
    [SerializeField] private Transform bell;
    [Tooltip("Where the player holds a masked card to look under it, seen from the eyes: right, up, forward, in metres")]
    [SerializeField] private Vector3 lookPlace = new Vector3(0.05f, -0.02f, 0.42f);
    [Tooltip("How long a look through the lens takes, in seconds")]
    [SerializeField, Min(0.3f)] private float lookSeconds = 2.4f;

    [Header("The player's hand")]
    [Tooltip("Metres between two cards in the hand")]
    [SerializeField, Min(0.01f)] private float handSpacing = 0.104f;
    [Tooltip("Where the hand is held, seen from the eyes: right, up, forward, in metres")]
    [SerializeField] private Vector3 handPlace = new Vector3(-0.035f, -0.29f, 0.55f);
    [Tooltip("How far a card rises when the player points at it, in metres")]
    [SerializeField, Min(0f)] private float handRise = 0.1f;
    [Tooltip("Where the big copy for reading is held, seen from the eyes, in metres")]
    [SerializeField] private Vector3 readPlace = new Vector3(-0.33f, 0.085f, 0.5f);
    [Tooltip("How big the copy for reading is")]
    [SerializeField, Min(0.1f)] private float readSize = 1.8f;
    [Tooltip("How long the big copy needs to slide in from the left, or back out, in seconds")]
    [SerializeField, Min(0.05f)] private float readSlide = 0.35f;
    [Tooltip("How long a card he plays open is held up big for you to read, in seconds. Pointing at another card puts it away sooner")]
    [SerializeField, Min(0f)] private float hisCardSeconds = 10f;
    [Tooltip("How long the cards you see in his hand (The Lost Child) stay up, all together in a row, in seconds. A click puts them away sooner")]
    [SerializeField, Min(0f)] private float hisHandSeconds = 8f;
    [Tooltip("Where the middle of that row is held, seen from the eyes, in metres")]
    [SerializeField] private Vector3 hisHandPlace = new Vector3(0f, 0.03f, 0.5f);
    [Tooltip("How big his cards are while you look at them. They get smaller when they would not fit on the screen side by side")]
    [SerializeField, Min(0.1f)] private float hisHandSize = 2.15f;

    [Header("Table")]
    [Tooltip("How much bigger the seals with the numbers are on his side, they are farther away")]
    [SerializeField, Min(1f)] private float farSeal = 1.45f;
    [Tooltip("How big the cards are once they lie in a row, so they can be read from the chair. 1 = as in the hand")]
    [SerializeField, Min(0.5f)] private float tableSize = 1.15f;
    [Tooltip("Metres between two cards in a row")]
    [SerializeField, Min(0.01f)] private float rowSpacing = 0.132f;
    [Tooltip("A full row is never wider than this, in metres: the cards move closer together")]
    [SerializeField, Min(0.2f)] private float rowWidth = 0.86f;
    [Tooltip("How crooked cards are put down, in degrees")]
    [SerializeField, Min(0f)] private float crooked = 2.5f;
    [Tooltip("Everything on the table runs this much faster. 1 = normal")]
    [SerializeField, Min(0.1f)] private float pace = 1f;

    // runs when an event starts to show. The table says the line and writes the note that goes with it
    public event Action<CardEvent> OnShown;

    public CardSoundsSO Sounds => sounds;
    public Vector3 TableCentre => showSpot != null ? showSpot.position : transform.position;
    public CardView Hovered { get; private set; }

    private Camera eyes;
    private CardRulesSO rules;
    private CardMatch match;
    private readonly List<CardView>[] hands = { new List<CardView>(), new List<CardView>() };
    private readonly List<PlacedCard>[] lying = { new List<PlacedCard>(), new List<PlacedCard>() };
    private readonly Dictionary<PlacedCard, CardView> views = new Dictionary<PlacedCard, CardView>();
    private readonly Dictionary<CardView, float> turned = new Dictionary<CardView, float>(); // how crooked each one lies
    private readonly List<CardView> cards = new List<CardView>(); // every card made for this match, to tidy up
    private readonly CardView[] piles = new CardView[2];
    private readonly CardView[] lastDiscard = new CardView[2];
    private readonly int[] deckCount = new int[2];
    private readonly int[] won = new int[2];
    private CardView reading, playing;
    private readonly List<CardView> seen = new List<CardView>(); // his cards held up together
    private bool seenAway;
    private CardSO readingCard;
    private float peek; // until then the copy for reading belongs to the game, not to the mouse
    private CardView peekHover; // what the mouse was on when the game held a card up
    private float nextHover;
    private Vector3[] antiqueHome;
    private Quaternion[] antiqueTurn;
    private Vector3 lensHome, hisLensHome;
    private Quaternion lensTurn, hisLensTurn;
    private float handle = 1f; // on which side of the ring the handle of a lens sticks out, along its own X
    private float shownMine, shownTheirs, wantMine, wantTheirs;

    private void Awake()
    {
        antiqueHome = new Vector3[antiques.Length];
        antiqueTurn = new Quaternion[antiques.Length];
        for (int i = 0; i < antiques.Length; i++)
        {
            if (antiques[i] == null) continue;
            antiqueHome[i] = antiques[i].position;
            antiqueTurn[i] = antiques[i].rotation;
        }
        if (lens != null)
        {
            lensHome = lens.position;
            lensTurn = lens.rotation;
            // the ring is the middle of the model, so the middle of all of it lies towards the handle
            Renderer[] parts = lens.GetComponentsInChildren<Renderer>();
            if (parts.Length > 0)
            {
                Bounds b = parts[0].bounds;
                foreach (Renderer r in parts) b.Encapsulate(r.bounds);
                handle = lens.InverseTransformPoint(b.center).x >= 0f ? 1f : -1f;
            }
        }
        if (hisLens != null)
        {
            hisLensHome = hisLens.position;
            hisLensTurn = hisLens.rotation;
        }
        if (opponent != null && sounds != null) opponent.OnTap += () => Play(Sfx.Pick(sounds.tap), opponent.Pinch, 0.7f);
        if (opponent != null && showSpot != null) opponent.SetTable(showSpot.position);
        ClearNumbers();
    }

    // ---------------------------------------------------------------- start and end of a match

    public void Begin(CardMatch match, Camera from, CardRulesSO with)
    {
        Clear();
        if (opponent != null) opponent.Calm(); // his hand may still be on its way from the last match
        eyes = from;
        rules = with;
        this.match = match;
        for (int s = 0; s < 2; s++)
        {
            deckCount[s] = match.deck[s].Count + match.hand[s].Count;
            piles[s] = Make(null, decks[s].position, FaceDown(decks[s], 0f));
            SizePile(s);
            SetCandle(s, with.candle);
            if (candles[s] != null) candles[s].Light(true);
        }
        if (sounds != null) Play(sounds.shuffle, decks[0].position);
    }

    public void Clear()
    {
        StopAllCoroutines();
        foreach (CardView v in cards) if (v != null) Destroy(v.gameObject);
        cards.Clear();
        seen.Clear();
        views.Clear();
        turned.Clear();
        Hovered = playing = reading = peekHover = null;
        readingCard = null;
        peek = 0f;
        for (int s = 0; s < 2; s++)
        {
            hands[s].Clear();
            lying[s].Clear();
            won[s] = 0;
            lastDiscard[s] = piles[s] = null;
            if (candles[s] == null) continue;
            candles[s].Light(false);
            candles[s].Tint(Color.white);
        }
        if (mood != null) mood.Cast(CardSpell.None);
        for (int i = 0; i < antiques.Length; i++)
            if (antiques[i] != null) antiques[i].SetPositionAndRotation(antiqueHome[i], antiqueTurn[i]);
        if (lens != null) lens.SetPositionAndRotation(lensHome, lensTurn);
        if (hisLens != null) hisLens.SetPositionAndRotation(hisLensHome, hisLensTurn);
        if (effects != null) effects.Clear();
        ClearNumbers();
    }

    private void ClearNumbers()
    {
        shownMine = shownTheirs = wantMine = wantTheirs = 0f;
        foreach (TMP_Text t in totals) if (t != null) t.text = "";
        foreach (TMP_Text t in notes) if (t != null) t.text = "";
    }

    // ---------------------------------------------------------------- showing what happened

    // the card that is about to be played, so exactly that one moves (a hand can hold two of the same)
    public void WillPlay(int side, int index) => playing = index >= 0 && index < hands[side].Count ? hands[side][index] : null;

    public IEnumerator Show(List<CardEvent> events)
    {
        for (int i = 0; i < events.Count; i++)
        {
            CardEvent e = events[i];
            // the cards the player gets to see in his hand come up all at once
            if (e.type == CardEventType.SeeHand && e.side == CardMatch.Player)
            {
                var cardsSeen = new List<CardSO>();
                for (; i < events.Count && events[i].type == CardEventType.SeeHand && events[i].side == CardMatch.Player; i++)
                {
                    OnShown?.Invoke(events[i]);
                    cardsSeen.Add(events[i].card);
                    Count(events[i]);
                }
                i--;
                yield return SeeHisHand(cardsSeen);
                continue;
            }
            OnShown?.Invoke(e);
            yield return ShowOne(e);
            Count(e);
        }
        playing = null;
    }

    // his cards side by side in front of the eyes, sliding in from the left one after the other
    private IEnumerator SeeHisHand(List<CardSO> cardsSeen)
    {
        Read(null);
        ClearSeen();
        seenAway = false;
        for (int i = 0; i < cardsSeen.Count; i++)
        {
            CardView v = Make(cardsSeen[i], SeenSpot(i, cardsSeen.Count, true), ReadTurn());
            v.transform.localScale = Vector3.one * SeenSize(cardsSeen.Count);
            foreach (Renderer r in v.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            v.Rest(SeenSpot(i, cardsSeen.Count, false), ReadTurn());
            v.Fly(readSlide, 0f, i * 0.12f);
            seen.Add(v);
        }
        if (sounds != null) Sfx.Play(Sfx.Pick(sounds.flip), sounds.volume * 0.8f, 1.05f);
        float until = Time.time + hisHandSeconds, least = Time.time + 0.8f;
        while (Time.time < until)
        {
            if (Time.time > least && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) break;
            yield return null;
        }
        seenAway = true;
        for (int i = 0; i < seen.Count; i++)
        {
            seen[i].Rest(SeenSpot(i, seen.Count, true), ReadTurn());
            seen[i].Fly(readSlide, 0f, (seen.Count - 1 - i) * 0.06f);
        }
        yield return new WaitForSeconds(readSlide + seen.Count * 0.06f);
        ClearSeen();
    }

    private void ClearSeen()
    {
        foreach (CardView v in seen) Remove(v);
        seen.Clear();
    }

    // as big as 'hisHandSize', or smaller, so that all of them fit on the screen side by side and in height
    private float SeenSize(int count)
    {
        float tall = 2f * hisHandPlace.z * Mathf.Tan(eyes.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float wide = tall * eyes.aspect;
        return Mathf.Min(hisHandSize, wide * 0.94f / (Mathf.Max(1, count) * CardView.Size.x * 1.06f), tall * 0.8f / CardView.Size.y);
    }

    // away = out of sight on the left, where they come from
    private Vector3 SeenSpot(int i, int count, bool away)
    {
        float gap = CardView.Size.x * SeenSize(count) * 1.06f;
        Vector3 local = hisHandPlace + Vector3.right * ((i - (count - 1) * 0.5f) * gap);
        if (away) local += Vector3.left * (0.6f + (count - 1 - i) * gap);
        return eyes.transform.TransformPoint(local);
    }

    private IEnumerator ShowOne(CardEvent e)
    {
        views.TryGetValue(e.placed ?? Nobody, out CardView card);
        switch (e.type)
        {
            case CardEventType.Draw:
                Draw(e.side, e.card);
                yield return Wait(0.13f);
                break;

            case CardEventType.Play:
            case CardEventType.Mask:
                yield return PutDown(e);
                break;

            case CardEventType.Reveal:
                if (card == null) break;
                card.Show(e.card);
                Lay();
                card.Fly(0.42f / pace, 0.09f);
                Play(Sfx.Pick(sounds.flip), card.transform.position);
                yield return Wait(0.42f);
                if (effects != null) effects.Sparks(card.transform.position, effects.gold, 10);
                yield return Wait(0.08f);
                break;

            case CardEventType.Burn:
                if (card != null) yield return BurnCard(e.placed, card);
                break;

            case CardEventType.Change:
                if (card == null) break;
                if (e.amount < 0) card.Shake();
                card.Flash(e.amount < 0 ? new Color(2.2f, 0.12f, 0.06f) : new Color(1.6f, 1.1f, 0.35f));
                if (card.Card != null) card.SetValue(ValueOf(e, e.placed));
                if (effects != null)
                {
                    Color c = e.amount < 0 ? effects.harm : effects.gold;
                    effects.Number(card.transform.position, e.amount, c);
                    effects.Sparks(card.transform.position, c, 8, 0.045f, e.amount < 0 ? 0.06f : 0.22f);
                }
                yield return Wait(0.45f);
                break;

            case CardEventType.ToHand:
                if (card == null) break;
                Forget(e.placed);
                hands[e.side].Add(card);
                card.Grow(1f);
                card.Chalk(null);
                card.Show(e.side == CardMatch.Player ? e.card : null);
                card.Fly(0.5f / pace, 0.12f);
                Play(Sfx.Pick(sounds.draw), card.transform.position);
                yield return Wait(0.5f);
                break;

            case CardEventType.Moon:
                yield return Cast(CardSpell.BloodMoon, sounds.moon);
                break;

            case CardEventType.Fog:
                yield return Cast(CardSpell.BlackFog, sounds.fog);
                break;

            case CardEventType.Shield:
                Play(sounds.ward, rows[e.side].position);
                if (effects != null) effects.Pulse(rows[e.side].position, effects.ward, 0.8f);
                foreach (PlacedCard p in lying[e.side])
                {
                    if (!views.TryGetValue(p, out CardView safe)) continue;
                    safe.Flash(new Color(0.7f, 1.2f, 0.95f));
                    if (effects != null) effects.Sparks(safe.transform.position, effects.ward, 5);
                }
                yield return Wait(0.5f);
                break;

            case CardEventType.Candle:
                Play(e.amount > 0 ? sounds.candleCharge : sounds.candleSnuff, CandleSpot(e.side), e.amount > 0 ? 1f : 0.6f);
                SetCandle(e.side, e.side == CardMatch.Player ? e.myCandle : e.theirCandle);
                if (effects != null)
                {
                    Vector3 flame = CandleSpot(e.side) + Vector3.up * 0.12f;
                    effects.Number(flame, e.amount, e.amount > 0 ? effects.gold : effects.harm);
                    if (e.amount > 0) effects.Sparks(flame, effects.gold, 14, 0.02f, 0.35f);
                    else effects.Land(CandleSpot(e.side) + Vector3.up * 0.1f, new Vector2(0.05f, 0.05f), 0.6f);
                }
                yield return Wait(0.5f);
                break;

            case CardEventType.SeeHand: // he looks into the player's hand. The player's own look is SeeHisHand
                yield return Wait(0.7f);
                break;

            case CardEventType.Look:
                if (card == null) break;
                if (e.side == CardMatch.Player) yield return LookUnder(e.placed, card);
                else yield return HeLooks(card);
                break;

            case CardEventType.Accuse:
                if (card == null) break;
                SetCandle(e.side, e.side == CardMatch.Player ? e.myCandle : e.theirCandle);
                if (e.side == CardMatch.Opponent && opponent != null) yield return opponent.Touch(card.transform.position, () => Slam(card), 0.9f, true);
                else Slam(card);
                yield return Wait(0.55f);
                break;

            case CardEventType.Pass:
                // he knocks twice on the table in front of him, the bell is on the player's side, out of his reach
                if (e.side == CardMatch.Opponent && opponent != null) yield return opponent.Knock(Knocked);
                else Ring();
                if (candles[e.side] != null) candles[e.side].Light(false);
                Play(sounds.candleSnuff, CandleSpot(e.side), 0.8f);
                yield return Wait(0.35f);
                break;

            case CardEventType.Bonus:
                if (effects != null && totals[e.side] != null) effects.Number(totals[e.side].transform.position, e.amount, effects.gold);
                yield return Wait(0.2f);
                break;

            case CardEventType.RoundEnd:
                yield return Wait(1.1f);
                yield return TakeAntique(e.side);
                break;

            case CardEventType.Discard:
                if (card == null) break;
                Forget(e.placed);
                Discard(card, e.placed.owner);
                yield return Wait(0.05f);
                break;

            case CardEventType.RoundStart:
                ClearMood();
                for (int s = 0; s < 2; s++)
                {
                    SetCandle(s, rules.candle);
                    if (candles[s] == null) continue;
                    candles[s].Light(true);
                    if (effects != null) effects.Sparks(CandleSpot(s) + Vector3.up * 0.18f, effects.gold, 6, 0.01f, 0.2f);
                }
                Play(sounds.candleLight, CandleSpot(0), 0.7f);
                yield return Wait(0.5f);
                break;

            case CardEventType.MatchEnd:
                ClearMood();
                break;
        }
    }

    private static readonly PlacedCard Nobody = new PlacedCard();

    private IEnumerator PutDown(CardEvent e)
    {
        bool his = e.side == CardMatch.Opponent;
        bool open = e.type == CardEventType.Play;
        bool spell = open && e.placed.card.IsEvent;

        CardView card = playing != null && hands[e.side].Contains(playing) ? playing : hands[e.side].Count > 0 ? hands[e.side][0] : null;
        playing = null;
        if (card == null) card = Make(null, decks[e.side].position, FaceDown(decks[e.side], 0f));
        hands[e.side].Remove(card);

        SetCandle(e.side, his ? e.theirCandle : e.myCandle);
        if (e.placed.card.cost > 0) Play(sounds.candleSpend, CandleSpot(e.side), 0.6f);

        Vector3 target = showSpot.position;
        Quaternion turn = FaceUp(showSpot, 0f);
        if (!spell)
        {
            views[e.placed] = card;
            lying[e.placed.side].Add(e.placed);
            turned[card] = UnityEngine.Random.Range(-crooked, crooked);
            Spot(e.placed, out target, out turn);
        }

        if (his && opponent != null)
        {
            // an open card shows its face as he turns it over on the way down. The row waits until it has left his fingers
            if (open) card.Show(e.placed.card);
            bool letGo = false;
            StartCoroutine(opponent.PlayCard(card, target, turn, () => letGo = true));
            while (!letGo) yield return null;
        }
        if (open) card.Show(e.placed.card);

        if (spell)
        {
            // held up between both of them, then it is used up
            Vector3 up = Vector3.Lerp(showSpot.position + Vector3.up * 0.26f, eyes.transform.position, 0.3f);
            card.Rest(up, eyes.transform.rotation);
            card.Fly(0.5f / pace, 0.06f);
            Play(Sfx.Pick(sounds.flip), target);
            yield return Wait(1.6f);
            StartCoroutine(Later(0.8f, () => Discard(card, e.side)));
            yield break;
        }

        Lay();
        card.Fly((his ? 0.26f : 0.42f) / pace, his && !open ? 0.015f : 0.07f);
        Play(Sfx.Pick(open && his ? sounds.flip : sounds.slide), target);
        yield return Wait(his ? 0.26f : 0.42f);
        Play(Sfx.Pick(sounds.place), target);
        if (his && open) Peek(e.placed.card, hisCardSeconds);
        if (effects != null)
        {
            effects.Land(target, CardView.Size * tableSize, open ? 1f : 0.7f);
            // a card with a power: it wakes up as it lands
            if (open && e.placed.card.power != CardPower.None)
            {
                effects.Pulse(target, effects.gold, 0.42f);
                effects.Sparks(target, effects.gold, 14, 0.05f, 0.3f);
                card.Flash(new Color(1.5f, 1.05f, 0.4f));
            }
        }
        yield return Wait(0.25f);
    }

    private IEnumerator BurnCard(PlacedCard placed, CardView card)
    {
        // it is lifted off the table first, so both of them can watch it go
        Vector3 up = Vector3.Lerp(card.transform.position + Vector3.up * 0.17f, eyes.transform.position, 0.12f);
        Forget(placed);
        card.Rest(up, Quaternion.Slerp(FaceUp(rows[placed.side], 0f), eyes.transform.rotation, 0.65f));
        card.Fly(0.4f / pace, 0.02f);
        yield return Wait(0.4f);
        card.Burn(1.9f / pace);
        Play(sounds.burn, up);
        if (mood != null) mood.Burn(up, 1.5f / pace);
        foreach (CardCandle c in candles) if (c != null) c.Startle();
        yield return Wait(2f);
        Remove(card);
    }

    private IEnumerator Cast(CardSpell spell, AudioClip sound)
    {
        Play(sound, showSpot.position);
        if (mood != null)
        {
            mood.Cast(spell);
            foreach (CardCandle c in candles) if (c != null) c.Tint(mood.CandleTint);
        }
        if (effects != null)
        {
            Color c = spell == CardSpell.BloodMoon ? effects.moon : effects.fog;
            effects.Pulse(showSpot.position, c, 1.3f);
            effects.Sparks(showSpot.position, c, 24, 0.4f, spell == CardSpell.BloodMoon ? 0.3f : 0.05f);
        }
        yield return Wait(1.2f);
    }

    private void ClearMood()
    {
        if (mood != null) mood.Cast(CardSpell.None);
        foreach (CardCandle c in candles) if (c != null) c.Tint(Color.white);
    }

    // the player lifts the masked card to his eyes and holds his lens in front of it: the card maker's seal shows through
    // the paper, or a forger's mark. Back on the table a bit of chalk on its back remembers it
    private IEnumerator LookUnder(PlacedCard placed, CardView card)
    {
        if (lens == null || eyes == null) yield break;
        Transform e = eyes.transform;
        Vector3 held = e.TransformPoint(lookPlace);
        card.Point(false);
        card.Rest(held, e.rotation * Quaternion.Euler(0f, 180f, 0f)); // its back to the player
        card.Fly(0.45f / pace, 0.05f);
        card.Grow(1f);
        Play(sounds.lens, lens.position);
        Vector3 glass = e.TransformPoint(lookPlace + new Vector3(0f, 0f, -0.11f));
        yield return Slide(lens, glass, Holding(-e.forward, e.right * 0.5f - e.up * 0.85f), 0.45f, 0.05f);

        // the marks under the mask, written on the glass so it cannot wash them out
        bool fake = placed.card.fake;
        Sprite mark = rules.MarkUnder(placed.card);
        if (effects != null) effects.Glimpse(mark != null ? null : fake ? "FORGED" : "TRUE SEAL", mark, glass - e.forward * 0.006f, e.rotation);
        card.Flash(fake ? new Color(1.4f, 0.25f, 0.1f) : new Color(1.1f, 0.8f, 0.4f));
        yield return Wait(lookSeconds);
        if (effects != null) effects.Glimpse(null, null, held, e.rotation);

        card.Chalk(CardRulesSO.Arabic ? (fake ? "مزيفة" : "صادقة") : fake ? "FAKE" : "TRUE");
        Lay();
        card.Fly(0.4f / pace, 0.04f);
        Play(sounds.lens, lens.position, 0.6f);
        yield return Slide(lens, lensHome, lensTurn, 0.45f, 0.05f);
    }

    // he takes his own lens and has a long look at one of the player's masked cards
    private IEnumerator HeLooks(CardView card)
    {
        if (opponent == null || hisLens == null)
        {
            card.Flash(new Color(1.1f, 0.8f, 0.4f));
            yield return Wait(0.9f);
            yield break;
        }
        Play(sounds.lens, hisLens.position);
        // on = the glass is over the card, off = he puts it back
        yield return opponent.UseLens(hisLens, handle, card.transform.position, lookSeconds * 0.7f, on =>
        {
            if (on) card.Flash(new Color(0.9f, 0.65f, 0.3f));
            else Play(sounds.lens, hisLens.position, 0.6f);
        });
    }

    // how a lens is turned when it is held up: the glass towards 'glass', the handle towards 'grip'
    private Quaternion Holding(Vector3 glass, Vector3 grip)
    {
        Vector3 up = glass.normalized;
        Vector3 along = Vector3.ProjectOnPlane(grip, up).normalized * handle;
        return Quaternion.LookRotation(Vector3.Cross(along, up), up);
    }

    private IEnumerator TakeAntique(int side)
    {
        int index = won[0] + won[1];
        int spot = side * 2 + won[side];
        won[side]++;
        if (index >= antiques.Length || antiques[index] == null || spot >= wonSpots.Length || wonSpots[spot] == null) yield break;
        Play(Sfx.Pick(sounds.slide), antiques[index].position);
        if (side == CardMatch.Opponent && opponent != null) StartCoroutine(opponent.Touch(Top(antiques[index]), null, 1.4f));
        yield return Slide(antiques[index], wonSpots[spot].position, antiqueTurn[index], 0.9f, 0.02f);
        if (effects == null) yield break;
        Color c = side == CardMatch.Player ? effects.gold : effects.fog;
        effects.Pulse(wonSpots[spot].position, c, 0.35f);
        effects.Sparks(wonSpots[spot].position, c, 16, 0.04f, 0.3f);
    }

    // ---------------------------------------------------------------- coins

    // the stake: every second coin comes from each side
    public IEnumerator CoinsIn()
    {
        Play(sounds.coinsPush, pot.position);
        for (int i = 0; i < coins.Length; i++)
        {
            if (coins[i] == null) continue;
            coins[i].gameObject.SetActive(true);
            coins[i].position = purses[i % 2].position + Scatter(i);
            StartCoroutine(Slide(coins[i], pot.position + Scatter(i), coins[i].rotation, 0.5f, 0.02f));
        }
        yield return Wait(0.6f);
        Play(sounds.coinsDrop, pot.position, 0.7f);
    }

    // everything to the winner
    public IEnumerator CoinsTo(int side)
    {
        Play(sounds.coinsPush, pot.position);
        for (int i = 0; i < coins.Length; i++)
            if (coins[i] != null) StartCoroutine(Slide(coins[i], purses[side].position + Scatter(i), coins[i].rotation, 0.7f, 0.01f));
        yield return Wait(0.8f);
        if (side == CardMatch.Player) Play(sounds.coinsDrop, purses[0].position);
        HideCoins();
    }

    public void HideCoins()
    {
        foreach (Transform c in coins) if (c != null) c.gameObject.SetActive(false);
    }

    private static Vector3 Scatter(int i)
    {
        float angle = i * 2.4f;
        return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (0.012f + 0.009f * Mathf.Sqrt(i)) + Vector3.up * (0.0035f * (i % 3));
    }

    // ---------------------------------------------------------------- pointing

    public enum Thing { None, HandCard, MyCard, TheirCard, Bell, Lens }

    // what is under the mouse. index = in the hand or in the row
    public Thing Point(Ray ray, out int index)
    {
        index = -1;
        Thing thing = Thing.None;
        float best = float.MaxValue;
        CardView hit = null;

        for (int i = 0; i < hands[0].Count; i++)
            if (hands[0][i].Hit(ray, out float d, hands[0][i] == Hovered ? handRise + 0.03f : 0f) && d < best)
            {
                best = d;
                hit = hands[0][i];
                index = i;
                thing = Thing.HandCard;
            }

        if (thing == Thing.None)
        {
            for (int s = 0; s < 2; s++)
                for (int i = 0; i < lying[s].Count; i++)
                    if (views.TryGetValue(lying[s][i], out CardView v) && v.Hit(ray, out float d) && d < best)
                    {
                        best = d;
                        hit = v;
                        index = i;
                        thing = s == 0 ? Thing.MyCard : Thing.TheirCard;
                    }
            if (thing == Thing.None && Over(bell, ray)) thing = Thing.Bell;
            else if (thing == Thing.None && Over(lens, ray)) thing = Thing.Lens;
        }
        if (hit != null && hit != Hovered && thing == Thing.HandCard && sounds != null && Time.time >= nextHover)
        {
            Sfx.Play(Sfx.Pick(sounds.hover), sounds.volume * sounds.hoverVolume, UnityEngine.Random.Range(0.95f, 1.06f));
            nextHover = Time.time + 0.05f;
        }
        Hovered = hit;
        return thing;
    }

    public PlacedCard Lying(int side, int index) => index >= 0 && index < lying[side].Count ? lying[side][index] : null;

    private static bool Over(Transform thing, Ray ray)
    {
        if (thing == null) return false;
        Renderer[] parts = thing.GetComponentsInChildren<Renderer>();
        if (parts.Length == 0) return false;
        Bounds b = parts[0].bounds;
        foreach (Renderer r in parts) b.Encapsulate(r.bounds);
        b.Expand(0.015f);
        return b.IntersectRay(ray);
    }

    // lights up what the player points at, and holds up a big copy of a card he may read. red = about to accuse or look
    public void Highlight(CardView card, bool red)
    {
        for (int s = 0; s < 2; s++)
        {
            foreach (CardView v in hands[s]) v.Point(v == card);
            foreach (PlacedCard p in lying[s])
                if (views.TryGetValue(p, out CardView v)) v.Point(v == card, red);
        }
        if (Time.time < peek && card != null && card != peekHover) peek = 0f;
        if (Time.time >= peek) Read(card != null ? card.Card : null);
    }

    // holds a card up big for the player for a while. Pointing at another card puts it away sooner
    private void Peek(CardSO card, float seconds)
    {
        peek = Time.time + seconds;
        peekHover = Hovered;
        Read(card);
    }

    // the big copy comes in from the left side of the view, and slides back out when nobody reads it any more
    private void Read(CardSO card)
    {
        if (card == readingCard || eyes == null) return;
        CardSO was = readingCard;
        readingCard = card;
        if (card == null)
        {
            if (reading != null && reading.gameObject.activeSelf)
            {
                reading.Rest(ReadSpot(true), ReadTurn());
                reading.Fly(readSlide);
            }
            return;
        }
        if (reading == null)
        {
            reading = Make(null, ReadSpot(true), ReadTurn());
            reading.transform.localScale = Vector3.one * readSize;
            foreach (Renderer r in reading.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        reading.Show(card);
        if (!reading.gameObject.activeSelf)
        {
            reading.gameObject.SetActive(true);
            reading.Jump(ReadSpot(true), ReadTurn());
        }
        if (was == null)
        {
            reading.Rest(ReadSpot(), ReadTurn());
            reading.Fly(readSlide);
        }
        else reading.Jump(ReadSpot() - eyes.transform.up * 0.03f, ReadTurn());
    }

    // the card he won today, held up for him
    public IEnumerator Present(CardSO card, float seconds)
    {
        Highlight(null, false);
        CardView v = Make(card, showSpot.position, FaceDown(showSpot, 0f));
        v.Rest(Vector3.Lerp(showSpot.position + Vector3.up * 0.3f, eyes.transform.position, 0.45f), eyes.transform.rotation);
        v.Fly(0.9f / pace, 0.1f);
        v.Flash(new Color(1.6f, 1.1f, 0.35f));
        Play(Sfx.Pick(sounds.flip), showSpot.position);
        yield return new WaitForSeconds(seconds);
        Remove(v);
    }

    // ---------------------------------------------------------------- every frame

    private void LateUpdate()
    {
        if (eyes == null || piles[0] == null) return;
        Transform e = eyes.transform;

        // the player's hand, a flat fan at the bottom of his view
        int n = hands[0].Count;
        float spacing = n > 1 ? Mathf.Min(handSpacing, 0.76f / (n - 1)) : 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i - (n - 1) * 0.5f;
            Vector3 p = handPlace + new Vector3(t * spacing, -t * t * 0.0022f, -i * 0.0015f);
            float angle = -t * 2.2f;
            if (hands[0][i] == Hovered)
            {
                p += new Vector3(0f, handRise + t * t * 0.0022f, -0.03f);
                angle = 0f;
            }
            hands[0][i].Rest(e.TransformPoint(p), e.rotation * Quaternion.Euler(8f, 0f, angle));
        }

        if (opponent != null)
            for (int i = 0; i < hands[1].Count; i++)
            {
                opponent.FanSpot(i, hands[1].Count, out Vector3 p, out Quaternion r);
                hands[1][i].Rest(p, r);
            }
        for (int i = 0; i < seen.Count; i++)
            if (seen[i] != null) seen[i].Rest(SeenSpot(i, seen.Count, seenAway), ReadTurn());
        if (reading != null && reading.gameObject.activeSelf)
        {
            bool away = readingCard == null;
            reading.Rest(ReadSpot(away), ReadTurn());
            if (away && !reading.IsMoving) reading.gameObject.SetActive(false);
        }

        shownMine = Mathf.MoveTowards(shownMine, wantMine, Time.deltaTime * 14f);
        shownTheirs = Mathf.MoveTowards(shownTheirs, wantTheirs, Time.deltaTime * 14f);
        if (totals[0] != null) totals[0].text = Mathf.RoundToInt(shownMine).ToString();
        if (totals[1] != null) totals[1].text = Mathf.RoundToInt(shownTheirs).ToString();
    }

    public void Note(int side, string text)
    {
        if (notes[side] != null) notes[side].text = text;
    }

    // away = out of sight on the left, where it slides in from
    private Vector3 ReadSpot(bool away = false) => eyes.transform.TransformPoint(readPlace + (away ? Vector3.left * 0.5f : Vector3.zero));
    private Quaternion ReadTurn() => eyes.transform.rotation * Quaternion.Euler(0f, -4f, 0f);

    // ---------------------------------------------------------------- bits and pieces

    // the numbers on the table and on the cards, as they were right after this event
    private void Count(CardEvent e)
    {
        wantMine = e.mine;
        wantTheirs = e.theirs;
        foreach (CardCount c in e.counts)
            if (views.TryGetValue(c.placed, out CardView v) && v.Card != null) v.SetValue(c.value);
    }

    private static int ValueOf(CardEvent e, PlacedCard placed)
    {
        foreach (CardCount c in e.counts) if (c.placed == placed) return c.value;
        return placed.card.strength;
    }

    private void SetCandle(int side, int left)
    {
        if (candles[side] != null) candles[side].Set(left, rules.candle);
    }

    private void Draw(int side, CardSO card)
    {
        CardView v = Make(side == CardMatch.Player ? card : null, decks[side].position + Vector3.up * 0.02f, FaceDown(decks[side], 0f));
        hands[side].Add(v);
        v.Fly(0.5f / pace, 0.1f);
        deckCount[side] = Mathf.Max(0, deckCount[side] - 1);
        SizePile(side);
        Play(Sfx.Pick(sounds.draw), decks[side].position, 0.8f);
    }

    private void Discard(CardView card, int side)
    {
        if (card == null) return;
        if (lastDiscard[side] != null) StartCoroutine(Later(0.6f, RemoveLater(lastDiscard[side])));
        lastDiscard[side] = card;
        card.Point(false);
        card.Grow(1f);
        card.Chalk(null);
        card.Rest(discards[side].position + Vector3.up * 0.004f, FaceUp(discards[side], UnityEngine.Random.Range(-6f, 6f)));
        card.Fly(0.45f / pace, 0.06f);
        Play(Sfx.Pick(sounds.slide), discards[side].position, 0.6f);
    }

    private Action RemoveLater(CardView card) => () => Remove(card);

    private void Remove(CardView card)
    {
        if (card == null) return;
        cards.Remove(card);
        turned.Remove(card);
        Destroy(card.gameObject);
    }

    private void Forget(PlacedCard p)
    {
        if (views.TryGetValue(p, out CardView gone)) gone.Seal(false);
        views.Remove(p);
        lying[0].Remove(p);
        lying[1].Remove(p);
        Lay();
    }

    // everybody in a row moves up so it stays in the middle
    private void Lay()
    {
        for (int s = 0; s < 2; s++)
            foreach (PlacedCard p in lying[s])
            {
                Spot(p, out Vector3 position, out Quaternion rotation);
                views[p].Rest(position, rotation);
                views[p].Grow(tableSize);
                views[p].Seal(!p.masked && views[p].Card != null, s == CardMatch.Player ? 1f : farSeal);
            }
    }

    private void Spot(PlacedCard p, out Vector3 position, out Quaternion rotation)
    {
        List<PlacedCard> row = lying[p.side];
        Transform at = rows[p.side];
        CardView card = views[p];
        float spacing = row.Count > 1 ? Mathf.Min(rowSpacing, rowWidth / (row.Count - 1)) : 0f;
        position = at.position + at.right * ((row.IndexOf(p) - (row.Count - 1) * 0.5f) * spacing) + Vector3.up * 0.002f;
        turned.TryGetValue(card, out float angle);
        // a masked card lies face down until somebody has turned it. The player's own one too
        rotation = card.Card == null || p.masked ? FaceDown(at, angle) : FaceUp(at, angle);
    }

    // rows, decks and piles all have their forward pointing away from the player, so he can read every card
    private static Quaternion FaceUp(Transform at, float angle) => Quaternion.AngleAxis(angle, Vector3.up) * Quaternion.LookRotation(Vector3.down, at.forward);
    private static Quaternion FaceDown(Transform at, float angle) => Quaternion.AngleAxis(angle, Vector3.up) * Quaternion.LookRotation(Vector3.up, at.forward);

    private CardView Make(CardSO card, Vector3 position, Quaternion rotation)
    {
        CardView v = Instantiate(cardPrefab, position, rotation, transform);
        v.Show(card);
        v.Jump(position, rotation);
        cards.Add(v);
        return v;
    }

    // a whole deck is one card made thick
    private void SizePile(int side)
    {
        CardView pile = piles[side];
        if (pile == null) return;
        pile.gameObject.SetActive(deckCount[side] > 0);
        pile.transform.localScale = new Vector3(1f, 1f, Mathf.Max(1, deckCount[side]));
        pile.Rest(decks[side].position + Vector3.up * (deckCount[side] * 0.0005f + 0.001f), FaceDown(decks[side], 0f));
    }

    private Vector3 CandleSpot(int side) => candles[side] != null ? candles[side].transform.position : transform.position;

    private void Slam(CardView card)
    {
        Play(sounds.accuse, card.transform.position);
        card.Shake();
        card.Flash(new Color(2f, 0.2f, 0.1f));
        if (effects != null)
        {
            effects.Pulse(card.transform.position, effects.harm, 0.3f);
            effects.Sparks(card.transform.position, effects.harm, 14, 0.05f, 0.12f);
        }
        foreach (CardCandle c in candles) if (c != null) c.Startle();
    }

    private void Ring() => Play(sounds.bell, bell != null ? bell.position : transform.position);

    // his knuckles on the wood: lower and harder than his finger taps
    private void Knocked()
    {
        if (sounds != null) Sfx.PlayAt(Sfx.Pick(sounds.tap), opponent.Pinch, sounds.volume, UnityEngine.Random.Range(0.78f, 0.86f), 10f);
    }

    // the middle of the top of a thing on the table
    private static Vector3 Top(Transform thing)
    {
        Renderer[] parts = thing.GetComponentsInChildren<Renderer>();
        if (parts.Length == 0) return thing.position;
        Bounds b = parts[0].bounds;
        foreach (Renderer r in parts) b.Encapsulate(r.bounds);
        return new Vector3(b.center.x, b.max.y, b.center.z);
    }

    private IEnumerator Later(float seconds, Action what)
    {
        yield return Wait(seconds);
        what();
    }

    private IEnumerator Slide(Transform thing, Vector3 to, Quaternion turn, float seconds, float height)
    {
        Vector3 from = thing.position;
        Quaternion was = thing.rotation;
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime * pace / seconds);
            float k = t * t * (3f - 2f * t);
            thing.SetPositionAndRotation(Vector3.Lerp(from, to, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * height), Quaternion.Slerp(was, turn, k));
            yield return null;
        }
    }

    private WaitForSeconds Wait(float seconds) => new WaitForSeconds(seconds / pace);

    public void Play(AudioClip clip, Vector3 at, float volume = 1f)
    {
        if (clip != null && sounds != null) Sfx.PlayAt(clip, at, volume * sounds.volume, UnityEngine.Random.Range(0.96f, 1.04f), 10f);
    }
}
