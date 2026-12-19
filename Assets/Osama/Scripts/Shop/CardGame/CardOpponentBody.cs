using System;
using System.Collections;
using UnityEngine;

// the man across the table. His model has no skeleton, only loose parts with their pivots at the joints (Body, Head,
// UpperArmL/R, ForearmL/R, HandL/R, FingersL/R), so the arms are bent here: give a hand a place and the elbow follows.
// He breathes, holds his cards, looks at what matters, taps his fingers when he thinks and leans back when he loses.
// Nothing of him goes through the table: every frame a hand that would sink into it is lifted out, and an elbow that
// would drag the sleeve through it swings up. The model faces +Z of this object
[AddComponentMenu("Shop/Cards/Card Opponent Body")]
public class CardOpponentBody : MonoBehaviour
{
    [Header("Parts")]
    [Tooltip("The model of the man, its parts are found by their names")]
    [SerializeField] private Transform model;
    [Tooltip("Where the hand with the cards is held: position of the wrist")]
    [SerializeField] private Transform cardHand;
    [Tooltip("Where the free hand rests on the table: position of the wrist")]
    [SerializeField] private Transform freeHand;

    [Header("His cards")]
    [Tooltip("Degrees between two cards in his hand")]
    [SerializeField, Min(0f)] private float fanAngle = 8f;
    [Tooltip("How far the cards lean back towards him, in degrees")]
    [SerializeField] private float fanLean = 14f;
    [Tooltip("How high above his grip the middle of each card in his hand is, in card heights. Lower = deeper between his fingers")]
    [SerializeField, Range(0f, 1f)] private float fanHeight = 0.36f;
    [Tooltip("How far the cards in his hand sit behind his grip, towards him, in metres. His fingers are in front of them")]
    [SerializeField] private float fanDepth = 0.018f;
    [Tooltip("How far the fingers of his card hand curl over the cards, in degrees")]
    [SerializeField] private float fanFingers = 15f;
    [Tooltip("How long the soft part of his gloves is at the wrist, in metres. The glove bends over this length, like leather, instead of breaking at the cuff")]
    [SerializeField, Min(0.005f)] private float wristSoftness = 0.045f;

    [Header("Manner")]
    [Tooltip("How far he breathes, in degrees")]
    [SerializeField, Min(0f)] private float breath = 0.7f;
    [Tooltip("How quickly the head turns. Lower = calmer")]
    [SerializeField, Min(0.1f)] private float headSpeed = 3.2f;
    [Tooltip("How far the head can turn and nod, in degrees")]
    [SerializeField] private Vector2 headLimits = new Vector2(48f, 15f);
    [Tooltip("How long he needs to put a card down, in seconds")]
    [SerializeField, Min(0.1f)] private float playSeconds = 1.15f;
    [Tooltip("How far his card hand brings the cards down and forward when he takes one out, seen from him in metres (x = to his right)")]
    [SerializeField] private Vector3 offerShift = new Vector3(0.08f, -0.05f, 0.07f);

    [Header("The table")]
    [Tooltip("Room left between his hand and the table top when it lies on it, in metres")]
    [SerializeField, Min(0f)] private float tableGap = 0.002f;
    [Tooltip("How thick his sleeves are: over the table his forearms and elbows stay this high above it, in metres")]
    [SerializeField, Min(0f)] private float sleeve = 0.08f;

    [Header("His lens")]
    [Tooltip("How far from the middle of the glass he holds the lens, in metres")]
    [SerializeField, Min(0.02f)] private float lensGrip = 0.11f;
    [Tooltip("How far from his eyes he holds the lens when he looks through it, in metres")]
    [SerializeField, Min(0.1f)] private float lensDistance = 0.68f;

    public Transform Eyes => eyes != null ? eyes : transform;
    public Vector3 Pinch => rightGrip != null ? rightGrip.position : transform.position;
    public event Action OnTap; // a finger hit the table

    private class Arm
    {
        public Transform upper, fore, hand, fingers;
        public Quaternion upperRest, foreRest, handRest, fingersRest;
        public float upperLength, foreLength, side; // side: +1 = his right
        public Vector3 wrist, point, back;          // where the hand is now, where the fingers point, where its back faces
        public Vector3[] handShape, fingerShape, foreShape; // points of the hand, fingers and forearm, to keep them out of the table
        public Mesh glove;                                  // his own copy of the glove, bent softly at the wrist
        public Vector3[] gloveRest, gloveNormals, gloveNow, normalsNow;
        public float[] soft;                                // per point of the glove: 0 = goes with the forearm, 1 = with the hand
        public Vector3 foreRestDir;                         // the forearm as the model was made, seen from the hand
    }

    private const int Taps = 3; // how many times a finger hits the table when he taps

    private readonly Arm left = new Arm { side = -1f };
    private readonly Arm right = new Arm { side = 1f };
    private Transform body, head, eyes, leftGrip, rightGrip;
    private Quaternion bodyRest, headRest;
    private Vector3 grip; // where the right hand pinches, seen from the hand
    private bool ready;

    private Vector3 lookPoint;
    private Vector2 look;
    private float lean, wantLean, tilt, wantTilt, nod, shake, tap;
    private bool busy;
    private CardVoice voice;
    private Transform lensHeld;
    private float lensHandle = 1f;
    private Quaternion lensWant;

    private bool hasTable;
    private float tableTop;
    private Bounds tableArea;

    private CardView held;           // the card between his fingers
    private Vector3 heldGrip;        // where he holds it, on the card
    private Quaternion heldFrom, heldTo;
    private float heldTurn;          // 0 = as it came out of his hand, 1 = as it will lie on the table

    private float fist, wantFist;    // 1 = the fingers curled in, for knocking with the knuckles
    private Vector3 leftHome;        // where the hand with the cards is held, seen from him
    private float offer, wantOffer;  // 1 = the cards are brought down to the other hand
    private float lying;             // 1 = the hand rests on the table and the fingers lie on the cloth

    private void Awake()
    {
        voice = GetComponentInChildren<CardVoice>();
        ready = FindParts();
        if (!ready) Debug.LogWarning("CardOpponentBody: the model misses some of its parts, he will sit still", this);
        lookPoint = transform.position + transform.forward * 2f + transform.up * 1.2f;
    }

    private bool FindParts()
    {
        if (model == null) return false;
        body = Deep(model, "Body");
        head = Deep(model, "Head");
        eyes = Deep(model, "Eyes");
        leftGrip = Deep(model, "GripL");
        rightGrip = Deep(model, "GripR");
        if (body == null || head == null || !Find(left, "L") || !Find(right, "R")) return false;

        // everything comes straight under the root, hang it together here
        head.SetParent(body, true);
        if (eyes != null) eyes.SetParent(head, true);
        foreach (Arm a in new[] { left, right })
        {
            a.upper.SetParent(body, true);
            a.fingers.SetParent(a.hand, true);
        }
        if (leftGrip != null) leftGrip.SetParent(left.hand, true);
        if (rightGrip != null) rightGrip.SetParent(right.hand, true);
        grip = Quaternion.Inverse(right.hand.rotation) * ((rightGrip != null ? rightGrip.position : right.fingers.position) - right.hand.position);

        bodyRest = body.localRotation;
        headRest = head.localRotation;
        Home(left, cardHand, true);
        Home(right, freeHand, false);
        leftHome = left.wrist;
        return true;
    }

    private bool Find(Arm a, string side)
    {
        a.upper = Deep(model, "UpperArm" + side);
        a.fore = Deep(model, "Forearm" + side);
        a.hand = Deep(model, "Hand" + side);
        a.fingers = Deep(model, "Fingers" + side);
        if (a.upper == null || a.fore == null || a.hand == null || a.fingers == null) return false;

        Quaternion toLocal = Quaternion.Inverse(transform.rotation);
        a.upperLength = Vector3.Distance(a.upper.position, a.fore.position);
        a.foreLength = Vector3.Distance(a.fore.position, a.hand.position);
        // as modelled the arms hang down with the palms to the body: remember how every part is turned then
        Quaternion hanging = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        a.upperRest = Quaternion.Inverse(hanging) * toLocal * a.upper.rotation;
        a.foreRest = Quaternion.Inverse(hanging) * toLocal * a.fore.rotation;
        a.handRest = Quaternion.Inverse(Quaternion.LookRotation(Vector3.down, Vector3.right * a.side)) * toLocal * a.hand.rotation;
        a.fingersRest = Quaternion.Inverse(a.hand.rotation) * a.fingers.rotation;
        SoftGlove(a);
        a.handShape = Shape(a.hand);
        a.fingerShape = Shape(a.fingers);
        a.foreShape = Shape(a.fore);
        return true;
    }

    // the glove is one stiff piece and goes far back into the sleeve. When the wrist bends, that hidden end swings
    // out through the cuff and its edge shows. So the glove gets its own copy of the mesh, and every frame the part
    // behind the wrist is turned back in line with the forearm, softly over 'wristSoftness', the way leather bends
    private void SoftGlove(Arm a)
    {
        MeshFilter mf = a.hand.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return;
        a.glove = Instantiate(mf.sharedMesh);
        a.glove.name = mf.sharedMesh.name + " (soft)";
        a.glove.MarkDynamic();
        mf.sharedMesh = a.glove;
        a.gloveRest = a.glove.vertices;
        a.gloveNormals = a.glove.normals;
        a.gloveNow = (Vector3[])a.gloveRest.Clone();
        a.normalsNow = (Vector3[])a.gloveNormals.Clone();
        a.foreRestDir = a.hand.InverseTransformDirection(a.hand.position - a.fore.position).normalized;
        Vector3 along = Quaternion.Inverse(a.handRest) * Vector3.forward; // towards the fingertips, in the glove's own space
        a.soft = new float[a.gloveRest.Length];
        for (int i = 0; i < a.soft.Length; i++)
            a.soft[i] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, wristSoftness, Vector3.Dot(a.gloveRest[i], along)));
    }

    private void OnDestroy()
    {
        if (left.glove != null) Destroy(left.glove);
        if (right.glove != null) Destroy(right.glove);
    }

    private static void Soften(Arm a)
    {
        if (a.glove == null) return;
        Vector3 foreNow = a.hand.InverseTransformDirection(a.hand.position - a.fore.position).normalized;
        Quaternion back = Quaternion.FromToRotation(a.foreRestDir, foreNow); // how the wrist is bent, seen from the hand
        bool normals = a.normalsNow.Length == a.gloveRest.Length;
        for (int i = 0; i < a.soft.Length; i++)
        {
            Quaternion q = Quaternion.Slerp(back, Quaternion.identity, a.soft[i]);
            a.gloveNow[i] = q * a.gloveRest[i];
            if (normals) a.normalsNow[i] = q * a.gloveNormals[i];
        }
        a.glove.vertices = a.gloveNow;
        if (normals) a.glove.normals = a.normalsNow;
    }

    // every point of the part when the model lets them be read, otherwise the corners of the box around it
    private static Vector3[] Shape(Transform part)
    {
        MeshFilter mf = part.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return new Vector3[0];
        Mesh mesh = mf.sharedMesh;
        if (mesh.isReadable) return mesh.vertices;
        Bounds b = mesh.bounds;
        var corners = new Vector3[8];
        for (int i = 0; i < 8; i++)
            corners[i] = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
        return corners;
    }

    // ---------------------------------------------------------------- what the table asks of him

    public void Look(Vector3 worldPoint) => lookPoint = worldPoint;
    public void Lean(float degrees) => wantLean = degrees;  // + towards the player
    public void Tilt(float degrees) => wantTilt = degrees;  // the head to one side
    public void Nod() => nod = 1f;
    public void ShakeHead() => shake = 1f;
    public void Tap() { if (!busy) tap = 1f; }

    // the table in front of him: a point on its cloth. Its edges come from the collider under that point
    public void SetTable(Vector3 onTop)
    {
        hasTable = true;
        tableTop = onTop.y;
        tableArea = new Bounds(onTop, new Vector3(1.4f, 0f, 1.4f));
        float nearest = float.MaxValue;
        foreach (RaycastHit h in Physics.RaycastAll(onTop + Vector3.up * 0.5f, Vector3.down, 1f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.transform.IsChildOf(transform) || h.distance >= nearest) continue;
            nearest = h.distance;
            tableArea = h.collider.bounds;
        }
    }

    // looks at his cards, the table and the player in turn until the time is up
    public IEnumerator Think(float seconds, float doubt, Vector3 player, Vector3 table)
    {
        float end = Time.time + seconds;
        if (doubt > 0.6f) Tap();
        while (Time.time < end)
        {
            float pick = UnityEngine.Random.value;
            Look(pick < 0.5f ? CardsPoint() : pick < 0.8f ? table : player);
            if (doubt > 0.5f && UnityEngine.Random.value < 0.35f) Tap();
            Tilt(UnityEngine.Random.Range(-1f, 1f) * 7f * doubt);
            float pause = Mathf.Min(end - Time.time, UnityEngine.Random.Range(0.5f, 1.1f));
            if (pause > 0f) yield return new WaitForSeconds(pause);
        }
        Tilt(0f);
    }

    // pinches the card at its top edge, draws it up out of his hand, swings it flat on the way down and lays it on its
    // place. 'turn' = how it will lie there. 'letGo' runs when it leaves his fingers
    public IEnumerator PlayCard(CardView card, Vector3 slot, Quaternion turn, Action letGo)
    {
        if (!ready || card == null)
        {
            letGo?.Invoke();
            yield break;
        }

        busy = true;
        tap = 0f;
        Look(card.transform.position);

        // the other hand brings the cards down and forward, the fingers come down on the top edge of the card from
        // just above it. Aimed at where the card will be once the cards are there
        wantOffer = 1f;
        Vector3 edge = new Vector3(0f, CardView.Size.y * 0.47f, 0f);
        Vector3 top = card.transform.TransformPoint(edge) + transform.TransformVector(offerShift) * (1f - Mathf.SmoothStep(0f, 1f, offer));
        Vector3 down = (Away(top) + Vector3.down * 0.9f).normalized;
        yield return To(top + Vector3.up * 0.05f, down, transform.up, playSeconds * 0.26f);
        yield return To(top, down, transform.up, playSeconds * 0.1f);

        // pinched: from here the card hangs from his fingers, and comes up out of the fan
        held = card;
        heldGrip = edge;
        heldFrom = card.transform.rotation;
        heldTo = turn;
        heldTurn = 0f;
        float tall = CardView.Size.y * card.transform.lossyScale.y;
        yield return To(top + card.transform.up * (tall * 0.6f), down, transform.up, playSeconds * 0.16f);

        // the cards go back, and over its place the card swings flat and its top edge is laid on the cloth
        wantOffer = 0f;
        Look(slot);
        wantLean += 5f;
        Vector3 lay = slot + turn * Vector3.Scale(edge, card.transform.lossyScale) + Vector3.up * 0.004f;
        Vector3 press = (Away(lay) + Vector3.down * 0.8f).normalized;
        yield return To(lay, press, transform.up, playSeconds * 0.42f, k => heldTurn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.8f, k)));
        heldTurn = 1f;

        // lets go, lifts the fingers off and goes back
        held = null;
        letGo?.Invoke();
        yield return new WaitForSeconds(0.06f);
        wantLean -= 5f;
        yield return To(lay + Vector3.up * 0.05f - transform.forward * 0.03f, press, transform.up, 0.16f);
        yield return Rest(playSeconds * 0.4f);
        busy = false;
    }

    // a hand on something and back: an antique he won, a card he thinks is a fake. What is out of his reach he cannot
    // touch: the hand comes down on the table as far towards it as his arm goes. hard = slapped down, not laid on it
    public IEnumerator Touch(Vector3 thing, Action touched, float seconds = 0.9f, bool hard = false)
    {
        if (!ready)
        {
            touched?.Invoke();
            yield break;
        }
        busy = true;
        tap = 0f;
        Look(thing);
        wantLean += 8f;
        Vector3 spot = Reachable(thing);
        Vector3 point = (Away(spot) + Vector3.down * 0.6f).normalized;
        yield return To(spot + Vector3.up * 0.04f, point, transform.up, seconds * 0.36f);
        yield return To(spot, point, transform.up, seconds * 0.14f, null, hard);
        touched?.Invoke();
        wantLean -= 8f;
        yield return Rest(seconds * 0.5f);
        busy = false;
    }

    // he passes: two hard knocks on the table in front of him. 'knock' runs as the hand hits the table
    public IEnumerator Knock(Action knock)
    {
        if (!ready || freeHand == null)
        {
            knock?.Invoke();
            yield break;
        }
        busy = true;
        tap = 0f;
        Vector3 spot = freeHand.position + transform.forward * 0.08f;
        if (hasTable) spot.y = tableTop;
        Vector3 point = (transform.forward + Vector3.down * 0.25f).normalized;
        Look(spot);
        wantFist = 1f;
        yield return To(spot + Vector3.up * 0.07f, point, transform.up, 0.28f);
        for (int i = 0; i < 2; i++)
        {
            yield return To(spot, point, transform.up, 0.07f, null, true);
            knock?.Invoke();
            if (i == 0) yield return To(spot + Vector3.up * 0.05f, point, transform.up, 0.12f);
        }
        yield return new WaitForSeconds(0.1f);
        wantFist = 0f;
        yield return Rest(0.4f);
        busy = false;
    }

    // picks up his lens, holds it between his eye and one of the player's cards and takes a long look, then puts it
    // back. handle = on which side of the ring the handle sticks out, along the lens's own X. looking(true) runs when
    // the glass is in front of the card, looking(false) when he starts to put it back
    public IEnumerator UseLens(Transform lens, float handle, Vector3 card, float seconds, Action<bool> looking)
    {
        if (!ready || lens == null)
        {
            looking?.Invoke(true);
            yield return new WaitForSeconds(seconds);
            looking?.Invoke(false);
            yield break;
        }

        busy = true;
        tap = 0f;
        Vector3 home = lens.position;
        Quaternion homeTurn = lens.rotation;
        Vector3 handleAt = home + homeTurn * Vector3.right * (handle * lensGrip);
        Vector3 pick = (Away(handleAt) + Vector3.down * 0.7f).normalized;
        Look(handleAt);
        yield return To(handleAt + Vector3.up * 0.04f, pick, transform.up, 0.36f);
        yield return To(handleAt, pick, transform.up, 0.12f);

        // from here the lens is in his fingers. Glass towards his eye, the handle hangs down to his hand
        lensHeld = lens;
        lensHandle = handle;
        lensWant = homeTurn;
        Vector3 sight = (card - Eyes.position).normalized;
        Vector3 down = Vector3.ProjectOnPlane(transform.right * 0.6f + Vector3.down * 0.8f, sight).normalized;
        lensWant = Quaternion.LookRotation(Vector3.Cross(down * handle, -sight), -sight);
        Vector3 fingers = Eyes.position + sight * lensDistance + down * lensGrip;
        wantLean += 18f;
        Look(card);
        yield return To(fingers, Away(fingers), transform.up, 0.55f);
        looking?.Invoke(true);

        // slowly over the card, from one side to the other
        Vector3 across = Vector3.ProjectOnPlane(transform.right, sight).normalized * 0.018f;
        yield return To(fingers + across, Away(fingers), transform.up, seconds * 0.5f);
        yield return To(fingers - across, Away(fingers), transform.up, seconds * 0.5f);

        looking?.Invoke(false);
        wantLean -= 18f;
        lensWant = homeTurn;
        Look(handleAt);
        yield return To(handleAt + Vector3.up * 0.03f, pick, transform.up, 0.4f);
        yield return To(handleAt, pick, transform.up, 0.1f);
        lensHeld = null;
        lens.SetPositionAndRotation(home, homeTurn);
        yield return Rest(0.45f);
        busy = false;
    }

    // where card i of n sits in his hand: fronts to him, backs to the player
    public void FanSpot(int i, int n, out Vector3 position, out Quaternion rotation)
    {
        float t = i - (n - 1) * 0.5f;
        float angle = Mathf.Min(fanAngle, 70f / Mathf.Max(1, n));
        Quaternion facing = Quaternion.LookRotation(transform.forward, transform.up) * Quaternion.Euler(-fanLean, 0f, 0f);
        Vector3 pivot = FanCentre();
        rotation = facing * Quaternion.Euler(0f, 0f, t * angle);
        position = pivot + rotation * new Vector3(0f, CardView.Size.y * fanHeight, 0f) + facing * Vector3.forward * (t * 0.0012f - fanDepth);
    }

    private Vector3 FanCentre() => leftGrip != null ? leftGrip.position : transform.position + transform.up * 0.95f + transform.forward * 0.4f;
    private Vector3 CardsPoint() => FanCentre() + transform.up * 0.1f;

    // ---------------------------------------------------------------- the hands

    // from his right shoulder towards the point, flat, a little down: how the fingers point when they reach for it
    private Vector3 Away(Vector3 target)
    {
        Vector3 d = target - right.upper.position;
        d -= transform.up * Vector3.Dot(d, transform.up);
        return (d.normalized - transform.up * 0.35f).normalized;
    }

    // where the wrist has to be so that his pinch lands exactly on the point, with the hand turned this way
    private Vector3 WristFor(Vector3 pinch, Vector3 point, Vector3 back)
    {
        Quaternion hand = Quaternion.LookRotation(point, back) * right.handRest;
        return pinch - hand * grip;
    }

    // the nearest point to 'thing' that his pinch can get to. Too far: on the table, as far towards it as he gets
    private Vector3 Reachable(Vector3 thing)
    {
        Vector3 shoulder = right.upper.position;
        float arm = (right.upperLength + right.foreLength) * 0.96f + grip.magnitude * 0.8f;
        Vector3 to = thing - shoulder;
        if (to.magnitude <= arm) return thing;
        float floor = hasTable ? tableTop : thing.y;
        float drop = shoulder.y - floor;
        Vector3 flat = Vector3.ProjectOnPlane(to, Vector3.up);
        float across = Mathf.Sqrt(Mathf.Max(0.01f, arm * arm - drop * drop));
        Vector3 spot = shoulder + flat.normalized * Mathf.Min(across, flat.magnitude);
        spot.y = floor;
        return spot;
    }

    private IEnumerator To(Vector3 pinch, Vector3 point, Vector3 back, float seconds, Action<float> each = null, bool strike = false)
    {
        return Reach(WristFor(pinch, point, back), point, back, seconds, each, strike);
    }

    // moves the right hand: wrist to the place, fingers pointing, back of the hand facing. A long way goes over a
    // little arc. strike = no arc, and faster and faster until it hits
    private IEnumerator Reach(Vector3 wrist, Vector3 point, Vector3 back, float seconds, Action<float> each = null, bool strike = false)
    {
        Vector3 fromWrist = right.wrist, fromPoint = right.point, fromBack = right.back;
        Vector3 toWrist = transform.InverseTransformPoint(wrist);
        Vector3 toPoint = transform.InverseTransformDirection(point);
        Vector3 toBack = transform.InverseTransformDirection(back);
        float lift = strike ? 0f : 0.035f + Vector3.Distance(fromWrist, toWrist) * 0.12f;
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / Mathf.Max(0.05f, seconds));
            float k = strike ? t * t : t * t * (3f - 2f * t);
            right.wrist = Vector3.Lerp(fromWrist, toWrist, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * lift);
            right.point = Vector3.Slerp(fromPoint, toPoint, k);
            right.back = Vector3.Slerp(fromBack, toBack, k);
            each?.Invoke(k);
            yield return null;
        }
    }

    private IEnumerator Rest(float seconds)
    {
        return Reach(freeHand.position, freeHand.forward, freeHand.up, seconds);
    }

    // back to how he sits when nothing happens (a match that was broken off)
    public void Calm()
    {
        StopAllCoroutines();
        busy = false;
        lensHeld = null;
        held = null;
        tap = 0f;
        wantFist = 0f;
        wantOffer = 0f;
        wantLean = wantTilt = 0f;
        if (ready) Home(right, freeHand, false);
    }

    private void Home(Arm a, Transform spot, bool cards)
    {
        if (spot == null)
        {
            a.wrist = new Vector3(a.side * 0.2f, 0.86f, 0.42f);
            a.point = new Vector3(-a.side * 0.35f, cards ? 0.5f : -0.1f, 0.9f).normalized;
            a.back = cards ? new Vector3(0f, 0.3f, 1f) : Vector3.up;
            return;
        }
        a.wrist = transform.InverseTransformPoint(spot.position);
        a.point = transform.InverseTransformDirection(spot.forward);
        a.back = transform.InverseTransformDirection(spot.up);
    }

    // ---------------------------------------------------------------- every frame

    private void LateUpdate()
    {
        if (!ready) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);

        lean = Mathf.Lerp(lean, wantLean, 1f - Mathf.Exp(-2.4f * dt));
        tilt = Mathf.Lerp(tilt, wantTilt, 1f - Mathf.Exp(-2.4f * dt));
        nod = Mathf.Max(0f, nod - dt * 1.1f);
        shake = Mathf.Max(0f, shake - dt * 0.6f);

        // the back: leans from the hips, rises a little with every breath
        float air = Mathf.Sin(Time.time * 1.35f) * breath;
        body.rotation = Quaternion.AngleAxis(lean + air, transform.right) * transform.rotation * bodyRest;

        // the head: towards the point, slowly, and moving along with his own voice
        Vector3 to = transform.InverseTransformDirection((lookPoint - Eyes.position).normalized);
        float yaw = Mathf.Clamp(Mathf.Atan2(to.x, Mathf.Max(0.05f, to.z)) * Mathf.Rad2Deg, -headLimits.x, headLimits.x);
        float pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(to.y, -1f, 1f)) * Mathf.Rad2Deg, -headLimits.y, headLimits.y);
        look = Vector2.Lerp(look, new Vector2(yaw, pitch), 1f - Mathf.Exp(-headSpeed * dt));
        float talk = voice != null ? voice.Loudness : 0f;
        float nodding = Mathf.Sin(nod * Mathf.PI * 2f) * 7f * nod + talk * 2.6f;
        float shaking = Mathf.Sin(shake * Mathf.PI * 5f) * 9f * shake;
        Quaternion turn = Quaternion.Euler(look.y + nodding - lean * 0.6f, look.x + shaking, tilt + talk * 1.2f);
        head.localRotation = HeadTurn(turn);

        // the fingers: a few quick taps. Each one rises, comes down harder and harder, and is heard as it hits the table
        float finger = 0f;
        if (tap > 0f)
        {
            float before = (1f - tap) * Taps;
            tap = Mathf.Max(0f, tap - dt * 1.3f);
            float beat = (1f - tap) * Taps;
            float inBeat = tap > 0f ? beat - Mathf.Floor(beat) : 0f;
            // a moment on the cloth (that is when it is heard), up, then down faster and faster
            if (inBeat < 0.15f) finger = 0f;
            else if (inBeat < 0.6f) finger = Mathf.Sin((inBeat - 0.15f) / 0.45f * Mathf.PI * 0.5f) * 17f;
            else finger = (1f - Mathf.Pow((inBeat - 0.6f) / 0.4f, 2f)) * 17f;
            if (Mathf.FloorToInt(before) != Mathf.FloorToInt(beat)) OnTap?.Invoke();
        }

        // the hands are put in place with the fingers straight (or curled to knock), lifted out of the table if they
        // sink into it, and then the fingers come down until they lie on the cloth. A tap rises from there
        offer = Mathf.MoveTowards(offer, wantOffer, dt / 0.25f);
        left.wrist = leftHome + offerShift * Mathf.SmoothStep(0f, 1f, offer);
        Bend(left);
        Fingers(left, -fanFingers * left.side);
        Bend(right);
        fist = Mathf.MoveTowards(fist, wantFist, dt * 6f);
        Fingers(-70f * fist);
        Settle(left);
        Settle(right);
        lying = Mathf.MoveTowards(lying, busy ? 0f : 1f, dt * 4f);
        float down = lying > 0f && fist <= 0f ? Touching() * lying : 0f;
        Fingers(-70f * fist + down + finger);
        Soften(left);
        Soften(right);

        // what he holds goes with his fingers in the same frame, so it never trails behind them
        if (held != null)
        {
            Quaternion r = HeldTurn(heldTurn);
            held.Jump(Pinch - r * Vector3.Scale(heldGrip, held.transform.lossyScale), r);
        }
        if (lensHeld != null)
        {
            Quaternion r = Quaternion.Slerp(lensHeld.rotation, lensWant, 1f - Mathf.Exp(-9f * dt));
            lensHeld.SetPositionAndRotation(Pinch - r * Vector3.right * (lensHandle * lensGrip), r);
        }
    }

    // bends the fingers of the right hand: + up, away from the palm, - down, towards it
    private void Fingers(float degrees) => Fingers(right, degrees);

    private static void Fingers(Arm a, float degrees)
    {
        Vector3 across = a.hand.rotation * Quaternion.Inverse(a.handRest) * Vector3.right;
        a.fingers.rotation = Quaternion.AngleAxis(-degrees, across) * a.hand.rotation * a.fingersRest;
    }

    // how far the fingers have to bend until they lie on the cloth. 0 when the hand is not lying on the table
    private float Touching()
    {
        if (!hasTable || Lowest(right.hand, right.handShape) > tableTop + 0.03f) return 0f;
        float target = tableTop + tableGap;
        float lo = -35f, hi = 20f;
        float atLo = FingersLow(lo) - target, atHi = FingersLow(hi) - target;
        if (atLo * atHi > 0f) return 0f;
        for (int i = 0; i < 10; i++)
        {
            float mid = (lo + hi) * 0.5f;
            float at = FingersLow(mid) - target;
            if (at * atLo > 0f)
            {
                lo = mid;
                atLo = at;
            }
            else hi = mid;
        }
        return (lo + hi) * 0.5f;
    }

    private float FingersLow(float degrees)
    {
        Fingers(degrees);
        return Lowest(right.fingers, right.fingerShape);
    }

    // how the card in his fingers is turned. An open card is first turned around between his fingers, its face to
    // the player, and then laid down flat; a masked one is just tipped over onto its back
    private Quaternion HeldTurn(float k)
    {
        Quaternion around = heldFrom * Quaternion.Euler(0f, 180f, 0f);
        if (Quaternion.Angle(around, heldTo) >= Quaternion.Angle(heldFrom, heldTo)) return Quaternion.Slerp(heldFrom, heldTo, k);
        return k < 0.45f ? Quaternion.Slerp(heldFrom, around, k / 0.45f) : Quaternion.Slerp(around, heldTo, (k - 0.45f) / 0.55f);
    }

    // the turn is meant in the man's own directions, whatever way the model's axes happen to point
    private Quaternion HeadTurn(Quaternion turn)
    {
        Quaternion inMan = Quaternion.Inverse(transform.rotation) * body.parent.rotation * bodyRest;
        return Quaternion.Inverse(inMan) * turn * inMan * headRest;
    }

    // two bones: the elbow lies on the circle both lengths allow, hanging down and a little outwards. lift = the wrist
    // this much higher than asked, to get the hand out of the table
    private void Bend(Arm a, float lift = 0f)
    {
        Vector3 shoulder = a.upper.position;
        Vector3 wrist = transform.TransformPoint(a.wrist) + Vector3.up * lift;
        Vector3 to = wrist - shoulder;
        float far = a.upperLength + a.foreLength - 0.004f;
        float d = Mathf.Clamp(to.magnitude, 0.08f, far);
        Vector3 along = to.normalized;
        wrist = shoulder + along * d;

        Vector3 hang = transform.TransformDirection(new Vector3(a.side * 0.55f, -0.8f, -0.25f));
        hang = Vector3.ProjectOnPlane(hang, along).normalized;
        float cos = (a.upperLength * a.upperLength + d * d - a.foreLength * a.foreLength) / (2f * a.upperLength * d);
        float sin = Mathf.Sqrt(Mathf.Max(0f, 1f - cos * cos));
        Vector3 elbow = shoulder + (along * cos + hang * sin) * a.upperLength;

        // over the table the sleeve may not go through it: the elbow swings up around the line shoulder to wrist,
        // as little as it takes
        float room = Clearance(shoulder, elbow, wrist);
        for (int step = 1; step <= 60 && room < 0f; step++)
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 e = shoulder + (along * cos + Quaternion.AngleAxis(s * step * 2f, along) * hang * sin) * a.upperLength;
                float r = Clearance(shoulder, e, wrist);
                if (r > room)
                {
                    room = r;
                    elbow = e;
                }
            }

        Vector3 first = (elbow - shoulder).normalized;
        Vector3 second = (wrist - elbow).normalized;
        Vector3 hinge = Vector3.Cross(first, second);
        hinge = hinge.sqrMagnitude > 1e-6f ? hinge.normalized : -transform.right;
        a.upper.rotation = Quaternion.LookRotation(first, Vector3.Cross(hinge, first)) * a.upperRest;
        a.fore.SetPositionAndRotation(elbow, Quaternion.LookRotation(second, Vector3.Cross(hinge, second)) * a.foreRest);
        a.hand.SetPositionAndRotation(wrist, Quaternion.LookRotation(transform.TransformDirection(a.point), transform.TransformDirection(a.back)) * a.handRest);
    }

    // how far the arm stays above the table where it lies over it or close to its edge, sleeve included.
    // Negative = it would go through. The end at the wrist is left to Settle, the elbow cannot move it
    private float Clearance(Vector3 shoulder, Vector3 elbow, Vector3 wrist)
    {
        if (!hasTable) return 1f;
        float room = 1f;
        for (int i = 1; i < 12; i++)
        {
            float t = i / 12f;
            Vector3 p = t <= 0.5f ? Vector3.Lerp(shoulder, elbow, t * 2f) : Vector3.Lerp(elbow, wrist, t * 2f - 1f);
            if (Over(p, sleeve)) room = Mathf.Min(room, p.y - sleeve - tableTop);
        }
        return room;
    }

    // a hand (or the cuff of a sleeve) that would sink into the table is lifted straight up, until its lowest point
    // just touches the cloth. Lifting the wrist turns the forearm too, so it is checked again
    private void Settle(Arm a)
    {
        if (!hasTable || a.hand.position.y > tableTop + 0.35f) return;
        float lift = 0f;
        for (int i = 0; i < 3; i++)
        {
            float low = Mathf.Min(Lowest(a.hand, a.handShape), Lowest(a.fingers, a.fingerShape), Lowest(a.fore, a.foreShape));
            float under = tableTop + tableGap - low;
            if (under <= 0.0005f) return;
            lift += under;
            Bend(a, lift);
        }
    }

    private float Lowest(Transform part, Vector3[] shape)
    {
        float low = float.MaxValue;
        Matrix4x4 m = part.localToWorldMatrix;
        for (int i = 0; i < shape.Length; i++)
        {
            Vector3 p = m.MultiplyPoint3x4(shape[i]);
            if (p.y < low && Over(p)) low = p.y;
        }
        return low;
    }

    // over the table top, or within 'margin' of its edges
    private bool Over(Vector3 p, float margin = 0f) =>
        p.x > tableArea.min.x - margin && p.x < tableArea.max.x + margin && p.z > tableArea.min.z - margin && p.z < tableArea.max.z + margin;

    private static Transform Deep(Transform t, string name)
    {
        foreach (Transform c in t)
        {
            if (c.name == name) return c;
            Transform f = Deep(c, name);
            if (f != null) return f;
        }
        return null;
    }
}
