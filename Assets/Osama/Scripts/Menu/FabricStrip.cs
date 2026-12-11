using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// a strip of cloth pulled out from behind a menu option.
// the cloth is a small verlet sheet (it really sags, creases and swings) and the loose threads are little ropes
// hanging off its torn edges. all of it goes out as one UI mesh for the Osama/Menu/Fabric shader, so the strip
// sits in the canvas like any image.
// how it comes out: there is a break in the boards of the wall right of the word. an invisible hand holds the leading edge and
// pulls it left past the word, and cloth is let out of the slit as the hand goes, always a little more than the
// gap needs, so it hangs and sags under its own weight. going back, the hand lets go from the bottom up and the
// slit reels the cloth back in
[AddComponentMenu("Menu/Fabric Strip")]
public class FabricStrip : MaskableGraphic
{
    [Header("Size")]
    [Tooltip("Height of the cloth, canvas pixels")]
    [SerializeField, Min(20f)] private float clothHeight = 118f;
    [Tooltip("How far past the left of the word the leading edge stops, canvas pixels")]
    [SerializeField] private float lead = 64f;
    [Tooltip("How far right of the word the break in the boards is, canvas pixels")]
    [SerializeField] private float tail = 120f;
    [Tooltip("Height of the slit the cloth comes out of, as a part of the cloth's height. Lower = it gathers more on the way in")]
    [SerializeField, Range(0.2f, 1f)] private float pinch = 0.5f;
    [Tooltip("Raises the strip above the middle of the word, so the sag ends up under the letters")]
    [SerializeField] private float lift = 8f;

    [Header("Weight")]
    [Tooltip("Pull of gravity, canvas pixels per second squared. Lower = slower, heavier swings")]
    [SerializeField, Min(0f)] private float gravity = 1500f;
    [Tooltip("Cloth let out on top of what the gap needs. 1 = taut, 1.03 = a soft sag")]
    [SerializeField, Range(0.97f, 1.08f)] private float slack = 1.03f;
    [Tooltip("How deep the old creases in the cloth are, canvas pixels")]
    [SerializeField, Range(0f, 12f)] private float creases = 7f;
    [Tooltip("How much the cloth resists bending. Low = soft silk, high = stiff canvas")]
    [SerializeField, Range(0f, 1f)] private float stiffness = 0.35f;
    [Tooltip("Part of the leading edge the hand holds, from the top. The rest hangs free")]
    [SerializeField, Range(0.1f, 1f)] private float held = 0.5f;
    [Tooltip("A slow draught moving the cloth while it hangs")]
    [SerializeField, Range(0f, 1f)] private float draught = 0.35f;

    [Header("Pull")]
    [Tooltip("Seconds the pull out takes, roughly")]
    [SerializeField, Min(0.1f)] private float pullTime = 0.75f;
    [Tooltip("Seconds the cloth takes to go back in, roughly")]
    [SerializeField, Min(0.1f)] private float backTime = 0.5f;
    [Tooltip("How far the hand dips on the way, canvas pixels")]
    [SerializeField] private float dip = 7f;

    [Header("Loose threads")]
    [SerializeField, Range(0, 16)] private int threads = 9;
    [Tooltip("Shortest and longest thread, canvas pixels")]
    [SerializeField] private Vector2 threadLength = new Vector2(14f, 80f);
    [Tooltip("Thinnest and thickest thread, canvas pixels")]
    [SerializeField] private Vector2 threadWidth = new Vector2(1.1f, 1.9f);
    [Tooltip("Threads that come out of the wall with the cloth: they stretch from the break to the cloth's edges, most snap on the way and hang, a few stay")]
    [SerializeField, Range(0, 10)] private int caught = 7;
    [Tooltip("Change it to get other creases and other threads")]
    [SerializeField] private int seed = 1;

    [Header("Slit in the wall")]
    [Tooltip("How wide the break in the boards opens while the cloth is out, canvas pixels")]
    [SerializeField, Min(0f)] private float slitOpen = 8f;
    [Tooltip("Length of the break, compared with the gathered cloth going into it")]
    [SerializeField, Range(1f, 2f)] private float slitLength = 1.35f;

    [Header("Depth")]
    [Tooltip("Where the shadow on the wall falls, canvas pixels")]
    [SerializeField] private Vector2 shadowOffset = new Vector2(8f, -13f);
    [Tooltip("How soft the shadow is, canvas pixels")]
    [SerializeField, Min(1f)] private float shadowBlur = 18f;
    [Tooltip("Shows the folds on the edges too, as if looking from a little above")]
    [SerializeField, Range(0f, 0.6f)] private float depthTilt = 0.42f;

    // the sheet: Cols along the strip (0 = leading edge), Rows top to bottom
    private const int Cols = 40;
    private const int Rows = 10;
    private const int Iterations = 8;
    private const float Step = 1f / 120f;
    private const int ThreadPoints = 12;
    private const int ThreadSmooth = 3;

    private float reach = 400f;
    private float dx, dy;
    private float[] px, py, pz, ox, oy, oz, crease, invMass;
    private float[] fold;          // the folds pressed into the cloth, -1..1, they travel with it
    private readonly float[] slitGap = new float[Cols + 1];
    private readonly float[] hold = new float[Rows];
    private int[] ca, cb, cLo, cHi, cRows;
    private float[] cStiff;

    // drawing scratch
    private float[] rx, ry, rz, open, lit;
    private Vector3[] nrm;
    private Vector2[] curve;

    // the pull
    private bool wanted, pendingWanted;
    private float waitLeft;
    private float pull, pullVel;
    private float feed;            // columns of cloth out of the slit
    private float tilt;
    private float spread = 1f;    // how open the hand holds the edge, from the slit's height to the full height
    private float tug, tugVel;
    private float clock, spare;
    private bool awake, ready;

    // the threads
    private int threadCount;
    private int[] tCol, tRow, tSide;
    private float[] tSeg, tWidth, tDamp, tSeed, tCurl;
    private float[] tx, ty, tox, toy;
    // caught threads: the far end is stuck at an anchor behind, until it breaks
    private float[] tAnchorX, tAnchorY, tBreak;
    private bool[] tCaught;

    protected override void OnEnable()
    {
        base.OnEnable();
        // the shader reads the extra uv sets and the normal, the canvas has to send them
        AdditionalCanvasShaderChannels need = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.Normal;
        if (canvas != null)
        {
            canvas.additionalShaderChannels |= need;
            if (canvas.rootCanvas != null) canvas.rootCanvas.additionalShaderChannels |= need;
        }
    }

    // put the slit right of the word and the stopping point left of it. points are in world space,
    // "slide" is how far the word itself moves left when picked
    public void Fit(Vector3 wordLeft, Vector3 wordRight, float slide)
    {
        RectTransform parent = rectTransform.parent as RectTransform;
        Vector3 left = parent != null ? parent.InverseTransformPoint(wordLeft) : wordLeft;
        Vector3 right = parent != null ? parent.InverseTransformPoint(wordRight) : wordRight;

        float slitX = right.x + tail;
        float midY = (left.y + right.y) * 0.5f + lift;
        rectTransform.pivot = new Vector2(1f, 0.5f);
        rectTransform.localPosition = new Vector3(slitX, midY, 0f);
        reach = slitX - (left.x - slide - lead);
        rectTransform.sizeDelta = new Vector2(reach + lead, clothHeight + 40f);
        Init();
    }

    // true = pull the cloth out (after "delay" seconds), false = let it go back in
    public void Show(bool on, float delay)
    {
        if (!ready) Init();
        pendingWanted = on;
        waitLeft = on ? delay : 0f;
        if (!on) wanted = false;
        awake = true;
    }

    // a short sharp tug on the cloth, for a click
    public void Tug()
    {
        tugVel -= 520f;
        awake = true;
    }

    private void Init()
    {
        dx = reach * 1.12f / (Cols - 2);
        dy = clothHeight / (Rows - 1);
        int count = Cols * Rows;
        px = new float[count]; py = new float[count]; pz = new float[count];
        ox = new float[count]; oy = new float[count]; oz = new float[count];
        crease = new float[count]; invMass = new float[count]; fold = new float[count];
        rx = new float[count]; ry = new float[count]; rz = new float[count]; open = new float[count]; lit = new float[count];
        nrm = new Vector3[count];
        curve = new Vector2[(ThreadPoints - 1) * ThreadSmooth + 1];

        // old creases the cloth remembers: two crossing sets of soft diagonal folds and some unevenness
        System.Random rng = new System.Random(seed);
        float ph1 = (float)rng.NextDouble() * 6.28f;
        float ph2 = (float)rng.NextDouble() * 6.28f;
        float ph3 = (float)rng.NextDouble() * 6.28f;
        float off = (float)rng.NextDouble() * 50f;
        float ridgeGap = clothHeight / 2.3f;
        for (int c = 0; c < Cols; c++)
        {
            for (int r = 0; r < Rows; r++)
            {
                int i = c * Rows + r;
                float u = c * dx;
                float v = r * dy;
                crease[i] = 0.55f * Mathf.Sin(u * 0.045f + v * 0.035f + ph1)
                          + 0.35f * Mathf.Sin(u * 0.105f - v * 0.05f + ph2)
                          + 0.6f * (Mathf.PerlinNoise(off + u * 0.03f, off + v * 0.03f) - 0.5f);

                // pulled cloth folds along the pull: long ridges that wander a little, a few cross folds, small bumps.
                // the rows meet at the slit, so the ridges fan in toward it by themselves
                float wander = (Mathf.PerlinNoise(off + u * 0.012f, 3.3f) - 0.5f) * 36f;
                float ridge = Mathf.Sin((v + wander) * 6.2832f / ridgeGap + ph3);
                float cross = 0.35f * Mathf.Sin(u * 0.07f - v * 0.09f + ph1);
                float bumps = 0.6f * (Mathf.PerlinNoise(off + 9f + u * 0.05f, off + v * 0.05f) - 0.5f);
                fold[i] = ridge * 0.75f + cross + bumps;
            }
        }

        BuildLinks();
        BuildThreads(rng);
        PutAway();
        ready = true;
    }

    private void BuildLinks()
    {
        List<int> a = new List<int>(), b = new List<int>();
        List<float> k = new List<float>();
        void Link(int c0, int r0, int c1, int r1, float stiff)
        {
            a.Add(c0 * Rows + r0);
            b.Add(c1 * Rows + r1);
            k.Add(stiff);
        }
        for (int c = 0; c < Cols; c++)
        {
            for (int r = 0; r < Rows; r++)
            {
                if (c + 1 < Cols) Link(c, r, c + 1, r, 1f);
                if (r + 1 < Rows) Link(c, r, c, r + 1, 1f);
                if (c + 1 < Cols && r + 1 < Rows)
                {
                    Link(c, r, c + 1, r + 1, 0.35f);
                    Link(c + 1, r, c, r + 1, 0.35f);
                }
                if (c + 2 < Cols) Link(c, r, c + 2, r, stiffness);
                if (r + 2 < Rows) Link(c, r, c, r + 2, stiffness);
            }
        }
        int n = a.Count;
        ca = a.ToArray(); cb = b.ToArray(); cStiff = k.ToArray();
        cLo = new int[n]; cHi = new int[n]; cRows = new int[n];
        for (int i = 0; i < n; i++)
        {
            int c0 = ca[i] / Rows, c1 = cb[i] / Rows;
            cLo[i] = Mathf.Min(c0, c1);
            cHi[i] = Mathf.Max(c0, c1);
            cRows[i] = Mathf.Abs(ca[i] % Rows - cb[i] % Rows);
        }
    }

    // a few long threads from the leading corner, one off the top, the rest along the bottom edge,
    // then the caught ones
    private void BuildThreads(System.Random rng)
    {
        threadCount = threads + caught;
        tCol = new int[threadCount]; tRow = new int[threadCount]; tSide = new int[threadCount];
        tSeg = new float[threadCount]; tWidth = new float[threadCount]; tDamp = new float[threadCount]; tSeed = new float[threadCount];
        tCurl = new float[threadCount];
        tx = new float[threadCount * ThreadPoints]; ty = new float[threadCount * ThreadPoints];
        tox = new float[threadCount * ThreadPoints]; toy = new float[threadCount * ThreadPoints];
        tAnchorX = new float[threadCount]; tAnchorY = new float[threadCount]; tBreak = new float[threadCount];
        tCaught = new bool[threadCount];

        int lastLit = Mathf.Max(2, Mathf.FloorToInt((reach - tail * 0.6f) / dx));
        for (int t = 0; t < threadCount; t++)
        {
            float roll = (float)rng.NextDouble();
            float length = Mathf.Lerp(threadLength.x, threadLength.y, Mathf.Pow(roll, 1.6f));
            if (t == 0)
            {
                tCol[t] = 0; tRow[t] = Rows - 1; tSide[t] = 1;
                length = Mathf.Lerp(threadLength.y * 0.8f, threadLength.y, roll);
            }
            else if (t == 1)
            {
                tCol[t] = 0; tRow[t] = Mathf.Clamp(Mathf.RoundToInt(Rows * (0.55f + 0.25f * roll)), 1, Rows - 2); tSide[t] = 1;
            }
            else if (t == 2)
            {
                tCol[t] = 1 + rng.Next(lastLit); tRow[t] = 0; tSide[t] = 2;
                length = Mathf.Min(length, threadLength.x * 1.4f);
            }
            else if (t < threads)
            {
                tCol[t] = 1 + rng.Next(lastLit); tRow[t] = Rows - 1; tSide[t] = 0;
                if (t == 3) length = Mathf.Lerp(threadLength.y * 0.6f, threadLength.y * 0.9f, roll);
            }
            else
            {
                // caught: tied to the back of the cloth near an edge and to a point behind, above or below the slit.
                // it breaks somewhere along the way out, each one at its own length
                int j = t - threads;
                bool above = j % 2 == 0;
                int from = Mathf.Max(1, Mathf.FloorToInt(lastLit * 0.3f));
                tCol[t] = from + rng.Next(Mathf.Max(1, lastLit - from));
                tRow[t] = above ? rng.Next(2) : Rows - 1 - rng.Next(2);
                tSide[t] = 3;
                // one in three never breaks: it keeps paying out of the wall and stays, swaying with the cloth
                float travel = Mathf.Max(reach - tCol[t] * dx, 40f);
                tBreak[t] = j % 3 == 2 ? float.MaxValue : Mathf.Lerp(0.35f, 0.9f, roll) * travel;
                float tear = clothHeight * 0.5f * pinch * slitLength;
                tAnchorX[t] = Mathf.Lerp(-1.5f, 1.5f, (float)rng.NextDouble());
                tAnchorY[t] = (above ? 1f : -1f) * tear * Mathf.Lerp(0.5f, 0.95f, (float)rng.NextDouble());
                length = 8f;
            }
            tSeg[t] = length / (ThreadPoints - 1);
            tWidth[t] = Mathf.Lerp(threadWidth.x, threadWidth.y, (float)rng.NextDouble()) * (tSide[t] == 3 ? 1.25f : 1f);
            // yarn remembers its twist, so a loose end never hangs quite plumb.
            // the ones at the leading edge were combed out by the pull and lean ahead of it
            tCurl[t] = tSide[t] == 1 ? -Mathf.Lerp(0.5f, 1f, (float)rng.NextDouble()) : ((float)rng.NextDouble() - 0.5f) * 0.6f;
            tDamp[t] = Mathf.Lerp(0.986f, 0.994f, (float)rng.NextDouble());
            tSeed[t] = (float)rng.NextDouble();
        }
    }

    // everything back inside the slit
    private void PutAway()
    {
        feed = 0f;
        pull = pullVel = 0f;
        tug = tugVel = 0f;
        tilt = 0f;
        for (int r = 0; r < Rows; r++) hold[r] = 0f;
        for (int c = 0; c < Cols; c++)
        {
            for (int r = 0; r < Rows; r++)
            {
                int i = c * Rows + r;
                px[i] = ox[i] = 0f;
                py[i] = oy[i] = SlitY(r);
                pz[i] = oz[i] = 0f;
            }
        }
        for (int t = 0; t < threadCount; t++) Tuck(t);
    }

    private void Update()
    {
        if (!Application.isPlaying || !ready || !awake) return;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (waitLeft > 0f)
        {
            waitLeft -= dt;
            if (waitLeft <= 0f) wanted = pendingWanted;
        }
        else wanted = pendingWanted;

        spare += dt;
        int steps = 0;
        while (spare >= Step && steps < 6)
        {
            spare -= Step;
            clock += Step;
            Simulate();
            steps++;
        }
        if (steps == 6) spare = 0f;

        // fully back in and still: stop working until the next pull
        if (!wanted && !pendingWanted && pull < 0.002f && Mathf.Abs(pullVel) < 0.01f && feed < 0.02f && Mathf.Abs(tug) < 0.1f)
        {
            PutAway();
            awake = false;
        }
        SetVerticesDirty();
    }

    // ------------------------------------------------------------------ the cloth

    private void Simulate()
    {
        // the hand: a spring toward out (1) or in (0). quick start, long soft finish going out, firmer coming back
        float target = wanted ? 1f : 0f;
        float omega = wanted ? 4.7f / pullTime : 4.7f / backTime;
        float zeta = wanted ? 0.82f : 1f;
        pullVel += (omega * omega * (target - pull) - 2f * zeta * omega * pullVel) * Step;
        pull += pullVel * Step;

        tugVel += (18f * 18f * -tug - 2f * 0.62f * 18f * tugVel) * Step;
        tug += tugVel * Step;

        // the hand leans with its speed, the lower fingers trail
        float lean = Mathf.Clamp(reach * pullVel * 0.00028f, -0.32f, 0.32f);
        tilt += (lean - tilt) * (1f - Mathf.Exp(-10f * Step));

        // it leaves the slit gathered and the hand spreads it open as it goes
        float settled = Mathf.Clamp01(pull);
        spread = Mathf.Lerp(pinch, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(pull * 1.6f)));
        float handX = -reach * pull + tug + (Mathf.PerlinNoise(clock * 0.45f, seed * 3.1f) - 0.5f) * 3f * settled;
        float handY = clothHeight * 0.5f * spread - dip * Mathf.Sin(Mathf.PI * settled) * (wanted ? 1f : 0.5f)
                    + (Mathf.PerlinNoise(seed * 1.7f, clock * 0.37f) - 0.5f) * 2.4f * settled;

        // cloth let out of the slit follows the hand, a touch late so the pull starts taut and then settles
        float want = Mathf.Max(0f, reach * pull) / dx * (wanted ? slack : 0.97f);
        feed += (want - feed) * (1f - Mathf.Exp(-(wanted ? 26f : 40f) * Step));
        feed = Mathf.Clamp(feed, 0f, Cols - 2.001f);
        int k = Mathf.FloorToInt(feed);
        float f = feed - k;
        int slitCol = k + 1;

        // the hand's grip, row by row: going out it holds the top part of the edge, coming back it lets go
        // from the bottom up and keeps only the corner until near the end
        int heldRows = Mathf.Clamp(Mathf.RoundToInt(held * Rows), 1, Rows);
        for (int r = 0; r < Rows; r++)
        {
            float goal = wanted ? (r < heldRows ? 1f : 0f) : (r == 0 && pull > 0.3f ? 1f : 0f);
            if (feed < 0.5f) hold[r] = goal;
            float rate = goal > hold[r] ? 14f : 18f;
            hold[r] += (goal - hold[r]) * (1f - Mathf.Exp(-rate * Step));
        }

        // how much cloth sits between each column and the next: full gaps outside, a part gap at the slit, none inside
        slitGap[0] = 0f;
        for (int c = 0; c < Cols; c++)
            slitGap[c + 1] = slitGap[c] + (c < k ? dx : (c == k ? f * dx : 0f));

        // cloth still inside the slit stays pinned there
        for (int c = slitCol; c < Cols; c++)
        {
            for (int r = 0; r < Rows; r++)
            {
                int i = c * Rows + r;
                px[i] = ox[i] = 0f;
                py[i] = oy[i] = SlitY(r);
                pz[i] = oz[i] = 0f;
                invMass[i] = 0f;
            }
        }

        // move: verlet with air drag (much more drag across the cloth than along it), gravity, the draught
        // and the pull back to the old creases
        float g = gravity * Step * Step;
        float air = draught * 900f * Step * Step;
        for (int c = 0; c <= k; c++)
        {
            float gust = (Mathf.PerlinNoise(clock * 0.32f + c * 0.07f, seed * 2.3f) - 0.5f) * air;
            for (int r = 0; r < Rows; r++)
            {
                int i = c * Rows + r;
                invMass[i] = c == 0 ? 1f - hold[r] : 1f;
                float vx = (px[i] - ox[i]) * 0.992f;
                float vy = (py[i] - oy[i]) * 0.992f;
                float vz = (pz[i] - oz[i]) * 0.95f;
                ox[i] = px[i]; oy[i] = py[i]; oz[i] = pz[i];
                px[i] += vx;
                py[i] += vy - g;
                pz[i] += vz + gust * (0.6f + 0.4f * r / Rows) + (crease[i] * creases * 0.4f - pz[i]) * 0.015f;
            }
        }

        Grip(handX, handY);
        for (int it = 0; it < Iterations; it++)
        {
            for (int n = 0; n < ca.Length; n++)
            {
                if (cLo[n] > k) continue;
                int a = ca[n], b = cb[n];
                float wa = invMass[a], wb = invMass[b];
                float w = wa + wb;
                if (w <= 0f) continue;

                float h = slitGap[cHi[n]] - slitGap[cLo[n]];
                float v = cRows[n] * dy;
                float rest = Mathf.Sqrt(h * h + v * v);

                float ex = px[b] - px[a], ey = py[b] - py[a], ez = pz[b] - pz[a];
                float d = Mathf.Sqrt(ex * ex + ey * ey + ez * ez);
                if (d < 0.0001f) continue;
                float s = (d - rest) / (d * w) * cStiff[n];
                px[a] += ex * s * wa; py[a] += ey * s * wa; pz[a] += ez * s * wa;
                px[b] -= ex * s * wb; py[b] -= ey * s * wb; pz[b] -= ez * s * wb;
            }
        }
        Grip(handX, handY);

        SimulateThreads(k);
    }

    // the slit is shorter than the cloth is tall, so the cloth gathers into it
    private float SlitY(int r)
    {
        return (clothHeight * 0.5f - r * dy) * pinch;
    }

    private void Grip(float handX, float handY)
    {
        float sin = Mathf.Sin(tilt), cos = Mathf.Cos(tilt);
        for (int r = 0; r < Rows; r++)
        {
            float w = hold[r];
            if (w <= 0.001f) continue;
            float gx = handX + r * dy * spread * sin;
            float gy = handY - r * dy * spread * cos;
            px[r] += (gx - px[r]) * w;
            py[r] += (gy - py[r]) * w;
            pz[r] += (0f - pz[r]) * w;
        }
    }

    // ------------------------------------------------------------------ the threads

    private void SimulateThreads(int k)
    {
        float g = gravity * Step * Step;
        for (int t = 0; t < threadCount; t++)
        {
            int s = t * ThreadPoints;
            if (tCol[t] > k || feed - tCol[t] < 0.6f)
            {
                Tuck(t);
                continue;
            }
            Vector2 root = Root(t);
            tx[s] = tox[s] = root.x;
            ty[s] = toy[s] = root.y;

            // a caught thread pays out as the cloth goes, pulled almost straight, until it is longer than it can take
            int end = s + ThreadPoints - 1;
            if (tCaught[t])
            {
                float ax = tAnchorX[t] - root.x, ay = tAnchorY[t] - root.y;
                float d = Mathf.Sqrt(ax * ax + ay * ay);
                if (d > tBreak[t]) Snap(t, root);
                // a breaking one is pulled tight, one that stays has a little give and sags
                else tSeg[t] = Mathf.Max(d * (tBreak[t] < float.MaxValue ? 0.985f : 1.012f), 2f) / (ThreadPoints - 1);
            }

            float sway = (Mathf.PerlinNoise(clock * 0.5f + tSeed[t] * 40f, 7f) - 0.5f) * draught * 160f * Step * Step;
            float damp = tDamp[t];
            for (int p = 1; p < ThreadPoints; p++)
            {
                int i = s + p;
                float vx = (tx[i] - tox[i]) * damp;
                float vy = (ty[i] - toy[i]) * damp;
                tox[i] = tx[i]; toy[i] = ty[i];
                tx[i] += vx + (sway + tCurl[t] * g) * p / ThreadPoints;
                ty[i] += vy - g;
            }

            float seg = tSeg[t];
            bool held = tCaught[t];
            for (int it = 0; it < 6; it++)
            {
                if (held)
                {
                    tx[end] = tox[end] = tAnchorX[t];
                    ty[end] = toy[end] = tAnchorY[t];
                }
                for (int p = 0; p < ThreadPoints - 1; p++)
                    Rope(s + p, s + p + 1, seg, p == 0 ? 0f : 1f, held && p == ThreadPoints - 2 ? 0f : 1f, 1f);
                // a yarn has a little body, it does not fold flat on itself
                for (int p = 0; p < ThreadPoints - 2; p++)
                    Rope(s + p, s + p + 2, seg * 1.94f, p == 0 ? 0f : 1f, 1f, 0.08f);
            }
        }
    }

    // the caught thread gives: it lets go of the anchor and springs back toward the cloth, shorter than it was
    // stretched (the slack it had been holding), then hangs from behind the cloth
    private void Snap(int t, Vector2 root)
    {
        tCaught[t] = false;
        tSeg[t] = tBreak[t] * 0.5f / (ThreadPoints - 1);
        int s = t * ThreadPoints;
        for (int p = 1; p < ThreadPoints; p++)
        {
            int i = s + p;
            float ex = root.x - tx[i], ey = root.y - ty[i];
            float d = Mathf.Max(Mathf.Sqrt(ex * ex + ey * ey), 0.001f);
            float kick = 6f * p / (ThreadPoints - 1);
            tox[i] = tx[i] - ex / d * kick;
            toy[i] = ty[i] - ey / d * kick;
        }
    }

    private void Rope(int a, int b, float rest, float wa, float wb, float stiff)
    {
        float ex = tx[b] - tx[a], ey = ty[b] - ty[a];
        float d = Mathf.Sqrt(ex * ex + ey * ey);
        if (d < 0.0001f) return;
        if (stiff < 1f && d > rest) return;   // the bend link only pushes apart
        if (wa + wb <= 0f) return;
        float s = (d - rest) / (d * (wa + wb)) * stiff;
        tx[a] += ex * s * wa; ty[a] += ey * s * wa;
        tx[b] -= ex * s * wb; ty[b] -= ey * s * wb;
    }

    // where a thread comes out of the cloth (drawn position, folds included)
    private Vector2 Root(int t)
    {
        int c = tCol[t];
        int i = c * Rows + tRow[t];
        float x = px[i];
        float y = py[i] - (pz[i] + Relief(i, c)) * depthTilt;
        if (tSide[t] == 0) y -= 1.5f;
        else if (tSide[t] == 1) x -= 2f;
        else if (tSide[t] == 2) y += 1.5f;
        return new Vector2(x, y);
    }

    // how deep the pressed folds are at a point: shallow where the hand holds the edge flat, deep where the
    // cloth gathers toward the slit
    private float Relief(int i, int c)
    {
        float span = (py[c * Rows] - py[c * Rows + Rows - 1]) / clothHeight;
        float gather = Mathf.Clamp01(1f - span);
        float nearHand = Mathf.Clamp01(c / 3f);
        return fold[i] * creases * (0.7f + 1.4f * gather) * nearHand;
    }

    // a thread still inside the slit hangs bunched under its root, ready to drop when it comes out.
    // a caught one is whole again, lying from its root to its anchor
    private void Tuck(int t)
    {
        Vector2 root = Root(t);
        int s = t * ThreadPoints;
        if (tSide[t] == 3)
        {
            tCaught[t] = true;
            for (int p = 0; p < ThreadPoints; p++)
            {
                float f = p / (float)(ThreadPoints - 1);
                tx[s + p] = tox[s + p] = Mathf.Lerp(root.x, tAnchorX[t], f);
                ty[s + p] = toy[s + p] = Mathf.Lerp(root.y, tAnchorY[t], f);
            }
            return;
        }
        for (int p = 0; p < ThreadPoints; p++)
        {
            tx[s + p] = tox[s + p] = root.x;
            ty[s + p] = toy[s + p] = root.y - p * tSeg[t] * 0.2f;
        }
    }

    // ------------------------------------------------------------------ drawing

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (!ready || !awake || feed < 0.02f) return;

        int k = Mathf.FloorToInt(feed);
        int last = Mathf.Min(k + 1, Cols - 1);
        float height = (Rows - 1) * dy;
        // it darkens only in the last stretch before the break, so it is seen going into the wall
        float fadeLength = Mathf.Max(dx * 1.6f, 26f);

        // drawn positions, normals, creases and how far out of the dark each point is
        for (int c = 0; c <= last; c++)
        {
            float fromSlit = (feed - c) * dx;
            float light = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fromSlit / fadeLength));
            for (int r = 0; r < Rows; r++)
            {
                int i = c * Rows + r;
                rz[i] = pz[i] + Relief(i, c);
                rx[i] = px[i];
                ry[i] = py[i] - rz[i] * depthTilt;
                lit[i] = light;
            }
        }
        for (int c = 0; c <= last; c++)
        {
            for (int r = 0; r < Rows; r++)
            {
                int i = c * Rows + r;

                int cl = Mathf.Max(c - 1, 0) * Rows + r, cr = Mathf.Min(c + 1, last) * Rows + r;
                int ru = c * Rows + Mathf.Max(r - 1, 0), rd = c * Rows + Mathf.Min(r + 1, Rows - 1);
                Vector3 along = new Vector3(px[cr] - px[cl], py[cr] - py[cl], rz[cr] - rz[cl]);
                Vector3 down = new Vector3(px[rd] - px[ru], py[rd] - py[ru], rz[rd] - rz[ru]);
                Vector3 n = Vector3.Cross(down, along);
                if (n.sqrMagnitude < 0.000001f) n = Vector3.forward;
                n.Normalize();
                if (n.z < 0f) n = -n;
                nrm[i] = n;

                // sitting lower than its neighbours = inside a crease, it gets less light
                float around = (rz[cl] + rz[cr] + rz[ru] + rz[rd]) * 0.25f;
                open[i] = Mathf.Clamp01(1f + (rz[i] - around) * 0.3f);
            }
        }

        Color32 tint = color;
        AddCloth(vh, last, height, shadowBlur, 2f, tint);
        AddSlit(vh, tint);
        AddThreads(vh, k, tint, true);      // threads from the wall go behind the cloth
        AddCloth(vh, last, height, FringeRoom(), 0f, tint);
        AddThreads(vh, k, tint, false);
    }

    // the break in the wall's boards the cloth comes out of. one quad, the shader draws the dark gap,
    // the slivers of pale wood on its lips and the thin cracks running on along the grain
    private void AddSlit(VertexHelper vh, Color32 tint)
    {
        float open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(feed / 1.5f));
        float halfWidth = slitOpen * open;
        float halfLength = clothHeight * 0.5f * pinch * slitLength;
        float w = halfWidth + 48f;
        float h = halfLength * 1.45f + 6f;
        int start = vh.currentVertCount;
        for (int corner = 0; corner < 4; corner++)
        {
            float x = corner == 0 || corner == 3 ? -w : w;
            float y = corner < 2 ? -h : h;
            UIVertex vert = UIVertex.simpleVert;
            vert.position = new Vector3(x, y, 0f);
            vert.color = tint;
            vert.uv0 = new Vector4(x, y, 0f, 0f);
            vert.uv1 = new Vector4(3f, halfLength, halfWidth, seed);
            vert.uv2 = new Vector4(1f, 1f, 0f, 0f);
            vert.normal = Vector3.forward;
            vh.AddVert(vert);
        }
        vh.AddTriangle(start, start + 1, start + 2);
        vh.AddTriangle(start, start + 2, start + 3);
    }

    // room past the edge for the frayed fibres, from the material's "Frayed Edge"
    private float FringeRoom()
    {
        Material m = materialForRendering;
        float fray = m != null && m.HasProperty("_Fray") ? m.GetFloat("_Fray") : 4f;
        return fray * 2.2f + 2f;
    }

    // one pass over the sheet with a rim of extra vertices (the skirt) round the top, bottom and leading edge,
    // so frayed fibres and the soft shadow have room past the cloth's outline
    private void AddCloth(VertexHelper vh, int last, float height, float skirt, float kind, Color32 tint)
    {
        int start = vh.currentVertCount;
        int gridCols = last + 2;     // skirt column + cloth columns
        int gridRows = Rows + 2;     // skirt rows above and below
        bool shadow = kind > 1.5f;

        for (int gc = 0; gc < gridCols; gc++)
        {
            int c = Mathf.Max(gc - 1, 0);
            bool leadSkirt = gc == 0;
            for (int gr = 0; gr < gridRows; gr++)
            {
                int r = Mathf.Clamp(gr - 1, 0, Rows - 1);
                int i = c * Rows + r;
                float x = rx[i], y = ry[i];
                float u = c * dx, v = r * dy;

                if (gr == 0) { Vector2 o = Out(i, c * Rows + Mathf.Min(1, Rows - 1)) * skirt; x += o.x; y += o.y; v = -skirt; }
                if (gr == gridRows - 1) { Vector2 o = Out(i, c * Rows + Rows - 2) * skirt; x += o.x; y += o.y; v = height + skirt; }
                if (leadSkirt)
                {
                    Vector2 o = last >= 1 ? Out(i, Rows + r) : Vector2.left;
                    x += o.x * skirt; y += o.y * skirt;
                    u = -skirt;
                }

                if (shadow)
                {
                    float lift = 1f + Mathf.Max(0f, rz[i]) * 0.04f;
                    x += shadowOffset.x * lift;
                    y += shadowOffset.y * lift;
                }

                UIVertex vert = UIVertex.simpleVert;
                vert.position = new Vector3(x, y, 0f);
                vert.color = tint;
                vert.uv0 = new Vector4(u, v, 0f, 0f);
                vert.uv1 = new Vector4(kind, height, skirt, 0f);
                vert.uv2 = new Vector4(open[i], lit[i], 0f, 0f);
                vert.normal = nrm[i];
                vh.AddVert(vert);
            }
        }

        for (int gc = 0; gc < gridCols - 1; gc++)
        {
            for (int gr = 0; gr < gridRows - 1; gr++)
            {
                int a = start + gc * gridRows + gr;
                int b = a + gridRows;
                vh.AddTriangle(a, b, b + 1);
                vh.AddTriangle(a, b + 1, a + 1);
            }
        }
    }

    // flat direction pointing out of the cloth from point i, away from its inner neighbour
    private Vector2 Out(int i, int inner)
    {
        Vector2 d = new Vector2(rx[i] - rx[inner], ry[i] - ry[inner]);
        float len = d.magnitude;
        return len > 0.0001f ? d / len : Vector2.zero;
    }

    private void AddThreads(VertexHelper vh, int k, Color32 tint, bool behind)
    {
        int segments = ThreadPoints - 1;
        for (int t = 0; t < threadCount; t++)
        {
            if ((tSide[t] == 3) != behind) continue;
            if (tCol[t] > k || feed - tCol[t] < 0.6f) continue;
            int s = t * ThreadPoints;
            float show = Mathf.Clamp01((feed - tCol[t] - 0.6f) / 1.4f);
            float light = lit[tCol[t] * Rows + tRow[t]];

            // smooth the rope through its points (catmull-rom)
            int n = 0;
            for (int p = 0; p < segments; p++)
            {
                Vector2 p0 = Pt(s, p - 1), p1 = Pt(s, p), p2 = Pt(s, p + 1), p3 = Pt(s, p + 2);
                for (int q = 0; q < ThreadSmooth; q++)
                    curve[n++] = CatmullRom(p0, p1, p2, p3, q / (float)ThreadSmooth);
            }
            curve[n++] = Pt(s, segments);

            float width = tWidth[t];
            float halfGeo = width * 0.5f + 1.3f;
            float phase = tSeed[t] * 6.28f;
            int start = vh.currentVertCount;
            for (int p = 0; p < n; p++)
            {
                Vector2 a = curve[Mathf.Max(p - 1, 0)], b = curve[Mathf.Min(p + 1, n - 1)];
                Vector2 dir = b - a;
                dir = dir.sqrMagnitude > 0.000001f ? dir.normalized : Vector2.down;
                Vector2 side = new Vector2(-dir.y, dir.x);

                // unravelled yarn stays crimped from the weave and kinks toward the loose end.
                // a caught thread is pulled straight while it holds.
                // "yarn" is measured on the thread at rest, not on the bent curve, so the crimp and the twist
                // stay on the same bit of yarn while it swings instead of crawling along it
                float yarn = p / (float)ThreadSmooth * tSeg[t];
                float loose = p / (float)(n - 1);
                float crimp = Mathf.Sin(yarn * 0.55f + phase) * 0.4f * (0.3f + 0.7f * loose);
                float kink = Mathf.Sin(yarn * 0.17f + phase * 1.7f) * 2.6f * loose * Mathf.Sqrt(loose);
                if (tSide[t] == 3 && tCaught[t]) { crimp *= 0.3f; kink = 0f; }
                Vector2 centre = curve[p] + side * (crimp + kink);
                // the far end of a caught thread is back in the dark
                float shade = tSide[t] == 3 && tCaught[t] ? Mathf.Lerp(Mathf.Max(light, 0.75f), 0.5f, loose) : light;

                Color32 col = tint;
                col.a = (byte)(col.a * show);
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    UIVertex vert = UIVertex.simpleVert;
                    Vector2 pos = centre + side * (halfGeo * sgn);
                    vert.position = new Vector3(pos.x, pos.y, 0f);
                    vert.color = col;
                    vert.uv0 = new Vector4(yarn, halfGeo * sgn, 0f, 0f);
                    vert.uv1 = new Vector4(1f, width, loose, tSeed[t]);
                    vert.uv2 = new Vector4(1f, shade, 0f, 0f);
                    vert.normal = Vector3.forward;
                    vh.AddVert(vert);
                }
            }
            for (int p = 0; p < n - 1; p++)
            {
                int a = start + p * 2;
                vh.AddTriangle(a, a + 2, a + 3);
                vh.AddTriangle(a, a + 3, a + 1);
            }
        }
    }

    private Vector2 Pt(int s, int p)
    {
        p = Mathf.Clamp(p, 0, ThreadPoints - 1);
        return new Vector2(tx[s + p], ty[s + p]);
    }

    private static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
    }
}
