using System.Collections;
using UnityEngine;

// the front of the shop behind the main menu: the board on the door, the door, the lantern swinging on its chain
// and the light inside. MainMenu calls Open() for PLAY: lightning, a gust under the porch that throws the board
// over to OPEN, then the latch, the door swinging in, the light of the shop coming out through the curtain,
// and the camera walking past the mask and in through the door
[AddComponentMenu("Menu/Shop Front")]
public class ShopFront : MonoBehaviour
{
    [Header("Board on the door")]
    [Tooltip("CLOSED on one face, OPEN on the other. It hangs from the nail on two cords and is moved by its own weight, not by a clip")]
    [SerializeField] private Transform board;
    [Tooltip("The nail in the door the cords hang from")]
    [SerializeField] private Transform nail;
    [Tooltip("The two cords, stretched from the nail to the holes in the board every frame")]
    [SerializeField] private Transform[] cords;
    [Tooltip("Width of the board, metres")]
    [SerializeField, Min(0.02f)] private float boardWide = 0.4f;
    [Tooltip("From the nail straight down to the holes in the board, metres. Has to be more than half the board's width")]
    [SerializeField, Min(0.02f)] private float cordDrop = 0.28f;
    [Tooltip("Where the cords go through the board, from its middle: sideways and up, metres")]
    [SerializeField] private Vector2 hole = new Vector2(0.165f, 0.078f);
    [Tooltip("How far the middle of the board stays off the door when it hangs flat, metres")]
    [SerializeField, Min(0f)] private float boardRest = 0.008f;
    [Tooltip("Thickness of a cord, metres")]
    [SerializeField, Min(0.0005f)] private float cordThick = 0.0036f;
    [Tooltip("How much of its speed the board keeps each time it slaps flat against the door. More = it rattles longer")]
    [SerializeField, Range(0f, 0.9f)] private float slapKeeps = 0.28f;
    [Tooltip("How fast the board is still turning when it stands on its edge halfway over, turns per second. Less = it hangs there longer")]
    [SerializeField, Range(0.4f, 2f)] private float overTheTop = 0.55f;
    [Tooltip("Shortest and longest wait between two draughts that tap the board against the door while the menu waits, seconds. 0 = never")]
    [SerializeField] private Vector2 rattleEvery = new Vector2(6f, 13f);

    [Header("Door")]
    [Tooltip("The hinge. The door and everything hanging on it are its children")]
    [SerializeField] private Transform hinge;
    [Tooltip("How far the door swings into the shop, degrees")]
    [SerializeField] private float swing = 104f;
    [Tooltip("Seconds the door takes to open")]
    [SerializeField, Min(0.1f)] private float doorTime = 2.3f;
    [Tooltip("How far open the door is when it reaches the bell, degrees")]
    [SerializeField, Min(0f)] private float bellAt = 16f;
    [Tooltip("The two halves of the curtain inside, each held at its outer edge. The draught of the door draws them apart")]
    [SerializeField] private Transform[] curtains;
    [Tooltip("How much of its width each half gives up, 0 to 1")]
    [SerializeField, Range(0f, 0.3f)] private float curtainDraw = 0.085f;
    [Tooltip("How much more each half gives up as the camera walks in between them, 0 to 1")]
    [SerializeField, Range(0f, 0.6f)] private float curtainPass = 0.2f;

    [Header("Lantern")]
    [Tooltip("Where the chain is hooked. The lantern and its light hang under it and swing from here")]
    [SerializeField] private Transform lantern;
    [Tooltip("How far the wind swings it, degrees")]
    [SerializeField, Range(0f, 8f)] private float sway = 1.6f;
    [Tooltip("How far the gust that turns the board throws it, degrees")]
    [SerializeField, Range(0f, 20f)] private float gustSwing = 9f;
    [Tooltip("The light of the flame. It shivers with the menu's flame and the shaders light the rain and the cloths from where it is on screen")]
    [SerializeField] private Light lamp;
    [Tooltip("How strongly the light follows the menu's flame")]
    [SerializeField, Range(0f, 8f)] private float lampShiver = 3f;
    [Tooltip("How much lighter the shadows get while the board stands out on its edge. A flame is not a point, so a shadow thrown that far is soft and pale, not a black slab")]
    [SerializeField, Range(0f, 1f)] private float edgeShadow = 0.55f;

    [Tooltip("The record on the gramophone inside. It turns while the waltz plays")]
    [SerializeField] private Transform record;
    [Tooltip("Turns a minute")]
    [SerializeField, Min(0f)] private float recordSpeed = 78f;

    [Header("Light inside")]
    [Tooltip("The lights of the shop inside. Dark until the door opens, then each comes up to the brightness it has here")]
    [SerializeField] private Light[] inside;

    [Header("The mask's eye")]
    [Tooltip("The glass of the loupe. It glows like an ember while the menu waits and wakes when PLAY is pressed")]
    [SerializeField] private Renderer eye;
    [Tooltip("A small light at the eye, so its red falls on the porcelain round it")]
    [SerializeField] private Light eyeLight;
    [SerializeField] private Color eyeColor = new Color(1f, 0.015f, 0.008f);
    [Tooltip("How bright the eye is while the menu waits, and once the shop has opened")]
    [SerializeField] private Vector2 eyeGlow = new Vector2(0.9f, 3f);
    [Tooltip("Brightness of its light for every bit of glow")]
    [SerializeField, Min(0f)] private float eyeSpill = 0.2f;
    [Tooltip("How much of its light the lantern loses as the eye wakes, 0 to 1. The red needs the dark to show")]
    [SerializeField, Range(0f, 1f)] private float lampSinks = 0.5f;

    [Header("Camera")]
    [SerializeField] private Camera view;
    [Tooltip("On a screen narrower than this the camera opens wider, so the lantern and the mask never fall off the side")]
    [SerializeField, Min(1f)] private float fitAspect = 16f / 9f;
    [Tooltip("On a screen wider than this the camera closes a little, so the ends of the wall stay out of the picture")]
    [SerializeField, Min(1f)] private float wideAspect = 1.9f;
    [Tooltip("How far the camera drifts while the menu waits, metres. Things near it slide over things far away, and the picture gets its depth")]
    [SerializeField, Range(0f, 0.1f)] private float drift = 0.03f;
    [Tooltip("Where the camera ends its walk: a step from the doorway, still walking. The screen is dark by then")]
    [SerializeField] private Transform closeUp;
    [Tooltip("Seconds the walk takes")]
    [SerializeField, Min(0.1f)] private float walkTime = 4.8f;
    [Tooltip("Length of one step of the walk, metres")]
    [SerializeField, Min(0.1f)] private float stride = 0.7f;
    [Tooltip("How much the camera dips with every step, metres")]
    [SerializeField, Range(0f, 0.05f)] private float bob = 0.012f;
    [SerializeField] private Storm storm;

    [Header("When things happen, seconds after PLAY")]
    [Tooltip("The gust throws the board over")]
    [SerializeField, Min(0f)] private float flipAt = 0.9f;
    [Tooltip("The door starts to open")]
    [SerializeField, Min(0f)] private float doorAt = 2.5f;
    [Tooltip("The camera starts to walk")]
    [SerializeField, Min(0f)] private float walkAt = 0.8f;

    [Header("Sound")]
    [Tooltip("Plays the latch, the door, the bell and the steps")]
    [SerializeField] private AudioSource sound;
    [Tooltip("Plays the board against the door. Its own source, because every knock gets its own pitch")]
    [SerializeField] private AudioSource knock;
    [SerializeField] private AudioClip knockClip;
    [Tooltip("How loud the lightest tap and the hardest slap are")]
    [SerializeField] private Vector2 knockLoud = new Vector2(0.3f, 0.9f);
    [Tooltip("The gust. Its own source, because the clip is started partway in")]
    [SerializeField] private AudioSource wind;
    [Tooltip("Seconds of the gust clip skipped, so its loudest moment meets the board turning")]
    [SerializeField, Min(0f)] private float windSkip = 1.3f;
    [SerializeField] private AudioClip latchClip;
    [Tooltip("Seconds from the start of the latch clip to its clunk. The clip starts this early, so the clunk is the door coming free")]
    [SerializeField, Min(0f)] private float latchLead = 0.45f;
    [SerializeField] private AudioClip doorClip;
    [SerializeField] private AudioClip bellClip;
    [SerializeField] private AudioClip[] stepClips;
    [Tooltip("Heard as the eye wakes")]
    [SerializeField] private AudioClip eyeClip;
    [Tooltip("What the shop sounds like inside. Each one comes up to the volume it has here as the door opens")]
    [SerializeField] private AudioSource[] indoors;
    [Tooltip("The rain. By the time the camera stands at the door it is down to this much of itself")]
    [SerializeField] private AudioSource[] outdoors;
    [SerializeField, Range(0f, 1f)] private float shelter = 0.45f;

    private static readonly int FlickerId = Shader.PropertyToID("_MenuLampFlicker");
    private static readonly int LampPosId = Shader.PropertyToID("_MenuLampPos");
    private static readonly int LampWorldId = Shader.PropertyToID("_MenuLampWorld");
    private static readonly int IndoorsId = Shader.PropertyToID("_MenuIndoors");
    private static readonly int GustId = Shader.PropertyToID("_MenuGust");
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private const float Step = 1f / 240f;
    private const float Gravity = 9.81f;

    private float lampSteady, lampShadow;
    private float baseFov;
    private Quaternion hung;
    private Vector3 stand;
    private bool walking;
    private float gustAt = -100f, gustPower;
    private float awake;
    private float[] indoorsFull, outdoorsFull, insideFull;
    private MaterialPropertyBlock eyeBlock;
    // the board: how far it has turned (0 = CLOSED flat on the door, pi = OPEN flat on the door) and how hard it is turning,
    // and its swing from side to side on the nail
    private float turn, push;
    private float lean, leanSpeed;
    private float boardClock;
    private float rattleIn;

    private void Start()
    {
        if (lamp != null) { lampSteady = lamp.intensity; lampShadow = lamp.shadowStrength; }
        if (lantern != null) hung = lantern.localRotation;
        if (view != null)
        {
            baseFov = view.fieldOfView;
            stand = view.transform.position;
        }
        rattleIn = Random.Range(3f, 6f);
        // the loops keep the volume they were given in the inspector as their loudest. the shop's own start silent
        indoorsFull = Volumes(indoors);
        outdoorsFull = Volumes(outdoors);
        Fade(indoors, indoorsFull, 0f);
        insideFull = new float[inside != null ? inside.Length : 0];
        for (int i = 0; i < insideFull.Length; i++)
            if (inside[i] != null) insideFull[i] = inside[i].intensity;
        Glow(0f);
        eyeBlock = new MaterialPropertyBlock();
        Shader.SetGlobalFloat(IndoorsId, 0f);
        Shader.SetGlobalFloat(GustId, 0f);
        PoseBoard();
    }

    private void OnDisable()
    {
        Shader.SetGlobalFloat(IndoorsId, 0f);
        Shader.SetGlobalFloat(GustId, 0f);
    }

    private void Update()
    {
        float t = Time.unscaledTime;
        // the wind: two slow swings that never quite line up, so it does not look like a clock.
        // a gust adds one big swing on top that dies away
        // a gust: it comes up fast and dies slowly. the rain leans over with it, the lantern is thrown, the board feels it
        float since = t - gustAt;
        Shader.SetGlobalFloat(GustId, gustPower * Mathf.SmoothStep(0f, 1f, since / 0.45f) * Mathf.Exp(-Mathf.Max(since - 0.45f, 0f) / 1.1f));
        if (lantern != null)
        {
            float thrown = gustSwing * gustPower * Mathf.Exp(-since / 2.2f) * Mathf.Sin(since * 3.3f);
            lantern.localRotation = hung * Quaternion.Euler(Mathf.Sin(t * 1.31f) * sway * 0.6f + Mathf.Sin(t * 0.47f) * sway * 0.4f + thrown * 0.5f, 0f, Mathf.Sin(t * 1.07f + 1.3f) * sway + thrown);
        }

        if (lamp != null)
        {
            lamp.intensity = lampSteady * (1f - lampSinks * awake) * (1f + Shader.GetGlobalFloat(FlickerId) * lampShiver);
            // flat on the door the board's shadow is a thin edge. stood out on its side it throws a long one across the door
            lamp.shadowStrength = lampShadow * (1f - edgeShadow * Mathf.Abs(Mathf.Sin(turn)));
            // where the flame is on screen, the rain and the cloths are lit from there. the drops on the deck need its real place
            if (view != null) Shader.SetGlobalVector(LampPosId, view.WorldToViewportPoint(lamp.transform.position));
            Shader.SetGlobalVector(LampWorldId, lamp.transform.position);
        }

        // now and then a draught lifts one edge of the board and lets it tap back
        if (!walking && rattleEvery.y > 0f)
        {
            rattleIn -= Time.unscaledDeltaTime;
            if (rattleIn <= 0f)
            {
                rattleIn = Random.Range(rattleEvery.x, rattleEvery.y);
                Gust(Random.Range(0.2f, 0.4f));
                Shove(Random.Range(0.3f, 0.6f));
                leanSpeed += Random.Range(0.04f, 0.12f);
            }
        }
        MoveBoard(Time.unscaledDeltaTime);

        // the eye: a slow ember, never quite steady. lightning does nothing to it, PLAY does
        if (eye != null)
        {
            float glow = Mathf.Lerp(eyeGlow.x, eyeGlow.y, awake) * (0.8f + 0.2f * Mathf.Sin(t * 1.7f) + 0.08f * Mathf.Sin(t * 7.3f));
            eyeBlock.SetColor(EmissionId, eyeColor * glow);
            eye.SetPropertyBlock(eyeBlock);
            if (eyeLight != null) eyeLight.intensity = glow * eyeSpill;
        }

        if (view == null) return;
        // a narrow screen sees as much of the wall from side to side as a wide one, and a very wide one no more than there is
        float aspect = view.aspect;
        float limit = aspect < fitAspect ? fitAspect : (aspect > wideAspect ? wideAspect : aspect);
        view.fieldOfView = Camera.HorizontalToVerticalFieldOfView(Camera.VerticalToHorizontalFieldOfView(baseFov, limit), aspect);

        if (!walking)
            view.transform.position = stand + new Vector3((Mathf.PerlinNoise(t * 0.11f, 3.7f) - 0.5f) * 2f * drift, (Mathf.PerlinNoise(8.1f, t * 0.09f) - 0.5f) * drift, 0f);
    }

    // how long Open() takes. MainMenu starts its dark this long after PLAY, less its own fade
    public float OpenTime => Mathf.Max(walkAt + walkTime, doorAt + doorTime);

    // PLAY: everything from the lightning to the camera going in through the curtain
    public IEnumerator Open()
    {
        // the storm answers first: a strike overhead and a gust under the porch. the board feels it before it goes
        if (storm != null) storm.Strike(true);
        if (wind != null && wind.clip != null)
        {
            wind.time = Mathf.Min(windSkip, wind.clip.length * 0.5f);
            wind.Play();
        }
        Gust(1f);
        Shove(0.5f);
        walking = true;

        Quaternion shut = hinge != null ? hinge.localRotation : Quaternion.identity;
        Transform eye = view != null ? view.transform : null;
        Vector3 fromPos = eye != null ? eye.position : Vector3.zero;
        Quaternion fromRot = eye != null ? eye.rotation : Quaternion.identity;
        bool flipped = false, unlatched = false, moving = false, rang = false;
        int steps = 0;
        float end = OpenTime;
        for (float t = 0f; t < end; t += Time.unscaledDeltaTime)
        {
            if (!flipped && t >= flipAt)
            {
                flipped = true;
                Flip();
            }
            if (!unlatched && t >= doorAt - latchLead)
            {
                unlatched = true;
                Play(latchClip, 0.7f);
            }

            float door = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(doorAt, doorAt + doorTime, t));
            if (!moving && door > 0f)
            {
                moving = true;
                Play(doorClip, 0.8f);
                Play(eyeClip, 0.55f);
                if (indoors != null)
                    foreach (AudioSource s in indoors)
                        if (s != null) s.Play();
                // the door pulls away under the board
                Shove(0.7f);
                leanSpeed += 0.3f;
            }
            if (!rang && door * swing >= bellAt)
            {
                rang = true;
                Play(bellClip, 0.8f);
            }
            if (hinge != null) hinge.localRotation = shut * Quaternion.Euler(0f, -swing * door, 0f);
            // the curtain follows the door a little late, and never hangs quite still
            float parted = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, door));
            float walk = Pace(Mathf.InverseLerp(walkAt, walkAt + walkTime, t));
            // and they are drawn further aside as the camera comes up to walk between them
            float through = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 0.95f, walk));
            Glow(door * door);
            // round the world's up, through its own middle: however the model was exported, a record lies flat
            if (record != null && door > 0f) record.Rotate(Vector3.up, recordSpeed * 6f * Time.unscaledDeltaTime, Space.World);
            if (curtains != null)
                for (int i = 0; i < curtains.Length; i++)
                    if (curtains[i] != null) curtains[i].localScale = new Vector3(1f - curtainDraw * parted * (1f + 0.1f * Mathf.Sin(t * 2.3f + i * 1.7f)) - curtainPass * through, 1f, 1f);
            Fade(indoors, indoorsFull, door);
            // the eye wakes as the shop does
            awake = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(doorAt - 0.4f, doorAt + doorTime, t));

            if (eye != null && closeUp != null)
            {
                Vector3 at = Vector3.Lerp(fromPos, closeUp.position, walk);
                // every stride a foot comes down on the boards: the camera dips a little and the step is heard
                float gone = Vector3.Distance(fromPos, at) / stride;
                at.y += bob * (Mathf.Abs(Mathf.Sin(gone * Mathf.PI)) - 0.5f) * Mathf.Clamp01(walk * 5f);
                if (Mathf.FloorToInt(gone) > steps)
                {
                    steps = Mathf.FloorToInt(gone);
                    if (stepClips != null && stepClips.Length > 0) Play(stepClips[Random.Range(0, stepClips.Length)], 0.9f);
                }
                // straight at the door: the mask is waiting inside, in the middle
                eye.SetPositionAndRotation(at, Quaternion.Slerp(fromRot, closeUp.rotation, walk));
                // the last part of the walk is under the porch roof and then indoors: the rain stays behind
                float under = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 0.92f, walk));
                Shader.SetGlobalFloat(IndoorsId, under);
                Fade(outdoors, outdoorsFull, Mathf.Lerp(1f, shelter, under));
            }
            yield return null;
        }
        if (hinge != null) hinge.localRotation = shut * Quaternion.Euler(0f, -swing, 0f);
        if (eye != null && closeUp != null) eye.SetPositionAndRotation(closeUp.position, closeUp.rotation);
    }

    // the walk: it sets off gently and then keeps its pace. it does not slow down for the door, the dark takes it
    private static float Pace(float u)
    {
        const float gather = 0.35f;
        return u < gather ? u * u / (gather * (2f - gather)) : (2f * u - gather) / (2f - gather);
    }

    private void Gust(float power)
    {
        gustAt = Time.unscaledTime;
        gustPower = power;
    }

    private void Glow(float amount)
    {
        if (inside == null || insideFull == null) return;
        for (int i = 0; i < inside.Length && i < insideFull.Length; i++)
            if (inside[i] != null) inside[i].intensity = insideFull[i] * amount;
    }

    private static float[] Volumes(AudioSource[] sources)
    {
        float[] full = new float[sources != null ? sources.Length : 0];
        for (int i = 0; i < full.Length; i++)
            if (sources[i] != null) full[i] = sources[i].volume;
        return full;
    }

    private static void Fade(AudioSource[] sources, float[] full, float amount)
    {
        if (sources == null || full == null) return;
        for (int i = 0; i < sources.Length && i < full.Length; i++)
            if (sources[i] != null) sources[i].volume = full[i] * amount;
    }

    // ---------- the board
    // it can only turn while one of its edges rides on the door. turning pushes it out on its cords, and the cords
    // lift it as they swing out: that weight is what pulls it flat again, on whichever face is nearer.
    // so it has two places to rest, CLOSED and OPEN, and a hill between them it has to be thrown over

    // how fast the board rises for every bit it turns
    private float Rise(float angle)
    {
        float half = boardWide * 0.5f;
        float s = Mathf.Sin(angle);
        return half * half * s * Mathf.Cos(angle) / Mathf.Sqrt(Mathf.Max(cordDrop * cordDrop - half * half * s * s, 0.0001f));
    }

    // how heavy it is to turn: its own spin, and the whole board having to move out and up as it does
    private float Weight(float angle)
    {
        float away = boardWide * 0.5f * Mathf.Cos(angle);
        float up = Rise(angle);
        return boardWide * boardWide / 12f + away * away + up * up;
    }

    // a push that sets the resting board turning at this speed, radians a second
    private void Shove(float speed)
    {
        push += Weight(turn) * speed;
    }

    // the gust: just enough to carry the board over on its edge to its other face.
    // it goes over on whichever edge is off the door at that moment. pushed the other way it would only slap flat and stop
    private void Flip()
    {
        float half = boardWide * 0.5f;
        float s = half * Mathf.Sin(turn);
        float hill = cordDrop - Mathf.Sqrt(Mathf.Max(cordDrop * cordDrop - half * half, 0.0001f));
        float here = cordDrop - Mathf.Sqrt(Mathf.Max(cordDrop * cordDrop - s * s, 0.0001f));
        float spin = overTheTop * 2f * Mathf.PI;
        float energy = Gravity * (hill - here) + 0.5f * boardWide * boardWide / 12f * spin * spin;
        float rocked = turn - Mathf.Round(turn / Mathf.PI) * Mathf.PI;
        push = Mathf.Sqrt(2f * energy * Weight(turn)) * (rocked < 0f ? -1f : 1f);
        leanSpeed += 0.45f;
    }

    private void MoveBoard(float dt)
    {
        if (board == null || nail == null) return;
        boardClock += Mathf.Min(dt, 0.1f);
        // small fixed steps, so it moves the same on a fast and a slow machine
        while (boardClock >= Step)
        {
            boardClock -= Step;
            float before = turn;
            float speed = push / Weight(turn);
            float heavier = (Weight(turn + 0.001f) - Weight(turn - 0.001f)) / 0.002f;
            push += (0.5f * heavier * speed * speed - Gravity * Rise(turn)) * Step;
            turn += push / Weight(turn) * Step;

            // flat against the door: a slap, and it rocks over onto its other edge with what speed it has left
            int was = Mathf.FloorToInt(before / Mathf.PI), now = Mathf.FloorToInt(turn / Mathf.PI);
            if (was != now && Mathf.Abs(before - Mathf.Round(before / Mathf.PI) * Mathf.PI) > 0.00001f)
            {
                float flat = Mathf.Max(was, now) * Mathf.PI;
                speed = push / Weight(flat);
                Knock(speed);
                push *= slapKeeps;
                if (Mathf.Abs(speed * slapKeeps) < 0.12f)
                {
                    turn = flat;
                    push = 0f;
                }
            }

            // from side to side it is a plain pendulum. flat on the door it rubs, and that swing dies sooner
            float rub = 1f - Mathf.Clamp01(Mathf.Abs(Mathf.Sin(turn)) * 6f);
            leanSpeed += (-Gravity / (cordDrop + hole.y) * Mathf.Sin(lean) - (0.5f + 2.5f * rub) * leanSpeed) * Step;
            lean += leanSpeed * Step;
        }
        PoseBoard();
    }

    // puts the board and its cords where the numbers say. the builder calls it too, to hang the board in the saved scene
    public void PoseBoard()
    {
        if (board == null || nail == null) return;
        float edge = boardWide * 0.5f * Mathf.Abs(Mathf.Sin(turn));           // how far its turning holds it off the door
        float drop = Mathf.Sqrt(Mathf.Max(cordDrop * cordDrop - edge * edge, 0f));
        Quaternion tilt = Quaternion.Euler(0f, 0f, lean * Mathf.Rad2Deg);
        board.localPosition = nail.localPosition + tilt * new Vector3(0f, -(drop + hole.y), -(boardRest + edge));
        board.localRotation = tilt * Quaternion.Euler(0f, turn * Mathf.Rad2Deg, 0f);

        if (cords == null) return;
        for (int i = 0; i < cords.Length; i++)
        {
            if (cords[i] == null) continue;
            Vector3 to = board.localPosition + board.localRotation * new Vector3(i == 0 ? -hole.x : hole.x, hole.y, 0f) - nail.localPosition;
            cords[i].localPosition = nail.localPosition;
            cords[i].localRotation = Quaternion.FromToRotation(Vector3.up, to);
            cords[i].localScale = new Vector3(cordThick, to.magnitude, cordThick);
        }
    }

    // a light tap sounds higher and thinner than a full slap
    private void Knock(float speed)
    {
        float hard = Mathf.Clamp01(Mathf.Abs(speed) / 5f);
        if (knock == null || knockClip == null || hard < 0.03f) return;
        knock.pitch = Mathf.Lerp(1.3f, 0.92f, hard) * Random.Range(0.96f, 1.04f);
        knock.PlayOneShot(knockClip, Mathf.Lerp(knockLoud.x, knockLoud.y, hard));
    }

    private void Play(AudioClip clip, float volume)
    {
        if (sound != null && clip != null) sound.PlayOneShot(clip, volume);
    }
}
