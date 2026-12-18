using System;
using System.Collections;
using UnityEngine;

// the man across the table. His model has no skeleton, only loose parts with their pivots at the joints (Body, Head,
// UpperArmL/R, ForearmL/R, HandL/R, FingersL/R), so the arms are bent here: give a hand a place and the elbow follows.
// He breathes, holds his cards, looks at what matters, taps his fingers when he thinks and leans back when he loses.
// The model faces +Z of this object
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

    [Header("Manner")]
    [Tooltip("How far he breathes, in degrees")]
    [SerializeField, Min(0f)] private float breath = 0.7f;
    [Tooltip("How quickly the head turns. Lower = calmer")]
    [SerializeField, Min(0.1f)] private float headSpeed = 3.2f;
    [Tooltip("How far the head can turn and nod, in degrees")]
    [SerializeField] private Vector2 headLimits = new Vector2(48f, 15f);
    [Tooltip("How long he needs to put a card down, in seconds")]
    [SerializeField, Min(0.1f)] private float playSeconds = 1.15f;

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
    }

    private readonly Arm left = new Arm { side = -1f };
    private readonly Arm right = new Arm { side = 1f };
    private Transform body, head, eyes, leftGrip, rightGrip;
    private Quaternion bodyRest, headRest;
    private bool ready;

    private Vector3 lookPoint;
    private Vector2 look;
    private float lean, wantLean, tilt, wantTilt, nod, shake, tap;
    private bool busy;
    private CardVoice voice;
    private Transform lensHeld;
    private float lensHandle = 1f;
    private Quaternion lensWant;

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

        bodyRest = body.localRotation;
        headRest = head.localRotation;
        Home(left, cardHand, true);
        Home(right, freeHand, false);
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
        return true;
    }

    // ---------------------------------------------------------------- what the table asks of him

    public void Look(Vector3 worldPoint) => lookPoint = worldPoint;
    public void Lean(float degrees) => wantLean = degrees;  // + towards the player
    public void Tilt(float degrees) => wantTilt = degrees;  // the head to one side
    public void Nod() => nod = 1f;
    public void ShakeHead() => shake = 1f;
    public void Tap() => tap = 1f;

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

    // takes the card out of his hand and brings it over the table. 'letGo' runs when it leaves his fingers
    public IEnumerator PlayCard(CardView card, Vector3 slot, Action letGo)
    {
        if (!ready)
        {
            letGo?.Invoke();
            yield break;
        }

        busy = true;
        Look(CardsPoint());
        Vector3 fan = FanCentre() + transform.up * 0.1f;
        yield return Reach(WristFor(fan, Vector3.up), Away(fan), transform.up, playSeconds * 0.36f);

        // from here the card sticks to his fingers
        bool held = true;
        StartCoroutine(Carry(card, () => held));
        Look(slot);
        wantLean += 5f;
        Vector3 over = slot + transform.up * 0.05f;
        yield return Reach(WristFor(over, Vector3.up), Away(over), transform.up, playSeconds * 0.46f);
        held = false;
        letGo?.Invoke();
        yield return new WaitForSeconds(0.08f);
        wantLean -= 5f;
        yield return Rest(playSeconds * 0.5f);
        busy = false;
    }

    // a hand on something and back: the bell, the lens, the edge of an antique he won
    public IEnumerator Touch(Vector3 thing, Action touched, float seconds = 0.9f)
    {
        if (!ready)
        {
            touched?.Invoke();
            yield break;
        }
        busy = true;
        Look(thing);
        yield return Reach(WristFor(thing + transform.up * 0.04f, Vector3.up), Away(thing), transform.up, seconds * 0.5f);
        touched?.Invoke();
        yield return Rest(seconds * 0.5f);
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
        Vector3 home = lens.position;
        Quaternion homeTurn = lens.rotation;
        Vector3 grip = home + homeTurn * Vector3.right * (handle * lensGrip);
        Look(grip);
        yield return Reach(WristFor(grip, Vector3.up), Away(grip), transform.up, 0.45f);

        // from here the lens is in his fingers. Glass towards his eye, the handle hangs down to his hand
        lensHeld = lens;
        lensHandle = handle;
        lensWant = homeTurn;
        StartCoroutine(CarryLens());
        Vector3 sight = (card - Eyes.position).normalized;
        Vector3 down = Vector3.ProjectOnPlane(transform.right * 0.6f + Vector3.down * 0.8f, sight).normalized;
        lensWant = Quaternion.LookRotation(Vector3.Cross(down * handle, -sight), -sight);
        Vector3 fingers = Eyes.position + sight * lensDistance + down * lensGrip;
        wantLean += 18f;
        Look(card);
        yield return Reach(WristFor(fingers, Vector3.up), Away(fingers), transform.up, 0.55f);
        looking?.Invoke(true);

        // slowly over the card, from one side to the other
        Vector3 across = Vector3.ProjectOnPlane(transform.right, sight).normalized * 0.018f;
        yield return Reach(WristFor(fingers + across, Vector3.up), Away(fingers), transform.up, seconds * 0.5f);
        yield return Reach(WristFor(fingers - across, Vector3.up), Away(fingers), transform.up, seconds * 0.5f);

        looking?.Invoke(false);
        wantLean -= 18f;
        lensWant = homeTurn;
        Look(grip);
        yield return Reach(WristFor(grip, Vector3.up), Away(grip), transform.up, 0.5f);
        lensHeld = null;
        lens.SetPositionAndRotation(home, homeTurn);
        yield return Rest(0.45f);
        busy = false;
    }

    private IEnumerator CarryLens()
    {
        while (lensHeld != null)
        {
            Quaternion turn = Quaternion.Slerp(lensHeld.rotation, lensWant, 1f - Mathf.Exp(-9f * Time.deltaTime));
            lensHeld.SetPositionAndRotation(Pinch - turn * Vector3.right * (lensHandle * lensGrip), turn);
            yield return null;
        }
    }

    private IEnumerator Carry(CardView card, Func<bool> held)
    {
        while (card != null && held())
        {
            // pinched at its lower edge, the back towards the player
            Vector3 up = (right.point + transform.up * 0.6f).normalized;
            Quaternion turn = Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, up), up);
            card.Rest(Pinch + up * (CardView.Size.y * 0.42f), turn);
            yield return null;
        }
    }

    // where card i of n sits in his hand: fronts to him, backs to the player
    public void FanSpot(int i, int n, out Vector3 position, out Quaternion rotation)
    {
        float t = i - (n - 1) * 0.5f;
        float angle = Mathf.Min(fanAngle, 70f / Mathf.Max(1, n));
        Quaternion facing = Quaternion.LookRotation(transform.forward, transform.up) * Quaternion.Euler(-fanLean, 0f, 0f);
        Vector3 pivot = FanCentre();
        rotation = facing * Quaternion.Euler(0f, 0f, t * angle);
        position = pivot + rotation * new Vector3(0f, CardView.Size.y * 0.62f, 0f) + facing * Vector3.forward * (t * 0.0012f);
    }

    private Vector3 FanCentre() => leftGrip != null ? leftGrip.position : transform.position + transform.up * 0.95f + transform.forward * 0.4f;
    private Vector3 CardsPoint() => FanCentre() + transform.up * 0.1f;

    // ---------------------------------------------------------------- the hands

    private Vector3 Away(Vector3 target)
    {
        Vector3 d = target - right.upper.position;
        d -= transform.up * Vector3.Dot(d, transform.up);
        return (d.normalized - transform.up * 0.35f).normalized;
    }

    // where the wrist has to be so the fingertips end up at the point
    private Vector3 WristFor(Vector3 fingertips, Vector3 up)
    {
        float reach = rightGrip != null ? Vector3.Distance(rightGrip.position, right.hand.position) : 0.12f;
        return fingertips - Away(fingertips) * reach + up * 0.015f;
    }

    private IEnumerator Reach(Vector3 wrist, Vector3 point, Vector3 back, float seconds)
    {
        Vector3 fromWrist = right.wrist, fromPoint = right.point, fromBack = right.back;
        Vector3 toWrist = transform.InverseTransformPoint(wrist);
        Vector3 toPoint = transform.InverseTransformDirection(point);
        Vector3 toBack = transform.InverseTransformDirection(back);
        float lift = 0.035f + Vector3.Distance(fromWrist, toWrist) * 0.12f;
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / Mathf.Max(0.05f, seconds));
            float k = t * t * (3f - 2f * t);
            right.wrist = Vector3.Lerp(fromWrist, toWrist, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * lift);
            right.point = Vector3.Slerp(fromPoint, toPoint, k);
            right.back = Vector3.Slerp(fromBack, toBack, k);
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
        body.rotation = Quaternion.AngleAxis(lean + air, transform.right) * transform.rotation * bodyRestWorld();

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

        // the fingers: two quick taps, one after the other
        float finger = 0f;
        if (tap > 0f)
        {
            float before = tap;
            tap = Mathf.Max(0f, tap - dt * 1.4f);
            finger = Mathf.Abs(Mathf.Sin(tap * Mathf.PI * 3f)) * 16f;
            if (!busy && Mathf.FloorToInt(before * 3f) != Mathf.FloorToInt(tap * 3f)) OnTap?.Invoke();
        }

        Bend(left);
        Bend(right);
        right.fingers.rotation = Quaternion.AngleAxis(-finger, right.hand.rotation * Quaternion.Inverse(right.handRest) * Vector3.right) * right.hand.rotation * right.fingersRest;
    }

    private Quaternion bodyRestWorld() => bodyRest;

    // the turn is meant in the man's own directions, whatever way the model's axes happen to point
    private Quaternion HeadTurn(Quaternion turn)
    {
        Quaternion inMan = Quaternion.Inverse(transform.rotation) * body.parent.rotation * bodyRest;
        return Quaternion.Inverse(inMan) * turn * inMan * headRest;
    }

    // two bones: the elbow lies on the circle both lengths allow, hanging down and a little outwards
    private void Bend(Arm a)
    {
        Vector3 shoulder = a.upper.position;
        Vector3 wrist = transform.TransformPoint(a.wrist);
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

        Vector3 first = (elbow - shoulder).normalized;
        Vector3 second = (wrist - elbow).normalized;
        Vector3 hinge = Vector3.Cross(first, second);
        hinge = hinge.sqrMagnitude > 1e-6f ? hinge.normalized : -transform.right;
        a.upper.rotation = Quaternion.LookRotation(first, Vector3.Cross(hinge, first)) * a.upperRest;
        a.fore.SetPositionAndRotation(elbow, Quaternion.LookRotation(second, Vector3.Cross(hinge, second)) * a.foreRest);
        a.hand.SetPositionAndRotation(wrist, Quaternion.LookRotation(transform.TransformDirection(a.point), transform.TransformDirection(a.back)) * a.handRest);
    }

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
