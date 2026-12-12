using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// the cleaning bench. Walk up holding a dirty item, press interact: the item goes on the mat, the view
// drops to the bench and you scrub the grime off with the mouse before time runs out.
// bring it back for another go until it is spotless. Whatever came off counts, in steps of 10%: every 10% adds 10% to the price,
// so 30% sells for x1.3 and a spotless item for double (ShopSettings.cleanBonus).
// It works like the real thing (DirtLayer): a tool only cleans while you rub it over the surface, dried crust
// hardly gives until it has been sprayed and left to soak a moment, the brush churns soaked crust into mud,
// the rag wipes the mud and the dust off, and wet mud runs down the item, so you work from the top
[AddComponentMenu("Shop/Minigames/Cleaning Station")]
public class CleaningStation : MonoBehaviour, IInteractable, IInteractionPrompt
{
    [Header("Setup")]
    [Tooltip("The cleaning settings asset: the tools, the time and grime per condition, how water and mud behave, and the sounds. The bench does nothing if empty")]
    [SerializeField] private CleaningSettingsSO settings;
    [Header("Parts (set up by the Tools > Shop builders)")]
    [Tooltip("where the item sits, on the mat")]
    [SerializeField] private Transform itemPoint;
    [Tooltip("the bench's own camera, off until a game starts")]
    [SerializeField] private Camera viewCamera;
    [Tooltip("empty = the CleaningUI in the scene")]
    [SerializeField] private CleaningUI ui;

    private readonly StationView view = new StationView();
    private readonly List<DirtLayer> layers = new List<DirtLayer>();
    private StationAudio audioOut;
    private ParticleSystem foam;
    private ParticleSystem mist;
    private ParticleSystem crumbs;
    private ParticleSystem dust;
    private ParticleSystem drops;
    private Transform matPlane;
    private readonly List<Object> made = new List<Object>();
    private float nextSpray;
    private float nextDrip;
    private float nextLookCheck;
    private bool otherSideHint;
    private bool helpOpen;
    private const string HelpSeen = "MaskShop.Help.CleaningBench";
    private int openedFrame = -1; // the E that opened the bench must not also close the help card

    private ShopItem item;
    private CleaningSettingsSO.Grade grade;
    private Transform turntable;
    private GameObject model;
    private float timeLeft;
    private int tool;
    private int lastPercent;
    private bool playing;
    private bool hasLast;
    private DirtLayer lastLayer;
    private Vector3 lastLocal; // the last scrub point, in the skin's own space so it turns with the item
    private Vector2 lastMouse;

    // the feel of the stroke
    private float rubSpeed;          // metres a second the tool travels over the surface, smoothed
    private Vector2 screenVelocity;  // pixels a second, for the tool leaning into the stroke
    private Vector3 strokeAcross;    // across the stroke, the streaks run the other way
    private float strokeSeed;
    private float stillFor;          // seconds pressed on the item without rubbing
    private float muddyFor;          // seconds there has been a fair bit of mud on it
    private string shownHint;

    public bool IsBusy => view.IsActive;

    // an item came off the bench cleaner (the share in percent), for the day's books
    public static event System.Action<int> Cleaned;

    private void Start()
    {
        if (viewCamera != null) viewCamera.enabled = false;
        if (ui == null) ui = FindFirstObjectByType<CleaningUI>(FindObjectsInactive.Include);
        audioOut = new StationAudio(gameObject);
        foam = MakeFoam();
        mist = MakeMist();
        MakeDebris();
    }

    private void OnDestroy()
    {
        foreach (Object o in made)
            if (o != null) Destroy(o);
    }

    // ---------- interaction ----------

    public string GetPrompt()
    {
        if (IsBusy) return null;
        PlayerCarry carry = PlayerCarry.instance;
        if (carry == null || !carry.HasSelected) return "Cleaning bench\nBring something dirty";

        ShopItem held = carry.Selected;
        ConditionSO condition = held.Condition;
        if (condition == null || held.IsSpotless) return "Cleaning bench\n" + held.DisplayName + " is already spotless";
        if (settings == null || settings.GradeFor(condition) == null) return "Cleaning bench\nNo cleaning settings for " + condition.DisplayName;

        return "Cleaning bench\n>Clean " + held.DisplayName + "   (spotless sells for x" + Mult(100) + ")";
    }

    // the price factor for a share of the grime gone, as text: 30 -> "1.3"
    private static string Mult(int percent)
    {
        return (1f + percent / 100f * ShopSettingsSO.CleanBonus).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }

    // how far the scrubbing got, as the 10% step the price uses. Scrubbing off 'cleanEnough' of the grime
    // counts as all of it: the last specks hide in creases nobody can reach
    private int Percent(float progress)
    {
        float share = Mathf.Clamp01(progress / Mathf.Max(0.01f, settings.cleanEnough));
        return share >= 0.999f ? 100 : Mathf.FloorToInt(share * 10f) * 10;
    }

    public void Interact()
    {
        if (IsBusy || settings == null) return;
        PlayerCarry carry = PlayerCarry.instance;
        if (carry == null || !carry.HasSelected) return;

        ShopItem held = carry.Selected;
        CleaningSettingsSO.Grade g = held.Condition != null ? settings.GradeFor(held.Condition) : null;
        if (g == null || held.IsSpotless) return;

        item = carry.TakeSelected();
        grade = g;
        Begin();
    }

    // ---------- the game ----------

    private void Begin()
    {
        Transform point = itemPoint != null ? itemPoint : transform;
        turntable = new GameObject("Turntable").transform;
        turntable.SetParent(point, false);
        // items are modelled with their front on -Z: turn that side to the bench camera
        if (viewCamera != null)
        {
            Vector3 toCam = viewCamera.transform.position - point.position;
            toCam.y = 0f;
            if (toCam.sqrMagnitude > 1e-4f) turntable.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
        }

        // the item goes on the mat as it was made: all of its dirt is on the grime skin, so every patch you get
        // off shows the real surface under it. (Out in the shop the dirt is a tint; it comes back after, minus
        // what came off here)
        if (item.product.displayPrefab != null)
        {
            model = Instantiate(item.product.displayPrefab, turntable);
            foreach (Collider c in model.GetComponentsInChildren<Collider>()) c.enabled = false;
        }

        int seed = Random.Range(1, 9999);
        if (model != null)
        {
            foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>())
            {
                DirtLayer layer = DirtLayer.Create(mf, settings, grade, seed++);
                if (layer == null) continue;
                layer.SetWater(settings.dryScrub, settings.wetScrub, settings.filmDryScrub, settings.filmWetScrub,
                               settings.soakSeconds, settings.drySeconds, settings.mudFlow, settings.mudSets);
                layers.Add(layer);
            }
        }
        if (layers.Count == 0)
        {
            Debug.LogWarning("Cleaning: no readable mesh on " + item.DisplayName + ", turn on Read/Write in its model import settings");
            item.ApplyLook(model);
        }

        view.Enter(viewCamera, true);
        if (viewCamera != null && model != null) StationView.Frame(viewCamera, Bounds(model), 0.62f);
        Cursor.visible = false;
        TrimUnreachable();
        if (matPlane != null) matPlane.position = point.position + Vector3.up * 0.002f;
        if (item.cleaned > 0) foreach (DirtLayer layer in layers) layer.Thin(item.cleaned / 100f * settings.cleanEnough);

        tool = 0;
        lastPercent = item.cleaned;
        lastMouse = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        otherSideHint = false;
        // the first time at the bench: what the tools are for. H brings it back any time
        nextLookCheck = 0f;
        timeLeft = grade.seconds;
        hasLast = false;
        rubSpeed = 0f;
        stillFor = 0f;
        muddyFor = 0f;
        shownHint = null;
        playing = true;
        openedFrame = Time.frameCount;
        if (Mouse.current != null) lastMouse = Mouse.current.position.ReadValue();

        if (ui != null)
        {
            ui.Show("CLEANING BENCH",
                item.DisplayName + "   " + item.Condition.DisplayName + "      spotless sells for x" + Mult(100)
                + (HasSpray ? "\nRub back and forth. Spray dried crust, let it soak, brush it to mud, wipe the mud off" : ""),
                DefaultHint);
            ui.SetTools(settings.tools, tool);
            helpOpen = PlayerPrefs.GetInt(HelpSeen, 0) == 0;
            if (helpOpen) ui.ShowHelp(settings.tools);
            ui.SetProgress(item.cleaned / 100f, item.cleaned, "x" + Mult(item.cleaned));
            ui.SetTimer(timeLeft, grade.seconds);
        }
    }

    private void Update()
    {
        if (!playing || Time.frameCount == openedFrame) return;

        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        // the help card: the clock waits while it is open
        if (kb.hKey.wasPressedThisFrame && ui != null)
        {
            helpOpen = !helpOpen;
            if (helpOpen) ui.ShowHelp(settings.tools); else ui.HideHelp();
            return;
        }
        if (helpOpen)
        {
            audioOut.SetLoop(null, 0f);
            audioOut.SetSecondLoop(settings.turnLoop, 0f);
            lastMouse = mouse.position.ReadValue();
            if (ui != null) ui.MoveCursor(lastMouse, false, false);
            if (mouse.leftButton.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame
                || kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)
            {
                helpOpen = false;
                PlayerPrefs.SetInt(HelpSeen, 1);
                if (ui != null) ui.HideHelp();
                hasLast = false;
            }
            return;
        }

        // done early: what is off so far still counts
        if (kb.escapeKey.wasPressedThisFrame)
        {
            StartCoroutine(Finish(Mathf.Max(item.cleaned, Percent(Progress())), false));
            return;
        }

        float dt = Mathf.Max(Time.deltaTime, 1e-4f);

        // tools: number keys or the wheel
        int count = settings.tools != null ? settings.tools.Length : 0;
        if (count > 0)
        {
            int before = tool;
            for (int i = 0; i < count && i < 9; i++)
                if (kb[Key.Digit1 + i].wasPressedThisFrame) tool = i;
            float wheel = mouse.scroll.ReadValue().y;
            if (wheel > 0.1f) tool = (tool + count - 1) % count;
            if (wheel < -0.1f) tool = (tool + 1) % count;
            if (tool != before)
            {
                if (ui != null) ui.SetTools(settings.tools, tool);
                audioOut.Play(settings.toolSwitch, 0.7f, Random.Range(0.95f, 1.05f));
                hasLast = false;
            }
        }

        // turn the item: A/D, or drag with the right button
        Vector2 mousePos = mouse.position.ReadValue();
        float turn = 0f;
        if (kb.aKey.isPressed) turn += 1f;
        if (kb.dKey.isPressed) turn -= 1f;
        float drag = mouse.rightButton.isPressed ? (lastMouse.x - mousePos.x) * 0.02f : 0f;
        if (turntable != null) turntable.Rotate(Vector3.up, (turn * Time.deltaTime + drag) * settings.turnSpeed, Space.World);

        CleaningSettingsSO.Tool held = CurrentTool;
        bool pressing = mouse.leftButton.isPressed && !mouse.rightButton.isPressed;
        bool spraying = pressing && held != null && held.sprays;
        bool scrubbing = pressing && !spraying;
        // every press of the button is a new stroke with its own bristle lines
        if (mouse.leftButton.wasPressedThisFrame) strokeSeed = Random.Range(0f, 200f);
        screenVelocity = Vector2.Lerp(screenVelocity, (mousePos - lastMouse) / dt, 1f - Mathf.Exp(-dt * 12f));
        lastMouse = mousePos;

        bool onItem = false;
        if (scrubbing) Scrub(mousePos, dt, out onItem);
        if (!scrubbing || !onItem)
        {
            hasLast = false;
            rubSpeed = Mathf.Lerp(rubSpeed, 0f, 1f - Mathf.Exp(-dt * 10f));
        }
        if (spraying && Time.time >= nextSpray)
        {
            nextSpray = Time.time + 1f / Mathf.Max(1f, settings.sprayRate);
            Spray(mousePos);
        }

        bool anyWet = false, dripped = false;
        float mud = 0f;
        foreach (DirtLayer layer in layers)
        {
            layer.Tick(Time.deltaTime);
            // the dirty water that ran off the bottom drops onto the mat
            if (layer.Drips.Count > 0)
            {
                Drops(layer.Drips, layer.DirtColor);
                layer.ClearDrips();
                dripped = true;
            }
            layer.Upload();
            anyWet |= layer.IsWet;
            mud += layer.Mud;
        }
        // drips: the ones that really fell, and now and then off a soaked item
        if ((dripped || anyWet) && Time.time >= nextDrip)
        {
            nextDrip = Time.time + (dripped ? Random.Range(0.35f, 0.8f) : Random.Range(1.4f, 2.8f));
            Sfx.Play(Sfx.Pick(settings.dripSounds), dripped ? 0.42f : 0.3f, Random.Range(0.9f, 1.1f));
        }

        // each tool its own sound, and only while it moves: louder and a little higher the brisker the rub
        AudioClip loop = held != null && held.loop != null ? held.loop : settings.scrubLoop;
        float loopVolume = held != null ? held.loopVolume : 0.45f;
        float rub = Mathf.Clamp01(rubSpeed / 0.2f);
        audioOut.SetLoop(loop, scrubbing && onItem ? loopVolume * Mathf.Lerp(0.15f, 1f, rub) * Mathf.Clamp01(rubSpeed / 0.02f) : 0f);
        audioOut.SetLoopPitch(0.9f + 0.22f * Mathf.Clamp01(rubSpeed / 0.6f));
        audioOut.SetSecondLoop(settings.turnLoop, Mathf.Clamp01(Mathf.Abs(turn + drag / Mathf.Max(Time.deltaTime, 1e-4f))) * 0.22f);
        bool spray = held != null && held.sprays;
        if (ui != null)
        {
            // the bottle is held back from the item; the ring shows where the spray lands. For the brush and the
            // rag the ring is the patch they work on, and the tool leans into the stroke
            float lean = scrubbing ? Mathf.Clamp(-screenVelocity.x * 0.012f, -22f, 22f) : 0f;
            ui.MoveCursor(mousePos, true, pressing, spray ? NozzleOffset : Vector2.zero, lean, Mathf.Clamp01(rubSpeed / 0.4f));
            float reach = spray ? settings.sprayRadius : (held != null ? ToolSize(held) : 0.025f);
            ui.SetFootprint(mousePos, FootprintPixels(mousePos, reach, out bool overItem), overItem);
        }

        // hints when the player seems stuck: pressing without rubbing, mud left lying, dirt only round the back
        stillFor = scrubbing && onItem && rubSpeed < 0.015f ? stillFor + dt : 0f;
        float initial = 0f;
        foreach (DirtLayer l in layers) initial += l.Initial;
        bool rag = held != null && !held.sprays && held.pickUp >= 1f;
        muddyFor = !rag && mud > initial * 0.04f ? muddyFor + dt : 0f;
        if (Time.time >= nextLookCheck)
        {
            nextLookCheck = Time.time + 0.4f;
            otherSideHint = RestIsOutOfSight();
        }
        string hint = stillFor > 0.8f ? "RUB IT  MOVE THE MOUSE BACK AND FORTH, A TOOL ONLY CLEANS WHILE IT MOVES"
                    : muddyFor > 1.5f && RagKey > 0 ? "THAT IS MUD NOW      WIPE IT OFF WITH THE RAG  " + RagKey + "      IT SETS AGAIN IF IT DRIES"
                    : otherSideHint ? "THE REST OF THE DIRT IS ON THE OTHER SIDE      A / D  TURN IT"
                    : DefaultHint;
        if (hint != shownHint && ui != null)
        {
            ui.SetHint(hint);
            shownHint = hint;
        }

        float progress = Progress();
        int percent = Mathf.Max(item.cleaned, Percent(progress));
        // every 10% that comes off gets a tink, climbing as the item gets cleaner
        if (percent > lastPercent)
        {
            if (percent < 100) Sfx.Play(settings.stepChime, 0.35f, 0.9f + percent / 200f);
            lastPercent = percent;
        }
        timeLeft -= Time.deltaTime;
        if (ui != null)
        {
            ui.SetProgress(Mathf.Clamp01(progress / Mathf.Max(0.01f, settings.cleanEnough)), percent, "x" + Mult(percent));
            ui.SetTimer(timeLeft, grade.seconds);
        }

        if (percent >= 100) StartCoroutine(Finish(100, false));
        else if (timeLeft <= 0f) StartCoroutine(Finish(percent, true));
    }

    // where the bottle sits on screen relative to the aim: down and to the right, a hand's length away
    private static Vector2 NozzleOffset => new Vector2(150f, -175f) * (Screen.height / 1080f);

    // a ray to the item under the mouse: how many pixels a patch of 'metres' radius covers there
    private float FootprintPixels(Vector2 mousePos, float metres, out bool onItem)
    {
        onItem = false;
        if (viewCamera == null) return 0f;
        Ray ray = viewCamera.ScreenPointToRay(mousePos);
        float best = float.MaxValue;
        foreach (DirtLayer l in layers)
            if (l.collider.Raycast(ray, out RaycastHit hit, 10f) && hit.distance < best) best = hit.distance;
        if (best == float.MaxValue) return 0f;
        onItem = true;
        float view = 2f * best * Mathf.Tan(viewCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
        return metres / view * Screen.height;
    }

    private CleaningSettingsSO.Tool CurrentTool =>
        settings.tools != null && settings.tools.Length > 0 ? settings.tools[Mathf.Clamp(tool, 0, settings.tools.Length - 1)] : null;

    private bool HasSpray
    {
        get
        {
            if (settings.tools == null) return false;
            foreach (CleaningSettingsSO.Tool t in settings.tools) if (t != null && t.sprays) return true;
            return false;
        }
    }

    // the number key of the tool that lifts mud best (the rag), 0 when there is none
    private int RagKey
    {
        get
        {
            if (settings.tools == null) return 0;
            int best = 0;
            float most = 0.99f;
            for (int i = 0; i < settings.tools.Length; i++)
            {
                CleaningSettingsSO.Tool t = settings.tools[i];
                if (t != null && !t.sprays && t.pickUp > most)
                {
                    most = t.pickUp;
                    best = i + 1;
                }
            }
            return best;
        }
    }

    private string DefaultHint => "HOLD LEFT MOUSE AND RUB      A / D  TURN      "
                                  + (settings.tools != null && settings.tools.Length >= 3 ? "1 2 3" : "1 2") + "  TOOLS      H  HELP      ESC  DONE";

    // one spritz: soaks a patch where the nozzle points, beads of water land there, a psst
    private void Spray(Vector2 mousePos)
    {
        Camera cam = viewCamera != null ? viewCamera : Camera.main;
        if (cam == null) return;
        Sfx.Play(Sfx.Pick(settings.spraySounds), 0.55f, Random.Range(0.94f, 1.06f));

        Ray ray = cam.ScreenPointToRay(mousePos);
        DirtLayer hitLayer = null;
        RaycastHit best = default;
        float bestDist = float.MaxValue;
        foreach (DirtLayer layer in layers)
            if (layer.collider.Raycast(ray, out RaycastHit hit, 10f) && hit.distance < bestDist)
            {
                best = hit;
                bestDist = hit.distance;
                hitLayer = layer;
            }
        if (hitLayer == null) return;

        // the spray lands on a patch of the surface around the aim, on every grime skin it reaches
        foreach (DirtLayer layer in layers) layer.SoakAt(best.point, settings.sprayRadius, 1f);

        if (mist != null)
        {
            var emit = new ParticleSystem.EmitParams();
            // the spray leaves the nozzle (down and right of the aim, near the camera) and flies to the surface
            Ray nozzleRay = cam.ScreenPointToRay(mousePos + NozzleOffset);
            Vector3 nozzle = nozzleRay.origin + nozzleRay.direction * Mathf.Min(0.35f, best.distance * 0.45f);
            Vector3 path = best.point + best.normal * 0.01f - nozzle;
            for (int i = 0; i < 18; i++)
            {
                float life = Random.Range(0.16f, 0.24f);
                emit.position = nozzle + Random.insideUnitSphere * 0.004f;
                emit.velocity = path / life + Random.insideUnitSphere * 0.25f;
                emit.startSize = Random.Range(0.0015f, 0.004f);
                emit.startLifetime = life;
                mist.Emit(emit, 1);
            }
            // and beads land on it, a hair off the surface so none sink into the item
            for (int i = 0; i < 10; i++)
            {
                Vector3 spread = Vector3.ProjectOnPlane(Random.insideUnitSphere, best.normal) * settings.sprayRadius * 0.7f;
                emit.position = best.point + best.normal * 0.012f + spread;
                emit.velocity = best.normal * Random.Range(0.02f, 0.08f);
                emit.startSize = Random.Range(0.002f, 0.005f);
                emit.startLifetime = Random.Range(0.3f, 0.6f);
                mist.Emit(emit, 1);
            }
        }
    }

    // is there grime left, and none of it in front of the camera? A quick look along a grid of rays
    private bool RestIsOutOfSight()
    {
        if (viewCamera == null || model == null || layers.Count == 0) return false;
        float initial = 0f, remaining = 0f;
        foreach (DirtLayer l in layers)
        {
            initial += l.Initial;
            remaining += l.Remaining;
        }
        if (remaining <= initial * 0.03f) return false;

        Rect rect = ScreenRect(Bounds(model));
        int hits = 0, dirty = 0;
        const int Grid = 18;
        for (int gy = 0; gy < Grid; gy++)
            for (int gx = 0; gx < Grid; gx++)
            {
                Ray ray = viewCamera.ScreenPointToRay(new Vector2(Mathf.Lerp(rect.xMin, rect.xMax, (gx + 0.5f) / Grid), Mathf.Lerp(rect.yMin, rect.yMax, (gy + 0.5f) / Grid)));
                DirtLayer hitLayer = null;
                RaycastHit best = default;
                float bestDist = float.MaxValue;
                foreach (DirtLayer l in layers)
                    if (l.collider.Raycast(ray, out RaycastHit hit, 10f) && hit.distance < bestDist)
                    {
                        best = hit;
                        bestDist = hit.distance;
                        hitLayer = l;
                    }
                if (hitLayer == null) continue;
                hits++;
                if (hitLayer.AmountAt(best.textureCoord) > 0.02f) dirty++;
            }
        return hits > 0 && dirty <= hits * 0.04f;
    }

    // turns the item through a full circle and looks at it from the bench camera at each step: whatever a ray can
    // reach (with a brush width around it) is grime the player can scrub. Everything else is taken off, so the
    // percentage is honest and 100% is really there to be had
    private void TrimUnreachable()
    {
        if (viewCamera == null || turntable == null || model == null || layers.Count == 0) return;

        var reach = new Dictionary<DirtLayer, bool[]>();
        var hits = new Dictionary<DirtLayer, List<Vector3>>();
        foreach (DirtLayer l in layers)
        {
            reach[l] = new bool[l.Size * l.Size];
            hits[l] = new List<Vector3>();
        }
        float radius = float.MaxValue;
        if (settings.tools != null)
            foreach (CleaningSettingsSO.Tool t in settings.tools)
                if (t != null && !t.sprays) radius = Mathf.Min(radius, ToolSize(t));
        if (radius == float.MaxValue) radius = 0.025f;
        radius *= 0.8f;

        // rays every few millimetres are plenty: each marks a brush width around where it lands
        const int Angles = 10, Grid = 36;
        Quaternion start = turntable.rotation;
        for (int a = 0; a < Angles; a++)
        {
            turntable.rotation = Quaternion.AngleAxis(a * 360f / Angles, Vector3.up) * start;
            Physics.SyncTransforms();
            Rect rect = ScreenRect(Bounds(model));
            for (int gy = 0; gy < Grid; gy++)
                for (int gx = 0; gx < Grid; gx++)
                {
                    Vector2 p = new Vector2(Mathf.Lerp(rect.xMin, rect.xMax, (gx + 0.5f) / Grid), Mathf.Lerp(rect.yMin, rect.yMax, (gy + 0.5f) / Grid));
                    Ray ray = viewCamera.ScreenPointToRay(p);
                    DirtLayer hitLayer = null;
                    RaycastHit best = default;
                    float bestDist = float.MaxValue;
                    foreach (DirtLayer l in layers)
                        if (l.collider.Raycast(ray, out RaycastHit hit, 10f) && hit.distance < bestDist)
                        {
                            best = hit;
                            bestDist = hit.distance;
                            hitLayer = l;
                        }
                    if (hitLayer != null)
                        foreach (DirtLayer l in layers) hits[l].Add(l.gameObject.transform.InverseTransformPoint(best.point));
                }
        }
        turntable.rotation = start;
        Physics.SyncTransforms();
        foreach (DirtLayer l in layers) l.MarkNear(reach[l], hits[l], radius);
        // a layer no ray found at all (a camera problem, not a clean item) keeps its grime: better too much
        // dirt than a free spotless stamp
        foreach (DirtLayer l in layers)
            if (System.Array.IndexOf(reach[l], true) >= 0) l.KeepOnly(reach[l]);
    }

    private Rect ScreenRect(Bounds b)
    {
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            Vector3 s = viewCamera.WorldToScreenPoint(corner);
            min = Vector2.Min(min, s);
            max = Vector2.Max(max, s);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    // casts the mouse onto the grime skins and rubs the tool along the path since last frame. The work done is the
    // distance travelled over the surface: back and forth cleans, pressing down in one place barely does
    private DirtLayer.Result Scrub(Vector2 mousePos, float dt, out bool onItem)
    {
        onItem = false;
        DirtLayer.Result done = default;
        Camera cam = viewCamera != null ? viewCamera : Camera.main;
        CleaningSettingsSO.Tool t = CurrentTool;
        if (cam == null || t == null) return done;

        Ray ray = cam.ScreenPointToRay(mousePos);
        DirtLayer hitLayer = null;
        RaycastHit best = default;
        float bestDist = float.MaxValue;
        foreach (DirtLayer layer in layers)
        {
            if (layer.collider.Raycast(ray, out RaycastHit hit, 10f) && hit.distance < bestDist)
            {
                best = hit;
                bestDist = hit.distance;
                hitLayer = layer;
            }
        }
        if (hitLayer == null) return done;
        onItem = true;

        float size = ToolSize(t);
        Vector3 point = best.point;
        Transform skin = hitLayer.gameObject.transform;
        Vector3 from = point;
        float dist = 0f;
        if (hasLast && lastLayer == hitLayer)
        {
            from = skin.TransformPoint(lastLocal);
            dist = Vector3.Distance(from, point);
            // a jump across the item (off one edge, on at another) is not a stroke
            if (dist > size * 8f)
            {
                from = point;
                dist = 0f;
            }
        }

        // how fast the tool goes over the surface, smoothed over a few frames
        rubSpeed = Mathf.Lerp(rubSpeed, dist / dt, 1f - Mathf.Exp(-dt * 14f));
        // flicking it about skims over the dirt: past a brisk scrub each bit of extra speed counts for less
        float skim = 1f / (1f + Mathf.Max(0f, rubSpeed - settings.fastestRub) / settings.fastestRub);
        Vector3 along = Vector3.zero;
        if (dist > 1e-5f)
        {
            along = (point - from) / dist;
            Vector3 across = Vector3.Cross(along, best.normal);
            if (across.sqrMagnitude > 1e-6f) strokeAcross = across.normalized;
        }

        var stroke = new DirtLayer.Stroke
        {
            strength = t.strength,
            hardness = t.hardness,
            onCrust = t.onCrust,
            pickUp = t.pickUp,
            churn = t.churn,
            across = strokeAcross,
            streak = t.streak,
            streakContrast = t.streakContrast,
            seed = strokeSeed,
        };
        if (dist > 1e-5f)
        {
            int steps = Mathf.Clamp(Mathf.CeilToInt(dist / (size * 0.5f)), 1, 16);
            stroke.passes = dist / steps / (2f * size) * skim;
            for (int i = 1; i <= steps; i++) done.Add(ScrubAll(Vector3.Lerp(from, point, (float)i / steps), size, stroke));
        }
        // pressing down without moving still grinds a little
        stroke.passes = settings.idlePasses * dt;
        done.Add(ScrubAll(point, size, stroke));

        lastLayer = hitLayer;
        lastLocal = skin.InverseTransformPoint(point);
        hasLast = true;

        Debris(done, best.point, best.normal, along, size, hitLayer.DirtColor);
        return done;
    }

    // a tool works on every grime skin it reaches (a lid sitting on a jar is its own skin)
    private DirtLayer.Result ScrubAll(Vector3 point, float size, DirtLayer.Stroke stroke)
    {
        DirtLayer.Result done = default;
        foreach (DirtLayer layer in layers) done.Add(layer.ScrubAt(point, size, stroke));
        return done;
    }

    // the reach in metres; older settings only had a size on the texture, roughly 0.6 m of surface per texture
    private static float ToolSize(CleaningSettingsSO.Tool t) => t.size > 0f ? t.size : t.radius * 0.6f;

    private float Progress()
    {
        float initial = 0f, remaining = 0f;
        foreach (DirtLayer layer in layers)
        {
            initial += layer.Initial;
            remaining += layer.Remaining;
        }
        // no grime to scrub (an unreadable mesh, a missing model) earns nothing, never a free spotless stamp
        if (layers.Count == 0 || initial <= 0f) return 0f;
        return Mathf.Clamp01(1f - remaining / initial);
    }

    // percent = the 10% step reached. No gain leaves the item as it was, so it can come back for a proper go
    private IEnumerator Finish(int percent, bool outOfTime)
    {
        playing = false;
        audioOut.StopLoop();
        if (ui != null)
        {
            ui.MoveCursor(Vector2.zero, false, false);
            ui.SetFootprint(Vector2.zero, 0f, false);
            ui.HideHelp();
        }

        if (percent > item.cleaned)
        {
            item = item.WithCleaned(percent);
            Cleaned?.Invoke(percent);
            bool spotless = percent >= 100;
            audioOut.Play(settings.finished); // anything that came off is a gain, even when the clock ran out
            if (ui != null)
            {
                ui.Stamp(spotless ? "SPOTLESS  X" + Mult(100) : percent + "%  X" + Mult(percent),
                    spotless ? new Color(0.3f, 0.5f, 0.27f) : new Color(0.8f, 0.6f, 0.22f));
                int price = ShopManager.instance != null ? ShopManager.instance.GetSellPrice(item) : item.product.basePrice;
                ui.SetInfo(item.DisplayName + (outOfTime ? "   out of time.  " : "   ") + "Now sells for " + ShopManager.FormatMoney(price));
            }

            // the specks that were scrubbed melt away, the rest stays on the model as a tint
            if (spotless)
                for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
                {
                    foreach (DirtLayer layer in layers) layer.FadeAll(t);
                    yield return null;
                }

            // grime skins go first: the new tint would otherwise land on them too and bring the dirt back
            foreach (DirtLayer layer in layers) layer.Dispose();
            layers.Clear();
            item.ApplyLook(model);
        }
        else
        {
            audioOut.Play(settings.failed);
            if (ui != null)
            {
                ui.Stamp(outOfTime ? "OUT OF TIME" : "NOT CLEANED", new Color(0.6f, 0.18f, 0.12f));
                ui.SetInfo(item.DisplayName + "   nothing came off, bring it back any time");
            }
        }

        yield return new WaitForSeconds(1.6f);
        yield return new WaitWhile(() => Keyboard.current != null && (Keyboard.current.aKey.isPressed || Keyboard.current.dKey.isPressed));
        End();
    }

    private void End()
    {
        foreach (DirtLayer layer in layers) layer.Dispose();
        layers.Clear();
        if (turntable != null) Destroy(turntable.gameObject);
        model = null;
        if (ui != null) ui.Hide();
        foreach (ParticleSystem ps in new[] { crumbs, dust, drops, foam, mist })
            if (ps != null) ps.Clear();

        view.Exit();

        // back in the player's hands, cleaned or not
        if (PlayerCarry.instance != null && item.IsValid && !PlayerCarry.instance.TryAdd(item))
            PickupItem.Spawn(item, (itemPoint != null ? itemPoint : transform).position + Vector3.up * 0.05f, Quaternion.identity);
        item = ShopItem.None;
    }

    private void OnDisable()
    {
        if (playing || view.IsActive)
        {
            playing = false;
            End();
        }
    }

    // ---------- what comes off ----------

    // what flies off under the tool: dry crust breaks into crumbs that fall to the mat, dry dust puffs up,
    // soaked grime foams up the colour of the dirt in it
    private void Debris(DirtLayer.Result done, Vector3 point, Vector3 normal, Vector3 along, float size, Color dirt)
    {
        var emit = new ParticleSystem.EmitParams();
        int n = Count(done.crumbs * 30f, 5);
        if (crumbs != null)
            for (int i = 0; i < n; i++)
            {
                emit.position = point + normal * 0.004f + Vector3.ProjectOnPlane(Random.insideUnitSphere, normal) * size * 0.5f;
                emit.velocity = normal * Random.Range(0.12f, 0.4f) + along * Random.Range(0.1f, 0.5f) + Random.insideUnitSphere * 0.12f;
                emit.startSize = Random.Range(0.0016f, 0.0042f);
                Color c = dirt * Random.Range(1.15f, 1.55f);
                c.a = 1f;
                emit.startColor = c;
                emit.startLifetime = Random.Range(2.6f, 4f);
                emit.rotation = Random.Range(0f, 360f);
                crumbs.Emit(emit, 1);
            }

        // a faint haze of dust off the rag, that hangs a moment and settles
        n = Count(done.dust * 10f, 2);
        if (dust != null)
            for (int i = 0; i < n; i++)
            {
                emit.position = point + normal * 0.006f + Vector3.ProjectOnPlane(Random.insideUnitSphere, normal) * size * 0.6f;
                emit.velocity = normal * Random.Range(0.01f, 0.04f) + along * Random.Range(0.02f, 0.08f) + Random.insideUnitSphere * 0.015f;
                emit.startSize = Random.Range(0.006f, 0.014f);
                Color c = Color.Lerp(dirt, new Color(0.78f, 0.75f, 0.7f), 0.45f);
                c.a = 0.14f;
                emit.startColor = c;
                emit.startLifetime = Random.Range(0.8f, 1.4f);
                emit.rotation = Random.Range(0f, 360f);
                dust.Emit(emit, 1);
            }

        // suds only where something churns soaked grime (the brush); a rag soaks it up
        n = Count(done.mud * 30f, 4);
        if (foam != null)
            for (int i = 0; i < n; i++)
            {
                emit.position = point + normal * 0.004f + Vector3.ProjectOnPlane(Random.insideUnitSphere, normal) * size * 0.45f;
                emit.velocity = normal * Random.Range(0.01f, 0.05f) + Random.insideUnitSphere * 0.02f;
                emit.startSize = Random.Range(0.003f, 0.009f);
                // dirty suds: off-white, browner the more mud is in them, never as dark as the mud itself
                Color c = Color.Lerp(new Color(0.95f, 0.93f, 0.88f), Color.Lerp(dirt, Color.white, 0.45f), Mathf.Clamp01(0.2f + done.mud * 2f));
                c.a = 0.75f;
                emit.startColor = c;
                emit.startLifetime = Random.Range(0.5f, 1.1f);
                emit.rotation = 0f;
                foam.Emit(emit, 1);
            }
    }

    // muddy water off the item's lowest edges, falling to the mat
    private void Drops(IReadOnlyList<Vector3> where, Color dirt)
    {
        if (drops == null) return;
        var emit = new ParticleSystem.EmitParams();
        Color c = Color.Lerp(dirt * 0.9f, new Color(0.4f, 0.37f, 0.33f), 0.35f);
        c.a = 0.9f;
        for (int i = 0; i < where.Count; i++)
        {
            if (Random.value > 0.5f) continue;
            emit.position = where[i] + Vector3.down * 0.003f;
            emit.velocity = Vector3.down * Random.Range(0.02f, 0.12f);
            emit.startSize = Random.Range(0.0025f, 0.0045f);
            emit.startColor = c;
            emit.startLifetime = Random.Range(1.6f, 2.4f);
            drops.Emit(emit, 1);
        }
    }

    // a fractional count: 2.3 gives 2, and 3 three times in ten
    private static int Count(float x, int max)
    {
        if (x <= 0f) return 0;
        int k = (int)x;
        if (Random.value < x - k) k++;
        return Mathf.Min(k, max);
    }

    // ---------- helpers ----------

    private static Bounds Bounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.1f);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    // the beads of water off a spritz: small, fall a little, gone in under a second
    private ParticleSystem MakeMist()
    {
        Material m = settings != null ? (settings.mistMaterial != null ? settings.mistMaterial : settings.foamMaterial) : null;
        if (m == null) return null;

        GameObject go = new GameObject("Mist");
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 1f;
        main.gravityModifier = 0.35f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 600;
        main.startColor = new Color(0.82f, 0.9f, 0.95f, 0.55f);
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = m;
        return ps;
    }

    // soap bubbles where soaked grime is scrubbed. Only made when there is a material for them
    private ParticleSystem MakeFoam()
    {
        if (settings == null || settings.foamMaterial == null) return null;

        GameObject go = new GameObject("Foam");
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.06f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.013f);
        main.gravityModifier = -0.01f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 400;
        main.startColor = new Color(1f, 1f, 1f, 0.85f);

        var emission = ps.emission;
        emission.rateOverTime = 0f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.008f;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = settings.foamMaterial;
        return ps;
    }

    // crumbs, dust and drops: their own little textures made here, on copies of the foam material
    // (an unlit particle shader that is sure to be in the build)
    private void MakeDebris()
    {
        if (settings == null || settings.foamMaterial == null) return;

        // the mat the crumbs and drops land on
        matPlane = new GameObject("MatPlane").transform;
        matPlane.SetParent(transform, false);
        matPlane.position = (itemPoint != null ? itemPoint : transform).position + Vector3.up * 0.002f;
        matPlane.rotation = Quaternion.identity;

        Material crumbMat = ParticleMaterial("Crumb", CrumbTexture());
        Material softMat = ParticleMaterial("Soft", SoftTexture());

        crumbs = Particles("Crumbs", crumbMat, 1f, 500, true, 1f, true);
        dust = Particles("Dust", softMat, 0.02f, 160, false, 2.2f, true);
        drops = Particles("Drops", softMat, 1f, 200, true, 1f, true);
        // the suds are soft little heaps and the spray fine drops of water, not soap-bubble rings
        if (foam != null) foam.GetComponent<ParticleSystemRenderer>().sharedMaterial = ParticleMaterial("Suds", SudsTexture());
        if (mist != null && settings.mistMaterial == null) mist.GetComponent<ParticleSystemRenderer>().sharedMaterial = softMat;
    }

    // a soft blob of foam, lit from above
    private static Texture2D SudsTexture()
    {
        const int S = 32;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Suds" };
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                float r2 = dx * dx + dy * dy;
                float a = Mathf.Clamp01((1f - r2) * 2.2f);
                float light = Mathf.Clamp01(0.78f + 0.22f * dy + 0.25f * Mathf.Clamp01(1f - ((dx + 0.3f) * (dx + 0.3f) + (dy - 0.35f) * (dy - 0.35f)) * 6f));
                byte v = (byte)(light * 255f);
                px[y * S + x] = new Color32(v, v, v, (byte)(a * 0.9f * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    private Material ParticleMaterial(string name, Texture2D tex)
    {
        Material m = new Material(settings.foamMaterial) { name = name };
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        m.mainTexture = tex;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
        made.Add(m);
        made.Add(tex);
        return m;
    }

    private ParticleSystem Particles(string name, Material m, float gravity, int max, bool landOnMat, float grow, bool fadeOut)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 1f;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = max;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        if (grow != 1f)
        {
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, grow));
        }
        if (fadeOut)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }
        if (landOnMat && matPlane != null)
        {
            // they land on the mat and stay there, a little bounce and done
            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.Planes;
            collision.SetPlane(0, matPlane);
            collision.bounce = 0.15f;
            collision.dampen = 0.75f;
            collision.lifetimeLoss = 0f;
            collision.radiusScale = 0.4f;
        }
        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = m;
        return ps;
    }

    // a soft round dot: dust, drops of water
    private static Texture2D SoftTexture()
    {
        const int S = 32;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SoftDot" };
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                float r = Mathf.Clamp01(1f - (dx * dx + dy * dy));
                px[y * S + x] = new Color32(255, 255, 255, (byte)(r * r * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    // a ragged little lump with a lighter top and a darker underside: a crumb of dried dirt
    private static Texture2D CrumbTexture()
    {
        const int S = 24;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Crumb" };
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                float ang = Mathf.Atan2(dy, dx);
                float edge = 0.72f + 0.16f * Mathf.Sin(ang * 3f + 1.3f) + 0.08f * Mathf.Sin(ang * 7f + 0.4f);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01((edge - d) * 9f);
                float light = Mathf.Lerp(0.72f, 1.12f, (dy + 1f) * 0.5f) * (0.92f + 0.08f * Mathf.PerlinNoise(x * 0.5f, y * 0.5f));
                byte v = (byte)(Mathf.Clamp01(light / 1.12f) * 255f);
                px[y * S + x] = new Color32(v, v, v, (byte)(a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }
}
