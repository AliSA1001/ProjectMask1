using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Builds a ready to play cup game: table, cups, ball, the pointer, the dealer, a camera for the table
// and the UI. Tools > Shop > Build Cup Game drops one into the scene you have open (on the selected
// object if there is one), and the shop scene builder calls Build / BuildUi to get one for free
public static class CupGameBuilder
{
    private const string Root = "Assets/Osama";
    private const string DataDir = Root + "/Data";
    private const string MaterialDir = Root + "/Materials";
    private const string SettingsPath = DataDir + "/CupGameSettings.asset";
    private const string ArtDir = Root + "/Art";
    private const string ArrowMeshPath = ArtDir + "/CupGameArrow.asset";

    // a bit of air between the cups so a swap reads clearly
    private static readonly Vector3[] SpotOffsets =
    {
        new Vector3(-0.6f, 1f, 0f),
        new Vector3(0f, 1f, 0f),
        new Vector3(0.6f, 1f, 0f),
    };

    [MenuItem("Tools/Shop/Build Cup Game")]
    public static void BuildFromMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Stop play mode first");
            return;
        }

        Vector3 position = Selection.activeTransform != null ? Selection.activeTransform.position : Vector3.zero;
        CupGameTable table = Build(null, position, Quaternion.identity);

        // an own little canvas, unless the scene already has a cup game UI (the shop scene builds its own)
        CupGameUI ui = Object.FindFirstObjectByType<CupGameUI>();
        if (ui != null) SetRef(ui, "table", table);
        else BuildUi(MakeCanvas().transform, table, null, null);

        Undo.RegisterCreatedObjectUndo(table.gameObject, "Build Cup Game");
        Selection.activeGameObject = table.gameObject;
        EditorSceneManager.MarkSceneDirty(table.gameObject.scene);

        AssetDatabase.SaveAssets();
        Debug.Log("Cup game built. Interact with the table to play, A / D move the pointer and E picks", table);
    }

    // the settings asset and the materials. Called on its own before a scene gets built so that
    // nothing new is written to disk while the scene is being put together
    public static void BuildAssets()
    {
        EnsureFolder(DataDir);
        EnsureFolder(MaterialDir);
        EnsureFolder(ArtDir);

        LoadOrCreate<CupGameSettingsSO>(SettingsPath);
        BuildArrowMesh();
        CupGameSoundBuilder.Build();
        MakeMaterial("CupGame_Table", new Color(0.30f, 0.20f, 0.12f));
        MakeMaterial("CupGame_Cup", new Color(0.65f, 0.18f, 0.16f));
        MakeMaterial("CupGame_Ball", new Color(0.95f, 0.93f, 0.88f));
        MakeMaterial("CupGame_Arrow", new Color(1f, 0.82f, 0.25f), 0.6f, new Color(1f, 0.7f, 0.2f) * 1.5f);
        MakeMaterial("CupGame_Dealer", new Color(0.22f, 0.22f, 0.28f));
        MakeMaterial("CupGame_DealerMask", new Color(0.88f, 0.86f, 0.80f));
    }

    // the whole table with everything wired up. The UI is a separate call so it can go on a canvas
    // that already exists
    public static CupGameTable Build(Transform parent, Vector3 position, Quaternion rotation)
    {
        BuildAssets();

        CupGameSettingsSO settings = AssetDatabase.LoadAssetAtPath<CupGameSettingsSO>(SettingsPath);
        Material tableMat = LoadMaterial("CupGame_Table");
        Material cupMat = LoadMaterial("CupGame_Cup");
        Material ballMat = LoadMaterial("CupGame_Ball");
        Material arrowMat = LoadMaterial("CupGame_Arrow");
        Material dealerMat = LoadMaterial("CupGame_Dealer");
        Material dealerMaskMat = LoadMaterial("CupGame_DealerMask");

        GameObject root = new GameObject("CupGame");
        if (parent != null) root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(position, rotation);

        CupGameTable table = root.AddComponent<CupGameTable>();

        BuildTable(root, tableMat);
        Transform[] spots = BuildSpots(root);
        Cup[] cups = BuildCups(root, spots, cupMat);
        GameObject ball = BuildBall(root, ballMat);
        GameObject arrow = BuildArrow(root, arrowMat);
        BuildDealer(root, dealerMat, dealerMaskMat);
        Camera camera = BuildCamera(root);
        BuildAudio(root, table);

        SetRef(table, "settings", settings);
        SetRefArray(table, "cups", cups);
        SetRefArray(table, "spots", spots);
        SetRef(table, "ball", ball.transform);
        SetRef(table, "selectionArrow", arrow.transform);
        SetRef(table, "gameCamera", camera);

        return table;
    }

    // ---------------------------------------------------------------- pieces

    private static void BuildTable(GameObject root, Material mat)
    {
        GameObject table = new GameObject("Table");
        table.transform.SetParent(root.transform, false);

        // deep enough that a cup swinging around the others stays over the table
        Box(table, "Top", new Vector3(0f, 0.95f, 0f), new Vector3(1.9f, 0.1f, 1.3f), mat);

        for (int x = -1; x <= 1; x += 2)
        {
            for (int z = -1; z <= 1; z += 2)
                Box(table, "Leg", new Vector3(0.85f * x, 0.45f, 0.55f * z), new Vector3(0.1f, 0.9f, 0.1f), mat);
        }
    }

    private static Transform[] BuildSpots(GameObject root)
    {
        GameObject parent = new GameObject("Spots");
        parent.transform.SetParent(root.transform, false);

        Transform[] spots = new Transform[SpotOffsets.Length];
        for (int i = 0; i < SpotOffsets.Length; i++)
        {
            GameObject go = new GameObject("Spot " + (i + 1));
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = SpotOffsets[i];
            spots[i] = go.transform;
        }
        return spots;
    }

    private static Cup[] BuildCups(GameObject root, Transform[] spots, Material mat)
    {
        GameObject parent = new GameObject("Cups");
        parent.transform.SetParent(root.transform, false);

        Cup[] cups = new Cup[spots.Length];
        for (int i = 0; i < spots.Length; i++)
        {
            GameObject go = new GameObject("Cup " + (i + 1));
            go.transform.SetParent(parent.transform, false);
            go.transform.position = spots[i].position;

            // the mesh sits in a child so the Cup script can move the whole thing around
            GameObject mesh = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            mesh.name = "Mesh";
            mesh.transform.SetParent(go.transform, false);
            // 24 cm wide: narrow enough that two of them swinging past each other never touch
            mesh.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            mesh.transform.localScale = new Vector3(0.24f, 0.15f, 0.24f);
            mesh.GetComponent<Renderer>().sharedMaterial = mat;

            cups[i] = go.AddComponent<Cup>();
        }
        return cups;
    }

    private static GameObject BuildBall(GameObject root, Material mat)
    {
        GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.name = "Ball";
        ball.transform.SetParent(root.transform, false);
        ball.transform.localPosition = new Vector3(0f, 1.06f, 0f);
        ball.transform.localScale = Vector3.one * 0.12f;
        ball.GetComponent<Renderer>().sharedMaterial = mat;
        StripCollider(ball);
        return ball;
    }

    // a cone on a stick pointing down at the cup the player is about to pick
    private static GameObject BuildArrow(GameObject root, Material mat)
    {
        GameObject arrow = new GameObject("SelectionArrow");
        arrow.transform.SetParent(root.transform, false);
        arrow.transform.localPosition = new Vector3(0f, 1.6f, 0f);

        GameObject head = new GameObject("Head", typeof(MeshFilter), typeof(MeshRenderer));
        head.transform.SetParent(arrow.transform, false);
        head.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(ArrowMeshPath);
        head.GetComponent<MeshRenderer>().sharedMaterial = mat;

        GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        shaft.name = "Shaft";
        shaft.transform.SetParent(arrow.transform, false);
        shaft.transform.localPosition = new Vector3(0f, 0.32f, 0f);
        shaft.transform.localScale = new Vector3(0.05f, 0.1f, 0.05f);
        shaft.GetComponent<Renderer>().sharedMaterial = mat;
        StripCollider(shaft);

        return arrow;
    }

    // the cone for the pointer, tip at the bottom. Saved as an asset, a mesh built at build time
    // would be gone the next time the scene is opened
    private static void BuildArrowMesh()
    {
        if (AssetDatabase.LoadAssetAtPath<Mesh>(ArrowMeshPath) != null) return;

        const int sides = 14;
        const float radius = 0.09f;
        const float height = 0.22f;

        List<Vector3> vertices = new List<Vector3>();
        List<int> triangles = new List<int>();

        Vector3 tip = Vector3.zero;
        Vector3 center = new Vector3(0f, height, 0f);

        for (int i = 0; i < sides; i++)
        {
            float a0 = (float)i / sides * Mathf.PI * 2f;
            float a1 = (float)(i + 1) / sides * Mathf.PI * 2f;
            Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, height, Mathf.Sin(a0) * radius);
            Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, height, Mathf.Sin(a1) * radius);

            AddTriangle(vertices, triangles, tip, p0, p1);    // the side
            AddTriangle(vertices, triangles, center, p1, p0); // the cap on top
        }

        Mesh mesh = new Mesh { name = "CupGameArrow" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        AssetDatabase.CreateAsset(mesh, ArrowMeshPath);
    }

    private static void AddTriangle(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, Vector3 c)
    {
        int start = vertices.Count;
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);

        triangles.Add(start);
        triangles.Add(start + 1);
        triangles.Add(start + 2);
    }

    private static void BuildDealer(GameObject root, Material body, Material mask)
    {
        GameObject dealer = new GameObject("Dealer");
        dealer.transform.SetParent(root.transform, false);
        dealer.transform.localPosition = new Vector3(0f, 0f, 0.95f);
        dealer.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // looking at the player

        GameObject torso = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        torso.name = "Body";
        torso.transform.SetParent(dealer.transform, false);
        torso.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        torso.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f);
        torso.GetComponent<Renderer>().sharedMaterial = body;

        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.name = "Head";
        head.transform.SetParent(dealer.transform, false);
        head.transform.localPosition = new Vector3(0f, 1.9f, 0f);
        head.transform.localScale = Vector3.one * 0.45f;
        head.GetComponent<Renderer>().sharedMaterial = mask;
        StripCollider(head);
    }

    // one source on the table so everything is heard from where it happens
    private static void BuildAudio(GameObject root, CupGameTable table)
    {
        AudioSource source = root.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1.5f;
        source.maxDistance = 14f;

        CupGameAudio cupAudio = root.AddComponent<CupGameAudio>();
        SetRef(cupAudio, "table", table);
        SetRef(cupAudio, "source", source);
        SetRef(cupAudio, "lift", CupGameSoundBuilder.Load("CupLift"));
        SetRef(cupAudio, "swap", CupGameSoundBuilder.Load("CupSwap"));
        SetRef(cupAudio, "move", CupGameSoundBuilder.Load("PointerMove"));
        SetRef(cupAudio, "pick", CupGameSoundBuilder.Load("CupPick"));
        SetRef(cupAudio, "win", CupGameSoundBuilder.Load("CupWin"));
        SetRef(cupAudio, "lose", CupGameSoundBuilder.Load("CupLose"));
    }

    private static Camera BuildCamera(GameObject root)
    {
        GameObject go = new GameObject("GameCamera");
        go.transform.SetParent(root.transform, false);
        // aimed a bit over the cups so the pointer above them stays in frame
        go.transform.localPosition = new Vector3(0f, 1.85f, -1.6f);
        go.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, 1.3f, 0f) - go.transform.localPosition);

        Camera camera = go.AddComponent<Camera>();
        camera.fieldOfView = 55f;
        camera.enabled = false; // the table switches it on for the round
        return camera;
    }

    // ---------------------------------------------------------------- ui

    // puts the dealer line, the result and the controls hint on a canvas that already exists.
    // The CupGameUI component goes on the canvas itself, only the panel under it gets switched off
    public static CupGameUI BuildUi(Transform canvas, CupGameTable table, TMP_FontAsset font, Material textMaterial)
    {
        GameObject panel = new GameObject("CupGamePanel", typeof(RectTransform));
        panel.transform.SetParent(canvas, false);

        RectTransform panelRect = (RectTransform)panel.transform;
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        TextMeshProUGUI dealer = MakeUiText(panel.transform, "DealerText", 36f);
        Anchor(dealer.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(1000f, 60f));
        dealer.color = new Color(0.93f, 0.82f, 0.60f);
        if (font != null) dealer.font = font;
        if (font != null && font.name.StartsWith("IMFell")) dealer.fontSize *= ShopFonts.HeaderScale; // sizes were picked for Ghost Shadow
        if (textMaterial != null) dealer.fontSharedMaterial = textMaterial;

        TextMeshProUGUI result = MakeUiText(panel.transform, "ResultText", 64f);
        Anchor(result.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 220f), new Vector2(600f, 90f));
        if (font != null) result.font = font;
        if (font != null && font.name.StartsWith("IMFell")) result.fontSize *= ShopFonts.HeaderScale;
        if (textMaterial != null) result.fontSharedMaterial = textMaterial;

        TextMeshProUGUI hint = MakeUiText(panel.transform, "HintText", 28f);
        Anchor(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 270f), new Vector2(900f, 50f));
        hint.color = new Color(1f, 1f, 1f, 0.7f);

        CupGameUI ui = canvas.gameObject.AddComponent<CupGameUI>();
        SetRef(ui, "table", table);
        SetRef(ui, "panel", panel);
        SetRef(ui, "dealerText", dealer);
        SetRef(ui, "resultText", result);
        SetRef(ui, "hintText", hint);
        return ui;
    }

    private static Canvas MakeCanvas()
    {
        GameObject go = new GameObject("CupGameCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));

        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        return canvas;
    }

    // ---------------------------------------------------------------- helpers

    private static GameObject Box(GameObject parent, string name, Vector3 localPos, Vector3 size, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private static void StripCollider(GameObject go)
    {
        Collider col = go.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
    }

    private static TextMeshProUGUI MakeUiText(Transform parent, string name, float fontSize)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.text = "";
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        return text;
    }

    private static void Anchor(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    private static Material LoadMaterial(string name)
    {
        return AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + "/" + name + ".mat");
    }

    private static Material MakeMaterial(string name, Color color, float smoothness = 0.3f, Color? emission = null)
    {
        string path = MaterialDir + "/" + name + ".mat";
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
        }

        mat.color = color;
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (emission.HasValue && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            mat.SetColor("_EmissionColor", emission.Value);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;

        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string name = Path.GetFileName(path);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    private static void SetRef(Object target, string field, Object value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty prop = so.FindProperty(field);
        if (prop == null)
        {
            Debug.LogWarning("No field " + field + " on " + target.GetType().Name);
            return;
        }

        prop.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetRefArray(Object target, string field, Object[] values)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty prop = so.FindProperty(field);
        if (prop == null)
        {
            Debug.LogWarning("No field " + field + " on " + target.GetType().Name);
            return;
        }

        prop.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
