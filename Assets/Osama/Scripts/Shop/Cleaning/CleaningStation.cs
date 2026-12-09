using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// the cleaning bench. Walk up holding a dirty item, press interact: the item goes on the mat, the view
// drops to the bench and you scrub the grime off with the mouse before time runs out.
// bring it back for another go until it is spotless. Whatever came off counts, in steps of 10%: every 10% adds 10% to the price,
// so 30% sells for x1.3 and a spotless item for double (ShopSettings.cleanBonus).
// Dry grime fights back; spray water on it first (tool 3) and it comes off about four times faster
public class CleaningStation : MonoBehaviour, IInteractable, IInteractionPrompt
{
    [SerializeField] private CleaningSettingsSO settings;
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
    private float nextSpray;
    private float nextDrip;
    private float nextLookCheck;
    private bool otherSideHint;
    private bool helpOpen;
    private const string HelpSeen = "MaskShop.Help.CleaningBench";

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

        if (item.product.displayPrefab != null)
        {
            model = Instantiate(item.product.displayPrefab, turntable);
            foreach (Collider c in model.GetComponentsInChildren<Collider>()) c.enabled = false;
            item.ApplyLook(model);
        }

        int seed = Random.Range(1, 9999);
        if (model != null)
        {
            foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>())
            {
                DirtLayer layer = DirtLayer.Create(mf, settings, grade, seed++);
                if (layer == null) continue;
                layer.SetWater(settings.dryScrub, settings.wetScrub);
                layers.Add(layer);
            }
        }
        if (layers.Count == 0) Debug.LogWarning("Cleaning: no readable mesh on " + item.DisplayName + ", turn on Read/Write in its model import settings");

        view.Enter(viewCamera, true);
        if (viewCamera != null && model != null) StationView.Frame(viewCamera, Bounds(model), 0.62f);
        Cursor.visible = false;
        TrimUnreachable();
        if (item.cleaned > 0) foreach (DirtLayer layer in layers) layer.Thin(item.cleaned / 100f * settings.cleanEnough);

        tool = 0;
        lastPercent = item.cleaned;
        lastMouse = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        otherSideHint = false;
        // the first time at the bench: what the tools are for. H brings it back any time
        nextLookCheck = 0f;
        timeLeft = grade.seconds;
        hasLast = false;
        playing = true;

        if (ui != null)
        {
            ui.Show("CLEANING BENCH",
                item.DisplayName + "   " + item.Condition.DisplayName + "      spotless sells for x" + Mult(100)
                + (HasSpray ? "\nWet it with the spray first: soaked grime comes off far quicker" : ""),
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
        if (!playing) return;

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
        float moved = (mousePos - lastMouse).magnitude;
        lastMouse = mousePos;

        float removed = scrubbing ? Scrub(mousePos) : 0f;
        if (!scrubbing) hasLast = false;
        if (spraying && Time.time >= nextSpray)
        {
            nextSpray = Time.time + 1f / Mathf.Max(1f, settings.sprayRate);
            Spray(mousePos);
        }

        bool anyWet = false;
        foreach (DirtLayer layer in layers)
        {
            layer.Dry(Time.deltaTime, settings.drySeconds);
            layer.Upload();
            anyWet |= layer.IsWet;
        }
        // a soaked item drips now and then
        if (anyWet && Time.time >= nextDrip)
        {
            nextDrip = Time.time + Random.Range(1.2f, 2.6f);
            Sfx.Play(Sfx.Pick(settings.dripSounds), 0.35f, Random.Range(0.9f, 1.1f));
        }

        // each tool its own sound, quiet enough to listen to for half a minute
        AudioClip loop = held != null && held.loop != null ? held.loop : settings.scrubLoop;
        float loopVolume = held != null ? held.loopVolume : 0.45f;
        audioOut.SetLoop(loop, scrubbing && removed > 0f ? loopVolume * Mathf.Clamp01(0.55f + moved * 0.015f) : 0f);
        audioOut.SetSecondLoop(settings.turnLoop, Mathf.Clamp01(Mathf.Abs(turn + drag / Mathf.Max(Time.deltaTime, 1e-4f))) * 0.22f);
        bool spray = held != null && held.sprays;
        if (ui != null)
        {
            // the bottle is held back from the item; the ring shows where the spray lands. For the brush and the
            // rag the ring is the patch they work on
            ui.MoveCursor(mousePos, true, pressing, spray ? NozzleOffset : Vector2.zero);
            float reach = spray ? settings.sprayRadius : (held != null ? ToolSize(held) : 0.025f);
            ui.SetFootprint(mousePos, FootprintPixels(mousePos, reach, out bool onItem), onItem);
        }

        // all that is left is round the back: say so
        if (Time.time >= nextLookCheck)
        {
            nextLookCheck = Time.time + 0.4f;
            bool wantHint = RestIsOutOfSight();
            if (wantHint != otherSideHint && ui != null)
                ui.SetHint(wantHint ? "THE REST OF THE DIRT IS ON THE OTHER SIDE      A / D  TURN IT" : DefaultHint);
            otherSideHint = wantHint;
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

    private string DefaultHint => "HOLD LEFT MOUSE  USE THE TOOL      A / D  TURN      "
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

        const int Angles = 10, Grid = 56;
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

    // casts the mouse onto the grime skins and scrubs along the path since last frame, so fast strokes leave no gaps
    private float Scrub(Vector2 mousePos)
    {
        Camera cam = viewCamera != null ? viewCamera : Camera.main;
        if (cam == null || settings.tools == null || settings.tools.Length == 0) return 0f;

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

        if (hitLayer == null)
        {
            hasLast = false;
            return 0f;
        }

        CleaningSettingsSO.Tool t = settings.tools[Mathf.Clamp(tool, 0, settings.tools.Length - 1)];
        float strength = t.strength * Time.deltaTime;
        float size = ToolSize(t);
        Vector3 point = best.point;
        float removed = 0f;

        // stroke from the last point, so a quick swipe leaves no gaps. The last point turns with the item
        Transform skin = hitLayer.gameObject.transform;
        if (hasLast && lastLayer == hitLayer)
        {
            Vector3 from = skin.TransformPoint(lastLocal);
            float dist = Vector3.Distance(from, point);
            if (dist < size * 8f)
            {
                int steps = Mathf.Clamp(Mathf.CeilToInt(dist / (size * 0.35f)), 1, 24);
                for (int i = 1; i <= steps; i++)
                    removed += ScrubAll(Vector3.Lerp(from, point, (float)i / steps), size, strength / steps, t.hardness);
            }
            else removed += ScrubAll(point, size, strength, t.hardness);
        }
        else
        {
            removed += ScrubAll(point, size, strength, t.hardness);
        }

        lastLayer = hitLayer;
        lastLocal = skin.InverseTransformPoint(point);
        hasLast = true;

        if (removed > 0f && foam != null)
        {
            foam.transform.position = best.point + best.normal * 0.004f;
            foam.Emit(Random.Range(1, 3));
        }
        return removed;
    }

    // a tool works on every grime skin it reaches (a lid sitting on a jar is its own skin)
    private float ScrubAll(Vector3 point, float size, float strength, float hardness)
    {
        float removed = 0f;
        CleaningSettingsSO.Tool t = CurrentTool;
        foreach (DirtLayer layer in layers) removed += layer.ScrubAt(point, size, strength, hardness, t != null ? t.onCrust : 1f);
        return removed;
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
        return 1f - remaining / initial;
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

    // ---------- helpers ----------

    private static Bounds Bounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.1f);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    // soap bubbles where the tool works. Only made when there is a material for them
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
}
