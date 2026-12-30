using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

[RequireComponent(typeof(Canvas))]
public class DayTransition : MonoBehaviour
{
    public static DayTransition Instance { get; private set; }

    private static readonly Vector2 ArtSize = new Vector2(1920f, 1080f);

    [Header("Pictures")]
    [SerializeField] private Sprite[] skies = new Sprite[0];
    [SerializeField] private Sprite[] moonPhases = new Sprite[0];
    [SerializeField, Min(1)] private int firstNightMoon = 1;

    [Header("Timing")]
    [SerializeField, Min(0.1f)] private float playTime = 8f;
    [SerializeField, Min(0f)] private float holdTime = 1.5f;
    [SerializeField, Min(0f)] private float blackFade = 0.6f;
    [SerializeField, Min(0f)] private float blackHold = 0.25f;

    [Header("Sun and moon path: they rise on the left and set on the right")]
    [SerializeField] private Vector2 riseLow = new Vector2(-550f, -650f);
    [SerializeField] private Vector2 riseHigh = new Vector2(-350f, 300f);
    [SerializeField] private Vector2 setHigh = new Vector2(350f, 300f);
    [SerializeField] private Vector2 setLow = new Vector2(550f, -650f);

    [Header("Title")]
    [SerializeField] private Color nightTitleColor = new Color(0.96f, 0.86f, 0.68f);

    [Header("Trees")]
    [SerializeField] private Sprite treeLeftDay;
    [SerializeField] private Sprite treeRightDay;
    [SerializeField] private Sprite treeLeftNight;
    [SerializeField] private Sprite treeRightNight;
    [SerializeField] private float treeBottomY = 740f;
    [SerializeField] private Vector2 leftTrunkBottom = new Vector2(15f, 740f);
    [SerializeField] private Vector2 leftTrunkTop = new Vector2(45f, 575f);
    [SerializeField] private Vector2 rightTrunkBottom = new Vector2(1890f, 740f);
    [SerializeField] private Vector2 rightTrunkTop = new Vector2(1872f, 620f);
    [SerializeField, Min(1f)] private float leftReach = 450f;
    [SerializeField, Min(1f)] private float rightReach = 300f;
    [SerializeField, Min(0f)] private float trunkWidth = 25f;
    [SerializeField, Range(0f, 40f)] private float dayWind = 7f;
    [SerializeField, Range(0f, 40f)] private float nightWind = 15f;
    [SerializeField, Min(0.01f)] private float swaySpeed = 0.4f;

    [Header("Smoke")]
    [SerializeField] private Sprite smoke;
    [SerializeField, Range(0f, 1f)] private float smokeStart = 0.4f;
    [SerializeField] private Vector2[] chimneys = { new Vector2(58f, 805f), new Vector2(889f, 703f), new Vector2(1464f, 737f) };
    [SerializeField, Min(1f)] private float smokeHeight = 150f;
    [SerializeField] private float smokeRise = 40f;
    [SerializeField] private float smokeDrift = -18f;
    [SerializeField, Min(0.5f)] private float smokeCycle = 7f;
    [SerializeField, Range(0f, 1f)] private float smokeAlpha = 0.85f;
    [SerializeField] private Color nightSmoke = new Color(0.36f, 0.38f, 0.46f, 0.75f);

    [Header("Birds (morning only)")]
    [SerializeField] private Sprite birdUp;
    [SerializeField] private Sprite birdDown;
    [SerializeField, Range(0, 6)] private int birdCount = 3;
    [SerializeField, Min(1f)] private float birdSize = 60f;
    [SerializeField, Min(0.05f)] private float flapTime = 0.16f;
    [SerializeField, Min(1f)] private float birdFlightTime = 9f;

    public bool IsPlaying => playing != null;

    private static readonly int[] DuskSkies = { 5, 6, 7, 8, 9, 10, 11 };
    private static readonly int[] DawnSkies = { 11, 0, 1, 2, 3, 4 };
    private const int PuffsPerChimney = 3;

    private Canvas canvas;
    private CanvasGroup group;
    private Image skyBack, skyFront, sun, moon, villageDay, villageNight, lights, black;
    private TMP_Text title;
    private Color dayTitleColor;
    private bool ready;
    private bool wasNight;
    private bool clockPaused;
    private Coroutine playing;

    private TreeWind leftDay, rightDay, leftNight, rightNight;
    private Image leftNightImage, rightNightImage;
    private readonly List<Image> puffs = new List<Image>();
    private float[] puffPhase = new float[0];
    private bool[] puffLit = new bool[0];
    private readonly List<Image> birds = new List<Image>();
    private float night;
    private bool birdsOn;
    private float birdsStart;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        canvas = GetComponent<Canvas>();
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();

        skyBack = Part<Image>("Sky Back");
        skyFront = Part<Image>("Sky Front");
        sun = Part<Image>("Sun");
        moon = Part<Image>("Moon");
        villageDay = Part<Image>("Village Day");
        villageNight = Part<Image>("Village Night");
        lights = Part<Image>("Lights");
        title = Part<TMP_Text>("Title");

        ready = skyBack && skyFront && sun && moon && villageNight && lights && title;
        if (skies.Length < 12)
        {
            Debug.LogWarning("DayTransition: needs the 12 skies in order, it has " + skies.Length);
            ready = false;
        }
        if (title != null) dayTitleColor = title.color;

        if (ready) MakeLayers();
        black = MakeBlack();

        Hide();
    }

    private void Start()
    {
        if (DayCycleManager.Instance == null) return;

        wasNight = DayCycleManager.Instance.IsNight;
        DayCycleManager.Instance.OnNightStarted += OnNight;
        DayCycleManager.Instance.OnMorningStarted += OnMorning;
    }

    private void OnDisable()
    {
        if (playing == null) return;
        playing = null;
        Hide();
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        Instance = null;
        ResumeClock();

        if (DayCycleManager.Instance == null) return;
        DayCycleManager.Instance.OnNightStarted -= OnNight;
        DayCycleManager.Instance.OnMorningStarted -= OnMorning;
    }

    private void Update()
    {
        if (ready && canvas.enabled) Animate(Time.unscaledTime);
    }

    private void OnNight(int day)
    {
        wasNight = true;
        Play(true, day);
    }

    private void OnMorning(int day)
    {
        if (!wasNight) return;
        wasNight = false;
        Play(false, day);
    }

    public void Play(bool toNight, int day)
    {
        if (!ready) return;
        if (playing != null) StopCoroutine(playing);
        playing = StartCoroutine(PlayRoutine(toNight, day));
    }

    private IEnumerator PlayRoutine(bool toNight, int day)
    {
        PauseClock();
        canvas.enabled = true;
        group.blocksRaycasts = true;
        if (group.alpha <= 0f) SetAlpha(black, 1f);

        yield return Fade(1f, 1f);

        moon.sprite = MoonFor(toNight ? day : day - 1);
        title.text = (toNight ? "Night " : "Day ") + day;
        Color titleColor = toNight ? nightTitleColor : dayTitleColor;
        int[] order = toNight ? DuskSkies : DawnSkies;
        birdsOn = !toNight;
        for (int i = 0; i < puffLit.Length; i++) puffLit[i] = !toNight;
        birdsStart = Time.unscaledTime + blackHold + blackFade + playTime * 0.35f;
        Draw(order, 0f, toNight, titleColor);

        yield return new WaitForSecondsRealtime(blackHold);
        yield return Fade(1f, 0f);

        for (float t = 0f; t < playTime; t += Time.unscaledDeltaTime)
        {
            Draw(order, t / playTime, toNight, titleColor);
            yield return null;
        }
        Draw(order, 1f, toNight, titleColor);

        yield return new WaitForSecondsRealtime(holdTime);
        yield return Fade(1f, 1f);
        yield return new WaitForSecondsRealtime(blackHold);
        yield return Fade(0f, 1f);

        playing = null;
        Hide();
    }

    private IEnumerator Fade(float groupTo, float blackTo)
    {
        float groupFrom = group.alpha;
        float blackFrom = black.color.a;
        for (float t = 0f; t < blackFade; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / blackFade);
            group.alpha = Mathf.Lerp(groupFrom, groupTo, k);
            SetAlpha(black, Mathf.Lerp(blackFrom, blackTo, k));
            yield return null;
        }
        group.alpha = groupTo;
        SetAlpha(black, blackTo);
    }

    private void Draw(int[] order, float progress, bool toNight, Color titleColor)
    {
        float step = Mathf.Clamp01(progress) * (order.Length - 1);
        int index = Mathf.Min(Mathf.FloorToInt(step), order.Length - 1);
        int next = Mathf.Min(index + 1, order.Length - 1);
        skyBack.sprite = skies[order[index]];
        skyFront.sprite = skies[order[next]];
        SetAlpha(skyFront, step - index);

        night = toNight ? progress : 1f - progress;
        // Evening: the sun goes down on the right while the moon comes up on the left.
        // Morning: the moon goes down on the right while the sun comes up on the left.
        Vector2 sunHigh = toNight ? setHigh : riseHigh;
        Vector2 sunLow = toNight ? setLow : riseLow;
        Vector2 moonHigh = toNight ? riseHigh : setHigh;
        Vector2 moonLow = toNight ? riseLow : setLow;
        sun.rectTransform.anchoredPosition = Vector2.Lerp(sunHigh, sunLow, Ramp(night, 0f, 0.6f));
        moon.rectTransform.anchoredPosition = Vector2.Lerp(moonLow, moonHigh, Ramp(night, 0.45f, 1f));
        float nightLayer = Ramp(night, 0.35f, 0.8f);
        SetAlpha(villageNight, nightLayer);
        if (leftNightImage != null) SetAlpha(leftNightImage, nightLayer);
        if (rightNightImage != null) SetAlpha(rightNightImage, nightLayer);
        SetAlpha(lights, Ramp(night, 0.6f, 0.95f));

        titleColor.a = Ramp(progress, 0.7f, 0.9f);
        title.color = titleColor;
    }

    private void Animate(float time)
    {
        float wind = Mathf.Lerp(dayWind, nightWind, night);
        Blow(leftDay, leftNight, wind, time, 0f);
        Blow(rightDay, rightNight, wind, time, 1.9f);

        Color tint = Color.Lerp(Color.white, nightSmoke, night);
        bool lit = night >= smokeStart;
        float sunrise = Ramp(night, 0.1f, 0.35f);
        for (int i = 0; i < puffs.Count; i++)
        {
            float p = Mathf.Repeat(time / smokeCycle + (i % PuffsPerChimney) / (float)PuffsPerChimney + (i / PuffsPerChimney) * 0.21f, 1f);
            if (p < puffPhase[i]) puffLit[i] = lit;
            puffPhase[i] = p;
            RectTransform rect = puffs[i].rectTransform;
            float wobble = Mathf.Sin(time * 0.9f + i * 1.7f) * 4f * p;
            rect.anchoredPosition = new Vector2(smokeDrift * p + wobble, smokeRise * p);
            rect.localScale = Vector3.one * Mathf.Lerp(0.55f, 1.25f, p);
            Color color = tint;
            color.a = puffLit[i] ? smokeAlpha * tint.a * sunrise * Ramp(p, 0f, 0.12f) * (1f - Ramp(p, 0.45f, 1f)) : 0f;
            puffs[i].color = color;
        }

        for (int i = 0; i < birds.Count; i++)
        {
            float flight = (time - birdsStart - i * 1.4f) / birdFlightTime;
            Image bird = birds[i];
            if (!birdsOn || flight < 0f || flight > 1f)
            {
                SetAlpha(bird, 0f);
                continue;
            }
            float height = 0.78f - i * 0.055f + Mathf.Sin(time * 1.6f + i * 2.1f) * 0.012f;
            Vector2 at = new Vector2(Mathf.Lerp(1.04f, -0.04f, flight), height);
            bird.rectTransform.anchorMin = at;
            bird.rectTransform.anchorMax = at;
            bird.sprite = Mathf.Repeat(time / flapTime + i * 0.37f, 2f) < 1f ? birdUp : birdDown;
            SetAlpha(bird, Ramp(flight, 0f, 0.06f) * (1f - Ramp(flight, 0.94f, 1f)) * (1f - Ramp(night, 0.5f, 0.75f)));
        }
    }

    private void Blow(TreeWind day, TreeWind dark, float strength, float time, float phase)
    {
        float w = time * swaySpeed * Mathf.PI * 2f;
        float gust = 0.5f + 0.5f * (0.6f * Mathf.Sin(w + phase) + 0.4f * Mathf.Sin(w * 2.3f + phase * 1.7f));
        float lean = strength * (0.25f + 0.75f * gust);
        if (day != null) day.Set(lean, strength, time + phase);
        if (dark != null) dark.Set(lean, strength, time + phase);
    }

    private void MakeLayers()
    {
        if (birdUp != null && birdDown != null && birdCount > 0)
        {
            RectTransform flock = MakeHolder("Birds", villageDay != null ? villageDay.transform.GetSiblingIndex() : moon.transform.GetSiblingIndex() + 1);
            float height = birdSize * birdUp.rect.height / birdUp.rect.width;
            for (int i = 0; i < birdCount; i++)
            {
                Image bird = MakeImage("Bird " + (i + 1), flock, birdUp);
                bird.rectTransform.sizeDelta = new Vector2(birdSize, height) * (1f - i * 0.12f);
                SetAlpha(bird, 0f);
                birds.Add(bird);
            }
        }

        if (smoke != null && chimneys.Length > 0)
        {
            RectTransform cloud = MakeHolder("Smoke", (villageDay != null ? villageDay : villageNight).transform.GetSiblingIndex());
            Vector2 size = new Vector2(smokeHeight * smoke.rect.width / smoke.rect.height, smokeHeight);
            foreach (Vector2 chimney in chimneys)
            {
                Vector2 at = new Vector2(chimney.x / ArtSize.x, 1f - chimney.y / ArtSize.y);
                for (int i = 0; i < PuffsPerChimney; i++)
                {
                    Image puff = MakeImage("Puff", cloud, smoke);
                    RectTransform rect = puff.rectTransform;
                    rect.anchorMin = at;
                    rect.anchorMax = at;
                    rect.pivot = new Vector2(0.5f, 0f);
                    rect.sizeDelta = size;
                    SetAlpha(puff, 0f);
                    puffs.Add(puff);
                }
            }
            puffPhase = new float[puffs.Count];
            puffLit = new bool[puffs.Count];
        }

        int treeSpot = lights.transform.GetSiblingIndex() + 1;
        leftDay = MakeTree("Tree Left Day", treeLeftDay, leftTrunkBottom, leftTrunkTop, leftReach, ref treeSpot, out _);
        rightDay = MakeTree("Tree Right Day", treeRightDay, rightTrunkBottom, rightTrunkTop, rightReach, ref treeSpot, out _);
        leftNight = MakeTree("Tree Left Night", treeLeftNight, leftTrunkBottom, leftTrunkTop, leftReach, ref treeSpot, out leftNightImage);
        rightNight = MakeTree("Tree Right Night", treeRightNight, rightTrunkBottom, rightTrunkTop, rightReach, ref treeSpot, out rightNightImage);
    }

    private TreeWind MakeTree(string treeName, Sprite sprite, Vector2 trunkBottom, Vector2 trunkTop, float reach, ref int spot, out Image image)
    {
        image = null;
        if (sprite == null) return null;
        image = MakeImage(treeName, transform, sprite);
        RectTransform rect = image.rectTransform;
        rect.SetSiblingIndex(spot++);
        Stretch(rect);
        rect.pivot = new Vector2(0.5f, 1f - treeBottomY / ArtSize.y);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        TreeWind wind = image.gameObject.AddComponent<TreeWind>();
        wind.Setup(trunkBottom, trunkTop, trunkWidth, reach, treeBottomY);
        return wind;
    }

    // Cuts the tree picture into a grid and moves the grid points in the wind.
    // The trunk, the cut line at the bottom and the screen edges stay still,
    // branches move more the further they are from the trunk line.
    private class TreeWind : BaseMeshEffect
    {
        private const int Columns = 32;
        private const int Rows = 24;

        private Vector2 trunkBottom, trunkTop;
        private float still, reach, bottom;
        private float lean, strength, time;

        public void Setup(Vector2 trunkFrom, Vector2 trunkTo, float trunkWidth, float branchReach, float bottomY)
        {
            trunkBottom = trunkFrom;
            trunkTop = trunkTo;
            still = trunkWidth;
            reach = branchReach;
            bottom = bottomY;
        }

        public void Set(float leanAmount, float windStrength, float windTime)
        {
            lean = leanAmount;
            strength = windStrength;
            time = windTime;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || mesh.currentVertCount != 4) return;

            UIVertex corner = new UIVertex();
            UIVertex far = new UIVertex();
            mesh.PopulateUIVertex(ref corner, 0);
            mesh.PopulateUIVertex(ref far, 2);
            Rect area = graphic.rectTransform.rect;
            Vector2 toArt = new Vector2(ArtSize.x / area.width, ArtSize.y / area.height);
            mesh.Clear();

            UIVertex vertex = corner;
            for (int row = 0; row <= Rows; row++)
            {
                float v = row / (float)Rows;
                for (int column = 0; column <= Columns; column++)
                {
                    float u = column / (float)Columns;
                    Vector3 position = new Vector3(
                        Mathf.Lerp(corner.position.x, far.position.x, u),
                        Mathf.Lerp(corner.position.y, far.position.y, v),
                        corner.position.z);
                    Vector2 move = Move((position.x - area.xMin) * toArt.x, (area.yMax - position.y) * toArt.y);
                    position.x += move.x / toArt.x;
                    position.y -= move.y / toArt.y;
                    vertex.position = position;
                    vertex.uv0 = new Vector4(
                        Mathf.Lerp(corner.uv0.x, far.uv0.x, u),
                        Mathf.Lerp(corner.uv0.y, far.uv0.y, v),
                        corner.uv0.z,
                        corner.uv0.w);
                    mesh.AddVert(vertex);
                }
            }

            for (int row = 0; row < Rows; row++)
            {
                for (int column = 0; column < Columns; column++)
                {
                    int i = row * (Columns + 1) + column;
                    mesh.AddTriangle(i, i + Columns + 1, i + Columns + 2);
                    mesh.AddTriangle(i + Columns + 2, i + 1, i);
                }
            }
        }

        private Vector2 Move(float x, float y)
        {
            if (y >= bottom) return Vector2.zero;
            float weight = Ramp(DistanceToTrunk(new Vector2(x, y)), still, reach);
            weight *= Ramp(y, bottom, bottom - 60f);
            weight *= Ramp(x, 0f, 40f) * Ramp(x, ArtSize.x, ArtSize.x - 40f);
            if (weight <= 0f) return Vector2.zero;

            float flutter = Mathf.Sin(time * 4.1f + x * 0.013f + y * 0.021f);
            float bob = Mathf.Sin(time * 3.3f + x * 0.017f - y * 0.011f);
            return new Vector2(weight * (strength * 0.3f * flutter - lean), weight * strength * 0.15f * bob);
        }

        private float DistanceToTrunk(Vector2 point)
        {
            Vector2 trunk = trunkTop - trunkBottom;
            float along = trunk.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(point - trunkBottom, trunk) / trunk.sqrMagnitude) : 0f;
            return Vector2.Distance(point, trunkBottom + trunk * along);
        }
    }

    private RectTransform MakeHolder(string holderName, int siblingIndex)
    {
        GameObject holder = new GameObject(holderName, typeof(RectTransform));
        holder.layer = gameObject.layer;
        RectTransform rect = (RectTransform)holder.transform;
        rect.SetParent(transform, false);
        rect.SetSiblingIndex(siblingIndex);
        Stretch(rect);
        return rect;
    }

    private Image MakeImage(string imageName, Transform parent, Sprite sprite)
    {
        GameObject piece = new GameObject(imageName, typeof(RectTransform), typeof(Image));
        piece.layer = gameObject.layer;
        piece.transform.SetParent(parent, false);
        Image image = piece.GetComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private Sprite MoonFor(int day)
    {
        if (moonPhases.Length == 0) return moon.sprite;
        int count = moonPhases.Length;
        return moonPhases[((day + firstNightMoon - 2) % count + count) % count];
    }

    private void Hide()
    {
        if (group != null)
        {
            group.alpha = 0f;
            group.blocksRaycasts = false;
        }
        if (canvas != null) canvas.enabled = false;
        ResumeClock();
    }

    private void PauseClock()
    {
        if (clockPaused || DayCycleManager.Instance == null) return;
        DayCycleManager.Instance.Pause();
        clockPaused = true;
    }

    private void ResumeClock()
    {
        if (!clockPaused) return;
        clockPaused = false;
        if (DayCycleManager.Instance != null) DayCycleManager.Instance.Resume();
    }

    private Image MakeBlack()
    {
        Transform child = transform.Find("Black");
        Image image = child != null ? child.GetComponent<Image>() : null;
        if (image == null)
        {
            image = MakeImage("Black", transform, null);
            Stretch(image.rectTransform);
            image.color = Color.black;
        }
        image.transform.SetAsLastSibling();
        return image;
    }

    private T Part<T>(string childName) where T : Component
    {
        Transform child = transform.Find(childName);
        T part = child != null ? child.GetComponent<T>() : null;
        if (part == null) Debug.LogWarning("DayTransition: no child called '" + childName + "' with a " + typeof(T).Name);
        return part;
    }

    private static float Ramp(float value, float from, float to)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));
    }

    private static void SetAlpha(Graphic graphic, float alpha)
    {
        Color color = graphic.color;
        color.a = alpha;
        graphic.color = color;
    }

    [ContextMenu("Test: Morning to night")]
    private void TestToNight()
    {
        if (Application.isPlaying) Play(true, DayCycleManager.Instance != null ? DayCycleManager.Instance.Day : 1);
    }

    [ContextMenu("Test: Night to morning")]
    private void TestToMorning()
    {
        if (Application.isPlaying) Play(false, DayCycleManager.Instance != null ? DayCycleManager.Instance.Day : 1);
    }

#if UNITY_EDITOR
    private const string TransitionFolder = "Assets/juri/UI/Transition";

    private void Reset()
    {
        FillPictures();
    }

    [ContextMenu("Fill pictures from the Transition folder")]
    private void FillPictures()
    {
        Undo.RecordObject(this, "Fill transition pictures");
        skies = LoadSprites("Assets/juri/UI/Transition/Skies");
        moonPhases = LoadSprites("Assets/juri/UI/Transition/Moon");

        treeLeftDay = Village("Day_Tree_Left_FullCanvas", treeLeftDay);
        treeRightDay = Village("Day_Tree_Right_FullCanvas", treeRightDay);
        treeLeftNight = Village("Night_Tree_Left_FullCanvas", treeLeftNight);
        treeRightNight = Village("Night_Tree_Right_FullCanvas", treeRightNight);
        smoke = Village("Smoke_Chimney", smoke);
        birdUp = Village("Bird_Flap_01", birdUp);
        birdDown = Village("Bird_Flap_02", birdDown);
        EditorUtility.SetDirty(this);

        SetChildSprite("Village Day", Village("Day_Background_NoTrees", null));
        SetChildSprite("Village Night", Village("Night_Background_NoTrees", null));
    }

    private static Sprite Village(string file, Sprite fallback)
    {
        foreach (string guid in AssetDatabase.FindAssets(file + " t:Sprite", new[] { TransitionFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) != file) continue;
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null) return sprite;
        }
        Debug.LogWarning("DayTransition: no sprite called '" + file + "' inside " + TransitionFolder + " (is it imported as Sprite?)");
        return fallback;
    }

    private void SetChildSprite(string childName, Sprite sprite)
    {
        Transform child = transform.Find(childName);
        Image image = child != null ? child.GetComponent<Image>() : null;
        if (image == null || sprite == null) return;
        Undo.RecordObject(image, "Fill transition pictures");
        image.sprite = sprite;
        EditorUtility.SetDirty(image);
    }

    private static Sprite[] LoadSprites(string folder)
    {
        if (!AssetDatabase.IsValidFolder(folder)) return new Sprite[0];

        List<string> paths = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Sprite", new[] { folder }))
        {
            paths.Add(AssetDatabase.GUIDToAssetPath(guid));
        }
        paths.Sort(System.StringComparer.Ordinal);

        List<Sprite> sprites = new List<Sprite>();
        foreach (string path in paths)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null) sprites.Add(sprite);
        }
        return sprites.ToArray();
    }
#endif
}