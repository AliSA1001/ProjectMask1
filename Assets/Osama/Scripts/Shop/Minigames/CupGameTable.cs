using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum CupGameState { Idle, Showing, Shuffling, Picking, Reveal }

// the little side game in the shop: the dealer hides a ball under a cup, shuffles them fast
// and the player says where it is. Right guess = money back times the payout.
// Interact with the table to play, then A / D (or the arrows) move the pointer and E picks.
// The player keeps his own camera unless a game camera is wired in
[AddComponentMenu("Shop/Minigames/Cup Game Table")]
public class CupGameTable : MonoBehaviour, IInteractable, IInteractionPrompt
{
    [Header("Setup")]
    [Tooltip("The cup game settings asset: bet, payout, how fast and how often the cups swap, and the dealer's lines. Defaults are used if empty")]
    [SerializeField] private CupGameSettingsSO settings;

    [Header("Table")]
    [Tooltip("The cups, left to right")]
    [SerializeField] private Cup[] cups;
    [Tooltip("Where the cups stand. Same count and order as the cups, empty = wherever the cups already are")]
    [SerializeField] private Transform[] spots;
    [Tooltip("The ball the dealer hides under a cup. Hidden between rounds")]
    [SerializeField] private Transform ball;
    [Tooltip("How high the ball sits over the spot, in metres")]
    [SerializeField] private float ballHeight = 0.06f;

    [Header("Pointer")]
    [Tooltip("The arrow floating over the cup the player is about to pick")]
    [SerializeField] private Transform selectionArrow;
    [Tooltip("How high the arrow floats over the cup's spot, in metres")]
    [SerializeField] private float arrowHeight = 0.6f;
    [Tooltip("How far the arrow bobs up and down, in metres")]
    [SerializeField, Min(0f)] private float arrowBob = 0.07f;
    [Tooltip("How fast the arrow bobs. Higher = faster")]
    [SerializeField, Min(0f)] private float arrowBobSpeed = 6f;
    [Tooltip("How fast the arrow spins, in degrees per second. Negative spins the other way")]
    [SerializeField] private float arrowSpinSpeed = 90f;

    [Header("While playing")]
    [Tooltip("Switched on during a round, the player camera goes off. Leave empty to keep the player view")]
    [SerializeField] private Camera gameCamera;
    [Tooltip("The day clock stops while the player is playing")]
    [SerializeField] private bool pauseDayClock = true;

    [Header("Keys")]
    [Tooltip("Moves the pointer one cup to the left. The left arrow key works too")]
    [SerializeField] private Key leftKey = Key.A;
    [Tooltip("Moves the pointer one cup to the right. The right arrow key works too")]
    [SerializeField] private Key rightKey = Key.D;
    [Tooltip("Picks the cup under the pointer. Space and Enter work too, and 1, 2, 3... pick a cup straight away")]
    [SerializeField] private Key confirmKey = Key.E;

    public CupGameState State { get; private set; } = CupGameState.Idle;
    public int WinStreak { get; private set; }
    public int Selection { get; private set; }
    public float TimeLeft { get; private set; }
    public bool IsPlaying => State != CupGameState.Idle;
    public CupGameSettingsSO Settings => settings;

    public event Action<CupGameState> OnStateChanged;
    public event Action<string> OnDealerLine;
    public event Action<int> OnSelectionChanged;
    public event Action<bool, int> OnRoundEnded; // won, how much the player got (0 when he lost)

    // the small moments, CupGameAudio hangs its sounds on these
    public event Action OnCupLifted;
    public event Action OnSwapped;
    public event Action OnPicked;

    private Cup[] atSpot;              // which cup is standing on which spot right now
    private Vector3[] spotPositions;
    private Cup ballCup;               // the cup the ball is under, the ball follows it around
    private float ballY;
    private int picked = -1;

    private readonly List<Behaviour> locked = new List<Behaviour>();
    private Camera playerCamera;
    private string gameCameraTag;
    private AudioListener playerListener;
    private bool dayClockWasRunning;

    private void Awake()
    {
        if (settings == null)
        {
            Debug.LogWarning("CupGameTable has no CupGameSettings asset, using defaults", this);
            settings = ScriptableObject.CreateInstance<CupGameSettingsSO>();
        }

        if (cups == null || cups.Length < 2)
        {
            Debug.LogWarning("CupGameTable needs at least two cups", this);
            enabled = false;
            return;
        }

        spotPositions = new Vector3[cups.Length];
        for (int i = 0; i < cups.Length; i++)
        {
            bool hasSpot = spots != null && i < spots.Length && spots[i] != null;
            spotPositions[i] = hasSpot ? spots[i].position : cups[i].transform.position;
        }

        atSpot = (Cup[])cups.Clone();
        ballY = spotPositions[0].y + ballHeight;
    }

    private void Start()
    {
        // snapping happens here and not in Awake so every cup had its own Awake first
        for (int i = 0; i < cups.Length; i++) cups[i].SnapTo(spotPositions[i]);

        HideBall();
        ShowArrow(false);
        if (gameCamera != null) gameCamera.enabled = false;
    }

    private void OnDisable()
    {
        // play mode stopped or the table got turned off mid round, give the player his controls back
        if (!IsPlaying) return;

        StopAllCoroutines();
        RestorePlayer();
        SetState(CupGameState.Idle);
    }

    private void Update()
    {
        // the ball rides along with its cup, only on x and z so a lifted cup leaves it on the table
        if (ballCup != null && ball != null)
        {
            Vector3 p = ballCup.Position;
            ball.position = new Vector3(p.x, ballY, p.z);
        }

        if (selectionArrow != null && selectionArrow.gameObject.activeSelf) MoveArrow();
    }

    // ---------------------------------------------------------------- player

    public string GetPrompt()
    {
        if (IsPlaying) return null;

        if (!CanAfford())
            return $"Cup game - {ShopManager.FormatMoney(settings.bet)}\nNot enough money";

        return $"Cup game - bet {ShopManager.FormatMoney(settings.bet)}, win {ShopManager.FormatMoney(settings.GetPayout())}\n>Play";
    }

    public void Interact()
    {
        if (IsPlaying || atSpot == null) return;

        if (!CanAfford())
        {
            Say(settings.lineNoMoney);
            return;
        }

        StartCoroutine(RoundRoutine());
    }

    // no shop in the scene (a test scene for example) means the game is free
    private bool CanAfford()
    {
        return ShopManager.instance == null || ShopManager.instance.Money >= settings.bet;
    }

    // ---------------------------------------------------------------- the round

    private IEnumerator RoundRoutine()
    {
        LockPlayer();

        if (ShopManager.instance != null) ShopManager.instance.TrySpend(settings.bet);

        // show the ball
        SetState(CupGameState.Showing);
        Say(settings.lineStart);

        ballCup = atSpot[UnityEngine.Random.Range(0, atSpot.Length)];
        ShowBall();

        yield return LiftAll();
        yield return new WaitForSeconds(settings.showTime);
        yield return DropAll();

        // shuffle
        SetState(CupGameState.Shuffling);
        Say(settings.lineShuffle);
        yield return ShuffleRoutine();

        // the player picks
        SetState(CupGameState.Picking);
        Say(settings.linePick);
        yield return PickRoutine();

        // and the dealer shows what was under there
        SetState(CupGameState.Reveal);
        yield return new WaitForSeconds(settings.revealDelay);

        bool won = picked >= 0 && atSpot[picked] == ballCup;
        if (picked >= 0) yield return LiftOne(atSpot[picked]);
        if (!won) yield return LiftOne(ballCup); // so he sees where it really was

        int payout = 0;
        if (won)
        {
            payout = settings.GetPayout();
            if (ShopManager.instance != null) ShopManager.instance.AddMoney(payout);
            WinStreak++;
        }
        else
        {
            WinStreak = 0;
        }

        Say(won ? settings.lineWin : picked < 0 ? settings.lineTimeUp : settings.lineLose);
        OnRoundEnded?.Invoke(won, payout);

        yield return new WaitForSeconds(settings.resultTime);

        yield return DropAll();
        HideBall();
        RestorePlayer();
        SetState(CupGameState.Idle);
    }

    private IEnumerator ShuffleRoutine()
    {
        int count = settings.GetSwaps(WinStreak);
        float time = settings.GetSwapTime(WinStreak);
        int lastA = -1;
        int lastB = -1;

        for (int i = 0; i < count; i++)
        {
            int a = 0;
            int b = 0;

            // the same two cups twice in a row looks like they are dancing in place, try again a few times
            for (int attempt = 0; attempt < 4; attempt++)
            {
                a = UnityEngine.Random.Range(0, atSpot.Length);
                b = UnityEngine.Random.Range(0, atSpot.Length - 1);
                if (b >= a) b++;

                if (atSpot.Length <= 2) break;
                if ((a != lastA || b != lastB) && (a != lastB || b != lastA)) break;
            }

            // two cups that are not neighbours have to clear whatever stands between them, so the
            // further they go the wider they swing
            float arc = settings.swapArc * (1f + (Mathf.Abs(a - b) - 1) * 0.8f);

            // both get the same sign on purpose. The cup works out "sideways" from its own travel
            // direction, and the two of them travel opposite ways, so the same sign sends one around
            // the front and the other around the back. Give them opposite signs and they swing onto
            // the same side and walk straight through each other
            StartCoroutine(atSpot[a].SwapRoutine(spotPositions[b], time, arc, 1f));
            StartCoroutine(atSpot[b].SwapRoutine(spotPositions[a], time, arc, 1f));

            Cup moved = atSpot[a];
            atSpot[a] = atSpot[b];
            atSpot[b] = moved;

            lastA = a;
            lastB = b;
            OnSwapped?.Invoke();

            yield return new WaitForSeconds(time + settings.pauseBetweenSwaps);
        }
    }

    private IEnumerator PickRoutine()
    {
        picked = -1;
        SetSelection(atSpot.Length / 2);
        ShowArrow(true);

        float timer = 0f;
        TimeLeft = settings.pickTimeLimit;

        while (picked < 0)
        {
            timer += Time.deltaTime;
            if (settings.pickTimeLimit > 0f)
            {
                TimeLeft = Mathf.Max(0f, settings.pickTimeLimit - timer);
                if (TimeLeft <= 0f) break; // out of time, the dealer keeps the bet
            }

            ReadKeys();
            yield return null;
        }

        TimeLeft = 0f;
        ShowArrow(false);
        foreach (Cup cup in cups) cup.SetHighlight(false);
    }

    // read straight from the keyboard, the player's own input is switched off while the game runs
    private void ReadKeys()
    {
        Keyboard keys = Keyboard.current;
        if (keys == null) return;

        if (keys[leftKey].wasPressedThisFrame || keys[Key.LeftArrow].wasPressedThisFrame) Move(-1);
        if (keys[rightKey].wasPressedThisFrame || keys[Key.RightArrow].wasPressedThisFrame) Move(1);

        // 1, 2, 3 ... pick a cup right away
        for (int i = 0; i < atSpot.Length && i < 9; i++)
        {
            if (!keys[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) continue;
            Confirm(i);
            return;
        }

        if (keys[confirmKey].wasPressedThisFrame || keys[Key.Space].wasPressedThisFrame || keys[Key.Enter].wasPressedThisFrame)
            Confirm(Selection);
    }

    private void Confirm(int index)
    {
        if (index != Selection) SetSelection(index);

        picked = Selection;
        OnPicked?.Invoke();
    }

    private void Move(int direction)
    {
        int next = (Selection + direction + atSpot.Length) % atSpot.Length; // runs around the ends
        SetSelection(next);
    }

    private void SetSelection(int index)
    {
        Selection = Mathf.Clamp(index, 0, atSpot.Length - 1);

        for (int i = 0; i < atSpot.Length; i++) atSpot[i].SetHighlight(i == Selection);
        OnSelectionChanged?.Invoke(Selection);
    }

    // ---------------------------------------------------------------- bits and pieces

    private IEnumerator LiftAll()
    {
        OnCupLifted?.Invoke();

        foreach (Cup cup in cups) StartCoroutine(cup.LiftRoutine(settings.liftTime));
        yield return new WaitForSeconds(settings.liftTime);
    }

    private IEnumerator LiftOne(Cup cup)
    {
        OnCupLifted?.Invoke();
        yield return cup.LiftRoutine(settings.liftTime);
    }

    private IEnumerator DropAll()
    {
        foreach (Cup cup in cups) StartCoroutine(cup.DropRoutine(settings.liftTime));
        yield return new WaitForSeconds(settings.liftTime);
    }

    private void ShowBall()
    {
        if (ball == null) return;

        Vector3 p = ballCup.Position;
        ball.position = new Vector3(p.x, ballY, p.z);
        ball.gameObject.SetActive(true);
    }

    private void HideBall()
    {
        ballCup = null;
        if (ball != null) ball.gameObject.SetActive(false);
    }

    private void ShowArrow(bool show)
    {
        if (selectionArrow == null) return;
        selectionArrow.gameObject.SetActive(show);
        if (show) MoveArrow();
    }

    private void MoveArrow()
    {
        if (spotPositions == null || Selection >= spotPositions.Length) return;

        float bob = Mathf.Sin(Time.time * arrowBobSpeed) * arrowBob;
        selectionArrow.position = spotPositions[Selection] + Vector3.up * (arrowHeight + bob);
        selectionArrow.Rotate(Vector3.up, arrowSpinSpeed * Time.deltaTime, Space.World);
    }

    private void SetState(CupGameState state)
    {
        if (State == state) return;
        State = state;
        OnStateChanged?.Invoke(state);
    }

    private void Say(string line)
    {
        if (string.IsNullOrEmpty(line)) return;
        OnDealerLine?.Invoke(line);
    }

    // ---------------------------------------------------------------- player control

    // same idea as the cutscenes: switch off what the player is holding and remember it,
    // so one round can never leave him stuck
    private void LockPlayer()
    {
        if (pauseDayClock && DayManager.instance != null)
        {
            dayClockWasRunning = DayManager.instance.RunClock;
            DayManager.instance.RunClock = false;
        }

        // every PlayerInput, Ali's guns, knife and inventory have their own
        foreach (PlayerInput input in PlayerInput.all.ToArray()) Lock(input);

        Movement player = Movement.instance;
        if (player == null) return;

        Transform root = player.transform;

        // PlayerInteraction stays on so the "[E] Play" prompt notices the table went quiet and hides itself,
        // the input is off anyway so no key of his reaches the game
        Lock(player);
        foreach (Pistol gun in root.GetComponentsInChildren<Pistol>(true)) Lock(gun);
        foreach (PlayerCarry carry in root.GetComponentsInChildren<PlayerCarry>(true)) Lock(carry);

        SwapCamera(player);
    }

    private void Lock(Behaviour behaviour)
    {
        if (behaviour == null || !behaviour.enabled) return;
        behaviour.enabled = false;
        locked.Add(behaviour);
    }

    private void SwapCamera(Movement player)
    {
        if (gameCamera == null) return;

        playerCamera = player.GetComponentInChildren<Camera>(true);
        if (playerCamera == null || !playerCamera.enabled) return;

        playerCamera.enabled = false;

        // only one AudioListener can be on at a time
        AudioListener listener = playerCamera.GetComponent<AudioListener>();
        if (listener != null && listener.enabled && gameCamera.GetComponent<AudioListener>() != null)
        {
            listener.enabled = false;
            playerListener = listener;
        }

        ViewCamera.MatchLook(gameCamera, playerCamera);
        // while it draws the screen it is the main camera, for scripts that ask Camera.main (Ali's inventory does every frame)
        gameCameraTag = gameCamera.tag;
        gameCamera.tag = "MainCamera";
        gameCamera.enabled = true;
    }

    private void RestorePlayer()
    {
        for (int i = locked.Count - 1; i >= 0; i--)
            if (locked[i] != null) locked[i].enabled = true;
        locked.Clear();

        if (gameCamera != null) gameCamera.enabled = false;
        if (gameCamera != null && gameCameraTag != null) gameCamera.tag = gameCameraTag;
        gameCameraTag = null;
        if (playerCamera != null) playerCamera.enabled = true;
        if (playerListener != null) playerListener.enabled = true;
        playerCamera = null;
        playerListener = null;

        if (pauseDayClock && DayManager.instance != null) DayManager.instance.RunClock = dayClockWasRunning;
    }

    private void OnDrawGizmos()
    {
        if (spots == null) return;

        Gizmos.color = new Color(1f, 0.6f, 0.2f);
        foreach (Transform spot in spots)
        {
            if (spot == null) continue;
            Gizmos.DrawWireSphere(spot.position, 0.12f);
        }
    }
}
