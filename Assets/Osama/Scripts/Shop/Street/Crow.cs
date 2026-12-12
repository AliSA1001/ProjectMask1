using UnityEngine;

// One crow, animated by code (no Animator): it sits on a perch and jerks its head around, hops, pecks and caws;
// when scared it bursts off, flaps up, circles for a while and lands on another free perch.
// The model is made of parts whose pivots sit on the joints (see the part names below); CrowFlock spawns and steers crows.
[AddComponentMenu("Shop/Street/Crow")]
public class Crow : MonoBehaviour
{
    public enum State { Perched, TakingOff, Flying, Landing }

    [Header("Parts (found by name if empty)")]
    [Tooltip("Body pivot at the feet. The crow looks along this object's forward (blue arrow)")]
    [SerializeField] private Transform body;
    [SerializeField] private Transform head, jaw, tail, legs;
    [SerializeField] private Transform wingLeftIn, wingLeftOut, wingRightIn, wingRightOut;
    [Tooltip("The folded wings shown while sitting (hidden in flight). Optional")]
    [SerializeField] private GameObject wingsFolded;

    [Header("Feel")]
    [Tooltip("Wing beats per second while climbing")]
    [SerializeField, Min(0.1f)] private float flapRate = 5.5f;
    [Tooltip("Flying speed in metres per second")]
    [SerializeField, Min(0.1f)] private float flySpeed = 7f;
    [Tooltip("Seconds between caws while sitting (random between x and y)")]
    [SerializeField] private Vector2 cawEvery = new Vector2(6f, 22f);

    [Header("Sound")]
    [SerializeField] private AudioSource voice;

    public State Now { get; private set; } = State.Perched;
    public CrowPerch Perch { get; private set; }
    public CrowFlock Flock { get; set; }

    // rest poses of the parts, everything animates as an offset from these
    private Quaternion headRest, jawRest, tailRest, legsRest, wlIn, wlOut, wrIn, wrOut, bodyRest;
    private Vector3 bodyPos;
    private float headYaw, headPitch, headYawTo, headPitchTo, nextLook, nextCaw, nextHop, cawT = -1f, peckT = -1f, hopT = -1f;
    private float flapPhase, flapAmount, glide, stateT, circleUntil;
    private Vector3 velocity, from, to, circleCentre;
    private float circleRadius, circleHeight, circleAngle, circleDir;
    private float hopFrom, hopTo;

    private void Awake()
    {
        if (body == null) body = Find("Crow_Body");
        if (head == null) head = Find("Crow_Head");
        if (jaw == null) jaw = Find("Crow_Jaw");
        if (tail == null) tail = Find("Crow_Tail");
        if (legs == null) legs = Find("Crow_Legs");
        if (wingLeftIn == null) wingLeftIn = Find("Crow_WingL_In");
        if (wingLeftOut == null) wingLeftOut = Find("Crow_WingL_Out");
        if (wingRightIn == null) wingRightIn = Find("Crow_WingR_In");
        if (wingRightOut == null) wingRightOut = Find("Crow_WingR_Out");
        if (wingsFolded == null) { Transform f = Find("Crow_WingsFolded"); if (f != null) wingsFolded = f.gameObject; }
        Remember(head, ref headRest); Remember(jaw, ref jawRest); Remember(tail, ref tailRest); Remember(legs, ref legsRest);
        Remember(wingLeftIn, ref wlIn); Remember(wingLeftOut, ref wlOut); Remember(wingRightIn, ref wrIn); Remember(wingRightOut, ref wrOut);
        Remember(body, ref bodyRest);
        if (body != null) bodyPos = body.localPosition;
        float r = Random.value;
        nextLook = r; nextCaw = Random.Range(cawEvery.x, cawEvery.y); nextHop = Random.Range(3f, 9f);
        ShowWings(false);
    }

    private Transform Find(string part)
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true)) if (t.name == part) return t;
        return null;
    }

    private static void Remember(Transform t, ref Quaternion q) { if (t != null) q = t.localRotation; }

    // ------------------------------------------------------------------ orders from the flock

    public void SitOn(CrowPerch perch)
    {
        if (Perch != null && Perch.Taken == this) Perch.Taken = null;
        Perch = perch;
        perch.Taken = this;
        transform.SetPositionAndRotation(perch.transform.position, Quaternion.LookRotation(Flat(perch.transform.forward)));
        Now = State.Perched;
        ShowWings(false);
    }

    // jump off and circle round 'centre' for a while, then come down on another perch
    public void Scare(Vector3 centre, float radius, float height, float seconds)
    {
        if (Now != State.Perched) return;
        if (Perch != null && Perch.Taken == this) Perch.Taken = null;
        Perch = null;
        Now = State.TakingOff;
        stateT = 0f;
        circleCentre = centre; circleRadius = radius; circleHeight = height;
        circleUntil = Time.time + seconds;
        circleDir = Random.value < 0.5f ? 1f : -1f;
        Vector3 away = Flat(transform.position - centre);
        circleAngle = Mathf.Atan2(away.x, away.z);
        velocity = Vector3.up * 3f + transform.forward * 2f;
        ShowWings(true);
        if (Random.value < 0.6f) Caw(1.05f);
        if (Flock != null) Flock.PlayFlap(this);
    }

    // a crow that only ever circles (the ones high up against the moon)
    public void CircleForever(Vector3 centre, float radius, float height)
    {
        Perch = null;
        Now = State.Flying;
        circleCentre = centre; circleRadius = radius; circleHeight = height;
        circleUntil = float.MaxValue;
        circleDir = Random.value < 0.5f ? 1f : -1f;
        circleAngle = Random.value * Mathf.PI * 2f;
        transform.position = centre + new Vector3(Mathf.Sin(circleAngle), 0f, Mathf.Cos(circleAngle)) * radius + Vector3.up * height;
        velocity = transform.forward * flySpeed;
        ShowWings(true);
    }

    public void Caw(float pitch = 1f)
    {
        cawT = 0f;
        if (voice != null && Flock != null) Flock.PlayCaw(voice, pitch);
    }

    // ------------------------------------------------------------------ every frame

    private void Update()
    {
        float dt = Time.deltaTime;
        stateT += dt;
        switch (Now)
        {
            case State.Perched: Sit(dt); break;
            case State.TakingOff: TakeOff(dt); break;
            case State.Flying: Fly(dt); break;
            case State.Landing: Land(dt); break;
        }
        Wings(dt);
    }

    private void Sit(float dt)
    {
        // quick little head snaps, the way crows look around
        nextLook -= dt;
        if (nextLook <= 0f)
        {
            nextLook = Random.Range(0.35f, 2.2f);
            headYawTo = Random.Range(-100f, 100f) * Random.value;
            headPitchTo = Random.Range(-25f, 20f);
        }
        headYaw = Mathf.Lerp(headYaw, headYawTo, 1f - Mathf.Exp(-dt * 28f));
        headPitch = Mathf.Lerp(headPitch, headPitchTo, 1f - Mathf.Exp(-dt * 28f));

        nextCaw -= dt;
        if (nextCaw <= 0f) { nextCaw = Random.Range(cawEvery.x, cawEvery.y); Caw(Random.Range(0.92f, 1.08f)); }

        // hop round on the spot now and then, peck when on the ground
        nextHop -= dt;
        if (nextHop <= 0f && hopT < 0f)
        {
            nextHop = Random.Range(2.5f, 8f);
            if (Perch != null && Perch.Ground && Random.value < 0.55f) peckT = 0f;
            else
            {
                hopT = 0f;
                float baseYaw = Perch != null ? Yaw(Perch.transform.forward) : transform.eulerAngles.y;
                float freedom = Perch != null ? Perch.TurnFreedom : 60f;
                hopFrom = transform.eulerAngles.y;
                hopTo = baseYaw + Random.Range(-freedom, freedom);
            }
        }

        float lift = 0f, bow = 0f;
        if (hopT >= 0f)
        {
            hopT += dt / 0.28f;
            lift = Mathf.Sin(Mathf.Clamp01(hopT) * Mathf.PI) * 0.07f;
            transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(hopFrom, hopTo, Mathf.SmoothStep(0f, 1f, hopT)), 0f);
            if (hopT >= 1f) hopT = -1f;
        }
        if (peckT >= 0f)
        {
            peckT += dt / 0.7f;
            bow = Mathf.Abs(Mathf.Sin(peckT * Mathf.PI * 2f)) * 38f;
            if (peckT >= 1f) peckT = -1f;
        }

        float caw = CawCurve(dt);
        if (body != null)
        {
            body.localPosition = bodyPos + Vector3.up * lift;
            body.localRotation = bodyRest * Quaternion.Euler(bow + caw * 12f, 0f, 0f);
        }
        if (head != null) head.localRotation = headRest * Quaternion.Euler(headPitch - caw * 10f, headYaw, 0f);
        if (jaw != null) jaw.localRotation = jawRest * Quaternion.Euler(caw * 26f, 0f, 0f);
        if (tail != null) tail.localRotation = tailRest * Quaternion.Euler(-caw * 14f + Mathf.Sin(Time.time * 1.3f) * 2f, 0f, 0f);
        if (legs != null) legs.localRotation = legsRest;
        flapAmount = Mathf.MoveTowards(flapAmount, 0f, dt * 4f);
    }

    private float CawCurve(float dt)
    {
        if (cawT < 0f) return 0f;
        cawT += dt / 0.55f;
        if (cawT >= 1f) { cawT = -1f; return 0f; }
        return Mathf.Sin(cawT * Mathf.PI);
    }

    private void TakeOff(float dt)
    {
        // steep burst away from the perch, hard flapping
        velocity += (Vector3.up * 6f - velocity * 0.6f) * dt;
        transform.position += velocity * dt;
        Face(velocity, dt, 10f);
        flapAmount = 1f; glide = 0f;
        Tuck(dt);
        if (stateT > 1.2f) { Now = State.Flying; stateT = 0f; }
    }

    private void Fly(float dt)
    {
        circleAngle += circleDir * flySpeed / Mathf.Max(circleRadius, 1f) * dt;
        float bob = Mathf.Sin(Time.time * 0.6f + circleRadius) * 1.5f;
        Vector3 target = circleCentre + new Vector3(Mathf.Sin(circleAngle), 0f, Mathf.Cos(circleAngle)) * circleRadius + Vector3.up * (circleHeight + bob);
        Vector3 want = (target - transform.position);
        Vector3 desired = want.normalized * flySpeed;
        velocity = Vector3.Lerp(velocity, desired, 1f - Mathf.Exp(-dt * 1.6f));
        transform.position += velocity * dt;
        Face(velocity, dt, 4f);
        // flap while climbing, glide on the way round and down
        float climb = Mathf.Clamp01(velocity.y * 0.4f + 0.35f);
        glide = Mathf.MoveTowards(glide, Mathf.PerlinNoise(Time.time * 0.25f, circleRadius) > 0.55f && climb < 0.6f ? 1f : 0f, dt * 1.5f);
        flapAmount = Mathf.Lerp(0.55f, 1f, climb) * (1f - glide);
        Tuck(dt);

        if (Time.time > circleUntil && Flock != null)
        {
            CrowPerch p = Flock.FreePerch(transform.position);
            if (p != null)
            {
                Perch = p; p.Taken = this;
                Now = State.Landing; stateT = 0f;
                from = transform.position; to = p.transform.position;
            }
            else circleUntil = Time.time + 5f;
        }
    }

    private void Land(float dt)
    {
        // glide in on a curve, flare at the end with quick flaps
        float dur = Mathf.Clamp(Vector3.Distance(from, to) / flySpeed, 1.2f, 6f);
        float k = Mathf.Clamp01(stateT / dur);
        Vector3 mid = (from + to) * 0.5f + Vector3.up * 2.5f;
        Vector3 p = Vector3.Lerp(Vector3.Lerp(from, mid, k), Vector3.Lerp(mid, to, k), k);
        Vector3 vel = (p - transform.position) / Mathf.Max(dt, 1e-4f);
        transform.position = p;
        if (k < 0.92f) Face(vel, dt, 6f);
        else transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(Flat(Perch.transform.forward)), dt * 8f);
        glide = k < 0.75f ? 1f : 0f;
        flapAmount = k > 0.75f ? 1f : 0.2f;
        Tuck(dt);
        if (k >= 1f) { SitOn(Perch); }
    }

    // body pitch and bank follow the flight, the legs tuck back
    private void Face(Vector3 v, float dt, float speed)
    {
        if (v.sqrMagnitude < 0.01f) return;
        Vector3 flat = Flat(v);
        Quaternion look = Quaternion.LookRotation(flat.sqrMagnitude > 1e-4f ? flat : transform.forward);
        float turn = Vector3.SignedAngle(transform.forward, flat, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, look, 1f - Mathf.Exp(-dt * speed));
        float pitch = -Mathf.Atan2(v.y, Mathf.Max(flat.magnitude, 0.01f)) * Mathf.Rad2Deg * 0.6f;
        if (body != null) body.localRotation = bodyRest * Quaternion.Euler(pitch, 0f, Mathf.Clamp(-turn * 1.5f, -35f, 35f));
    }

    private void Tuck(float dt)
    {
        if (legs != null) legs.localRotation = Quaternion.Slerp(legs.localRotation, legsRest * Quaternion.Euler(-70f, 0f, 0f), dt * 6f);
        if (head != null) head.localRotation = Quaternion.Slerp(head.localRotation, headRest, dt * 6f);
        if (jaw != null) jaw.localRotation = Quaternion.Slerp(jaw.localRotation, jawRest * Quaternion.Euler(CawCurve(dt) * 26f, 0f, 0f), dt * 12f);
        if (tail != null) tail.localRotation = tailRest * Quaternion.Euler(Mathf.Sin(Time.time * 2.1f) * 4f, 0f, 0f);
    }

    // wing beats: the inner half swings round the shoulder, the outer half follows a little later round the wrist
    private void Wings(float dt)
    {
        if (Now == State.Perched) return;
        flapPhase += dt * flapRate * Mathf.Lerp(0.8f, 1.15f, flapAmount) * Mathf.PI * 2f;
        float beat = Mathf.Sin(flapPhase) * flapAmount;
        float lagged = Mathf.Sin(flapPhase - 0.9f) * flapAmount;
        float held = glide * 6f;
        float inner = beat * 42f + held - 4f;
        float outer = lagged * 26f + held * 0.5f;
        if (wingLeftIn != null) wingLeftIn.localRotation = wlIn * Quaternion.Euler(0f, 0f, inner);
        if (wingRightIn != null) wingRightIn.localRotation = wrIn * Quaternion.Euler(0f, 0f, -inner);
        if (wingLeftOut != null) wingLeftOut.localRotation = wlOut * Quaternion.Euler(0f, 0f, outer);
        if (wingRightOut != null) wingRightOut.localRotation = wrOut * Quaternion.Euler(0f, 0f, -outer);
    }

    private void ShowWings(bool spread)
    {
        foreach (Transform w in new[] { wingLeftIn, wingRightIn }) if (w != null) w.gameObject.SetActive(spread);
        if (wingsFolded != null) wingsFolded.SetActive(!spread);
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }
    private static float Yaw(Vector3 f) { f = Flat(f); return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; }
}
