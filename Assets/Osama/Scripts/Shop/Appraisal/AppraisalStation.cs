using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// the appraiser's desk. Put an item on the velvet, sweep the lens over it to find the small marks,
// compare the maker's stamp with the reference card, then call it GENUINE or FAKE.
// right call on a real piece = Certified (sells for more). Right call on a forgery = a bounty now.
// wrong call = Doubtful (sells for less).
// The right mouse button tilts the item: a stamp only reads clearly when the desk lamp's light glances off it
// (the marks are drawn with Osama/Shop/Hallmark). While the lens is out everything around it goes a little soft
[AddComponentMenu("Shop/Minigames/Appraisal Station")]
public class AppraisalStation : MonoBehaviour, IInteractable, IInteractionPrompt
{
    [Header("Setup")]
    [Tooltip("The appraisal settings asset: the marks, the lens zoom, what a verdict does to the price, and the sounds. The desk does nothing if empty")]
    [SerializeField] private AppraisalSettingsSO settings;
    [Header("Parts (set up by the Tools > Shop builders)")]
    [Tooltip("Where the item sits on the velvet. Empty = this object")]
    [SerializeField] private Transform itemPoint;
    [Tooltip("The desk's own camera, off until the player starts inspecting")]
    [SerializeField] private Camera viewCamera;
    [Tooltip("renders the zoomed view inside the lens. Made at runtime when empty")]
    [SerializeField] private Camera lensCamera;
    [Tooltip("empty = the AppraisalUI in the scene")]
    [SerializeField] private AppraisalUI ui;
    [Header("Tuning")]
    [Tooltip("Degrees per second the item turns while inspecting, so marks on the sides come into view. 0 = it stands still, negative turns the other way")]
    [SerializeField] private float idleSpin = 0f;

    private class Mark
    {
        public GameObject go;
        public SpriteRenderer renderer;
        public Sprite sprite;
        public string name;
        public bool tell;
        public bool found;
    }

    // one mark to put on the item: its picture, whether it gives a forgery away, whether it is the maker's stamp
    private struct Pick
    {
        public Sprite sprite;
        public bool tell;
        public bool stamp;
        public Pick(Sprite sprite, bool tell, bool stamp) { this.sprite = sprite; this.tell = tell; this.stamp = stamp; }
    }

    private const string Keys = "      RMB  TILT      G  GENUINE      F  FAKE      ESC  PUT IT BACK";

    private readonly StationView view = new StationView();
    private readonly List<Mark> marks = new List<Mark>();
    private readonly List<Collider> tempColliders = new List<Collider>();
    private StationAudio audioOut;
    private RenderTexture lensTexture;

    private ShopItem item;
    private HallmarkSO hallmark;
    private GameObject model;
    private bool playing;
    // while searching the marks only show through the lens. After the call they show everywhere
    private bool marksHidden;
    private Vector2 lastLens;

    // tilting: the item turns about the middle of its bounds, from where it was set down
    private Light workLight;
    private Quaternion restRotation;
    private Vector3 restPosition, pivot;
    private Vector2 tilt, tiltGoal;
    private bool tilting;
    private Vector2 lensHeld;

    // the soft focus around the lens: a depth of field only the desk camera gets, the lens camera stays sharp
    private Volume focus;
    private DepthOfField focusBlur;
    private float focusAmount;
    private float itemDistance = 0.6f;

    private static readonly int HallmarkLightId = Shader.PropertyToID("_HallmarkLight");
    private static readonly int HallmarkLightColorId = Shader.PropertyToID("_HallmarkLightColor");

    public bool IsBusy => view.IsActive;

    // every verdict, for the day's books
    public static event System.Action<Appraisal> Judged;

    private void Start()
    {
        if (viewCamera != null) viewCamera.enabled = false;
        if (ui == null) ui = FindFirstObjectByType<AppraisalUI>(FindObjectsInactive.Include);
        if (ui != null) ui.OnVerdict += Verdict;
        audioOut = new StationAudio(gameObject);
    }

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += BeforeCamera;
    }

    // each camera gets the marks or not right before it draws: the lens sees them, the desk view does not
    private void BeforeCamera(ScriptableRenderContext context, Camera cam)
    {
        // URP reads the volumes right after this, camera by camera
        if (focus != null) focus.weight = cam == viewCamera ? 1f : 0f;
        if (marks.Count == 0) return;
        bool show = !marksHidden || cam == lensCamera;
        foreach (Mark m in marks)
            if (m.renderer != null) m.renderer.enabled = show;
    }

    private void OnDestroy()
    {
        if (ui != null) ui.OnVerdict -= Verdict;
        if (lensTexture != null) lensTexture.Release();
    }

    // ---------- interaction ----------

    public string GetPrompt()
    {
        if (IsBusy) return null;
        PlayerCarry carry = PlayerCarry.instance;
        if (carry == null || !carry.HasSelected) return "Appraisal desk\nBring something to inspect";
        ShopItem held = carry.Selected;
        if (!WorthChecking(held))
            return "Appraisal desk\nNobody forges " + (held.Rarity != null ? held.Rarity.DisplayName + " " : "") + "goods. Rare and up come here";
        if (held.IsAppraised) return "Appraisal desk\n" + held.DisplayName + " is already " + held.AppraisalLabel;
        return "Appraisal desk\n>Inspect " + held.DisplayName;
    }

    // only the rarities forgers bother with come to the desk: no checking every jar and tin
    private static bool WorthChecking(ShopItem item)
    {
        return item.IsValid && item.product.CanBeFake;
    }

    public void Interact()
    {
        if (IsBusy || settings == null) return;
        PlayerCarry carry = PlayerCarry.instance;
        if (carry == null || !carry.HasSelected || carry.Selected.IsAppraised || !WorthChecking(carry.Selected)) return;

        item = carry.TakeSelected();
        Begin();
    }

    // ---------- the game ----------

    private void Begin()
    {
        hallmark = item.product.hallmark != null ? item.product.hallmark : settings.defaultHallmark;

        Transform point = itemPoint != null ? itemPoint : transform;
        if (item.product.displayPrefab != null)
        {
            model = Instantiate(item.product.displayPrefab, point);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            // the front of the item (its -Z) faces the desk camera, so the marks land on the side you look at
            if (viewCamera != null)
            {
                Vector3 toCam = viewCamera.transform.position - point.position;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 1e-4f) model.transform.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
            }
            foreach (Collider c in model.GetComponentsInChildren<Collider>()) c.enabled = false;
            item.ApplyLook(model);
            restRotation = model.transform.rotation;
            restPosition = model.transform.position;
            pivot = Bounds(model).center;
        }
        tilt = tiltGoal = Vector2.zero;
        tilting = false;
        if (workLight == null) workLight = GetComponentInChildren<Light>(true);

        view.Enter(viewCamera, true);
        // a bit smaller than the bench: the reference card and the notes need room around it
        if (viewCamera != null && model != null) StationView.Frame(viewCamera, Bounds(model), 0.5f);
        Cursor.visible = false;

        PlaceMarks();
        marksHidden = settings.marksOnlyInLens;
        SetupLens();

        if (ui != null)
        {
            string rarity = item.Rarity != null
                ? "<color=#" + ColorUtility.ToHtmlStringRGB(Color.Lerp(item.Rarity.color, Color.black, 0.45f)) + ">" + item.Rarity.DisplayName + "</color>"
                : "";
            ui.Show("APPRAISAL", item.DisplayName + "   " + rarity, "");
            ui.ShowReference(hallmark);
            ui.ResetNotes(marks.Count);
            ui.SetButtons(true);
            UpdateHint();
        }

        playing = true;
    }

    // what the bar along the bottom says: how many marks are still hidden, then what to do once all are found
    private void UpdateHint()
    {
        if (ui == null) return;
        int found = 0;
        foreach (Mark m in marks) if (m.found) found++;
        if (marks.Count == 0 || found < marks.Count)
            ui.SetHint("FIND THE MARKS WITH THE LENS, CLICK ONE TO NOTE IT  " + found + "/" + marks.Count + Keys);
        else
            ui.SetHint("ALL FOUND.  DOES THE MAKER'S MARK MATCH THE CARD?      G  GENUINE      F  FAKE");
    }

    // what goes on the item: the maker's stamp (maybe a bad copy of it) and some details.
    // a forgery always carries at least one giveaway
    private List<Pick> ChooseMarks()
    {
        var list = new List<Pick>();
        int total = Mathf.Max(1, settings.marksPerItem);

        int tells = 0;
        if (item.fake) tells = Random.Range(1, Mathf.Max(1, settings.maxFakeTells) + 1);

        bool badHallmark = item.fake && hallmark != null && hallmark.fakes != null && hallmark.fakes.Length > 0
                           && Random.value < settings.fakeHallmarkChance;
        if (hallmark != null)
        {
            if (badHallmark) list.Add(new Pick(hallmark.fakes[Random.Range(0, hallmark.fakes.Length)], true, true));
            else list.Add(new Pick(hallmark.genuine, false, true));
            if (badHallmark) tells--;
        }

        while (list.Count < total)
        {
            bool tell = tells > 0 && settings.fakeTells != null && settings.fakeTells.Length > 0;
            Sprite[] pool = tell ? settings.fakeTells : settings.genuineDetails;
            if (pool == null || pool.Length == 0) break;
            list.Add(new Pick(Unused(pool, list), tell, false));
            if (tell) tells--;
        }

        // shuffle so the stamp is not always the first note
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        return list;
    }

    // a mark not on the item yet, so one piece never carries the same date letter twice.
    // Only repeats when the pool has run out
    private static Sprite Unused(Sprite[] pool, List<Pick> taken)
    {
        var free = new List<Sprite>();
        foreach (Sprite s in pool)
        {
            bool used = false;
            foreach (Pick p in taken) if (p.sprite == s) used = true;
            if (s != null && !used) free.Add(s);
        }
        return free.Count > 0 ? free[Random.Range(0, free.Count)] : pool[Random.Range(0, pool.Length)];
    }

    // marks go on the side of the item the camera sees, spread apart, flat on the surface
    private void PlaceMarks()
    {
        marks.Clear();
        if (model == null || viewCamera == null) return;

        foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            tempColliders.Add(mc);
        }

        Bounds b = Bounds(model);
        Rect rect = ScreenRect(b);
        float minGap = settings.markSize * 2.2f;

        foreach (var pick in ChooseMarks())
        {
            if (pick.sprite == null) continue;

            for (int attempt = 0; attempt < 140; attempt++)
            {
                Vector2 screen = new Vector2(Random.Range(rect.xMin, rect.xMax), Random.Range(rect.yMin, rect.yMax));
                Ray ray = viewCamera.ScreenPointToRay(screen);
                if (!RaycastModel(ray, out RaycastHit hit)) continue;
                if (Vector3.Dot(hit.normal, -ray.direction) < 0.55f) continue; // too steep to read
                // a stamp goes on a flat face, not across bullet tips or a curl. Round things (a vial, a crystal)
                // have none: after a good try anywhere readable will do
                if (attempt < 100 && !FlatAround(hit)) continue;

                bool crowded = false;
                foreach (Mark m in marks)
                    if (Vector3.Distance(m.go.transform.position, hit.point) < minGap) crowded = true;
                if (crowded) continue;

                GameObject markGo = MakeMark(pick.sprite, hit, ray);
                marks.Add(new Mark
                {
                    go = markGo,
                    renderer = markGo.GetComponent<SpriteRenderer>(),
                    sprite = pick.sprite,
                    name = settings.NameOf(pick.sprite, pick.stamp),
                    tell = pick.tell
                });
                break;
            }
        }

        foreach (Collider c in tempColliders) Destroy(c);
        tempColliders.Clear();
    }

    // the whole stamp has to fit on one flat bit: four rays around the spot must land on the same plane
    private bool FlatAround(RaycastHit hit)
    {
        float r = settings.markSize * 0.6f;
        Vector3 right = Vector3.ProjectOnPlane(viewCamera.transform.right, hit.normal).normalized;
        Vector3 up = Vector3.Cross(hit.normal, right);
        Vector3[] offsets = { right * r, -right * r, up * r, -up * r };
        foreach (Vector3 o in offsets)
        {
            Vector3 target = hit.point + o;
            Ray ray = new Ray(viewCamera.transform.position, (target - viewCamera.transform.position).normalized);
            if (!RaycastModel(ray, out RaycastHit h)) return false;
            if (Vector3.Dot(h.normal, hit.normal) < 0.94f) return false;
            if (Mathf.Abs(Vector3.Dot(h.point - hit.point, hit.normal)) > settings.markSize * 0.12f) return false;
        }
        return true;
    }

    private bool RaycastModel(Ray ray, out RaycastHit best)
    {
        best = default;
        float bestDist = float.MaxValue;
        bool any = false;
        foreach (Collider c in tempColliders)
        {
            if (c.Raycast(ray, out RaycastHit hit, 10f) && hit.distance < bestDist)
            {
                best = hit;
                bestDist = hit.distance;
                any = true;
            }
        }
        return any;
    }

    private GameObject MakeMark(Sprite sprite, RaycastHit hit, Ray ray)
    {
        GameObject go = new GameObject("Mark");
        go.transform.SetParent(model.transform, true);
        go.transform.position = hit.point + hit.normal * 0.0007f;
        // faces the viewer the right way round, so printed letters are not mirrored
        Vector3 up = Vector3.ProjectOnPlane(viewCamera.transform.up, hit.normal);
        if (up.sqrMagnitude < 0.001f) up = Vector3.ProjectOnPlane(Vector3.forward, hit.normal);
        go.transform.rotation = Quaternion.LookRotation(-hit.normal, up) * Quaternion.Euler(0f, 0f, Random.Range(-25f, 25f));

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (settings.markMaterial != null) sr.sharedMaterial = settings.markMaterial;
        float width = Mathf.Max(0.0001f, sprite.bounds.size.x);
        go.transform.localScale = Vector3.one * (settings.markSize / width) / Mathf.Max(0.0001f, model.transform.lossyScale.x);
        return go;
    }

    private void SetupLens()
    {
        if (viewCamera == null) return;
        if (lensTexture == null) lensTexture = new RenderTexture(512, 512, 24) { name = "Lens", antiAliasing = 4 };

        if (lensCamera == null)
        {
            lensCamera = new GameObject("LensCamera").AddComponent<Camera>();
            lensCamera.transform.SetParent(viewCamera.transform, false);
        }
        lensCamera.CopyFrom(viewCamera);
        // CopyFrom leaves out the URP part: without it the lens shows the lamp-lit desk washed out to white
        ViewCamera.MatchLook(lensCamera, viewCamera);
        lensCamera.targetTexture = lensTexture;
        lensCamera.fieldOfView = viewCamera.fieldOfView / settings.lensZoom;
        lensCamera.nearClipPlane = 0.01f;
        lensCamera.enabled = true;

        if (settings.focusBlur > 0f && focus == null)
        {
            GameObject go = new GameObject("Loupe Focus");
            go.transform.SetParent(transform, false);
            focus = go.AddComponent<Volume>();
            focus.isGlobal = true;
            focus.priority = 100f;
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Loupe Focus";
            focusBlur = profile.Add<DepthOfField>(true);
            focusBlur.mode.Override(DepthOfFieldMode.Gaussian);
            focusBlur.highQualitySampling.Override(true);
            focus.profile = profile;
            go.SetActive(false);
        }
        if (model != null) itemDistance = Mathf.Max(0.1f, Vector3.Distance(viewCamera.transform.position, pivot));
    }

    private void Update()
    {
        if (!playing) return;
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        if (kb.escapeKey.wasPressedThisFrame)
        {
            StartCoroutine(Finish(null)); // put back unchanged, nothing learned
            return;
        }
        if (kb.gKey.wasPressedThisFrame) { Verdict(false); return; }
        if (kb.fKey.wasPressedThisFrame) { Verdict(true); return; }

        if (model != null && idleSpin != 0f)
        {
            Quaternion spin = Quaternion.AngleAxis(idleSpin * Time.deltaTime, Vector3.up);
            restRotation = spin * restRotation;
            restPosition = pivot + spin * (restPosition - pivot);
        }

        Vector2 mousePos = mouse.position.ReadValue();

        // right mouse held: the mouse tilts the item and the lens waits where it was, then the pointer goes back to it
        if (mouse.rightButton.wasPressedThisFrame)
        {
            tilting = true;
            lensHeld = mousePos;
        }
        if (tilting)
        {
            tiltGoal += mouse.delta.ReadValue() * settings.tiltPerPixel;
            tiltGoal.x = Mathf.Clamp(tiltGoal.x, -settings.tiltLimit, settings.tiltLimit);
            tiltGoal.y = Mathf.Clamp(tiltGoal.y, -settings.tiltLimit, settings.tiltLimit);
            if (!mouse.rightButton.isPressed)
            {
                tilting = false;
                mouse.WarpCursorPosition(lensHeld);
            }
            mousePos = lensHeld;
        }
        Tilt();
        LightTheMarks();

        // the lens camera looks down the mouse ray, narrower, so its picture is the magnified spot.
        // its field of view is the slice of the screen the glass covers, divided by the zoom
        if (lensCamera != null && viewCamera != null)
        {
            Ray ray = viewCamera.ScreenPointToRay(mousePos);
            lensCamera.transform.rotation = Quaternion.LookRotation(ray.direction, viewCamera.transform.up);
            float glass = (ui != null ? ui.LensRadiusPixels * 2f : 300f) / Mathf.Max(1f, Screen.height);
            lensCamera.fieldOfView = Mathf.Max(0.5f, viewCamera.fieldOfView * glass / settings.lensZoom);
        }
        if (ui != null) ui.SetLens(lensTexture, mousePos, true);

        // the lens rim on the felt: quiet when it rests, a soft drag when it moves
        float lensSpeed = Time.deltaTime > 0f ? (mousePos - lastLens).magnitude / Time.deltaTime / Mathf.Max(1f, Screen.height) : 0f;
        lastLens = mousePos;
        audioOut.SetLoop(settings.lensSlide, Mathf.Clamp01(lensSpeed * 0.9f) * 0.45f);

        // the player has to spot a mark in the lens and click on it: that is the proof it was seen
        if (mouse.leftButton.wasPressedThisFrame) NoteMarkAt(mousePos);
    }

    // the item follows the tilt smoothly, turning about its own middle so it stays under the lens
    private void Tilt()
    {
        if (model == null || viewCamera == null) return;
        tilt = Vector2.Lerp(tilt, tiltGoal, 1f - Mathf.Exp(-12f * Time.deltaTime));
        Transform cam = viewCamera.transform;
        Quaternion turn = Quaternion.AngleAxis(tilt.x, cam.up) * Quaternion.AngleAxis(-tilt.y, cam.right);
        model.transform.SetPositionAndRotation(pivot + turn * (restPosition - pivot), turn * restRotation);
    }

    // the stamps need to know where the desk lamp is to catch its light
    private void LightTheMarks()
    {
        if (workLight == null || !workLight.isActiveAndEnabled)
        {
            Shader.SetGlobalVector(HallmarkLightId, Vector4.zero);
            return;
        }
        Vector3 at = workLight.transform.position;
        Shader.SetGlobalVector(HallmarkLightId, new Vector4(at.x, at.y, at.z, 1f));
        Color c = workLight.color.linear * Mathf.Max(0.6f, workLight.intensity);
        Shader.SetGlobalVector(HallmarkLightColorId, new Vector4(c.r, c.g, c.b, 1f));
    }

    // the soft focus fades in while the lens is out and away after the call
    private void LateUpdate()
    {
        float want = playing && settings != null ? settings.focusBlur : 0f;
        focusAmount = Mathf.MoveTowards(focusAmount, want, Time.deltaTime * 2.5f);
        if (focus == null) return;
        focus.gameObject.SetActive(focusAmount > 0.001f);
        if (focusAmount <= 0.001f) return;
        // starts just in front of the item and is full a little behind it: the whole desk goes soft, the room more
        focusBlur.gaussianStart.Override(Mathf.Lerp(40f, itemDistance * 0.3f, focusAmount));
        focusBlur.gaussianEnd.Override(Mathf.Lerp(60f, itemDistance * 1.5f, focusAmount));
        focusBlur.gaussianMaxRadius.Override(Mathf.Lerp(0.5f, 1.5f, focusAmount));
    }

    // notes the mark nearest the middle of the lens, if one is close enough
    private void NoteMarkAt(Vector2 mousePos)
    {
        float radius = (ui != null ? ui.LensRadiusPixels : 120f) * settings.noteRadius;
        int best = -1;
        float bestDistance = radius;
        for (int i = 0; i < marks.Count; i++)
        {
            Mark m = marks[i];
            if (m.found || m.go == null) continue;

            Vector3 screen = viewCamera.WorldToScreenPoint(m.go.transform.position);
            float distance = ((Vector2)screen - mousePos).magnitude;
            if (screen.z <= 0f || distance >= bestDistance) continue;
            best = i;
            bestDistance = distance;
        }

        if (best < 0) return; // nothing there, the click just misses

        Mark noted = marks[best];
        noted.found = true;
        audioOut.Play(settings.found, 0.8f);
        Sfx.Play(Sfx.Pick(settings.noteScribble), 0.55f, Random.Range(0.95f, 1.08f), 0.14f);
        bool all = true;
        foreach (Mark other in marks) if (!other.found) all = false;
        if (all) Sfx.Play(settings.allFound, 0.6f, 1f, 0.45f);
        if (ui != null) ui.RevealNote(best, noted.sprite, noted.name);
        UpdateHint();
    }

    private void Verdict(bool calledFake)
    {
        if (!playing) return;
        StartCoroutine(Finish(calledFake));
    }

    private IEnumerator Finish(bool? calledFake)
    {
        playing = false;
        audioOut.StopLoop();
        marksHidden = false; // the call is made: show where everything was
        if (ui != null)
        {
            ui.SetButtons(false);
            ui.SetLens(null, Vector2.zero, false);
            ui.SetHint("");
        }
        if (lensCamera != null) lensCamera.enabled = false;
        Cursor.visible = true;

        if (calledFake.HasValue)
        {
            bool right = calledFake.Value == item.fake;
            Appraisal result = right ? (item.fake ? Appraisal.Forgery : Appraisal.Certified) : Appraisal.Doubtful;

            // show the truth on every mark, found or not
            for (int i = 0; i < marks.Count; i++)
            {
                if (ui == null) break;
                ui.RevealNote(i, marks[i].sprite, marks[i].name);
                ui.JudgeNote(i, marks[i].tell);
            }

            int before = ShopManager.instance != null ? ShopManager.instance.GetSellPrice(item) : item.product.basePrice;
            item = item.WithAppraisal(result);
            Judged?.Invoke(result);

            if (result == Appraisal.Certified)
            {
                audioOut.Play(settings.stampGenuine);
                if (ui != null)
                {
                    ui.Stamp("CERTIFIED", new Color(0.27f, 0.47f, 0.24f));
                    ui.SetInfo(item.DisplayName + " is genuine.  Now sells for " + Money(item));
                }
            }
            else if (result == Appraisal.Forgery)
            {
                int bounty = Mathf.RoundToInt(before * settings.bountyFraction);
                if (ShopManager.instance != null && bounty > 0) ShopManager.instance.AddMoney(bounty);
                audioOut.Play(settings.stampFake);
                audioOut.Play(settings.coins, 0.8f);
                if (ui != null)
                {
                    ui.Stamp("FORGERY", new Color(0.63f, 0.16f, 0.1f));
                    ui.SetInfo("Caught it.  Bounty +" + ShopManager.FormatMoney(bounty) + ".  Sells as a replica for " + Money(item));
                }
            }
            else
            {
                audioOut.Play(settings.wrongCall);
                if (ui != null)
                {
                    ui.Stamp("WRONG CALL", new Color(0.55f, 0.36f, 0.12f));
                    ui.SetInfo("It was " + (item.fake ? "a forgery" : "genuine") + ".  Doubtful now, sells for " + Money(item));
                }
            }

            yield return new WaitForSeconds(2.4f);
        }

        End();
    }

    private static string Money(ShopItem item)
    {
        return ShopManager.FormatMoney(ShopManager.instance != null ? ShopManager.instance.GetSellPrice(item) : item.product.basePrice);
    }

    private void End()
    {
        foreach (Mark m in marks)
            if (m.go != null) Destroy(m.go);
        marks.Clear();
        if (model != null) Destroy(model);
        model = null;
        if (ui != null) ui.Hide();

        view.Exit();

        if (PlayerCarry.instance != null && item.IsValid && !PlayerCarry.instance.TryAdd(item))
            PickupItem.Spawn(item, (itemPoint != null ? itemPoint : transform).position + Vector3.up * 0.05f, Quaternion.identity);
        item = ShopItem.None;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;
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

    private Rect ScreenRect(Bounds b)
    {
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 max = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            Vector3 s = viewCamera.WorldToScreenPoint(corner);
            min = Vector2.Min(min, s);
            max = Vector2.Max(max, s);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }
}
