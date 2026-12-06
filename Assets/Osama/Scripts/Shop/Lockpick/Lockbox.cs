using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// a locked strongbox from the night. Interact to kneel at the padlock:
// swing the pick with the mouse and listen, the pins click faster and higher near the sweet spot.
// hold left mouse (or space) to turn: at the sweet spot the pin sets, anywhere else the lock binds,
// the pick strains and finally snaps. Set every pin and the box opens and spills its loot
[AddComponentMenu("Shop/Minigames/Lockbox")]
public class Lockbox : MonoBehaviour, IInteractable, IInteractionPrompt
{
    [Header("Setup")]
    [Tooltip("Which kind of box this is: its name, how many pins, how hard the lock is and the loot inside. Can't be picked if empty")]
    [SerializeField] private LockboxSO box;
    [Tooltip("Shared lock picking settings: mouse feel, sounds, the pick models and how many picks the player starts with. Can't be picked if empty")]
    [SerializeField] private LockpickSettingsSO settings;

    [Header("Parts of the model (set up by the Tools > Shop builders)")]
    [Tooltip("The lid. Swings open on its local X axis (the hinge) when the lock opens")]
    [SerializeField] private Transform lid;
    [Tooltip("The padlock. Hidden once the lock opens")]
    [SerializeField] private Transform padlock;
    [Tooltip("The padlock's shackle (the U bar). Pops up when the last pin sets")]
    [SerializeField] private Transform shackle;
    [Tooltip("Where the pick and the tension wrench go in. The camera aims at it")]
    [SerializeField] private Transform keyhole;
    [Tooltip("The box's own camera, off until the player starts picking")]
    [SerializeField] private Camera viewCamera;
    [Tooltip("where loot lands. Empty = in front of the box")]
    [SerializeField] private Transform lootPoint;
    [Tooltip("empty = the LockpickUI in the scene")]
    [SerializeField] private LockpickUI ui;
    [Tooltip("the lantern the player holds up to the lock while picking. Made at runtime when empty: the boxes "
             + "sit outside, and at night (or with the lock turned from the sun) the padlock is too dark to see")]
    [SerializeField] private Light lantern;
    [Tooltip("Brightness of the lantern while picking. It flickers a little around this, like a flame")]
    [SerializeField, Min(0f)] private float lanternIntensity = 1.6f;
    private bool madeLantern;

    private readonly StationView view = new StationView();
    private StationAudio audioOut;

    private Transform pickPivot;
    private Transform wrenchPivot;
    private Quaternion pickBase;
    private Quaternion wrenchBase;

    private bool opened;
    private bool playing;
    private bool readyToOpen; // every pin is set, the box waits for the player to press E
    private int pinsSet;
    private float sweet;
    private float angle;
    private float turn;
    private float strain;
    private float tickTimer;
    private float cooldown;

    public bool IsOpened => opened;

    private void Start()
    {
        if (lantern == null && viewCamera != null)
        {
            // placed up and to the left of the eyes in Begin, like a lamp held in the other hand
            lantern = new GameObject("Lantern").AddComponent<Light>();
            lantern.transform.SetParent(transform, false);
            madeLantern = true;
            lantern.type = LightType.Point;
            lantern.range = 1.5f;
            lantern.color = new Color(1f, 0.78f, 0.52f);
            lantern.shadows = LightShadows.None;
        }
        if (lantern != null) lantern.enabled = false;
        if (viewCamera != null) viewCamera.enabled = false;
        if (ui == null) ui = FindFirstObjectByType<LockpickUI>(FindObjectsInactive.Include);
        if (settings != null) LockpickPouch.FillIfEmpty(settings.startingPicks);
        audioOut = new StationAudio(gameObject);
    }

    // ---------- interaction ----------

    public string GetPrompt()
    {
        if (playing) return null;
        string title = box != null ? box.DisplayName : "Locked box";
        if (opened) return title + "\nEmpty";
        if (LockpickPouch.Count <= 0) return title + "\nLocked. You have no lock picks";
        return title + "\n>Pick the lock (" + LockpickPouch.Count + " picks)";
    }

    public void Interact()
    {
        if (opened || playing || box == null || settings == null) return;
        if (LockpickPouch.Count <= 0) return;
        Begin();
    }

    // ---------- the game ----------

    private Vector3 Outward => viewCamera != null && keyhole != null
        ? (viewCamera.transform.position - keyhole.position).normalized
        : transform.forward;

    private void Begin()
    {
        if (viewCamera != null && keyhole != null) StationView.Aim(viewCamera, keyhole.position);
        view.Enter(viewCamera, false);
        if (lantern != null)
        {
            if (madeLantern && viewCamera != null)
                lantern.transform.position = viewCamera.transform.position + viewCamera.transform.up * 0.14f - viewCamera.transform.right * 0.18f;
            lantern.enabled = true;
        }

        MakeTools();

        pinsSet = 0;
        readyToOpen = false;
        angle = 0f;
        turn = 0f;
        strain = 0f;
        NewSweetSpot();
        playing = true;

        if (ui != null)
        {
            ui.Show("LOCKPICKING", box.DisplayName,
                "MOVE THE MOUSE AND LISTEN      HOLD LEFT MOUSE OR SPACE  TURN      ESC  STOP");
            ui.SetPins(box.pins, pinsSet);
            ui.SetPicks(LockpickPouch.Count);
            ui.SetStrain(0f);
        }
    }

    private void NewSweetSpot()
    {
        float edge = Mathf.Max(5f, settings.pickRange - box.sweetSpot - 6f);
        sweet = Random.Range(-edge, edge);
    }

    // the pick and the tension wrench sit in the keyhole, turned so their long side points at the player
    private void MakeTools()
    {
        if (keyhole == null) return;
        Vector3 outward = Outward;

        pickPivot = new GameObject("PickPivot").transform;
        pickPivot.SetPositionAndRotation(keyhole.position, Quaternion.identity);
        pickPivot.SetParent(transform, true);
        if (settings.pickModel != null)
        {
            GameObject pick = Instantiate(settings.pickModel, pickPivot);
            Point(pick.transform, pickPivot, outward);
        }
        pickBase = pickPivot.rotation;

        wrenchPivot = new GameObject("WrenchPivot").transform;
        wrenchPivot.SetPositionAndRotation(keyhole.position - Vector3.up * 0.004f, Quaternion.identity);
        wrenchPivot.SetParent(transform, true);
        if (settings.wrenchModel != null)
        {
            GameObject wrench = Instantiate(settings.wrenchModel, wrenchPivot);
            Point(wrench.transform, wrenchPivot, (Vector3.down * 0.85f + outward * 0.35f).normalized);
        }
        wrenchBase = wrenchPivot.rotation;
    }

    // turns a model so the bulk of it (from its origin to its middle) points along a direction,
    // whatever axis it was exported with
    private static void Point(Transform model, Transform pivot, Vector3 direction)
    {
        model.localPosition = Vector3.zero;
        model.localRotation = Quaternion.identity;
        foreach (Collider c in model.GetComponentsInChildren<Collider>()) c.enabled = false;

        Renderer[] rs = model.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);

        Vector3 bulk = b.center - pivot.position;
        if (bulk.sqrMagnitude < 1e-8f) return;
        // exactly opposite has no unique shortest turn, so spin about the vertical instead of tumbling
        Quaternion turn = Vector3.Dot(bulk.normalized, direction) < -0.999f
            ? Quaternion.AngleAxis(180f, Vector3.up)
            : Quaternion.FromToRotation(bulk.normalized, direction);
        model.rotation = turn * model.rotation;
    }

    private void Update()
    {
        if (!playing) return;
        // a flame, not a bulb: it breathes a little
        if (lantern != null) lantern.intensity = lanternIntensity * (0.9f + 0.1f * Mathf.PerlinNoise(Time.time * 3.1f, 0.37f));
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        if (kb.escapeKey.wasPressedThisFrame)
        {
            Stop();
            return;
        }

        // the lock is beaten: the player opens the lid with E
        if (readyToOpen)
        {
            if (kb.eKey.wasPressedThisFrame)
            {
                readyToOpen = false;
                StartCoroutine(Open());
            }
            return;
        }

        float dt = Time.deltaTime;
        if (cooldown > 0f)
        {
            cooldown -= dt;
            return;
        }

        bool tension = mouse.leftButton.isPressed || kb.spaceKey.isPressed;
        float before = angle;
        if (!tension) angle = Mathf.Clamp(angle + mouse.delta.ReadValue().x * settings.mouseSensitivity, -settings.pickRange, settings.pickRange);

        float distance = Mathf.Abs(angle - sweet);

        // listening: the pins answer the pick
        if (!tension && Mathf.Abs(angle - before) > 0.05f)
        {
            float close = 1f - Mathf.Clamp01(distance / settings.hearingRange);
            tickTimer -= dt;
            if (tickTimer <= 0f)
            {
                audioOut.Play(settings.tick, Mathf.Lerp(0.25f, 0.9f, close), Mathf.Lerp(settings.tickPitch.x, settings.tickPitch.y, close));
                tickTimer = Mathf.Lerp(settings.tickInterval.y, settings.tickInterval.x, close);
            }
        }

        // turning: as far as the pick's position allows
        float allowed = distance <= box.sweetSpot ? 1f : 1f - Mathf.Clamp01((distance - box.sweetSpot) / settings.give);
        if (tension)
        {
            turn = Mathf.MoveTowards(turn, allowed, settings.turnSpeed * dt);
            bool binding = allowed < 0.999f && turn >= allowed - 0.02f;
            if (binding) strain += dt / box.strainSeconds;
            else strain = Mathf.Max(0f, strain - dt * 0.5f);
            audioOut.SetLoop(settings.strainLoop, binding ? 0.25f + strain * 0.75f : 0f);

            if (!binding && turn >= 0.98f)
            {
                PinSet();
                return;
            }
            if (strain >= 1f)
            {
                Snap();
                return;
            }
        }
        else
        {
            turn = Mathf.MoveTowards(turn, 0f, settings.springBack * dt);
            strain = Mathf.Max(0f, strain - dt * 0.5f);
            audioOut.SetLoop(settings.strainLoop, 0f);
        }

        Pose(tension ? strain : 0f);
        if (ui != null) ui.SetStrain(strain);
    }

    private void Pose(float shake)
    {
        Vector3 outward = Outward;
        float jitter = shake > 0f ? Random.Range(-1f, 1f) * shake * 3f : 0f;
        if (pickPivot != null) pickPivot.rotation = Quaternion.AngleAxis(angle + jitter + turn * 25f, outward) * pickBase;
        if (wrenchPivot != null) wrenchPivot.rotation = Quaternion.AngleAxis(turn * 35f, outward) * wrenchBase;
    }

    private void PinSet()
    {
        pinsSet++;
        audioOut.Play(settings.pinSet);
        audioOut.SetLoop(settings.strainLoop, 0f);
        turn = 0f;
        strain = 0f;
        cooldown = 0.35f;
        if (ui != null)
        {
            ui.SetPins(box.pins, pinsSet);
            ui.SetStrain(0f);
        }

        if (pinsSet >= box.pins)
        {
            readyToOpen = true;
            Pose(0f);
            if (ui != null) ui.SetHint("ALL PINS SET      E  OPEN THE LID      ESC  STOP");
            return;
        }
        NewSweetSpot();
    }

    private void Snap()
    {
        audioOut.Play(settings.snap);
        audioOut.StopLoop();
        LockpickPouch.TryUse();
        strain = 0f;
        turn = 0f;
        cooldown = 0.6f;
        Pose(0f);

        if (ui != null)
        {
            ui.SetPicks(LockpickPouch.Count);
            ui.SetStrain(0f);
            ui.Stamp("SNAP", new Color(0.62f, 0.18f, 0.1f));
        }

        if (LockpickPouch.Count <= 0) StartCoroutine(OutOfPicks());
    }

    private IEnumerator OutOfPicks()
    {
        playing = false;
        yield return new WaitForSeconds(1.2f);
        Stop();
    }

    private IEnumerator Open()
    {
        playing = false;
        audioOut.StopLoop();
        audioOut.Play(settings.unlock);
        if (ui != null) ui.Stamp("OPEN", new Color(0.78f, 0.6f, 0.25f));

        // shackle pops, the padlock drops away
        Vector3 shackleStart = shackle != null ? shackle.localPosition : Vector3.zero;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.18f)
        {
            if (shackle != null) shackle.localPosition = shackleStart + shackle.parent.InverseTransformDirection(Vector3.up) * 0.018f * t;
            yield return null;
        }
        yield return new WaitForSeconds(0.25f);
        ClearTools();
        if (padlock != null) padlock.gameObject.SetActive(false);

        // step back from the padlock so the lid and the loot are in view
        if (viewCamera != null)
        {
            Vector3 center = transform.position + Vector3.up * 0.25f;
            Vector3 back = Outward;
            back.y = 0f;
            back = back.sqrMagnitude > 0.01f ? back.normalized : -transform.forward;
            Vector3 fromPos = viewCamera.transform.position;
            Quaternion fromRot = viewCamera.transform.rotation;
            Vector3 toPos = center + back * 1.7f + Vector3.up * 1.15f;
            Quaternion toRot = Quaternion.LookRotation(center + back * 0.5f - toPos, Vector3.up);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
            {
                float k = t * t * (3f - 2f * t);
                viewCamera.transform.SetPositionAndRotation(Vector3.Lerp(fromPos, toPos, k), Quaternion.Slerp(fromRot, toRot, k));
                yield return null;
            }
        }

        // lid swings up on its hinge
        audioOut.Play(settings.lidOpen);
        if (lid != null)
        {
            float sign = LidOpensPositive() ? 1f : -1f;
            Quaternion closed = lid.localRotation;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.9f)
            {
                float k = 1f - (1f - t) * (1f - t);
                lid.localRotation = closed * Quaternion.AngleAxis(sign * 105f * k, Vector3.right);
                yield return null;
            }
        }

        opened = true;
        SpillLoot();
        yield return new WaitForSeconds(1.4f);
        Stop();
    }

    // the hinge axis is the lid's local X. Whichever way lifts the front edge is open
    private bool LidOpensPositive()
    {
        Renderer r = lid.GetComponentInChildren<Renderer>();
        if (r == null) return false;
        Vector3 local = lid.InverseTransformPoint(r.bounds.center);
        Vector3 plus = Quaternion.AngleAxis(60f, Vector3.right) * local;
        Vector3 minus = Quaternion.AngleAxis(-60f, Vector3.right) * local;
        return lid.TransformPoint(plus).y > lid.TransformPoint(minus).y;
    }

    private void SpillLoot()
    {
        if (box.loot == null) return;
        List<ShopItem> loot = box.loot.Roll();
        if (loot.Count == 0) return;

        Vector3 front = Outward;
        front.y = 0f;
        if (front.sqrMagnitude < 0.01f) front = transform.forward;
        front.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, front);
        Vector3 origin = lootPoint != null ? new Vector3(lootPoint.position.x, transform.position.y, lootPoint.position.z) : transform.position;
        origin += front * 0.6f;

        for (int i = 0; i < loot.Count; i++)
        {
            float offset = (i - (loot.Count - 1) * 0.5f) * 0.32f;
            Vector3 pos = origin + side * offset + Vector3.up * 0.02f;
            PickupItem.Spawn(loot[i], pos, Quaternion.LookRotation(-front) * Quaternion.Euler(0f, Random.Range(-25f, 25f), 0f));
        }
    }

    private void Stop()
    {
        playing = false;
        if (lantern != null) lantern.enabled = false;
        audioOut.StopLoop();
        ClearTools();
        if (ui != null) ui.Hide();
        view.Exit();
    }

    private void ClearTools()
    {
        if (pickPivot != null) Destroy(pickPivot.gameObject);
        if (wrenchPivot != null) Destroy(wrenchPivot.gameObject);
        pickPivot = null;
        wrenchPivot = null;
    }

    private void OnDisable()
    {
        if (view.IsActive) Stop();
    }
}
