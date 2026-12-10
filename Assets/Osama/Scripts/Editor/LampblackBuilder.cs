using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Builds the Lampblack look scenes: the same corner of the shop in every one, each wearing another look.
// Tools > Shop > Lampblack > Build Look Scenes. Safe to run again: the scenes are made new, the numbers you tuned
// (Data/Lampblack and Settings/Lampblack) stay
public static class LampblackBuilder
{
    private const string Root = "Assets/Osama";
    private const string SceneDir = Root + "/Scenes/Looks";
    private const string DataDir = Root + "/Data/Lampblack";
    private const string ProfileDir = Root + "/Settings/Lampblack";
    private const string ArtDir = Root + "/Art/Lampblack";
    private const string PostShaderPath = Root + "/Shaders/Lampblack/LampblackPost.shader";
    private const string ItemDir = Root + "/Prefabs/Shop/Items";
    private const string PlayerPath = Root + "/Prefabs/ShopPlayer.prefab";

    [MenuItem("Tools/Shop/Lampblack/Build Look Scenes")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Stop play mode first");
            return;
        }
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        foreach (string dir in new[] { SceneDir, DataDir, ProfileDir, LampblackMaterials.Folder }) EnsureFolder(dir);
        ImportArt();
        BuildOil();
        AssetDatabase.SaveAssets();

        BuildScene("Look_A_Oil");

        AssetDatabase.SaveAssets();
        Debug.Log("Lampblack look scenes built in " + SceneDir);
    }

    // ---------------------------------------------------------------- the looks

    private static void BuildOil()
    {
        LampblackOilSO data = LoadOrCreate<LampblackOilSO>(DataDir + "/Look_A_Oil.asset", out _);
        SetRef(data, "strokes", AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir + "/lampblack_strokes.png"));
        SetRef(data, "canvas", AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir + "/lampblack_canvas.png"));

        VolumeProfile profile = LoadOrCreate<VolumeProfile>(ProfileDir + "/Look_A_Oil.asset", out bool made);
        if (!made) return;

        Add<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);

        Bloom bloom = Add<Bloom>(profile);
        bloom.threshold.Override(0.9f);
        bloom.intensity.Override(1.1f);
        bloom.scatter.Override(0.72f);
        bloom.tint.Override(new Color(1f, 0.74f, 0.46f));

        ColorAdjustments grade = Add<ColorAdjustments>(profile);
        grade.postExposure.Override(0.3f);
        grade.contrast.Override(12f);

        // old varnish: the picture closes in towards its edges
        Vignette vignette = Add<Vignette>(profile);
        vignette.color.Override(new Color(0.03f, 0.025f, 0.02f));
        vignette.intensity.Override(0.36f);
        vignette.smoothness.Override(0.5f);
        EditorUtility.SetDirty(profile);
    }

    private static void ImportArt()
    {
        foreach (string file in new[] { "lampblack_strokes", "lampblack_canvas" })
        {
            TextureImporter ti = AssetImporter.GetAtPath(ArtDir + "/" + file + ".png") as TextureImporter;
            if (ti == null || !ti.sRGBTexture) continue;
            // numbers, not a picture to look at
            ti.sRGBTexture = false;
            ti.alphaIsTransparency = false;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.mipmapEnabled = file != "lampblack_canvas"; // the canvas is always drawn pixel for pixel
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 8;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
        }
    }

    // ---------------------------------------------------------------- the scene

    private static void BuildScene(string name)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.05f, 0.065f, 0.1f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.reflectionIntensity = 0f;
        RenderSettings.fog = false;

        GameObject room = new GameObject("Room");
        BuildShop(room.transform);
        BuildLamp(room.transform);
        BuildMoon(room.transform);
        LampblackMaterials.Dress(room);

        GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath));
        Vector3 from = new Vector3(-0.4f, 1.1f, 2.6f);
        player.transform.SetPositionAndRotation(from, LookAlong(new Vector3(3f, 0f, -0.75f) - from));
        foreach (Camera cam in player.GetComponentsInChildren<Camera>(true))
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.12f, 0.22f); // the night outside the windows
        }

        GameObject lookGo = new GameObject("Look");
        Volume volume = lookGo.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfileDir + "/" + name + ".asset");
        LampblackLook look = lookGo.AddComponent<LampblackLook>();
        SetRef(look, "look", AssetDatabase.LoadAssetAtPath<LampblackLookSO>(DataDir + "/" + name + ".asset"));
        SetRef(look, "postShader", AssetDatabase.LoadAssetAtPath<Shader>(PostShaderPath));

        EditorSceneManager.SaveScene(scene, SceneDir + "/" + name + ".unity");
    }

    // the hall of the shop with the counter, a shelf of goods and a customer. Positions are the ones in ShopTest
    private static void BuildShop(Transform room)
    {
        GameObject shell = Model("Building/ShopBuilding", room, Vector3.zero, 0f);
        Swap(shell, "Walls_Hall", "Shop_Wall", "Shop_Wall_L2");
        Swap(shell, "Floor_Hall", "Shop_Floor", "Shop_Floor_L1");
        Part(shell, "Baseboard_Hall").gameObject.SetActive(false); // the wainscot stands in its place
        foreach (string door in new[] { "Door_Front", "Door_Hardware" }) Part(shell, door).Rotate(Vector3.up, 180f, Space.World); // shut for the night
        foreach (MeshRenderer r in shell.GetComponentsInChildren<MeshRenderer>())
        {
            if (r.name.StartsWith("Glass")) r.shadowCastingMode = ShadowCastingMode.Off; // the moon comes through
            else if (!r.name.StartsWith("Curtain")) r.gameObject.AddComponent<MeshCollider>();
        }

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.SetParent(room, false);
        ground.transform.localPosition = new Vector3(0f, -0.1f, 0f);
        ground.transform.localScale = new Vector3(4f, 1f, 4f);
        ground.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/Grass.mat");

        Block(Model("Furnish/ShopCounter", room, new Vector3(4.3f, 0f, 0f), 90f));
        Model("Furnish/CashRegister", room, new Vector3(4.4f, 0.98f, -0.62f), -90f);

        GameObject shelf = Prefab(Root + "/Prefabs/Shop/ShelfLooks/ShelfLook_1.prefab", room, new Vector3(5.6f, 0f, 2.4f), Quaternion.Euler(0f, 90f, 0f));
        Block(shelf);
        string[] goods = { "RustyCan", "PistolAmmo", "OldJar", "Bandages", "SnakeVenom", "OldJar", "OldJar", "KingsMirror", "Amethyst" };
        for (int i = 0; i < goods.Length; i++)
        {
            // the slots of the real shelf: three rows of three
            Vector3 slot = new Vector3((i % 3 - 1) * 0.5f, new[] { 0.09f, 0.6f, 1.2f }[i / 3], 0f);
            Prefab(ItemDir + "/" + goods[i] + ".prefab", room, shelf.transform.TransformPoint(slot), shelf.transform.rotation);
        }

        Block(Model("Customers/Customer_Stranger", room, new Vector3(2.5f, 0f, -0.9f), 140f));
    }

    // a hanging oil lamp over the customer, the only warm light
    private static void BuildLamp(Transform room)
    {
        GameObject lamp = Model("Furnish/Lamp_Hanging", room, new Vector3(2.3f, 2.78f, 0.25f), 0f);
        GameObject flame = Part(lamp, "Flame").gameObject;
        foreach (Renderer r in lamp.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off; // the light sits inside it

        Light light = new GameObject("Light").AddComponent<Light>();
        light.transform.SetParent(Part(lamp, "LightPoint"), false);
        light.type = LightType.Point;
        light.color = new Color(1f, 0.72f, 0.44f);
        light.intensity = 6.5f;
        light.range = 9f;
        light.shadows = LightShadows.Soft;
        light.shadowStrength = 1f;
        light.shadowNearPlane = 0.15f;
        // six sides of 512 fit the shadow atlas, six of 1024 don't
        SerializedObject shadow = new SerializedObject(light.GetUniversalAdditionalLightData());
        shadow.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
        shadow.ApplyModifiedPropertiesWithoutUndo();

        LampFixture fixture = lamp.AddComponent<LampFixture>();
        SetRef(fixture, "lamp", light);
        SetRefArray(fixture, "flames", new Object[] { flame.GetComponent<Renderer>() });
    }

    // the moon shines in through the window behind the counter
    private static void BuildMoon(Transform room)
    {
        Light moon = new GameObject("Moon").AddComponent<Light>();
        moon.transform.SetParent(room, false);
        moon.transform.rotation = Quaternion.LookRotation(new Vector3(-0.8f, -0.5f, 0.3f));
        moon.type = LightType.Directional;
        moon.color = new Color(0.5f, 0.66f, 1f);
        moon.intensity = 1.6f;
        moon.shadows = LightShadows.Soft;
        moon.shadowStrength = 1f;
        RenderSettings.sun = moon;

        // the glow of the night sky around that window
        Light sky = new GameObject("Window light").AddComponent<Light>();
        sky.transform.SetParent(room, false);
        sky.transform.SetPositionAndRotation(new Vector3(5.85f, 1.7f, -2.7f), Quaternion.LookRotation(new Vector3(-1f, -0.4f, 0.1f)));
        sky.type = LightType.Spot;
        sky.spotAngle = 140f;
        sky.innerSpotAngle = 60f;
        sky.range = 7f;
        sky.color = new Color(0.5f, 0.66f, 1f);
        sky.intensity = 1f;
        sky.shadows = LightShadows.None;
    }

    // ---------------------------------------------------------------- helpers

    // yaw 0 faces -Z, 180 faces +Z, 90 faces -X (same as ShopWorldBuilder.Place)
    private static GameObject Model(string model, Transform parent, Vector3 at, float yaw)
    {
        return Prefab(ModelLibrary.Root + "/" + model + ".fbx", parent, at, Quaternion.Euler(0f, yaw, 0f) * ShopContentBuilder.ModelFix);
    }

    private static GameObject Prefab(string path, Transform parent, Vector3 at, Quaternion rotation)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(at, rotation);
        return go;
    }

    private static Transform Part(GameObject root, string name) => ModelLibrary.Find(root.transform, name);

    // one material slot of one part of the building, like the upgrades do it
    private static void Swap(GameObject shell, string part, string slot, string material)
    {
        Renderer r = Part(shell, part).GetComponent<Renderer>();
        Material[] mats = r.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
            if (mats[i] != null && mats[i].name.StartsWith(slot))
                mats[i] = AssetDatabase.LoadAssetAtPath<Material>(ModelLibrary.MaterialDir + "/" + material + ".mat");
        r.sharedMaterials = mats;
    }

    // a box you can't walk through
    private static void Block(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.center = go.transform.InverseTransformPoint(b.center);
        Vector3 s = go.transform.InverseTransformVector(b.size);
        box.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
    }

    private static Quaternion LookAlong(Vector3 direction)
    {
        direction.y = 0f;
        return Quaternion.LookRotation(direction);
    }

    private static T LoadOrCreate<T>(string path, out bool made) where T : ScriptableObject
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        made = asset == null;
        if (!made) return asset;
        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    private static T Add<T>(VolumeProfile profile) where T : VolumeComponent
    {
        T c = profile.Add<T>(true);
        c.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(c, profile);
        return c;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    private static void SetRef(Object target, string field, Object value)
    {
        SerializedObject so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetRefArray(Object target, string field, Object[] values)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
