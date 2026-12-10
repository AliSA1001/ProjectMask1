using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Builds the main menu scene: Tools > Menu > Build Main Menu.
// The scene is made new every time. The materials (each cloth, the wall, the shadow under the words) are only
// made once, so what you tune on them stays
public static class MainMenuBuilder
{
    private const string Root = "Assets/Osama";
    public const string ScenePath = Root + "/Scenes/MainMenu.unity";
    private const string MatDir = Root + "/Materials/Menu";

    private static readonly Color Bone = new Color(0.93f, 0.87f, 0.74f, 1f);

    // the three options: word, cloth material, and how that cloth behaves
    private struct Cloth
    {
        public string word;
        public string material;
        public float gravity, slack, creases, stiffness, held, pinch, draught, pullTime, backTime;
        public int threads, seed;
        public Vector2 threadLength;
    }

    private static readonly Cloth[] Options =
    {
        // oxblood velvet: heavy, slow, a long confident pull
        new Cloth { word = "PLAY", material = "Fabric_Play", gravity = 1500f, slack = 1.03f, creases = 9f, stiffness = 0.35f, held = 0.5f, pinch = 0.5f,
                    draught = 0.35f, pullTime = 0.75f, backTime = 0.5f, threads = 9, seed = 1, threadLength = new Vector2(14f, 80f) },
        // bottle green baize: felted and springy, short threads
        new Cloth { word = "SETTINGS", material = "Fabric_Settings", gravity = 1700f, slack = 1.025f, creases = 5f, stiffness = 0.55f, held = 0.55f, pinch = 0.55f,
                    draught = 0.3f, pullTime = 0.65f, backTime = 0.45f, threads = 7, seed = 2, threadLength = new Vector2(10f, 55f) },
        // black mourning crepe: limp, droops low, long threads
        new Cloth { word = "QUIT", material = "Fabric_Quit", gravity = 1300f, slack = 1.04f, creases = 11f, stiffness = 0.2f, held = 0.4f, pinch = 0.4f,
                    draught = 0.25f, pullTime = 0.85f, backTime = 0.6f, threads = 11, seed = 3, threadLength = new Vector2(18f, 95f) },
    };

    [MenuItem("Tools/Menu/Build Main Menu")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Stop play mode first");
            return;
        }
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        EnsureFolder(MatDir);
        EnsureFolder(Path.GetDirectoryName(ScenePath).Replace('\\', '/'));
        ShopFonts.EnsureAll();
        TMP_FontAsset font = ShopFonts.Header;

        Material wallMat = LoadOrCreate(MatDir + "/MenuWall.mat", "Osama/Menu/Backdrop", m => { });
        Material labelMat = MakeLabelMaterial(font);
        Material[] clothMats =
        {
            LoadOrCreate(MatDir + "/Fabric_Play.mat", "Osama/Menu/Fabric", Velvet),
            LoadOrCreate(MatDir + "/Fabric_Settings.mat", "Osama/Menu/Fabric", Baize),
            LoadOrCreate(MatDir + "/Fabric_Quit.mat", "Osama/Menu/Fabric", Crepe),
        };
        AssetDatabase.SaveAssets();

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---------- camera and input
        GameObject camGo = new GameObject("MenuCamera", typeof(Camera), typeof(AudioListener));
        camGo.tag = "MainCamera";
        Camera cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 50f;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;

        GameObject eventsGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        eventsGo.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();

        // ---------- canvas
        GameObject canvasGo = new GameObject("MainMenu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(MainMenu));
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 5f;
        canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        MainMenu menu = canvasGo.GetComponent<MainMenu>();

        // the wall
        GameObject wallGo = new GameObject("Wall", typeof(RectTransform), typeof(RawImage));
        wallGo.transform.SetParent(canvasGo.transform, false);
        Stretch(wallGo.GetComponent<RectTransform>());
        RawImage wall = wallGo.GetComponent<RawImage>();
        wall.material = wallMat;
        wall.raycastTarget = false;

        // the name of the game
        TMP_Text title = Text(canvasGo.transform, "Title", "MASK", font, labelMat, 200f, 36f, new Vector2(210f, 236f), new Vector2(1000f, 260f));
        title.color = new Color(Bone.r, Bone.g, Bone.b, 0.92f);
        GameObject ruleGo = new GameObject("Rule", typeof(RectTransform), typeof(Image));
        ruleGo.transform.SetParent(canvasGo.transform, false);
        RectTransform rule = ruleGo.GetComponent<RectTransform>();
        LeftMiddle(rule, new Vector2(226f, 136f), new Vector2(380f, 2f));
        Image ruleImage = ruleGo.GetComponent<Image>();
        ruleImage.color = new Color(Bone.r, Bone.g, Bone.b, 0.28f);
        ruleImage.raycastTarget = false;

        // the cloths, on their own canvas so their mesh changing every frame does not rebuild the words
        GameObject clothsGo = new GameObject("Cloths", typeof(RectTransform), typeof(Canvas));
        clothsGo.transform.SetParent(canvasGo.transform, false);
        Stretch(clothsGo.GetComponent<RectTransform>());
        clothsGo.GetComponent<Canvas>().additionalShaderChannels = canvas.additionalShaderChannels;

        GameObject listGo = new GameObject("Options", typeof(RectTransform));
        listGo.transform.SetParent(canvasGo.transform, false);
        Stretch(listGo.GetComponent<RectTransform>());

        MenuOption[] made = new MenuOption[Options.Length];
        Button[] buttons = new Button[Options.Length];
        for (int i = 0; i < Options.Length; i++)
        {
            Cloth o = Options[i];
            float y = -20f - i * 122f;

            GameObject fabricGo = new GameObject("Cloth_" + o.word, typeof(RectTransform), typeof(CanvasRenderer), typeof(FabricStrip));
            fabricGo.transform.SetParent(clothsGo.transform, false);
            RectTransform fabricRect = fabricGo.GetComponent<RectTransform>();
            LeftMiddle(fabricRect, new Vector2(700f, y), new Vector2(560f, 140f));
            fabricRect.pivot = new Vector2(1f, 0.5f);
            FabricStrip fabric = fabricGo.GetComponent<FabricStrip>();
            fabric.material = clothMats[i];
            fabric.raycastTarget = false;
            SetFabric(fabric, o);

            GameObject optionGo = new GameObject(o.word, typeof(RectTransform), typeof(Image), typeof(Button), typeof(MenuOption));
            optionGo.transform.SetParent(listGo.transform, false);
            LeftMiddle(optionGo.GetComponent<RectTransform>(), new Vector2(232f, y), new Vector2(560f, 110f));
            Image hit = optionGo.GetComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);   // invisible, only catches the mouse
            Button button = optionGo.GetComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = hit;

            TMP_Text label = Text(optionGo.transform, "Label", o.word, font, labelMat, 78f, 10f, Vector2.zero, new Vector2(700f, 110f));
            label.raycastTarget = false;

            MenuOption option = optionGo.GetComponent<MenuOption>();
            SetRef(option, "label", label);
            SetRef(option, "fabric", fabric);
            made[i] = option;
            buttons[i] = button;
        }

        UnityEventTools.AddPersistentListener(buttons[0].onClick, menu.Play);
        UnityEventTools.AddPersistentListener(buttons[1].onClick, menu.OpenSettings);
        UnityEventTools.AddPersistentListener(buttons[2].onClick, menu.Quit);

        // up and down wrap round
        for (int i = 0; i < buttons.Length; i++)
        {
            Navigation nav = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = buttons[(i + buttons.Length - 1) % buttons.Length],
                selectOnDown = buttons[(i + 1) % buttons.Length],
            };
            buttons[i].navigation = nav;
        }

        // black cover for the fades
        GameObject coverGo = new GameObject("Blackout", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        coverGo.transform.SetParent(canvasGo.transform, false);
        Stretch(coverGo.GetComponent<RectTransform>());
        coverGo.GetComponent<Image>().color = Color.black;
        CanvasGroup cover = coverGo.GetComponent<CanvasGroup>();
        cover.alpha = 1f;
        cover.blocksRaycasts = false;
        cover.interactable = false;

        SerializedObject so = new SerializedObject(menu);
        SerializedProperty list = so.FindProperty("options");
        list.arraySize = made.Length;
        for (int i = 0; i < made.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = made[i];
        so.FindProperty("first").objectReferenceValue = made[0];
        so.FindProperty("blackout").objectReferenceValue = cover;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("Main menu built: " + ScenePath);
    }

    // ---------------------------------------------------------------- cloth looks (only used when the material is new)

    private static void Velvet(Material m)
    {
        m.SetColor("_BaseColor", new Color(0.36f, 0.045f, 0.05f));
        m.SetColor("_ShadeColor", new Color(0.05f, 0.006f, 0.01f));
        m.SetColor("_SheenColor", new Color(0.95f, 0.40f, 0.32f));
        m.SetFloat("_SheenAmount", 1.0f);
        m.SetFloat("_SheenPower", 2.2f);
        m.SetFloat("_Wrap", 0.25f);
        m.SetFloat("_Crush", 0.7f);
        m.SetFloat("_Slub", 0.15f);
        m.SetFloat("_Felt", 0.25f);
        m.SetFloat("_Crinkle", 0f);
        m.SetFloat("_Weave", 0.1f);
        m.SetFloat("_WeaveSize", 2.5f);
        m.SetFloat("_Wear", 0.35f);
        m.SetFloat("_Fray", 4f);
        m.SetFloat("_Seed", 1f);
        m.SetColor("_ThreadColor", new Color(0.6f, 0.27f, 0.22f));
    }

    private static void Baize(Material m)
    {
        m.SetColor("_BaseColor", new Color(0.08f, 0.20f, 0.13f));
        m.SetColor("_ShadeColor", new Color(0.01f, 0.03f, 0.02f));
        m.SetColor("_SheenColor", new Color(0.45f, 0.62f, 0.42f));
        m.SetFloat("_SheenAmount", 0.45f);
        m.SetFloat("_SheenPower", 3f);
        m.SetFloat("_Wrap", 0.3f);
        m.SetFloat("_Crush", 0.15f);
        m.SetFloat("_Slub", 0.3f);
        m.SetFloat("_Felt", 0.9f);
        m.SetFloat("_Crinkle", 0f);
        m.SetFloat("_Weave", 0.15f);
        m.SetFloat("_WeaveSize", 3f);
        m.SetFloat("_Wear", 0.45f);
        m.SetFloat("_Fray", 3.5f);
        m.SetFloat("_Seed", 2f);
        m.SetColor("_ThreadColor", new Color(0.5f, 0.6f, 0.42f));
    }

    private static void Crepe(Material m)
    {
        m.SetColor("_BaseColor", new Color(0.10f, 0.095f, 0.10f));
        m.SetColor("_ShadeColor", new Color(0.01f, 0.01f, 0.012f));
        m.SetColor("_SheenColor", new Color(0.55f, 0.52f, 0.55f));
        m.SetFloat("_SheenAmount", 0.6f);
        m.SetFloat("_SheenPower", 3.5f);
        m.SetFloat("_Wrap", 0.2f);
        m.SetFloat("_Crush", 0f);
        m.SetFloat("_Slub", 0.1f);
        m.SetFloat("_Felt", 0.2f);
        m.SetFloat("_Crinkle", 0.85f);
        m.SetFloat("_Weave", 0.2f);
        m.SetFloat("_WeaveSize", 2.5f);
        m.SetFloat("_Wear", 0.25f);
        m.SetFloat("_Fray", 5f);
        m.SetFloat("_Seed", 3f);
        m.SetColor("_ThreadColor", new Color(0.6f, 0.58f, 0.56f));
    }

    // the menu's words get a soft dark shadow under them so they read on any cloth
    private static Material MakeLabelMaterial(TMP_FontAsset font)
    {
        string path = MatDir + "/MenuWords.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(font.material);
        m.EnableKeyword("UNDERLAY_ON");
        m.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.85f));
        m.SetFloat("_UnderlayOffsetX", 0.35f);
        m.SetFloat("_UnderlayOffsetY", -0.45f);
        m.SetFloat("_UnderlayDilate", 0.25f);
        m.SetFloat("_UnderlaySoftness", 0.6f);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    private static void SetFabric(FabricStrip fabric, Cloth o)
    {
        SerializedObject so = new SerializedObject(fabric);
        so.FindProperty("gravity").floatValue = o.gravity;
        so.FindProperty("slack").floatValue = o.slack;
        so.FindProperty("creases").floatValue = o.creases;
        so.FindProperty("stiffness").floatValue = o.stiffness;
        so.FindProperty("held").floatValue = o.held;
        so.FindProperty("pinch").floatValue = o.pinch;
        so.FindProperty("draught").floatValue = o.draught;
        so.FindProperty("pullTime").floatValue = o.pullTime;
        so.FindProperty("backTime").floatValue = o.backTime;
        so.FindProperty("threads").intValue = o.threads;
        so.FindProperty("threadLength").vector2Value = o.threadLength;
        so.FindProperty("seed").intValue = o.seed;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------------------------------------------------------- helpers

    private static TMP_Text Text(Transform parent, string name, string text, TMP_FontAsset font, Material mat, float size, float spacing, Vector2 pos, Vector2 box)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        LeftMiddle(go.GetComponent<RectTransform>(), pos, box);
        TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
        t.text = text;
        t.font = font;
        t.fontSharedMaterial = mat;
        t.fontSize = size;
        t.characterSpacing = spacing;
        t.alignment = TextAlignmentOptions.MidlineLeft;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.color = Bone;
        return t;
    }

    private static void LeftMiddle(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private static Material LoadOrCreate(string path, string shaderName, System.Action<Material> setup)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find(shaderName));
        setup(m);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    private static void SetRef(Object target, string field, Object value)
    {
        SerializedObject so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
