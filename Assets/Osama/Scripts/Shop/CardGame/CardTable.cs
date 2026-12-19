using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// UNDER THE MASK, the village's card game. Look at the table, press E and sit down across from the masked man.
// This script runs the evening: sitting down, the stake, whose turn it is, what the mouse does, winning, losing and
// getting up again. The rules are in CardMatch, his head is in CardAI, everything you see move is in CardBoard
[AddComponentMenu("Shop/Cards/Card Table")]
public class CardTable : MonoBehaviour, IInteractable, IInteractionPrompt
{
    [Header("Setup")]
    [Tooltip("The numbers of the game and the deck the player starts with")]
    [SerializeField] private CardRulesSO rules;
    [Tooltip("Who sits at this table: his cards, his manners, his stake")]
    [SerializeField] private CardOpponentSO opponent;

    [Header("Parts")]
    [Tooltip("Everything that lies on the table")]
    [SerializeField] private CardBoard board;
    [Tooltip("The opponent's body")]
    [SerializeField] private CardOpponentBody body;
    [Tooltip("The opponent's voice")]
    [SerializeField] private CardVoice voice;
    [Tooltip("What the player sees while he sits. Off until then")]
    [SerializeField] private Camera seat;
    [Tooltip("A soft light on the player's own cards, only on while he sits. Optional")]
    [SerializeField] private Light handLight;
    [Tooltip("Everything written on the screen")]
    [SerializeField] private CardTableScreen screen;
    [Tooltip("The player's card book: the cards he found, and the deck he plays with")]
    [SerializeField] private CardBook book;

    [Header("Manner")]
    [Tooltip("He speaks to a player who comes this close, in metres. 0 = never")]
    [SerializeField, Min(0f)] private float greetDistance = 4f;
    [Tooltip("How far the view follows the mouse, in degrees")]
    [SerializeField] private Vector2 headTurn = new Vector2(5f, 3f);
    [Tooltip("He says something when the player needs longer than this, in seconds")]
    [SerializeField, Min(5f)] private float hurryAfter = 28f;

    [Header("Keys")]
    [Tooltip("Passes the round. The bell on the table does the same")]
    [SerializeField] private Key passKey = Key.Space;
    [Tooltip("Picks up the lens. Clicking it does the same")]
    [SerializeField] private Key lensKey = Key.L;
    [Tooltip("Shows the rules")]
    [SerializeField] private Key rulesKey = Key.H;
    [Tooltip("Gets up. In a running match it has to be pressed twice, the stake is lost")]
    [SerializeField] private Key leaveKey = Key.Escape;
    [Tooltip("Deals a match")]
    [SerializeField] private Key againKey = Key.E;
    [Tooltip("Opens the card book between matches")]
    [SerializeField] private Key bookKey = Key.B;

    public bool IsPlaying => view.IsActive;
    public CardMatch Match => match;

    private readonly StationView view = new StationView();
    private CardMatch match;
    private CardAI ai;
    private bool staked, lensInHand, near;
    private float leaveArmed, passArmed, accuseArmed;
    private int accuseIndex = -1;
    private int takingBack = -1; // The Broken Mask waits in the hand while the player picks which card goes back
    private Quaternion seatTurn;
    private Vector2 sway;
    private float nextGreeting;

    private void Awake()
    {
        if (rules != null) rules.Use();
        if (seat != null)
        {
            seat.enabled = false;
            seatTurn = seat.transform.localRotation;
        }
        if (handLight != null) handLight.enabled = false;
        if (board != null) board.OnShown += React;
        if (voice != null) voice.OnLine += Subtitle;
    }

    private void Start()
    {
        if (board != null) board.HideCoins();
    }

    private void OnDisable()
    {
        // the scene closes or the table is switched off in the middle of it: everything back as it was
        if (view.IsActive) StandUp(true);
    }

    // ---------------------------------------------------------------- walking up to it

    public string GetPrompt()
    {
        if (view.IsActive || opponent == null) return null;
        string stake = ShopManager.FormatMoney(opponent.stake);
        return CanPay() ? "Under the Mask, stake " + stake + "\n>Sit down" : "Under the Mask\nThe stake is " + stake;
    }

    public void Interact()
    {
        if (view.IsActive || rules == null || opponent == null || board == null || body == null || seat == null) return;
        if (!CanPay())
        {
            Say(CardMoment.NoMoney, 1f, true);
            return;
        }
        StartCoroutine(Evening());
    }

    private bool CanPay() => ShopManager.instance == null || ShopManager.instance.Money >= opponent.stake;

    private void Update()
    {
        if (view.IsActive)
        {
            if (book == null || !book.IsOpen) FollowMouse(); // the open book stands still under the mouse
            WatchKeys();
        }
        else WatchDoor();
    }

    // somebody comes up the steps: he looks up, and now and then he says something
    private void WatchDoor()
    {
        Camera cam = ViewCamera.Current;
        if (cam == null || body == null || board == null) return;
        bool close = Vector3.Distance(cam.transform.position, body.transform.position) < greetDistance;
        body.Look(close ? cam.transform.position : board.TableCentre);
        if (close && !near && Time.time > nextGreeting && Say(CardMoment.Greet)) nextGreeting = Time.time + 60f;
        if (voice != null && close != near) voice.Breathe(close);
        near = close;
    }

    // ---------------------------------------------------------------- the evening

    private IEnumerator Evening()
    {
        view.Enter(seat);
        if (board.Sounds != null) board.Play(board.Sounds.sit, seat.transform.position);
        if (handLight != null) handLight.enabled = true;
        if (screen != null) screen.Show(null, null, "");
        body.Look(seat.transform.position);
        yield return new WaitForSeconds(CameraGlide.Seconds + 0.1f);
        if (voice != null) voice.Breathe(true);
        Say(CardMoment.Sit, 1f, true);

        if (!CardCollection.KnowsRules && screen != null)
        {
            yield return new WaitForSeconds(1.4f);
            screen.ShowRules(true);
            while (screen.RulesOpen) yield return null;
            CardCollection.KnowsRules = true;
        }

        bool first = true;
        while (true)
        {
            // between matches: deal, or open the book and change the deck first
            string deal = "[" + againKey + "] " + (first ? "Deal" : "Play again") + ", " + ShopManager.FormatMoney(opponent.stake);
            string keys = deal + (book != null ? Gap + "[" + bookKey + "] Your card book" : "") + Gap + "[Esc] Get up";
            Hint(keys);
            while (!Pressed(againKey))
            {
                if (book != null && Pressed(bookKey) && (screen == null || !screen.RulesOpen))
                {
                    yield return book.Open(seat, rules, opponent, screen);
                    Hint(keys);
                }
                yield return null;
            }
            first = false;

            yield return PlayMatch();
            yield return Quiet(3f);
            if (!CanPay())
            {
                Say(CardMoment.NoMoney, 1f, true);
                yield return Quiet(5f);
                StandUp(false);
                yield break;
            }
            Say(CardMoment.Again);
        }
    }

    private IEnumerator PlayMatch()
    {
        if (screen != null) screen.HideStamp();
        Note(null);
        if (ShopManager.instance != null) ShopManager.instance.TrySpend(opponent.stake);
        staked = true;

        int seed = Random.Range(1, int.MaxValue);
        match = new CardMatch(rules, CardCollection.Deck(rules, opponent), opponent.deck, seed);
        ai = new CardAI(opponent, seed ^ 5081);
        lensInHand = false;
        Hint("");
        board.Begin(match, seat, rules);
        yield return board.CoinsIn();
        yield return Quiet(2f);
        Say(CardMoment.Start);
        yield return Show();

        while (!match.IsOver)
        {
            if (match.Turn == CardMatch.Player) yield return PlayerTurn();
            else yield return OpponentTurn();
        }

        bool won = match.Winner == CardMatch.Player;
        match = null;
        staked = false;
        yield return Over(won);
    }

    private IEnumerator Show() => board.Show(match.TakeEvents());

    private IEnumerator Over(bool won)
    {
        Highlight(CardBoard.Thing.None, -1);
        Hint("");
        if (screen != null) screen.Stamp(won ? "YOU WIN" : "HE WINS", won ? new Color(0.85f, 0.66f, 0.3f) : new Color(0.62f, 0.1f, 0.08f));
        if (board.Sounds != null) Sfx.Play(won ? board.Sounds.matchWin : board.Sounds.matchLose, board.Sounds.volume);
        body.Lean(won ? -7f : 5f);
        if (won) body.ShakeHead();
        else body.Tilt(8f);
        yield return new WaitForSeconds(0.8f);
        Say(won ? CardMoment.MatchLost : CardMoment.MatchWon, 1f, true);
        yield return board.CoinsTo(won ? CardMatch.Player : CardMatch.Opponent);
        yield return new WaitForSeconds(0.8f);
        if (screen != null) screen.HideStamp();
        if (won) yield return Reward();
        body.Lean(0f);
        body.Tilt(0f);
    }

    // money only for the first wins of the day, a card for every win
    private IEnumerator Reward()
    {
        bool paid = CardCollection.PaysToday(opponent);
        int money = paid ? opponent.prize : opponent.stake;
        CardSO prize = CardCollection.NextPrize(rules, opponent);
        bool fresh = prize != null && CardCollection.Owned(prize, rules) == 0;
        CardCollection.CountWin(opponent);
        CardCollection.Add(prize);
        if (ShopManager.instance != null) ShopManager.instance.AddMoney(money);

        string text = paid ? "You win " + ShopManager.FormatMoney(money) + "." : "Your stake is back in your pocket. He only pays once a day.";
        if (prize != null) text += (fresh ? " A new card for your book: " : " Another copy for your book: ") + prize.displayName + ". [" + bookKey + "] puts it in your deck.";
        if (screen != null) screen.Note(text, 7f);
        if (prize != null) yield return board.Present(prize, 3.5f);
    }

    // ---------------------------------------------------------------- his turn

    private IEnumerator OpponentTurn()
    {
        Hint(match.passed[CardMatch.Player] ? "You passed, he may still play" : "His turn");
        CardMove move = new CardMove(CardMoveType.Pass);
        if (match.MustPass(CardMatch.Opponent)) yield return Think(0.8f);
        else
        {
            int look = ai.WantsLook(CardSight.Of(match, CardMatch.Opponent));
            if (look >= 0 && match.Look(CardMatch.Opponent, look))
            {
                yield return Think(0.5f);
                yield return Show();
            }
            move = ai.Decide(CardSight.Of(match, CardMatch.Opponent));
            yield return Think(Mathf.Lerp(opponent.thinkTime.x, opponent.thinkTime.y, ai.Doubt) * Random.Range(0.8f, 1.2f));
        }

        Highlight(CardBoard.Thing.None, -1);
        Announce(move);
        if (move.type == CardMoveType.Accuse) yield return new WaitForSeconds(0.6f);
        if (move.type == CardMoveType.Play || move.type == CardMoveType.PlayMasked) board.WillPlay(CardMatch.Opponent, move.index);
        match.Do(CardMatch.Opponent, move);
        yield return Show();
        body.Look(seat.transform.position);
    }

    // the player can still read cards while he thinks
    private IEnumerator Think(float seconds)
    {
        Coroutine thinking = StartCoroutine(body.Think(seconds, ai.Doubt, seat.transform.position, board.TableCentre));
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            Highlight(board.Point(MouseRay(), out int index), index);
            yield return null;
        }
        yield return thinking;
    }

    // what he says before he does it. Not a tell: he talks about open and masked cards alike
    private void Announce(CardMove move)
    {
        if (move.type == CardMoveType.Accuse) Say(CardMoment.Accuse, 1f, true);
        else if (move.type == CardMoveType.PlayMasked) Say(CardMoment.SelfMasks, 0.5f);
        else if (move.type == CardMoveType.Play)
        {
            CardSO card = match.hand[1][move.index];
            if (card.power != CardPower.None && card.power != CardPower.Pack) Say(CardMoment.SelfAbility, 0.35f);
            else if (card.strength >= 6) Say(CardMoment.SelfStrong, 0.5f);
        }
    }

    // ---------------------------------------------------------------- the player's turn

    private IEnumerator PlayerTurn()
    {
        body.Look(seat.transform.position);
        if (match.MustPass(CardMatch.Player))
        {
            Note(match.hand[0].Count > 0 ? "Your candle is too low for any of your cards. You pass." : "No cards left. You pass.", 3f);
            yield return new WaitForSeconds(1.4f);
            match.Do(CardMatch.Player, new CardMove(CardMoveType.Pass));
            yield return Show();
            yield break;
        }

        accuseIndex = -1;
        takingBack = -1;
        accuseArmed = passArmed = 0f;
        float hurry = Time.time + hurryAfter;
        while (true)
        {
            yield return null;
            if (screen != null && screen.RulesOpen) continue;
            if (Time.time > hurry)
            {
                hurry = Time.time + hurryAfter * 1.5f;
                if (Say(CardMoment.Hurry)) body.Tap();
            }

            CardBoard.Thing thing = board.Point(MouseRay(), out int index);
            Highlight(thing, index);
            Mouse mouse = Mouse.current;
            bool left = mouse != null && mouse.leftButton.wasPressedThisFrame;
            bool right = mouse != null && mouse.rightButton.wasPressedThisFrame;

            if (lensInHand)
            {
                if (right || Pressed(lensKey))
                {
                    lensInHand = false;
                    Note(null);
                }
                else if (left && thing == CardBoard.Thing.TheirCard) yield return LookUnder(index);
                continue;
            }

            if (takingBack >= 0)
            {
                if (right || (left && thing == CardBoard.Thing.HandCard))
                {
                    takingBack = -1;
                    Note(null);
                }
                else if (left && thing == CardBoard.Thing.MyCard)
                {
                    if (match.CanTakeBack(CardMatch.Player, index))
                    {
                        yield return Do(new CardMove(CardMoveType.Play, takingBack, index));
                        yield break;
                    }
                    Note("That one cannot go back. Pick one of your open cards.", 2.5f);
                }
                continue;
            }

            CardMove move;
            if (Pressed(lensKey) || (left && thing == CardBoard.Thing.Lens))
            {
                TakeLens();
                continue;
            }
            if (Pressed(passKey) || (left && thing == CardBoard.Thing.Bell))
            {
                if (!Sure(ref passArmed, "Pass? You play nothing more this round. Once more to ring the bell.")) continue;
                move = new CardMove(CardMoveType.Pass);
            }
            else if (left && thing == CardBoard.Thing.TheirCard)
            {
                if (!ReadyToAccuse(index)) continue;
                move = new CardMove(CardMoveType.Accuse, index);
            }
            else if ((left || right) && thing == CardBoard.Thing.HandCard)
            {
                move = new CardMove(left ? CardMoveType.Play : CardMoveType.PlayMasked, index);
                if (!match.CanDo(CardMatch.Player, move))
                {
                    Note(WhyNot(move), 2.5f);
                    board.Hovered.Shake();
                    continue;
                }
                // The Broken Mask played open: with more than one card that could go back, the player picks it
                if (left && match.hand[0][index].power == CardPower.TakeBack && BackCount() > 1)
                {
                    takingBack = index;
                    Note("Pick one of your open cards: it goes back to your hand. Right click to cancel.");
                    continue;
                }
            }
            else continue;

            yield return Do(move);
            yield break;
        }
    }

    private IEnumerator Do(CardMove move)
    {
        Highlight(CardBoard.Thing.None, -1);
        Hint("");
        Note(null);
        if (move.type == CardMoveType.Play || move.type == CardMoveType.PlayMasked)
        {
            CardSO card = match.hand[0][move.index];
            board.WillPlay(CardMatch.Player, move.index);
            body.Look(board.TableCentre);
            if (move.type == CardMoveType.PlayMasked) Say(CardMoment.PlayerMasks, 0.45f);
            else if (card.IsEvent || card.power == CardPower.StrikeAll || card.power == CardPower.Mirror || card.power == CardPower.UnmaskAll) Say(CardMoment.PlayerAbility, 0.6f);
            else if (card.strength >= 6) Say(CardMoment.PlayerStrong, 0.55f);
            else if (card.strength <= 3) Say(CardMoment.PlayerWeak, 0.25f);
        }
        match.Do(CardMatch.Player, move);
        yield return Show();
    }

    private void TakeLens()
    {
        bool masks = false, any = false;
        for (int i = 0; i < match.row[1].Count; i++)
        {
            masks |= match.row[1][i].masked && !match.row[1][i].lensed[0];
            any |= match.CanLook(CardMatch.Player, i);
        }
        if (!masks) Note("There is no masked card to look at.", 2.5f);
        else if (!any) Note("A look costs " + rules.lensCost + " of your candle. Yours is too low.", 2.5f);
        else
        {
            lensInHand = true;
            Say(CardMoment.LensPlayer, 0.7f);
            Note("Click one of his masked cards. A look costs " + rules.lensCost + " of your candle.");
        }
    }

    private IEnumerator LookUnder(int index)
    {
        PlacedCard p = board.Lying(CardMatch.Opponent, index);
        if (p == null || !match.Look(CardMatch.Player, index))
        {
            Note("The lens only helps with a masked card you have not looked at yet.", 2.5f);
            yield break;
        }
        // while he holds the card up nothing else can be done: no keys at the bottom, no box
        lensInHand = false;
        Hint("");
        board.Highlight(null, false);
        if (screen != null) screen.Info(null);
        yield return Show();
    }

    // what the lens found, as soon as the card is up in front of the eyes
    private IEnumerator Verdict(PlacedCard p)
    {
        yield return new WaitForSeconds(0.9f);
        Note(p.card.fake ? "A forger's mark. Call it a fake and it burns." : "The true seal. It is honest: calling it a fake would only help him.", 5f);
    }

    private bool ReadyToAccuse(int index)
    {
        PlacedCard p = board.Lying(CardMatch.Opponent, index);
        if (p == null || !p.masked) return false;
        if (!match.CanDo(CardMatch.Player, new CardMove(CardMoveType.Accuse, index)))
        {
            Note("Calling a fake costs " + rules.accuseCost + " of your candle.", 2.5f);
            return false;
        }
        if (index != accuseIndex) accuseArmed = 0f;
        accuseIndex = index;
        return Sure(ref accuseArmed, "Call it a fake? If it is honest, it gets +" + rules.honestBonus + ". Click once more.");
    }

    private int BackCount()
    {
        int n = 0;
        for (int i = 0; i < match.row[0].Count; i++)
            if (match.CanTakeBack(CardMatch.Player, i)) n++;
        return n;
    }

    private string WhyNot(CardMove move)
    {
        CardSO card = match.hand[0][move.index];
        if (card.cost > match.candle[0]) return "Your candle is too low. " + card.displayName + " costs " + card.cost + ".";
        if (move.type == CardMoveType.Play && card.fake) return "A fake can only be played masked. Right click.";
        if (move.type == CardMoveType.PlayMasked && card.IsEvent) return "An event cannot wear a mask. Left click.";
        if (move.type == CardMoveType.PlayMasked && match.MaskedCount(0) >= rules.maxMasked) return "Only " + rules.maxMasked + " masked cards at once.";
        return "There is no room left on the table.";
    }

    private static string Seen(PlacedCard p) => p.card.fake ? "a forgery" : "honest";

    // asks once, does it the second time
    private bool Sure(ref float armed, string question)
    {
        if (Time.time < armed) return true;
        armed = Time.time + 3f;
        Note(question, 3f);
        return false;
    }

    // ---------------------------------------------------------------- what he makes of it all

    private void React(CardEvent e)
    {
        bool mine = e.side == CardMatch.Player;
        switch (e.type)
        {
            case CardEventType.Accuse:
                if (mine)
                {
                    Say(e.flag ? CardMoment.Caught : CardMoment.NotCaught, 1f, true);
                    if (e.flag) body.Lean(-5f);
                    else body.Nod();
                }
                else StartCoroutine(After(1.4f, e.flag ? CardMoment.AccuseRight : CardMoment.AccuseWrong));
                if (e.flag) Note((mine ? "A fake! You get +" : "He caught your fake. He gets +") + rules.catchBonus + ".", 3f);
                else Note(mine ? "It was honest. It gets stronger." : "He was wrong. Your card gets stronger.", 3f);
                break;
            case CardEventType.Burn:
                body.Look(board.TableCentre);
                break;
            case CardEventType.Look:
                if (!mine) Say(CardMoment.LensSelf, 0.8f);
                else if (e.placed != null) StartCoroutine(Verdict(e.placed));
                break;
            case CardEventType.SeeHand:
                if (mine) Note("In his hand. Click to put them away.", 3f);
                else Note("He has seen a card of yours: " + e.card.displayName, 2.5f);
                break;
            case CardEventType.Candle:
                if (e.flag) Note((mine ? "Your candle loses " : "His candle loses ") + -e.amount + ".", 2.5f);
                break;
            case CardEventType.Pass:
                board.Note(e.side, "passed");
                Say(mine ? CardMoment.PassPlayer : CardMoment.PassSelf, 0.75f);
                break;
            case CardEventType.RoundEnd:
                board.Note(0, "");
                board.Note(1, "");
                if (board.Sounds != null) Sfx.Play(mine ? board.Sounds.roundWin : board.Sounds.roundLose, board.Sounds.volume);
                string tie = e.amount == 0 ? (mine ? "A tie, and you passed first. " : "A tie, and he passed first. ") : "";
                Note(tie + (mine ? "The antique is yours." : "He takes the antique."), 3.5f);
                if (!match.IsOver) Say(mine ? CardMoment.RoundLost : CardMoment.RoundWon, 0.85f, true);
                if (mine) body.ShakeHead();
                else body.Nod();
                break;
            case CardEventType.RoundStart:
                body.Lean(0f);
                if (match.Round > 0) Say(match.Round == 2 ? CardMoment.RoundLast : CardMoment.RoundTwo, 0.7f);
                break;
        }
        if (e.type == CardEventType.Mask || e.type == CardEventType.Reveal || e.type == CardEventType.Discard)
            if (!match.passed[1]) board.Note(1, e.theirMasks == 0 ? "" : "+ " + e.theirMasks + " masked");
    }

    private IEnumerator After(float seconds, CardMoment moment)
    {
        yield return new WaitForSeconds(seconds);
        Say(moment, 1f, true);
    }

    private bool Say(CardMoment moment, float chance = 1f, bool important = false)
    {
        return voice != null && opponent != null && voice.Say(opponent.voice, moment, chance, important);
    }

    // until he has finished talking, but never longer than this
    private IEnumerator Quiet(float longest)
    {
        float end = Time.time + longest;
        while (voice != null && voice.IsTalking && Time.time < end) yield return null;
    }

    // ---------------------------------------------------------------- mouse, keys, view and text

    private Ray MouseRay()
    {
        Vector2 at = Mouse.current != null ? Mouse.current.position.ReadValue() : new Vector2(seat.pixelWidth, seat.pixelHeight) * 0.5f;
        return seat.ScreenPointToRay(at);
    }

    private const string Gap = "          ";

    private void Highlight(CardBoard.Thing thing, int index)
    {
        PlacedCard p = thing == CardBoard.Thing.TheirCard ? board.Lying(CardMatch.Opponent, index) : null;
        bool masked = p != null && p.masked;
        board.Highlight(thing == CardBoard.Thing.None ? null : board.Hovered, masked);
        if (screen != null) screen.Info(match != null ? Explain(thing, index) : null);

        if (match == null || match.Turn != CardMatch.Player) return;
        string keys = Gap + "[Space] Pass" + Gap + "[" + lensKey + "] Lens, " + rules.lensCost + " candle" + Gap + "[" + rulesKey + "] Rules" + Gap + "[Esc] Leave";
        if (lensInHand) Hint("[Click] Look under a mask" + Gap + "[Right click] Put the lens back");
        else if (takingBack >= 0) Hint("[Click] This one goes back to your hand" + Gap + "[Right click] Cancel");
        else if (masked) Hint((p.lensed[0] ? "The lens showed: " + Seen(p) + Gap : "") + "[Click] Call it a fake" + keys);
        else if (thing == CardBoard.Thing.HandCard) Hint("[Click] Play it open" + Gap + "[Right click] Play it masked" + keys);
        else Hint("Your turn" + keys);
    }

    // ---------------------------------------------------------------- the box that explains what the mouse is on

    private const string Gold = "<color=#D9A85A>", Grey = "<color=#B5A07E>", Dim = "<color=#8C7B63>", End = "</color>";

    private string Explain(CardBoard.Thing thing, int index)
    {
        switch (thing)
        {
            case CardBoard.Thing.HandCard:
                CardSO card = index >= 0 && index < match.hand[0].Count ? match.hand[0][index] : null;
                return card != null ? Explain(card, card.strength, false) : null;
            case CardBoard.Thing.MyCard:
                PlacedCard mine = board.Lying(CardMatch.Player, index);
                return mine != null ? Explain(mine.card, match.Value(mine), mine.masked) : null;
            case CardBoard.Thing.TheirCard:
                PlacedCard his = board.Lying(CardMatch.Opponent, index);
                if (his == null) return null;
                if (!his.masked) return Explain(his.card, match.Value(his), false);
                if (CardRulesSO.Arabic)
                {
                    string lensed = his.lensed[0] ? "\n" + Grey + "عدستك أظهرت أنها " + (his.card.fake ? "مزيفة" : "صادقة") + "." + End : "";
                    return "<size=120%>" + Gold + "بطاقة مقلوبة" + End + "</size>\nلا أحد يعرف ما تحتها. اضغط عليها مرتين لتتهمها بأنها مزيفة، أو انظر تحت القناع بعدستك." + lensed;
                }
                string seen = his.lensed[0] ? "\n" + Grey + "Your lens showed: " + Seen(his) + "." + End : "";
                return "<size=120%>" + Gold + "A masked card" + End + "</size>\nNobody knows what lies under it. Click it twice to call it a fake, or look under the mask with your lens." + seen;
            case CardBoard.Thing.Lens:
                if (CardRulesSO.Arabic)
                    return "<size=120%>" + Gold + "عدستك" + End + "</size>\nاضغط عليها، ثم على بطاقة مقلوبة عنده. تريك الختم تحت القناع: الختم الصحيح على البطاقة الصادقة، وعلامة المزور على المزيفة.\n" + Grey + "كل نظرة تأكل " + rules.lensCost + " من شمعتك، ولا تأخذ دورك." + End;
                return "<size=120%>" + Gold + "Your lens" + End + "</size>\nClick it, then one of his masked cards. It shows the seal under the mask: the true one on an honest card, a forger's mark on a fake.\n" + Grey + "Every look costs " + rules.lensCost + " of your candle, not your turn." + End;
            case CardBoard.Thing.Bell:
                if (CardRulesSO.Arabic)
                    return "<size=120%>" + Gold + "الجرس" + End + "</size>\nاضربه لتمرر. لا تلعب شيئا بعده في هذه الجولة، وهو قد يكمل.";
                return "<size=120%>" + Gold + "The bell" + End + "</size>\nRing it to pass. You play nothing more this round, he may still play.";
        }
        return null;
    }

    private static readonly string[] Families = { "قروي", "وحش", "قناع", "تحفة", "سلاح", "حدث" };

    public static string Explain(CardSO card, int value, bool masked)
    {
        if (card.InArabic)
        {
            string power = card.IsEvent ? "" : "القوة " + card.strength + (value != card.strength ? "، الآن " + value : "") + ".  ";
            string box = "<size=120%>" + Gold + card.arabicName + End + "</size>\n" + Grey + Families[(int)card.family] + ".  " + power + "تأكل " + card.cost + " من الشمعة." + End + "\n";
            if (card.fake) box += "مزيفة: قوية ورخيصة، لكنها لا تلعب إلا مقلوبة. وإن اتهمها أحد احترقت.";
            else if (card.power == CardPower.None) box += "بلا قدرة. تحسب قوتها فقط.";
            else box += card.arabicRules;
            if (masked) box += "\n" + Grey + "لعبت مقلوبة: تحسب، لكن قدرتها نائمة." + End;
            if (!string.IsNullOrEmpty(card.arabicFlavour)) box += "\n" + Dim + card.arabicFlavour + End;
            return box;
        }

        string kind = card.IsEvent ? "Event" : card.family.ToString();
        string worth = card.IsEvent ? "" : "Strength " + card.strength + (value != card.strength ? ", now " + value : "") + ".  ";
        string text = "<size=120%>" + Gold + card.displayName + End + "</size>\n" + Grey + kind + ".  " + worth + "Costs " + card.cost + " candle." + End + "\n";
        if (card.fake) text += "A fake: strong and cheap, but it can only be played masked. If somebody calls it a fake, it burns.";
        else if (card.power == CardPower.None) text += "No power. It only counts its strength.";
        else text += card.rules;
        if (masked) text += "\n" + Grey + "Played masked: it counts, but its power sleeps." + End;
        if (!string.IsNullOrEmpty(card.flavour)) text += "\n<i>" + Dim + card.flavour + End + "</i>";
        return text;
    }

    private void FollowMouse()
    {
        if (!seat.enabled || Mouse.current == null || seat.pixelWidth == 0) return;
        Vector2 at = Mouse.current.position.ReadValue();
        Vector2 want = new Vector2(Mathf.Clamp(at.x / seat.pixelWidth * 2f - 1f, -1f, 1f), Mathf.Clamp(at.y / seat.pixelHeight * 2f - 1f, -1f, 1f));
        sway = Vector2.Lerp(sway, want, 1f - Mathf.Exp(-4f * Time.deltaTime));
        seat.transform.localRotation = Quaternion.AngleAxis(sway.x * headTurn.x, Vector3.up) * seatTurn * Quaternion.Euler(-sway.y * headTurn.y, 0f, 0f);
    }

    private void WatchKeys()
    {
        if (book != null && book.IsOpen) return; // the book has its own keys
        if (screen != null && Pressed(rulesKey)) screen.ShowRules(!screen.RulesOpen);
        if (!Pressed(leaveKey)) return;
        if (screen != null && screen.RulesOpen)
        {
            screen.ShowRules(false);
            return;
        }
        bool running = match != null && staked;
        if (running && !Sure(ref leaveArmed, "Leave? Your stake stays on the table. Once more to get up.")) return;
        Say(running ? CardMoment.Forfeit : CardMoment.Leave, 1f, true);
        StandUp(false);
    }

    // 'broken' = it was not the player's choice, he gets his stake back
    private void StandUp(bool broken)
    {
        if (!view.IsActive) return;
        StopAllCoroutines();
        if (broken && staked && ShopManager.instance != null) ShopManager.instance.AddMoney(opponent.stake);
        staked = lensInHand = false;
        match = null;

        if (book != null) book.Close();
        board.Clear();
        board.HideCoins();
        body.Calm();
        if (broken && voice != null) voice.Quiet();
        if (screen != null) screen.Hide();
        if (handLight != null) handLight.enabled = false;
        if (!broken && board.Sounds != null) board.Play(board.Sounds.stand, seat.transform.position);
        near = true;
        seat.transform.localRotation = seatTurn;
        view.Exit();
    }

    private void Subtitle(string line)
    {
        if (screen != null && view.IsActive) screen.Subtitle(opponent.displayName, line);
    }

    private void Note(string text, float seconds = 0f)
    {
        if (screen != null) screen.Note(text, seconds);
    }

    private void Hint(string text)
    {
        if (screen != null) screen.SetHint(text);
    }

    private static bool Pressed(Key key) => Keyboard.current != null && key != Key.None && Keyboard.current[key].wasPressedThisFrame;
}
