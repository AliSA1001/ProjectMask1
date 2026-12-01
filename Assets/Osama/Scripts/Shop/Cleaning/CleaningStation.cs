using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// the cleaning bench. Walk up holding a dirty item, press interact: the item goes on the mat, the view
// drops to the bench and you scrub the grime off with the mouse before time runs out.
// clean enough = the item moves one step up its condition chain (Filthy > Dirty > Clean > Pristine)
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

    private ShopItem item;
    private CleaningSettingsSO.Grade grade;
    private Transform turntable;
    private GameObject model;
    private float timeLeft;
    private int tool;
    private bool playing;
    private bool hasLast;
    private DirtLayer lastLayer;
    private Vector2 lastUv;
    private Vector2 lastMouse;

    public bool IsBusy => view.IsActive;

    private void Start()
    {
        if (viewCamera != null) viewCamera.enabled = false;
        if (ui == null) ui = FindFirstObjectByType<CleaningUI>(FindObjectsInactive.Include);
        audioOut = new StationAudio(gameObject);
        foam = MakeFoam();
    }

    // ---------- interaction ----------

    public string GetPrompt()
    {
        if (IsBusy) return null;
        PlayerCarry carry = PlayerCarry.instance;
        if (carry == null || !carry.HasSelected) return "Cleaning bench\nBring something dirty";

        ShopItem held = carry.Selected;
        ConditionSO condition = held.condition;
        if (condition == null || !condition.CanBeCleaned) return "Cleaning bench\n" + held.DisplayName + " is already spotless";
        if (settings == null || settings.GradeFor(condition) == null) return "Cleaning bench\nNo cleaning settings for " + condition.DisplayName;

        return "Cleaning bench\n>Clean " + held.DisplayName + " (" + condition.DisplayName + " to " + condition.cleansInto.DisplayName + ")";
    }

    public void Interact()
    {
        if (IsBusy || settings == null) return;
        PlayerCarry carry = PlayerCarry.instance;
        if (carry == null || !carry.HasSelected) return;

        ShopItem held = carry.Selected;
        CleaningSettingsSO.Grade g = held.condition != null ? settings.GradeFor(held.condition) : null;
        if (g == null || !held.condition.CanBeCleaned) return;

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
            item.condition.ApplyTo(model);
        }

        int seed = Random.Range(1, 9999);
        if (model != null)
        {
            foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>())
            {
                DirtLayer layer = DirtLayer.Create(mf, settings, grade, seed++);
                if (layer != null) layers.Add(layer);
            }
        }
        if (layers.Count == 0) Debug.LogWarning("Cleaning: no readable mesh on " + item.DisplayName + ", turn on Read/Write in its model import settings");

        view.Enter(viewCamera, true);
        if (viewCamera != null && model != null) StationView.Frame(viewCamera, Bounds(model), 0.62f);
        Cursor.visible = false;

        tool = 0;
        timeLeft = grade.seconds;
        hasLast = false;
        playing = true;

        if (ui != null)
        {
            ui.Show("CLEANING BENCH",
                item.DisplayName + "   " + item.condition.DisplayName + "  >  " + item.condition.cleansInto.DisplayName,
                "HOLD LEFT MOUSE  SCRUB      A / D  OR  RIGHT MOUSE  TURN      1 2  TOOLS      ESC  STOP");
            ui.SetTools(settings.tools, tool);
            ui.SetProgress(0f, settings.cleanEnough);
            ui.SetTimer(timeLeft, grade.seconds);
        }
    }

    private void Update()
    {
        if (!playing) return;

        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        if (kb.escapeKey.wasPressedThisFrame)
        {
            StartCoroutine(Finish(false, "STOPPED"));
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
            if (tool != before && ui != null) ui.SetTools(settings.tools, tool);
        }

        // turn the item: A/D, or drag with the right button
        Vector2 mousePos = mouse.position.ReadValue();
        float turn = 0f;
        if (kb.aKey.isPressed) turn += 1f;
        if (kb.dKey.isPressed) turn -= 1f;
        if (mouse.rightButton.isPressed) turn -= (mousePos.x - lastMouse.x) * 0.02f * 60f;
        if (turntable != null) turntable.Rotate(Vector3.up, turn * settings.turnSpeed * Time.deltaTime, Space.World);

        bool scrubbing = mouse.leftButton.isPressed && !mouse.rightButton.isPressed;
        float moved = (mousePos - lastMouse).magnitude;
        lastMouse = mousePos;

        float removed = scrubbing ? Scrub(mousePos) : 0f;
        if (!scrubbing) hasLast = false;

        foreach (DirtLayer layer in layers) layer.Upload();

        audioOut.SetLoop(settings.scrubLoop, scrubbing && removed > 0f ? Mathf.Clamp01(0.35f + moved * 0.02f) : 0f);
        if (ui != null) ui.MoveCursor(mousePos, true, scrubbing);

        float progress = Progress();
        timeLeft -= Time.deltaTime;
        if (ui != null)
        {
            ui.SetProgress(progress, settings.cleanEnough);
            ui.SetTimer(timeLeft, grade.seconds);
        }

        if (progress >= settings.cleanEnough) StartCoroutine(Finish(true, item.condition.cleansInto.DisplayName.ToUpperInvariant()));
        else if (timeLeft <= 0f) StartCoroutine(Finish(false, "OUT OF TIME"));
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
        Vector2 uv = best.textureCoord;
        float removed = 0f;

        // stroke from the last point, unless it jumped to another part of the texture (a seam)
        if (hasLast && lastLayer == hitLayer && (uv - lastUv).magnitude < 0.12f)
        {
            int steps = Mathf.Clamp(Mathf.CeilToInt((uv - lastUv).magnitude / (t.radius * 0.35f)), 1, 24);
            for (int i = 1; i <= steps; i++)
                removed += hitLayer.Scrub(Vector2.Lerp(lastUv, uv, (float)i / steps), t.radius, strength / steps, t.hardness);
        }
        else
        {
            removed += hitLayer.Scrub(uv, t.radius, strength, t.hardness);
        }

        lastLayer = hitLayer;
        lastUv = uv;
        hasLast = true;

        if (removed > 0f && foam != null)
        {
            foam.transform.position = best.point + best.normal * 0.004f;
            foam.Emit(Random.Range(1, 3));
        }
        return removed;
    }

    private float Progress()
    {
        float initial = 0f, remaining = 0f;
        foreach (DirtLayer layer in layers)
        {
            initial += layer.Initial;
            remaining += layer.Remaining;
        }
        if (initial <= 0f) return 1f;
        return 1f - remaining / initial;
    }

    private IEnumerator Finish(bool cleaned, string word)
    {
        playing = false;
        audioOut.StopLoop();
        if (ui != null) ui.MoveCursor(Vector2.zero, false, false);

        if (cleaned)
        {
            item = item.WithCondition(item.condition.cleansInto);
            audioOut.Play(settings.finished);
            if (ui != null) ui.Stamp(word, new Color(0.3f, 0.5f, 0.27f));

            // the last specks melt away and the item takes its new look
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
            {
                foreach (DirtLayer layer in layers) layer.FadeAll(t);
                yield return null;
            }

            // grime skins go first: the new tint would otherwise land on them too and bring the dirt back
            foreach (DirtLayer layer in layers) layer.Dispose();
            layers.Clear();
            if (model != null && item.condition != null) item.condition.ApplyTo(model);
        }
        else
        {
            audioOut.Play(settings.failed);
            if (ui != null) ui.Stamp(word, new Color(0.6f, 0.18f, 0.12f));
        }

        yield return new WaitForSeconds(1.3f);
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
