using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// the shop as a place: the Blender building (hall + storeroom under one roof), the furniture, the mess the
// player cleans up, the lamps, the things to order from the ledger, day and night, the sound of the world.
//
// two halves:
//   BuildAssets()  - imports the models, sounds and art, makes the materials and the data assets
//                    (Data/World, Data/Upgrades), renders the ledger photos. Run before the scene is made
//   BuildInScene() - puts the building and everything in it into the open scene, saves Prefabs/World/ShopBuilding
//
// all positions follow the layout in Docs/ShopWorld_AR.md (hall X -6..6 / Z -4..6, storeroom Z 6..10)
internal static class ShopWorldBuilder
{
    private const string Root = "Assets/Osama";
    private const string BuildingDir = ModelLibrary.Root + "/Building";
    private const string FurnishDir = ModelLibrary.Root + "/Furnish";
    private const string StoreDir = ModelLibrary.Root + "/Storeroom";
    private const string CustomersDir = ModelLibrary.Root + "/Customers";

    // the masked customers: Customer_Villager, Customer_Stranger, Customer_OldMan
    public static GameObject CustomerModel(string name) => Model(CustomersDir, name);
    public const string DataDir = Root + "/Data/World";
    public const string UpgradeDir = Root + "/Data/Upgrades";
    private const string MatDir = Root + "/Materials/World";
    private const string ArtWorld = Root + "/Art/World";
    private const string ArtSigns = Root + "/Art/Signs";
    private const string PreviewDir = Root + "/Art/Ledger/Previews";
    private const string AudioItems = Root + "/Audio/Items";
    private const string AudioShop = Root + "/Audio/Shop";
    private const string AudioWorld = Root + "/Audio/World";
    private const string AudioCustomers = Root + "/Audio/Customers";
    private const string PrefabDir = Root + "/Prefabs/World";
    private const string ProfilePath = Root + "/Settings/ShopWorldProfile.asset";
    private const string BuildingPrefabPath = PrefabDir + "/ShopBuilding.prefab";
    private const string StorageRackTypePath = Root + "/Data/ShelfTypes/StorageRack.asset";

    private static Quaternion ModelFix => ShopContentBuilder.ModelFix;

    // a lamp that casts shadows draws the whole room around it again six times (once per side of a cube).
    // Off for every lamp keeps the shop light; flip this to give the lamps marked for it their soft shadows back
    private const bool LampShadows = false;

    public static bool HasBuilding => Model(BuildingDir, "ShopBuilding") != null;

    // ================================================================ assets

    public static void BuildAssets()
    {
        foreach (string dir in new[] { DataDir, UpgradeDir, MatDir, PrefabDir, Root + "/Settings", PreviewDir })
            EnsureFolder(dir);

        ImportSounds();
        ImportArt();

        ModelLibrary.ImportFolder(BuildingDir, false);
        ModelLibrary.ImportFolder(FurnishDir, false);
        ModelLibrary.ImportFolder(StoreDir, false);
        ModelLibrary.ImportFolder(CustomersDir, false);
        FixGlass();

        BuildMaterials();
        BuildData();
        BuildUpgrades();
        BuildStorageRackType();
        BuildProfile();
        AssetDatabase.SaveAssets();

        RenderUpgradePreviews();
        RenderProductIcons();
        AssetDatabase.SaveAssets();
    }

    // ---------------------------------------------------------------- product icons

    // a picture of every product on a clear background (the thought bubbles over customers use them).
    // Shot twice, on black and on white: where the two differ the background shows through, so the alpha comes out
    // right without any special render settings. Only fills icons that are still empty
    private static void RenderProductIcons()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
        // paths, not the assets: a refresh in the middle (the new folder, the new pictures) unloads what we held
        string dir = Root + "/Art/Products";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Root + "/Art", "Products");
        var todoPaths = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:ProductSO", new[] { Root + "/Data/Products" }))
        {
            string ap = AssetDatabase.GUIDToAssetPath(guid);
            ProductSO p = AssetDatabase.LoadAssetAtPath<ProductSO>(ap);
            if (p != null && p.icon == null && p.displayPrefab != null) todoPaths.Add(ap);
        }
        if (todoPaths.Count == 0) return;

        Scene before = SceneManager.GetActiveScene();
        bool untitled = string.IsNullOrEmpty(before.path);
        if (untitled && !Application.isBatchMode) return;
        Scene stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, untitled ? NewSceneMode.Single : NewSceneMode.Additive);
        SceneManager.SetActiveScene(stage);
        AmbientMode modeBefore = RenderSettings.ambientMode;
        Color ambientBefore = RenderSettings.ambientLight;
        bool fogBefore = RenderSettings.fog;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.42f, 0.38f, 0.34f);
        RenderSettings.fog = false;
        var made = new List<(string product, string path)>();
        try
        {
            Light key = new GameObject("Key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.25f;
            key.color = new Color(1f, 0.9f, 0.78f);
            key.transform.rotation = Quaternion.Euler(35f, -40f, 0f);
            Light rim = new GameObject("Rim").AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.intensity = 0.6f;
            rim.color = new Color(0.75f, 0.82f, 1f);
            rim.transform.rotation = Quaternion.Euler(20f, 150f, 0f);
            Camera cam = new GameObject("Cam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.fieldOfView = 26f;
            cam.nearClipPlane = 0.01f;

            foreach (string productPath in todoPaths)
            {
                ProductSO p = AssetDatabase.LoadAssetAtPath<ProductSO>(productPath);
                if (p == null || p.displayPrefab == null) continue;
                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(p.displayPrefab, stage);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 200f, 0f));
                Bounds b = BoundsOf(go);
                float dist = b.extents.magnitude / Mathf.Tan(13f * Mathf.Deg2Rad) * 0.8f;
                cam.transform.position = b.center + new Vector3(0f, 0.38f, -1f).normalized * dist;
                cam.transform.LookAt(b.center);

                Color[] black = Snap(cam, Color.black);
                Color[] white = Snap(cam, Color.white);
                var px = new Color[black.Length];
                for (int i = 0; i < px.Length; i++)
                {
                    float a = 1f - ((white[i].r - black[i].r) + (white[i].g - black[i].g) + (white[i].b - black[i].b)) / 3f;
                    a = Mathf.Clamp01(a);
                    px[i] = a > 0.004f ? new Color(black[i].r / a, black[i].g / a, black[i].b / a, a) : Color.clear;
                }
                Texture2D tex = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
                tex.SetPixels(px);
                tex.Apply();
                string path = dir + "/icon_" + p.name + ".png";
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(go);
                made.Add((productPath, path));
            }
        }
        finally
        {
            RenderSettings.ambientMode = modeBefore;
            RenderSettings.ambientLight = ambientBefore;
            RenderSettings.fog = fogBefore;
            if (!untitled)
            {
                if (before.IsValid() && before.isLoaded) SceneManager.SetActiveScene(before);
                EditorSceneManager.CloseScene(stage, true);
            }
            AssetDatabase.Refresh();
        }

        foreach (var (productPath, path) in made)
        {
            ProductSO product = AssetDatabase.LoadAssetAtPath<ProductSO>(productPath);
            if (product == null) continue;
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.Sprite)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.SaveAndReimport();
            }
            product.icon = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            EditorUtility.SetDirty(product);
        }
    }

    private const int IconSize = 256;

    private static Color[] Snap(Camera cam, Color background)
    {
        cam.backgroundColor = background;
        RenderTexture rt = new RenderTexture(IconSize, IconSize, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
        cam.targetTexture = rt;
        RenderPipeline.StandardRequest request = new RenderPipeline.StandardRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
        else cam.Render();
        Texture2D tex = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, IconSize, IconSize), 0, 0);
        tex.Apply();
        RenderTexture.active = previous;
        Color[] px = tex.GetPixels();
        cam.targetTexture = null;
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
        return px;
    }

    // ---------------------------------------------------------------- sounds

    private static void ImportSounds()
    {
        foreach (string folder in new[] { AudioItems, AudioShop, AudioWorld, AudioCustomers, Root + "/Audio/Minigames" })
        {
            if (!AssetDatabase.IsValidFolder(folder)) continue;
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                AudioImporter ai = AssetImporter.GetAtPath(path) as AudioImporter;
                if (ai == null) continue;

                // long loops stay compressed in memory, short sounds decompress once and play instantly
                long bytes = new FileInfo(path).Length;
                AudioClipLoadType want = bytes > 600000 ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                AudioImporterSampleSettings s = ai.defaultSampleSettings;
                if (s.loadType == want && s.compressionFormat == AudioCompressionFormat.Vorbis) continue;
                s.loadType = want;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.7f;
                ai.defaultSampleSettings = s;
                ai.SaveAndReimport();
            }
        }
    }

    private static AudioClip Clip(string folder, string name)
    {
        return AssetDatabase.LoadAssetAtPath<AudioClip>(folder + "/" + name + ".wav");
    }

    // carry_slosh_1, carry_slosh_2 ... every numbered piece of one sound
    private static AudioClip[] Clips(string folder, string name)
    {
        List<AudioClip> list = new List<AudioClip>();
        AudioClip single = Clip(folder, name);
        if (single != null) list.Add(single);
        for (int i = 1; i < 12; i++)
        {
            AudioClip c = Clip(folder, name + "_" + i);
            if (c != null) list.Add(c);
        }
        return list.ToArray();
    }

    // ---------------------------------------------------------------- art

    private static void ImportArt()
    {
        if (!AssetDatabase.IsValidFolder(ArtWorld)) return;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtWorld, ArtSigns }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) continue;

            string file = Path.GetFileNameWithoutExtension(path);
            bool sprite = file.StartsWith("star_") || file.StartsWith("badge_") || file == "hold_ring";
            bool decal = !sprite && !path.StartsWith(ArtSigns);

            bool changed = false;
            TextureImporterType type = sprite ? TextureImporterType.Sprite : TextureImporterType.Default;
            if (ti.textureType != type) { ti.textureType = type; changed = true; }
            if (sprite && ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; changed = true; }
            if (!ti.alphaIsTransparency && !path.StartsWith(ArtSigns)) { ti.alphaIsTransparency = true; changed = true; }
            TextureWrapMode wrap = decal || sprite ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (ti.wrapMode != wrap) { ti.wrapMode = wrap; changed = true; }
            if (!ti.mipmapEnabled && !sprite) { ti.mipmapEnabled = true; changed = true; }
            if (changed) ti.SaveAndReimport();
        }
    }

    private static Texture2D Tex(string folder, string file)
    {
        return AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/" + file + ".png");
    }

    public static Sprite Sprite(string file)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(ArtWorld + "/" + file + ".png");
    }

    // ---------------------------------------------------------------- models

    private static GameObject Model(string folder, string name)
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>(folder + "/" + name + ".fbx");
    }

    // the window glass has to be able to glow at night (seen from outside), so emission is switched on, black
    private static void FixGlass()
    {
        foreach (string name in new[] { "Window_Glass", "Window_Glass_Cracked" })
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(ModelLibrary.MaterialDir + "/" + name + ".mat");
            if (m == null) continue;
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
        }
    }

    private static Material ModelMat(string name)
    {
        return AssetDatabase.LoadAssetAtPath<Material>(ModelLibrary.MaterialDir + "/" + name + ".mat");
    }

    // ---------------------------------------------------------------- materials

    private static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/" + name + ".mat");

    private static void BuildMaterials()
    {
        // the mess: see-through decals that fade as the player cleans
        Decal("Mess_Dust_A", "mess_dust_a", new Color(1f, 1f, 1f, 0.95f), false);
        Decal("Mess_Dust_B", "mess_dust_b", new Color(1f, 1f, 1f, 0.95f), false);
        Decal("Mess_Dust_C", "mess_dust_c", new Color(1f, 1f, 1f, 0.95f), false);
        Decal("Mess_Mud", "mess_mud", Color.white, false);
        Decal("Mess_StainFloor_A", "mess_stain_floor_a", Color.white, false);
        Decal("Mess_StainFloor_B", "mess_stain_floor_b", Color.white, false);
        Decal("Mess_StainWall_A", "mess_stain_wall_a", Color.white, false);
        Decal("Mess_StainWall_B", "mess_stain_wall_b", Color.white, false);
        Decal("Mess_Cobweb_A", "cobweb_corner_a", new Color(1f, 1f, 1f, 0.9f), true);
        Decal("Mess_Cobweb_B", "cobweb_corner_b", new Color(1f, 1f, 1f, 0.9f), true);
        Decal("Mess_Grime", "window_grime", Color.white, true);

        // particles and light
        Particles("Fx_Dust", "soft_dot", false, false, Color.white);
        Particles("Fx_Glow", "soft_dot", true, false, Color.white);
        Particles("Fx_Shaft", "light_shaft", true, true, Color.white);
        Particles("Fx_Stars", "soft_dot", true, false, Color.white);
        Particles("Fx_Rain", "rain_streak", false, true, RainTint);

        // the painted faces of the four signs
        for (int i = 0; i < 4; i++)
            ModelLibrary.MakeLit(MatDir + "/Sign_Face_L" + i + ".mat", Tex(ArtSigns, "sign_face_l" + i), Color.white, i == 3 ? 0.55f : 0.2f, 0f);

        // the sky
        Shader sky = Shader.Find("Skybox/Procedural");
        if (sky != null)
        {
            Material m = Mat("Sky");
            if (m == null)
            {
                m = new Material(sky);
                AssetDatabase.CreateAsset(m, MatDir + "/Sky.mat");
            }
            m.shader = sky;
            m.SetFloat("_SunDisk", 2f);
            m.SetFloat("_SunSize", 0.035f);
            m.SetFloat("_SunSizeConvergence", 6f);
            m.SetFloat("_AtmosphereThickness", 1f);
            m.SetColor("_SkyTint", new Color(0.5f, 0.52f, 0.55f));
            m.SetColor("_GroundColor", new Color(0.24f, 0.22f, 0.2f));
            m.SetFloat("_Exposure", 1.1f);
            EditorUtility.SetDirty(m);
        }
    }

    private static Material Decal(string name, string tex, Color tint, bool twoSided)
    {
        Material m = ModelLibrary.MakeLit(MatDir + "/" + name + ".mat", Tex(ArtWorld, tex), tint, 0.05f, 0f, null, null, true, false);
        ModelLibrary.PlainAlpha(m);
        m.SetFloat("_Cull", twoSided ? 0f : 2f);
        m.SetFloat("_ReceiveShadows", 1f);
        // a hair in front of what it sits on, the depth is shared with the floor
        m.renderQueue = (int)RenderQueue.Transparent - 50;
        EditorUtility.SetDirty(m);
        return m;
    }

    // soft particles that take the light of the lamps (breath, dust falling through the lamplight), and fade where
    // they touch a surface instead of cutting a hard line into it
    public static Material LitParticles(string name, string tex, Color tint)
    {
        Material m = Particles(name, tex, false, false, tint, "Universal Render Pipeline/Particles/Simple Lit");
        m.SetFloat("_SoftParticlesEnabled", 1f);
        m.SetFloat("_SoftParticlesNearFadeDistance", 0f);
        m.SetFloat("_SoftParticlesFarFadeDistance", 0.12f);
        m.EnableKeyword("_SOFTPARTICLES_ON");
        m.SetFloat("_ReceiveShadows", 0f);
        m.EnableKeyword("_RECEIVE_SHADOWS_OFF");
        EditorUtility.SetDirty(m);
        return m;
    }

    // a material on one of our own shaders, made once. Numbers tuned on it in the Inspector stay on a rebuild
    private static Material ShaderMat(string name, string shaderName)
    {
        string path = MatDir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogWarning("ShopWorld: shader " + shaderName + " missing, " + name + " not made");
            return null;
        }
        m = new Material(shader);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    private static Material Particles(string name, string tex, bool additive, bool twoSided, Color tint,
        string shaderName = "Universal Render Pipeline/Particles/Unlit")
    {
        Shader shader = Shader.Find(shaderName);
        string path = MatDir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = shader;
        m.SetTexture("_BaseMap", Tex(ArtWorld, tex));
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", additive ? 2f : 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", twoSided ? 0f : 2f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    // ---------------------------------------------------------------- data

    public static ItemSoundsSO ItemSounds => AssetDatabase.LoadAssetAtPath<ItemSoundsSO>(DataDir + "/ItemSounds.asset");
    public static MessSettingsSO MessSettings => AssetDatabase.LoadAssetAtPath<MessSettingsSO>(DataDir + "/MessSettings.asset");
    public static ReputationSettingsSO ReputationSettings => AssetDatabase.LoadAssetAtPath<ReputationSettingsSO>(DataDir + "/ReputationSettings.asset");
    public static AmbienceSoundsSO AmbienceSounds => AssetDatabase.LoadAssetAtPath<AmbienceSoundsSO>(DataDir + "/AmbienceSounds.asset");
    public static WorldLightingSO WorldLightingSettings => AssetDatabase.LoadAssetAtPath<WorldLightingSO>(DataDir + "/WorldLighting.asset");

    private static void BuildData()
    {
        // numbers are written once, when the asset is made. After that they belong to whoever balances the game;
        // a rebuild only fills sound slots that are empty
        WorldLightingSO light = LoadOrCreate<WorldLightingSO>(DataDir + "/WorldLighting.asset", out bool lightNew);
        if (lightNew || light.sunColor == null || light.sunIntensity == null || light.sunIntensity.length == 0) light.FillDefaults();
        EditorUtility.SetDirty(light);

        ItemSoundsSO items = LoadOrCreate<ItemSoundsSO>(DataDir + "/ItemSounds.asset", out bool itemsNew);
        if (itemsNew || items.kinds == null || items.kinds.Length == 0)
        {
            items.kinds = new[]
            {
                new ItemSoundsSO.Kind { kind = ItemSoundKind.Generic },
                new ItemSoundsSO.Kind { kind = ItemSoundKind.Glass },
                new ItemSoundsSO.Kind { kind = ItemSoundKind.Metal },
                new ItemSoundsSO.Kind { kind = ItemSoundKind.Cloth },
                new ItemSoundsSO.Kind { kind = ItemSoundKind.Stone },
                new ItemSoundsSO.Kind { kind = ItemSoundKind.Mirror },
            };
        }
        foreach (ItemSoundsSO.Kind k in items.kinds)
        {
            AudioClip[] place = Clips(AudioItems, "place_shelf");
            switch (k.kind)
            {
                case ItemSoundKind.Glass: Fill(ref k.pickup, Clips(AudioItems, "pickup_glass")); Fill(ref k.carry, Clips(AudioItems, "carry_glass")); break;
                case ItemSoundKind.Metal: Fill(ref k.pickup, Clips(AudioItems, "pickup_metal")); Fill(ref k.carry, Clips(AudioItems, "carry_metal")); break;
                case ItemSoundKind.Cloth: Fill(ref k.pickup, Clips(AudioItems, "pickup_cloth")); Fill(ref k.carry, Clips(AudioItems, "carry_cloth")); break;
                case ItemSoundKind.Stone: Fill(ref k.pickup, Clips(AudioItems, "pickup_stone")); Fill(ref k.carry, Clips(AudioItems, "carry_glass")); break;
                case ItemSoundKind.Mirror: Fill(ref k.pickup, Clips(AudioItems, "pickup_mirror")); Fill(ref k.carry, Clips(AudioItems, "carry_glass")); break;
                default: Fill(ref k.pickup, Clips(AudioItems, "pickup_metal")); Fill(ref k.carry, Clips(AudioItems, "carry_cloth")); break;
            }
            Fill(ref k.place, place);
        }
        Fill(ref items.slosh, Clips(AudioItems, "carry_slosh"));
        EditorUtility.SetDirty(items);

        MessSettingsSO mess = LoadOrCreate<MessSettingsSO>(DataDir + "/MessSettings.asset", out _);
        foreach (MessSettingsSO.Kind k in mess.kinds)
        {
            switch (k.kind)
            {
                case MessKind.Dust:
                case MessKind.Mud:
                    if (k.loop == null) k.loop = Clip(AudioShop, "broom_sweep");
                    break;
                case MessKind.Cobweb:
                    if (k.loop == null) k.loop = Clip(AudioShop, "broom_sweep");
                    Fill(ref k.bits, Clips(AudioShop, "cobweb_brush"));
                    k.bitEvery = Mathf.Max(k.bitEvery, 0.9f);
                    break;
                case MessKind.Litter:
                    Fill(ref k.bits, Clips(AudioShop, "litter_pickup"));
                    break;
                case MessKind.Stain:
                case MessKind.Grime:
                    if (k.loop == null) k.loop = Clip(AudioShop, "glass_wipe");
                    break;
            }
        }
        if (mess.doneSound == null) mess.doneSound = Clip(AudioShop, "clean_done");
        if (mess.puffSound == null) mess.puffSound = Clip(AudioShop, "dust_puff");
        EditorUtility.SetDirty(mess);

        ReputationSettingsSO rep = LoadOrCreate<ReputationSettingsSO>(DataDir + "/ReputationSettings.asset", out bool repNew);
        if (repNew) rep.prestigeForFullComfort = 45f;
        if (rep.starUp == null) rep.starUp = Clip(AudioShop, "rep_up");
        if (rep.starDown == null) rep.starDown = Clip(AudioShop, "rep_down");
        EditorUtility.SetDirty(rep);

        AmbienceSoundsSO amb = LoadOrCreate<AmbienceSoundsSO>(DataDir + "/AmbienceSounds.asset", out bool ambNew);
        if (amb.morning == null) amb.morning = Clip(AudioWorld, "amb_morning");
        if (amb.day == null) amb.day = Clip(AudioWorld, "amb_day");
        if (amb.evening == null) amb.evening = Clip(AudioWorld, "amb_evening");
        if (amb.night == null) amb.night = Clip(AudioWorld, "amb_night");
        if (amb.inside == null) amb.inside = Clip(AudioWorld, "amb_indoor");
        if (amb.dawnCall == null) amb.dawnCall = Clip(AudioWorld, "rooster");
        if (ambNew || amb.spots == null || amb.spots.Length == 0)
        {
            amb.spots = new[]
            {
                new AmbienceSoundsSO.Spot { name = "Crow", clips = Clips(AudioWorld, "crow_caw"), volume = 0.55f, every = new Vector2(30f, 80f), night = false, distance = 18f },
                new AmbienceSoundsSO.Spot { name = "Owl", clips = Clips(AudioWorld, "owl_hoot"), volume = 0.6f, every = new Vector2(35f, 90f), morning = false, day = false, distance = 20f },
                new AmbienceSoundsSO.Spot { name = "Wind on the shutters", clips = Clips(AudioWorld, "wind_shutter"), volume = 0.5f, every = new Vector2(40f, 110f), morning = false, day = false, distance = 8f },
                new AmbienceSoundsSO.Spot { name = "Floor creak", clips = Clips(AudioWorld, "creak_floor"), volume = 0.4f, every = new Vector2(25f, 70f), whenOutside = false, fromInsideTheShop = true, distance = 6f },
                new AmbienceSoundsSO.Spot { name = "Beam creak", clips = Clips(AudioWorld, "creak_beam"), volume = 0.45f, every = new Vector2(40f, 120f), whenOutside = false, fromInsideTheShop = true, distance = 8f },
                new AmbienceSoundsSO.Spot { name = "Mice", clips = Clips(AudioWorld, "mouse_scurry"), volume = 0.5f, every = new Vector2(20f, 60f), whenOutside = false, fromInsideTheShop = true, onlyWhenDirtierThan = 0.45f, distance = 6f },
            };
        }
        EditorUtility.SetDirty(amb);

        // boots on the boards and the small noises people make
        CustomerSoundsSO people = LoadOrCreate<CustomerSoundsSO>(CustomerSoundsPath, out _);
        Fill(ref people.heavySteps, Clips(AudioCustomers, "cust_steps_heavy"));
        Fill(ref people.lightSteps, Clips(AudioCustomers, "cust_steps_light"));
        Fill(ref people.browsing, Join(Clips(AudioCustomers, "cust_hmm"), Clips(AudioCustomers, "cust_throat")));
        Fill(ref people.waiting, Join(Clips(AudioCustomers, "cust_cough"), Clips(AudioCustomers, "cust_sigh"), Clips(AudioCustomers, "cust_throat")));
        Fill(ref people.pleased, Clips(AudioCustomers, "cust_pleased"));
        Fill(ref people.unhappy, Clips(AudioCustomers, "cust_grumble"));
        EditorUtility.SetDirty(people);

        // the good finds announce themselves
        for (int tier = 0; tier < 5; tier++)
        {
            RaritySO r = ShopContentBuilder.Rarity(tier);
            if (r == null) continue;
            if (tier >= 2 && r.pickupSting == null) r.pickupSting = Clip(AudioItems, tier >= 4 ? "pickup_legendary" : "pickup_rare");
            r.stingVolume = tier >= 4 ? 0.85f : 0.55f;
            r.sparkle = tier >= 3;
            r.forgeries = tier >= 2; // nobody forges an old jar
            EditorUtility.SetDirty(r);
        }
    }

    public const string CustomerSoundsPath = Root + "/Data/World/CustomerSounds.asset";

    private static AudioClip[] Join(params AudioClip[][] sets)
    {
        List<AudioClip> all = new List<AudioClip>();
        foreach (AudioClip[] set in sets)
            if (set != null) all.AddRange(set);
        return all.ToArray();
    }

    private static void Fill(ref AudioClip[] slot, AudioClip[] clips)
    {
        bool empty = slot == null || slot.Length == 0;
        if (!empty) foreach (AudioClip c in slot) if (c == null) { empty = true; break; }
        if (empty && clips != null && clips.Length > 0) slot = clips;
    }

    // what each product sounds like in the hands. The jars and the venom vial have a little liquid in them
    public static void SoundOf(ProductSO product)
    {
        if (product == null) return;
        switch (product.productName)
        {
            case "Old Jar": product.soundKind = ItemSoundKind.Glass; product.sloshes = true; break;
            case "Rusty Can": product.soundKind = ItemSoundKind.Metal; product.sloshes = true; break;
            case "Snake Venom": product.soundKind = ItemSoundKind.Glass; product.sloshes = true; break;
            case "Bandages": product.soundKind = ItemSoundKind.Cloth; product.sloshes = false; break;
            case "Pistol Ammo": product.soundKind = ItemSoundKind.Metal; product.sloshes = false; break;
            case "Amethyst": product.soundKind = ItemSoundKind.Stone; product.sloshes = false; break;
            case "King's Mirror": product.soundKind = ItemSoundKind.Mirror; product.sloshes = false; break;
        }
        EditorUtility.SetDirty(product);
    }

    // ---------------------------------------------------------------- the things to order

    private class LevelDef
    {
        public string name, features;
        public int cost, prestige;
        public LevelDef(string name, int cost, int prestige, string features)
        {
            this.name = name;
            this.cost = cost;
            this.prestige = prestige;
            this.features = features;
        }
    }

    public static ShopUpgradeSO Upgrade(string file) => AssetDatabase.LoadAssetAtPath<ShopUpgradeSO>(UpgradeDir + "/" + file + ".asset");

    private static void BuildUpgrades()
    {
        AudioClip build = Clip(AudioShop, "upgrade_build");
        AudioClip done = Clip(AudioShop, "upgrade_done");

        MakeUpgrade("Floor", "Floor", UpgradeGroup.Shop, 0, MessSurface.Floor, build,
            "The boards under everyone's feet. Customers notice a rotten floor first.",
            new LevelDef("Rotten boards", 0, 0, "Gaps, rot and nail heads\nThe first thing people notice"),
            new LevelDef("Scrubbed boards", 60, 3, "The rotten boards replaced\nScrubbed with lye until pale"),
            new LevelDef("Oiled oak", 220, 6, "Warm oak boards\nOiled to a soft shine"),
            new LevelDef("Patterned tiles", 520, 10, "Cement tiles in a four petal pattern\nThe envy of the village"));

        MakeUpgrade("Walls", "Walls", UpgradeGroup.Shop, 1, MessSurface.Wall, build,
            "What the shop looks like on the inside.",
            new LevelDef("Cracked plaster", 0, 0, "Water stains and mould\nLaths showing through the holes"),
            new LevelDef("Fresh limewash", 50, 3, "Cracks filled, walls limewashed\nBrighter, cleaner, smells of lime"),
            new LevelDef("Oak wainscot", 180, 6, "Oak panelling up to the chair rail\nSage paint above"),
            new LevelDef("Damask wallpaper", 420, 10, "Green and gold damask over the oak\nA proper merchant's shop"));

        MakeUpgrade("Windows", "Windows", UpgradeGroup.Shop, 2, MessSurface.Window, build,
            "Light, and a look inside for passers-by.",
            new LevelDef("Boarded up", 0, 0, "Planks over the front windows\nCracked panes on the sides"),
            new LevelDef("New panes", 45, 2, "Boards off, new glass in\nDaylight comes in again"),
            new LevelDef("Curtains", 120, 4, "Heavy drapes tied back\nThe front looks cared for"));

        MakeUpgrade("Lighting", "Lighting", UpgradeGroup.Lighting, 0, MessSurface.None, done,
            "How the shop is lit, day and night.",
            new LevelDef("Tallow candles", 0, 0, "A few candles in the windows\nDim, smoky, everything in shadow"),
            new LevelDef("Hanging oil lamps", 80, 3, "Four oil lamps under the beams\nYou can see what you sell"),
            new LevelDef("Brass sconces", 240, 6, "Brass wall lamps on top of the oil lamps\nWarm light into every corner"),
            new LevelDef("Chandelier", 600, 9, "A six arm chandelier in the middle\nThe brightest room in the village"));

        MakeUpgrade("Sign", "Shop sign", UpgradeGroup.Outside, 0, MessSurface.None, build,
            "The board over the porch. How people find you, and what they think before they come in.",
            new LevelDef("Scrawled plank", 0, 0, "SHOP, painted by somebody in a hurry"),
            new LevelDef("Painted board", 45, 2, "GOODS & CURIOS\nCream letters on green"),
            new LevelDef("Carved sign", 160, 4, "CURIOSITIES & SUNDRIES\nCarved and gilded letters"),
            new LevelDef("Gilded sign", 380, 7, "THE CURIO EMPORIUM\nGold leaf, two lanterns that light up at dusk"));

        MakeUpgrade("Facade", "Facade", UpgradeGroup.Outside, 1, MessSurface.None, build,
            "The outside walls, seen from the road.",
            new LevelDef("Weathered boards", 0, 0, "Grey boards, the paint long gone"),
            new LevelDef("Tarred boards", 90, 2, "Boards sealed with dark tar\nKeeps the rain out"),
            new LevelDef("Oxblood paint", 260, 5, "Oxblood boards, cream trim\nFlower boxes under the windows"));

        MakeUpgrade("Rug", "Runner rug", UpgradeGroup.Decor, 0, MessSurface.None, done, "A long rug down the middle of the shop.",
            new LevelDef("Bare floor", 0, 0, ""), new LevelDef("Persian runner", 70, 2, "A long worn runner from the door\nSoftens every step"));
        MakeUpgrade("Clock", "Grandfather clock", UpgradeGroup.Decor, 1, MessSurface.None, done, "A tall clock that ticks and strikes the hours.",
            new LevelDef("No clock", 0, 0, ""), new LevelDef("Grandfather clock", 180, 3, "Ticks all day, strikes every hour\nKeeps the shop company"));
        MakeUpgrade("Gramophone", "Gramophone", UpgradeGroup.Decor, 2, MessSurface.None, done, "Music while people browse.",
            new LevelDef("Silence", 0, 0, ""), new LevelDef("Gramophone", 260, 4, "An old waltz on a side table\nE to start or stop the record"));
        MakeUpgrade("Paintings", "Paintings", UpgradeGroup.Decor, 3, MessSurface.None, done, "Something on the walls.",
            new LevelDef("Bare walls", 0, 0, ""), new LevelDef("Two oil paintings", 140, 3, "A masked portrait and a moonlit village\nIn heavy gilt frames"));
        MakeUpgrade("Flowers", "Dried flowers", UpgradeGroup.Decor, 4, MessSurface.None, done, "A small touch on the counter.",
            new LevelDef("Nothing", 0, 0, ""), new LevelDef("Dried flowers", 25, 1, "A vase of dried flowers and wheat\nOn the counter"));
    }

    private static void MakeUpgrade(string file, string display, UpgradeGroup group, int order, MessSurface clears, AudioClip sound,
        string description, params LevelDef[] defs)
    {
        ShopUpgradeSO up = LoadOrCreate<ShopUpgradeSO>(UpgradeDir + "/" + file + ".asset", out bool created);
        if (created || up.levels == null || up.levels.Length == 0)
        {
            up.displayName = display;
            up.description = description;
            up.group = group;
            up.order = order;
            up.clearsMess = clears;
            up.levels = new ShopUpgradeSO.Level[defs.Length];
            for (int i = 0; i < defs.Length; i++)
                up.levels[i] = new ShopUpgradeSO.Level { name = defs[i].name, features = defs[i].features, cost = defs[i].cost, prestige = defs[i].prestige };
        }
        if (up.buildSound == null) up.buildSound = sound;
        for (int i = 0; i < up.levels.Length; i++)
            if (up.levels[i] != null && up.levels[i].preview == null)
                up.levels[i].preview = AssetDatabase.LoadAssetAtPath<Sprite>(PreviewDir + "/upgrade_" + file.ToLowerInvariant() + "_" + i + ".png");
        EditorUtility.SetDirty(up);
    }

    // ---------------------------------------------------------------- storage racks in the storeroom

    private static void BuildStorageRackType()
    {
        ShelfTypeSO type = LoadOrCreate<ShelfTypeSO>(StorageRackTypePath, out bool created);
        if (created || type.levels == null || type.levels.Length == 0)
        {
            type.displayName = "Storage Rack";
            type.description = "Stock waiting in the back. Customers never see it.";
            type.levels = new[]
            {
                new ShelfTypeSO.Level { name = "Rough rack", features = "Nine spaces\nHolds 3 of the same item per space", stackSize = 3, cost = 0 },
                new ShelfTypeSO.Level { name = "Braced rack", features = "Holds 5 of the same item per space\nCross braces, no more sagging", stackSize = 5, cost = 90 },
                new ShelfTypeSO.Level { name = "Storeroom shelving", features = "Holds 8 of the same item per space\nDeep boards, labelled bins", stackSize = 8, cost = 220 },
            };
        }
        EditorUtility.SetDirty(type);
    }

    // ---------------------------------------------------------------- post fx

    private static void BuildProfile()
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
        }

        Tonemapping tone = Get<Tonemapping>(profile);
        tone.mode.Override(TonemappingMode.ACES);

        Bloom bloom = Get<Bloom>(profile);
        bloom.threshold.Override(1.05f);
        bloom.intensity.Override(0.55f);
        bloom.scatter.Override(0.68f);
        bloom.tint.Override(new Color(1f, 0.86f, 0.7f));

        ColorAdjustments grade = Get<ColorAdjustments>(profile);
        grade.postExposure.Override(0f);
        grade.contrast.Override(14f);
        grade.saturation.Override(-14f);
        grade.colorFilter.Override(new Color(1f, 0.97f, 0.92f));

        WhiteBalance balance = Get<WhiteBalance>(profile);
        balance.temperature.Override(0f);

        Vignette vignette = Get<Vignette>(profile);
        vignette.intensity.Override(0.28f);
        vignette.smoothness.Override(0.45f);
        vignette.color.Override(new Color(0.05f, 0.03f, 0.02f));

        FilmGrain grain = Get<FilmGrain>(profile);
        grain.type.Override(FilmGrainLookup.Medium1);
        grain.intensity.Override(0.16f);
        grain.response.Override(0.75f);

        // cold shadows, warm lights: lamp light against the night
        SplitToning split = Get<SplitToning>(profile);
        split.shadows.Override(new Color(0.35f, 0.42f, 0.5f));
        split.highlights.Override(new Color(0.62f, 0.52f, 0.4f));
        split.balance.Override(-15f);

        EditorUtility.SetDirty(profile);
    }

    private static T Get<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (profile.TryGet(out T existing)) return existing;
        T c = profile.Add<T>(true);
        c.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(c, profile);
        return c;
    }

    public static VolumeProfile Profile => AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);

    // ================================================================ the scene

    // everything the building holds. Positions in world space, the building's origin sits at 0,0,0
    public class Built
    {
        public GameObject root;
        public Renderer[] windows;
        public Transform bedPoint;
        public Transform deskTop;
    }

    // hall X -6..6 Z -4..6, storeroom Z 6..10, floor at y 0, ceiling 3
    public static Built BuildInScene(Transform parent)
    {
        Built built = new Built();
        GameObject root = new GameObject("ShopBuilding");
        root.transform.SetParent(parent, false);
        built.root = root;

        GameObject buildingModel = Model(BuildingDir, "ShopBuilding");
        GameObject shell = (GameObject)PrefabUtility.InstantiatePrefab(buildingModel);
        shell.name = "Shell";
        shell.transform.SetParent(root.transform, false);
        shell.transform.localRotation = ModelFix;

        // walls you can't walk through, floors you can stand on
        foreach (MeshRenderer r in shell.GetComponentsInChildren<MeshRenderer>(true))
        {
            string n = r.gameObject.name;
            if (n.StartsWith("Curtain") || n.StartsWith("Glass")) continue;
            if (r.GetComponent<MeshCollider>() == null) r.gameObject.AddComponent<MeshCollider>();
        }
        // the roof and everything up high stays out of the customers' navmesh
        foreach (string n in new[] { "Roof", "Porch_Roof", "Ceiling_Hall", "Ceiling_Store", "Beams_Hall", "Beams_Store", "Chimney", "Curtain_Doorway", "Gable_Vent", "Door_Front" })
            IgnoreNav(Find(shell, n));
        foreach (string n in new[] { "Glass_FrontL", "Glass_FrontR", "Glass_SideL", "Glass_SideR", "Glass_Store" })
            IgnoreNav(Find(shell, n));

        ShopInterior interior = root.AddComponent<ShopInterior>();
        interior.SetRooms(new[]
        {
            new Bounds(new Vector3(0f, 1.5f, 1f), new Vector3(11.8f, 3f, 9.8f)),
            new Bounds(new Vector3(0f, 1.5f, 8f), new Vector3(11.8f, 3f, 3.8f)),
        });

        Transform props = Child(root, "Props");
        Transform lamps = Child(root, "Lamps");
        Transform upgrades = Child(root, "Upgrades");
        Transform mess = Child(root, "Mess");
        IgnoreNav(lamps);
        IgnoreNav(mess);
        IgnoreNav(upgrades);

        List<Renderer> windows = new List<Renderer>();
        foreach (string n in new[] { "Glass_FrontL", "Glass_FrontR", "Glass_SideL", "Glass_SideR", "Glass_Store" })
        {
            Transform g = Find(shell, n);
            if (g != null && g.GetComponent<Renderer>() != null) windows.Add(g.GetComponent<Renderer>());
        }
        built.windows = windows.ToArray();

        BuildUpgradeLooks(shell, upgrades, lamps);
        BuildStoreroom(props, lamps, built, shell);
        BuildDoorBell(shell, props);
        BuildShafts(shell, root.transform);
        BuildMess(mess, shell);
        AddGramophoneStandIn(props);

        return built;
    }

    // ---------------------------------------------------------------- upgrades in the room

    private static void BuildUpgradeLooks(GameObject shell, Transform upgrades, Transform lamps)
    {
        // floor: the hall boards swap material
        {
            UpgradeLook look = Look(upgrades, "Floor");
            Renderer floor = R(shell, "Floor_Hall");
            if (floor != null)
                look.AddMaterial(floor, Slot(floor, "Shop_Floor"), ModelMat("Shop_Floor_L0"), ModelMat("Shop_Floor_L1"), ModelMat("Shop_Floor_L2"), ModelMat("Shop_Floor_L3"));
        }

        // walls: plaster, limewash, wainscot with sage above, damask
        {
            UpgradeLook look = Look(upgrades, "Walls");
            Renderer walls = R(shell, "Walls_Hall");
            if (walls != null)
                look.AddMaterial(walls, Slot(walls, "Shop_Wall"), ModelMat("Shop_Wall_L0"), ModelMat("Shop_Wall_L1"), ModelMat("Shop_Wall_L2"), ModelMat("Shop_Wall_L3"));
            Transform wainscot = Find(shell, "Wainscot_Hall");
            Transform baseboard = Find(shell, "Baseboard_Hall");
            if (wainscot != null) look.AddObjects(wainscot.gameObject, 2);
            if (baseboard != null) look.AddObjects(baseboard.gameObject, 0, 1);
        }

        // facade: the outside boards and trim, flower boxes at the end
        {
            UpgradeLook look = Look(upgrades, "Facade");
            Renderer ext = R(shell, "Walls_Exterior");
            if (ext != null)
                look.AddMaterial(ext, Slot(ext, "Exterior_Siding"), ModelMat("Exterior_Siding_L0"), ModelMat("Exterior_Siding_L1"), ModelMat("Exterior_Siding_L2"));
            Renderer trim = R(shell, "Trim_Exterior");
            if (trim != null)
                look.AddMaterial(trim, Slot(trim, "Exterior_Trim"), ModelMat("Exterior_Trim_L0"), ModelMat("Exterior_Trim_L1"), ModelMat("Exterior_Trim_L2"));
            foreach (float x in new[] { -3.6f, 3.6f })
            {
                GameObject box = Place(FurnishDir, "FlowerBox", look.transform, new Vector3(x, 0.6f, -4.12f), 0f);
                if (box != null) look.AddObjects(box, 2);
            }
        }

        // windows: boards and cracked panes, then new glass, then curtains
        {
            UpgradeLook look = Look(upgrades, "Windows");
            foreach (string g in new[] { "Glass_FrontL", "Glass_FrontR", "Glass_SideL", "Glass_SideR", "Glass_Store" })
            {
                Renderer glass = R(shell, g);
                if (glass != null) look.AddMaterial(glass, 0, ModelMat("Window_Glass_Cracked"), ModelMat("Window_Glass"));
            }
            foreach (float x in new[] { -3.6f, 3.6f })
            {
                GameObject boards = Place(FurnishDir, "WindowBoards_Wide", look.transform, new Vector3(x, 1.6f, -4.13f), 0f);
                if (boards != null) look.AddObjects(boards, 0, 0);
                GameObject curtains = Place(FurnishDir, "Curtains_Window", look.transform, new Vector3(x, 2.42f, -3.86f), 180f);
                if (curtains != null) look.AddObjects(curtains, 2);
            }
        }

        // the sign over the porch: one model per level, the lettering is our own texture
        {
            UpgradeLook look = Look(upgrades, "Sign");
            Vector3 at = Anchor(shell, "SignAnchor", new Vector3(0f, 4.05f, -4.12f));
            for (int i = 0; i < 4; i++)
            {
                GameObject sign = Place(FurnishDir, "Sign_L" + i, look.transform, at, 0f);
                if (sign == null) continue;
                SetSlotMaterial(sign, "Sign_Face_L" + i, Mat("Sign_Face_L" + i));
                if (i == 3) AddLanterns(sign);
                look.AddObjects(sign, i, i);
            }
        }

        // the lamps
        {
            UpgradeLook look = Look(upgrades, "Lighting");
            GameObject candles = new GameObject("Candles");
            candles.transform.SetParent(look.transform, false);
            foreach (float x in new[] { -3.6f, 3.6f })
                Lamp(candles.transform, "Lamp_Candle", new Vector3(x, 0.93f, -3.8f), 0f, 2.2f, 5f, new Color(1f, 0.6f, 0.3f), false, 0.16f);
            // two more, on the floor by the back wall, dripping onto a saucer
            Lamp(candles.transform, "Lamp_Candle", new Vector3(-1.3f, 0f, 5.6f), 0f, 1.8f, 4.5f, new Color(1f, 0.6f, 0.3f), true, 0.16f);
            Lamp(candles.transform, "Lamp_Candle", new Vector3(1.4f, 0f, 5.65f), 0f, 1.8f, 4.5f, new Color(1f, 0.6f, 0.3f), false, 0.16f);
            look.AddObjects(candles, 0, 0);

            GameObject hanging = new GameObject("Hanging lamps");
            hanging.transform.SetParent(look.transform, false);
            for (int i = 1; i <= 4; i++)
            {
                Vector3 at = Anchor(shell, "LampHall_" + i, new Vector3(i % 2 == 1 ? -3f : 3f, 2.78f, i <= 2 ? -1f : 3f));
                GameObject lamp = Lamp(hanging.transform, "Lamp_Hanging", at, 0f, 3.2f, 7.5f, new Color(1f, 0.72f, 0.44f), i <= 2, 0.08f);
                Shake(lamp, ThunderShake.Kind.Swing, 2.4f, 0.8f + 0.06f * i, 0.7f);
            }
            look.AddObjects(hanging, 1);

            GameObject sconces = new GameObject("Sconces");
            sconces.transform.SetParent(look.transform, false);
            for (int i = 1; i <= 4; i++)
            {
                Vector3 fallback = new Vector3(i % 2 == 1 ? -1.7f : 1.7f, 2f, i <= 2 ? -3.88f : 5.88f);
                Vector3 at = Anchor(shell, "Sconce_" + i, fallback);
                // the open door leaf lies flat against the front wall up to x -2.09, so the two front sconces
                // move out to x 2.4, clear of it and still short of the windows
                if (i <= 2) at.x = i == 1 ? -2.4f : 2.4f;
                Lamp(sconces.transform, "Lamp_Sconce", at, i <= 2 ? 180f : 0f, 1.9f, 5f, new Color(1f, 0.74f, 0.46f), false, 0.08f);
            }
            look.AddObjects(sconces, 2);

            GameObject chandelier = new GameObject("Chandelier");
            chandelier.transform.SetParent(look.transform, false);
            GameObject crown = Lamp(chandelier.transform, "Lamp_Chandelier", Anchor(shell, "LampChandelier", new Vector3(0f, 2.78f, 1f)), 0f, 5.5f, 12f, new Color(1f, 0.76f, 0.5f), true, 0.06f);
            // heavier: swings less and slower
            Shake(crown, ThunderShake.Kind.Swing, 1.3f, 0.6f, 0.55f);
            look.AddObjects(chandelier, 3);
        }

        // decorations, each one bought once
        {
            UpgradeLook rug = Look(upgrades, "Rug");
            GameObject r = Place(FurnishDir, "Rug_Runner", rug.transform, new Vector3(0f, 0.004f, 0.9f), 0f);
            if (r != null) { rug.AddObjects(r, 1); IgnoreNav(r.transform); }

            UpgradeLook clock = Look(upgrades, "Clock");
            GameObject c = Place(FurnishDir, "GrandfatherClock", clock.transform, new Vector3(-5.62f, 0f, -3.35f), -90f);
            if (c != null)
            {
                clock.AddObjects(c, 1);
                Collide(c);
                GrandfatherClock gc = c.AddComponent<GrandfatherClock>();
                SetRef(gc, "pendulum", Find(c, "Pendulum"));
                SetRef(gc, "hourHand", Find(c, "Hand_Hour"));
                SetRef(gc, "minuteHand", Find(c, "Hand_Minute"));
                SetRef(gc, "tickLoop", Clip(AudioShop, "clock_tick"));
                SetRef(gc, "strike", Clip(AudioShop, "clock_chime"));
            }

            UpgradeLook gram = Look(upgrades, "Gramophone");
            GameObject holder = new GameObject("Gramophone corner");
            holder.transform.SetParent(gram.transform, false);
            GameObject table = Place(FurnishDir, "SideTable", holder.transform, new Vector3(5.45f, 0f, 1.95f), 90f);
            GameObject g = Place(FurnishDir, "Gramophone", holder.transform, new Vector3(5.45f, 0.72f, 1.95f), 90f);
            if (table != null) Collide(table);
            if (g != null)
            {
                Collide(g);
                Gramophone gp = g.AddComponent<Gramophone>();
                SetRef(gp, "record", Find(g, "Record"));
                SetRef(gp, "music", Clip(AudioShop, "gramophone"));
                SetRef(gp, "needle", Clip(AudioItems, "place_shelf"));
            }
            gram.AddObjects(holder, 1);

            UpgradeLook paint = Look(upgrades, "Paintings");
            GameObject frames = new GameObject("Frames");
            frames.transform.SetParent(paint.transform, false);
            Shake(Place(FurnishDir, "PictureFrame_Wide", frames.transform, new Vector3(5.88f, 1.8f, 0f), 90f), ThunderShake.Kind.Knock, 1.6f, 1.4f, 1.2f);
            Shake(Place(FurnishDir, "PictureFrame_Tall", frames.transform, new Vector3(-5.88f, 1.65f, 4.7f), -90f), ThunderShake.Kind.Knock, 1.8f, 1.3f, 1.2f);
            paint.AddObjects(frames, 1);

            UpgradeLook flowers = Look(upgrades, "Flowers");
            GameObject v = Place(FurnishDir, "Vase_DriedFlowers", flowers.transform, new Vector3(4.42f, 0.98f, -0.75f), 90f);
            if (v != null) flowers.AddObjects(v, 1);
        }

        // the porch lamp burns from dusk
        Lamp(lamps, "Lamp_Porch", Anchor(shell, "PorchLamp", new Vector3(1.15f, 2.2f, -4.12f)), 0f, 2.2f, 7f, new Color(1f, 0.68f, 0.38f), true, 0.1f, LampFixture.When.WhenDark);

        // the shell's own objects start at level 0 too, so the scene looks right before play
        foreach (UpgradeLook look in upgrades.GetComponentsInChildren<UpgradeLook>(true)) look.Apply(0);
    }

    // the thunder moves it: lamps swing on their chains, frames knock against the wall
    private static void Shake(GameObject go, ThunderShake.Kind kind, float strength, float frequency, float settle)
    {
        if (go == null) return;
        ThunderShake shake = go.AddComponent<ThunderShake>();
        SetEnum(shake, "kind", (int)kind);
        SetFloat(shake, "strength", strength);
        SetFloat(shake, "frequency", frequency);
        SetFloat(shake, "settle", settle);
    }

    private static UpgradeLook Look(Transform parent, string file)
    {
        GameObject go = new GameObject(file);
        go.transform.SetParent(parent, false);
        UpgradeLook look = go.AddComponent<UpgradeLook>();
        look.Setup(Upgrade(file));
        return look;
    }

    // small brass lanterns on the gilded sign, lit at dusk
    private static void AddLanterns(GameObject sign)
    {
        foreach (string n in new[] { "LightPoint_L", "LightPoint_R" })
        {
            Transform p = Find(sign, n);
            if (p == null) continue;
            GameObject go = new GameObject("Lantern light");
            go.transform.SetParent(p, false);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 3.5f;
            l.intensity = 1.2f;
            l.color = new Color(1f, 0.7f, 0.4f);
            l.shadows = LightShadows.None;
            LampFixture f = go.AddComponent<LampFixture>();
            SetRef(f, "lamp", l);
            SetEnum(f, "when", (int)LampFixture.When.WhenDark);
        }
    }

    // a lamp model with a real light at its LightPoint, a flickering flame and a quiet hiss
    private static GameObject Lamp(Transform parent, string model, Vector3 at, float yaw, float intensity, float range, Color color,
        bool shadows, float flicker, LampFixture.When when = LampFixture.When.Always)
    {
        GameObject go = Place(FurnishDir, model, parent, at, yaw);
        if (go == null)
        {
            go = new GameObject(model);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
        }

        Transform point = Find(go, "LightPoint");
        GameObject lightGo = new GameObject("Light");
        lightGo.transform.SetParent(point != null ? point : go.transform, false);
        if (point == null) lightGo.transform.localPosition = Vector3.down * 0.3f;

        Light l = lightGo.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = range;
        l.intensity = intensity;
        l.color = color;
        l.shadows = shadows && LampShadows ? LightShadows.Soft : LightShadows.None;
        l.shadowStrength = 0.85f;
        l.shadowNearPlane = 0.15f;

        List<Renderer> flames = new List<Renderer>();
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (model != "Lamp_Porch") r.shadowCastingMode = ShadowCastingMode.Off;
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null) continue;
                // the light sits inside the flame and the glass, if they cast shadows the lamp lights nothing
                if (m.name.Contains("Flame") || m.name.Contains("Glass") || m.name.Contains("Fire"))
                    r.shadowCastingMode = ShadowCastingMode.Off;
                if (m.name.Contains("Flame") || m.name.Contains("Fire")) { flames.Add(r); break; }
            }
        }

        LampFixture fixture = go.AddComponent<LampFixture>();
        SetRef(fixture, "lamp", l);
        SetRefArray(fixture, "flames", flames.ToArray());
        SetEnum(fixture, "when", (int)when);
        SetFloat(fixture, "flicker", flicker);
        AudioClip hiss = Clip(AudioShop, "lamp_flame");
        if (hiss != null && model != "Lamp_Candle")
        {
            SetRef(fixture, "loop", hiss);
            SetFloat(fixture, "loopVolume", 0.12f);
            SetFloat(fixture, "loopRange", 3f);
        }
        return go;
    }

    // ---------------------------------------------------------------- storeroom

    private static void BuildStoreroom(Transform props, Transform lamps, Built built, GameObject shell)
    {
        Transform store = Child(props.gameObject, "Storeroom");

        // the desk with the ledger, facing the doorway
        GameObject desk = Place(StoreDir, "LedgerDesk", store, new Vector3(0f, 0f, 9.45f), 0f);
        if (desk != null) Collide(desk);
        // pushed aside to the right end of the desk, so the front stays free to walk up to the ledger
        GameObject chair = Place(StoreDir, "Chair", store, new Vector3(1.05f, 0f, 8.95f), 115f);
        if (chair != null) Collide(chair);
        GameObject deskTop = new GameObject("DeskTop");
        deskTop.transform.SetParent(store, false);
        deskTop.transform.position = new Vector3(0f, 0.78f, 9.45f);
        built.deskTop = deskTop.transform;

        // the bed against the right wall
        GameObject cot = Place(StoreDir, "Cot", store, new Vector3(5.38f, 0f, 8.3f), 90f);
        if (cot != null) Collide(cot);
        built.bedPoint = cot != null ? cot.transform : null;

        // the stove in the back right, its pipe goes up to the flue
        Vector3 flue = new Vector3(3.2f, 0f, 9.4f);
        GameObject stove = Place(StoreDir, "Stove", store, flue, 0f);
        if (stove != null)
        {
            Collide(stove);
            Transform fire = Find(stove, "FirePoint");
            GameObject lightGo = new GameObject("Fire light");
            lightGo.transform.SetParent(fire != null ? fire : stove.transform, false);
            if (fire == null) lightGo.transform.localPosition = new Vector3(0f, 0.4f, -0.3f);
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 4.5f;
            l.intensity = 1.6f;
            l.color = new Color(1f, 0.5f, 0.22f);
            l.shadows = LightShadows.None;
            LampFixture f = stove.AddComponent<LampFixture>();
            SetRef(f, "lamp", l);
            SetFloat(f, "flicker", 0.28f);
            SetFloat(f, "flickerSpeed", 4f);
            List<Renderer> flames = new List<Renderer>();
            foreach (Renderer r in stove.GetComponentsInChildren<Renderer>(true))
                foreach (Material m in r.sharedMaterials)
                    if (m != null && m.name.Contains("Fire")) { flames.Add(r); break; }
            SetRefArray(f, "flames", flames.ToArray());
            SetRef(f, "loop", Clip(AudioShop, "stove_fire"));
            SetFloat(f, "loopVolume", 0.5f);
            SetFloat(f, "loopRange", 6f);
        }

        // storage racks: two against the partition either side of the doorway, one at the back
        Rack(store, "Storeroom rack (left)", new Vector3(-3.2f, 0f, 6.45f), 180f);
        Rack(store, "Storeroom rack (right)", new Vector3(3.2f, 0f, 6.45f), 180f);
        Rack(store, "Storeroom rack (back)", new Vector3(-3.9f, 0f, 9.55f), 0f);

        // clutter: crates, a barrel, sacks, tools, a wash stand
        Dress(store, "Crate_Large", new Vector3(5.35f, 0f, 6.55f), 8f);
        Dress(store, "Crate_Small", new Vector3(5.2f, 0.6f, 6.6f), -14f, false);
        Dress(store, "Barrel", new Vector3(1.75f, 0f, 9.55f), 30f);
        Dress(store, "Sack_Pile", new Vector3(-1.9f, 0f, 9.45f), 5f);
        Dress(store, "Crate_Open", new Vector3(-5.45f, 0f, 9.45f), -80f);
        Dress(store, "WashBasin", new Vector3(-5.5f, 0f, 6.65f), -90f);
        Dress(store, "Broom", new Vector3(-5.8f, 0f, 7.15f), -90f, false, new Vector3(0f, 0f, -12f));
        Dress(store, "Bucket_Rag", new Vector3(-4.85f, 0f, 7.0f), 25f);
        PlaceWall(store, "ToolRack_Wall", new Vector3(-5.9f, 1.55f, 8.2f), -90f);
        PlaceWall(store, "WallShelf_Jars", new Vector3(1.6f, 1.65f, 9.9f), 0f);
        // the cleaning bench goes on the left wall (ShopTestSceneBuilder places that prefab)

        foreach (Renderer r in store.GetComponentsInChildren<Renderer>(true))
            r.shadowCastingMode = ShadowCastingMode.Off;

        // a lamp over the desk, a candle on it
        Lamp(lamps, "Lamp_Hanging", Anchor(shell, "LampStore_1", new Vector3(0f, 2.78f, 8.5f)), 0f, 2.6f, 6.5f, new Color(1f, 0.7f, 0.42f), true, 0.08f);
        Lamp(lamps, "Lamp_Candle", new Vector3(0.45f, 0.78f, 9.6f), 0f, 0.9f, 2.6f, new Color(1f, 0.6f, 0.3f), false, 0.16f);
        // and one by the hall counter that stays whatever lamps are bought
        Lamp(lamps, "Lamp_Candle", new Vector3(4.42f, 0.98f, 0.9f), 0f, 1.6f, 4f, new Color(1f, 0.6f, 0.3f), true, 0.16f);
    }

    private static void Rack(Transform parent, string label, Vector3 at, float yaw)
    {
        GameObject go = new GameObject(label);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));

        GameObject model = Place(StoreDir, "StorageRack", go.transform, at, yaw);
        if (model != null) Collide(model);

        Shelf shelf = go.AddComponent<Shelf>();
        SetRef(shelf, "shelfType", AssetDatabase.LoadAssetAtPath<ShelfTypeSO>(StorageRackTypePath));
        SetBool(shelf, "forSale", false);

        NavMeshObstacle obstacle = go.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.center = new Vector3(0f, 0.95f, 0f);
        obstacle.size = new Vector3(2f, 1.9f, 0.6f);
        obstacle.carving = true;

        GameObject slots = new GameObject("Slots");
        slots.transform.SetParent(go.transform, false);
        float[] heights = { 0.12f, 0.78f, 1.44f };
        float[] cols = { -0.62f, 0f, 0.62f };
        for (int i = 0; i < 9; i++)
        {
            // the slot empties from Blender, or the numbers they were made from
            Transform empty = model != null ? Find(model, "Slot_" + i) : null;
            Vector3 world = empty != null ? empty.position : go.transform.TransformPoint(new Vector3(cols[i % 3], heights[i / 3], 0f));

            GameObject slotGo = new GameObject("Slot_" + i);
            slotGo.transform.SetParent(slots.transform, false);
            slotGo.transform.position = world;
            slotGo.transform.rotation = go.transform.rotation;

            BoxCollider trigger = slotGo.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 0.22f, 0f);
            trigger.size = new Vector3(0.55f, 0.44f, 0.45f);

            // items face the way the rack faces, like on a shop shelf
            GameObject anchor = new GameObject("Anchor");
            anchor.transform.SetParent(slotGo.transform, false);

            ShelfSlot slot = slotGo.AddComponent<ShelfSlot>();
            SetRef(slot, "anchor", anchor.transform);
        }
    }

    private static GameObject Dress(Transform parent, string model, Vector3 at, float yaw, bool collide = true, Vector3? tilt = null)
    {
        GameObject go = Place(StoreDir, model, parent, at, yaw);
        if (go == null) return null;
        if (tilt.HasValue) go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(tilt.Value) * ModelFix;
        if (collide) Collide(go);
        return go;
    }

    private static GameObject PlaceWall(Transform parent, string model, Vector3 at, float yaw)
    {
        return Place(StoreDir, model, parent, at, yaw);
    }

    // ---------------------------------------------------------------- the door bell

    private static void BuildDoorBell(GameObject shell, Transform props)
    {
        Vector3 at = Anchor(shell, "DoorBell", new Vector3(0.45f, 2.45f, -3.86f));
        GameObject bellModel = Place(FurnishDir, "DoorBell", props, at, 180f);

        GameObject trigger = new GameObject("Door bell");
        trigger.transform.SetParent(props, false);
        trigger.transform.position = Anchor(shell, "DoorThreshold", new Vector3(0f, 0f, -4f)) + new Vector3(0f, 1.1f, 0.1f);
        BoxCollider box = trigger.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(1.4f, 2.2f, 0.5f);
        WoodTag(trigger);

        DoorBell bell = trigger.AddComponent<DoorBell>();
        SetRef(bell, "bell", bellModel != null ? (Find(bellModel, "Bell") ?? bellModel.transform) : null);
        SetRefArray(bell, "rings", Clips(AudioShop, "door_bell"));
        SetRef(bell, "openSound", Clip(AudioShop, "shop_open"));
        SetRef(bell, "closeSound", Clip(AudioShop, "shop_close"));
    }

    // ---------------------------------------------------------------- light through the windows

    private static void BuildShafts(GameObject shell, Transform root)
    {
        Transform shafts = Child(root.gameObject, "Light shafts");
        IgnoreNav(shafts);
        Shaft(shafts, R(shell, "Glass_SideL"), Vector3.right, 0.55f, 2.4f);
        Shaft(shafts, R(shell, "Glass_SideR"), Vector3.left, 0.55f, 2.4f);
        Shaft(shafts, R(shell, "Glass_FrontL"), Vector3.forward, 0.18f, 1.6f);
        Shaft(shafts, R(shell, "Glass_FrontR"), Vector3.forward, 0.18f, 1.6f);
        // the storeroom window faces north, never a beam of sun, only the soft daylight
        Shaft(shafts, R(shell, "Glass_Store"), Vector3.back, 0f, 1.6f);
    }

    private static void Shaft(Transform parent, Renderer glass, Vector3 intoRoom, float strength, float fillStrength)
    {
        if (glass == null) return;
        Bounds b = glass.bounds;
        GameObject go = new GameObject("Shaft " + glass.name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(b.center + intoRoom * 0.05f, Quaternion.LookRotation(intoRoom, Vector3.up));
        go.AddComponent<MeshFilter>();
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = Mat("Fx_Shaft");

        float width = Mathf.Abs(intoRoom.x) > 0.5f ? b.size.z : b.size.x;
        LightShaft shaft = go.AddComponent<LightShaft>();
        SetFloat(shaft, "strength", strength);

        // there is no light bouncing around in realtime, so a soft spot from each window stands in for the
        // daylight that would come off the sky and the ground
        GameObject fillGo = new GameObject("Daylight");
        fillGo.transform.SetParent(go.transform, false);
        fillGo.transform.position = b.center + intoRoom * 0.2f;
        fillGo.transform.rotation = Quaternion.LookRotation((intoRoom + Vector3.down * 0.45f).normalized, Vector3.up);
        Light fill = fillGo.AddComponent<Light>();
        fill.type = LightType.Spot;
        fill.spotAngle = 150f;
        fill.innerSpotAngle = 70f;
        fill.range = 9f;
        fill.intensity = 0f;
        fill.shadows = LightShadows.None;
        SetRef(shaft, "fill", fill);
        SetFloat(shaft, "fillStrength", fillStrength);

        // dust drifting in the beam
        GameObject motesGo = new GameObject("Dust in the light");
        motesGo.transform.SetParent(go.transform, false);
        ParticleSystem ps = motesGo.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.03f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.02f);
        main.startColor = new Color(1f, 0.9f, 0.75f, 0.55f);
        main.maxParticles = 400;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0f;
        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 0f;
        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.04f;
        noise.frequency = 0.25f;
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        ParticleSystemRenderer pr = motesGo.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = Mat("Fx_Glow");
        pr.shadowCastingMode = ShadowCastingMode.Off;

        shaft.Setup(new Vector2(width * 0.92f, b.size.y * 0.92f), null, ps);
        EditorUtility.SetDirty(shaft);
    }

    // ---------------------------------------------------------------- the mess

    private static Mesh webMesh;

    // where the shop starts: dust everywhere, cobwebs in the corners, rubbish, stains, grimy glass
    private static void BuildMess(Transform mess, GameObject shell)
    {
        MessSettingsSO settings = MessSettings;
        webMesh = WebMesh();
        string[] dust = { "Mess_Dust_A", "Mess_Dust_B", "Mess_Dust_C" };

        // dust on the boards [x, z, size]
        float[,] floorDust =
        {
            { -2.5f, -1.0f, 2.2f }, { 1.8f, -2.2f, 1.8f }, { -0.5f, 2.4f, 2.4f }, { 3.0f, 3.4f, 1.6f }, { -4.3f, 4.5f, 1.7f },
            { 2.4f, 0.6f, 1.5f }, { -3.9f, -3.0f, 1.4f }, { 4.7f, 4.9f, 1.2f }, { -1.2f, -3.2f, 1.2f },
            // storeroom
            { -3.4f, 8.0f, 2.0f }, { 1.9f, 7.6f, 1.8f }, { 4.3f, 9.1f, 1.3f },
        };
        for (int i = 0; i < floorDust.GetLength(0); i++)
            Floor(mess, settings, MessKind.Dust, dust[i % 3], new Vector3(floorDust[i, 0], 0f, floorDust[i, 1]), floorDust[i, 2], i * 47f, true, false, 1f, i);

        // old spills
        Floor(mess, settings, MessKind.Stain, "Mess_StainFloor_A", new Vector3(0.9f, 0f, 1.3f), 1.1f, 20f, false, false, 1f, 20);
        Floor(mess, settings, MessKind.Stain, "Mess_StainFloor_B", new Vector3(-1.7f, 0f, 4.3f), 0.9f, 140f, false, false, 1f, 21);
        Floor(mess, settings, MessKind.Stain, "Mess_StainFloor_A", new Vector3(1.2f, 0f, 8.4f), 1.0f, 75f, false, false, 1f, 22);

        // mud by the door, the customers bring more of it in
        Floor(mess, settings, MessKind.Mud, "Mess_Mud", new Vector3(0.15f, 0f, -3.1f), 1.3f, 180f, false, true, 0.7f, 30);
        Floor(mess, settings, MessKind.Mud, "Mess_Mud", new Vector3(-0.35f, 0f, -1.8f), 1.1f, 172f, false, true, 0.2f, 31);
        Floor(mess, settings, MessKind.Mud, "Mess_Mud", new Vector3(0.1f, 0.04f, -4.9f), 1.4f, 186f, false, true, 0.8f, 32);

        // rubbish
        Litter(mess, settings, "Litter_Paper", new Vector3(-1.2f, 0f, 0.6f), 30f, false, false);
        Litter(mess, settings, "Litter_Leaves", new Vector3(0.9f, 0f, -3.35f), 0f, true, true);
        Litter(mess, settings, "Litter_Glass", new Vector3(-3.9f, 0f, 1.9f), 70f, false, false);
        Litter(mess, settings, "Litter_Planks", new Vector3(4.3f, 0f, 5.0f), -20f, false, false);
        Litter(mess, settings, "Litter_Straw", new Vector3(-2.6f, 0f, 4.9f), 10f, false, false);
        Litter(mess, settings, "DustBunnies", new Vector3(-5.3f, 0f, -1.2f), 0f, true, false);
        Litter(mess, settings, "DustBunnies", new Vector3(2.2f, 0f, 5.5f), 90f, true, false);
        Litter(mess, settings, "Litter_Straw", new Vector3(-1.4f, 0f, 9.2f), 40f, false, false);
        Litter(mess, settings, "Litter_Planks", new Vector3(4.6f, 0f, 7.05f), 60f, false, false);
        Litter(mess, settings, "DustBunnies", new Vector3(-5.4f, 0f, 9.55f), 0f, true, false);

        // water stains on the walls [x, y, z, width, height, normal]
        Wall(mess, settings, "Mess_StainWall_A", new Vector3(-5.885f, 2.05f, 4.8f), new Vector2(1.4f, 1.8f), Vector3.right, 40);
        Wall(mess, settings, "Mess_StainWall_B", new Vector3(5.885f, 1.95f, -1.6f), new Vector2(1.1f, 1.6f), Vector3.left, 41);
        Wall(mess, settings, "Mess_StainWall_A", new Vector3(2.05f, 1.6f, -3.885f), new Vector2(0.9f, 1.3f), Vector3.forward, 42);

        // cobwebs in the corners [corner point, the two walls running away from it]
        Web(mess, settings, new Vector3(-5.9f, 3f, -3.9f), Vector3.right, Vector3.forward, 1.0f, 50);
        Web(mess, settings, new Vector3(5.9f, 3f, -3.9f), Vector3.left, Vector3.forward, 0.9f, 51);
        Web(mess, settings, new Vector3(-5.9f, 3f, 5.9f), Vector3.right, Vector3.back, 1.1f, 52);
        Web(mess, settings, new Vector3(5.9f, 3f, 5.9f), Vector3.left, Vector3.back, 0.9f, 53);
        Web(mess, settings, new Vector3(-5.9f, 2.78f, 1.08f), Vector3.right, Vector3.forward, 0.7f, 54);
        Web(mess, settings, new Vector3(5.9f, 2.78f, 2.92f), Vector3.left, Vector3.back, 0.7f, 55);
        Web(mess, settings, new Vector3(-5.9f, 3f, 6.1f), Vector3.right, Vector3.forward, 1.0f, 57);
        Web(mess, settings, new Vector3(5.9f, 3f, 9.9f), Vector3.left, Vector3.back, 1.1f, 58);
        Web(mess, settings, new Vector3(-5.9f, 3f, 9.9f), Vector3.right, Vector3.back, 0.9f, 59);
        Web(mess, settings, new Vector3(-5.75f, 3.0f, -4.12f), Vector3.right, Vector3.back, 0.6f, 60);
        Web(mess, settings, new Vector3(5.75f, 3.0f, -4.12f), Vector3.left, Vector3.back, 0.6f, 61);

        // grime on every pane
        foreach (string g in new[] { "Glass_FrontL", "Glass_FrontR", "Glass_SideL", "Glass_SideR", "Glass_Store" })
            Grime(mess, settings, R(shell, g), 70);
    }

    private static MessSpot Spot(GameObject go, MessSettingsSO settings, MessKind kind, MessSurface surface, float size, bool regrows, bool traffic,
        float startDirt, Renderer[] fade, Transform[] pieces)
    {
        MessSpot spot = go.AddComponent<MessSpot>();
        SetRef(spot, "settings", settings);
        SetEnum(spot, "kind", (int)kind);
        SetEnum(spot, "surface", (int)surface);
        SetFloat(spot, "size", size);
        SetFloat(spot, "startDirt", startDirt);
        SetBool(spot, "regrows", regrows);
        SetBool(spot, "traffic", traffic);
        if (fade != null) SetRefArray(spot, "fade", fade);
        if (pieces != null) SetRefArray(spot, "pieces", pieces);
        return spot;
    }

    private static void Floor(Transform parent, MessSettingsSO settings, MessKind kind, string mat, Vector3 at, float size, float yaw,
        bool regrows, bool traffic, float startDirt, int order)
    {
        GameObject go = new GameObject(kind + " " + order);
        go.transform.SetParent(parent, false);
        // layered a hair apart so two patches never flicker against each other
        go.transform.position = at + Vector3.up * (0.006f + (order % 7) * 0.0015f);
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Decal";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(go.transform, false);
        quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        quad.transform.localScale = new Vector3(size, size, 1f);
        Renderer r = quad.GetComponent<Renderer>();
        r.sharedMaterial = Mat(mat);
        r.shadowCastingMode = ShadowCastingMode.Off;

        BoxCollider box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0f, 0.03f, 0f);
        box.size = new Vector3(size * 0.75f, 0.06f, size * 0.75f);
        // Ali's footsteps ray down and read the tag of what they hit first, and this box sits on the boards
        WoodTag(go);

        Spot(go, settings, kind, MessSurface.Floor, size * size / 3f, regrows, traffic, startDirt, new[] { r }, null);
    }

    private static void Wall(Transform parent, MessSettingsSO settings, string mat, Vector3 at, Vector2 size, Vector3 normal, int order)
    {
        GameObject go = new GameObject("Stain " + order);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(at + normal * 0.004f, Quaternion.LookRotation(-normal, Vector3.up));

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Decal";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(go.transform, false);
        quad.transform.localScale = new Vector3(size.x, size.y, 1f);
        Renderer r = quad.GetComponent<Renderer>();
        r.sharedMaterial = Mat(mat);
        r.shadowCastingMode = ShadowCastingMode.Off;

        BoxCollider box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(size.x * 0.8f, size.y * 0.8f, 0.05f);

        Spot(go, settings, MessKind.Stain, MessSurface.Wall, 1f, false, false, 1f, new[] { r }, null);
    }

    private static void Web(Transform parent, MessSettingsSO settings, Vector3 corner, Vector3 wallA, Vector3 wallB, float size, int order)
    {
        GameObject go = new GameObject("Cobweb " + order);
        go.transform.SetParent(parent, false);
        go.transform.position = corner;
        // the web mesh runs along +X and +Z from its corner; turn it so those lie along the two walls
        go.transform.rotation = Quaternion.LookRotation(wallB, Vector3.up);
        if (Vector3.Dot(go.transform.right, wallA) < 0f) go.transform.rotation = Quaternion.LookRotation(wallA, Vector3.up);
        go.transform.localScale = Vector3.one * size;

        GameObject web = new GameObject("Web");
        web.transform.SetParent(go.transform, false);
        web.AddComponent<MeshFilter>().sharedMesh = webMesh;
        MeshRenderer r = web.AddComponent<MeshRenderer>();
        r.sharedMaterial = Mat(order % 2 == 0 ? "Mess_Cobweb_A" : "Mess_Cobweb_B");
        r.shadowCastingMode = ShadowCastingMode.Off;

        BoxCollider box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0.35f, -0.3f, 0.35f);
        box.size = new Vector3(0.7f, 0.6f, 0.7f);

        Spot(go, settings, MessKind.Cobweb, MessSurface.Ceiling, 0.8f, true, false, 1f, new Renderer[] { r }, null);
    }

    // a sheet strung into a corner: from the corner point it runs a little down along both walls and sags out
    private static Mesh WebMesh()
    {
        string path = MatDir + "/CobwebCorner.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool create = mesh == null;
        if (create) mesh = new Mesh();
        mesh.name = "CobwebCorner";

        // a 5x5 grid so it can sag: u along wall A (+X), v along wall B (+Z), falling away from the corner
        const int n = 5;
        Vector3[] v = new Vector3[n * n];
        Vector2[] uv = new Vector2[n * n];
        for (int j = 0; j < n; j++)
        {
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)(n - 1), b = j / (float)(n - 1);
                float sag = 0.15f * (a + b) + 0.35f * a * b + 0.12f * Mathf.Sin(a * Mathf.PI) * Mathf.Sin(b * Mathf.PI);
                // pulled in off the walls a touch so it never z-fights with them
                v[j * n + i] = new Vector3(a * 0.95f + 0.01f, -sag, b * 0.95f + 0.01f);
                // the picture's top left (u 0, v 1) is the corner
                uv[j * n + i] = new Vector2(a, 1f - b);
            }
        }
        List<int> tris = new List<int>();
        for (int j = 0; j < n - 1; j++)
        {
            for (int i = 0; i < n - 1; i++)
            {
                int k = j * n + i;
                tris.AddRange(new[] { k, k + n, k + 1, k + 1, k + n, k + n + 1 });
            }
        }
        mesh.Clear();
        mesh.vertices = v;
        mesh.uv = uv;
        mesh.triangles = tris.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        if (create) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static void Litter(Transform parent, MessSettingsSO settings, string model, Vector3 at, float yaw, bool regrows, bool traffic)
    {
        GameObject go = new GameObject(model);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));

        GameObject m = Place(StoreDir, model, go.transform, at, yaw);
        if (m == null)
        {
            Object.DestroyImmediate(go);
            return;
        }

        // every separate bit of the cluster vanishes on its own as it is picked up
        List<Transform> pieces = new List<Transform>();
        foreach (Renderer r in m.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            pieces.Add(r.transform);
        }
        if (pieces.Count == 1) pieces[0] = m.transform;

        Bounds b = BoundsOf(m);
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = go.transform.InverseTransformPoint(b.center);
        box.size = new Vector3(Mathf.Max(0.35f, b.size.x), Mathf.Max(0.15f, b.size.y), Mathf.Max(0.35f, b.size.z));
        WoodTag(go);

        MessKind kind = model == "DustBunnies" ? MessKind.Dust : MessKind.Litter;
        Spot(go, settings, kind, MessSurface.Floor, 1f, regrows, traffic, 1f, null, pieces.ToArray());
    }

    private static void Grime(Transform parent, MessSettingsSO settings, Renderer glass, int order)
    {
        if (glass == null) return;
        Bounds b = glass.bounds;
        bool side = b.size.x < b.size.z;
        // the outside of the glass: front windows face -Z, side windows face out of their wall
        Vector3 outward = side ? (b.center.x < 0f ? Vector3.left : Vector3.right) : (b.center.z < 4f ? Vector3.back : Vector3.forward);

        GameObject go = new GameObject("Grime " + glass.name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(b.center + outward * 0.012f, Quaternion.LookRotation(-outward, Vector3.up));

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Film";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(go.transform, false);
        quad.transform.localScale = new Vector3(side ? b.size.z : b.size.x, b.size.y, 1f);
        Renderer r = quad.GetComponent<Renderer>();
        r.sharedMaterial = Mat("Mess_Grime");
        r.shadowCastingMode = ShadowCastingMode.Off;

        // clickable from inside and out
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(side ? b.size.z : b.size.x, b.size.y, 0.12f);

        Spot(go, settings, MessKind.Grime, MessSurface.Window, 1f, true, false, 1f, new[] { r }, null);
    }

    // ================================================================ scene systems

    // sun and moon, sky, post fx, ambience, little effects, the mess keeper and the reputation
    public static void AddSystems(Light sun, Renderer[] windows)
    {
        GameObject world = new GameObject("World");

        GameObject volumeGo = new GameObject("Post FX");
        volumeGo.transform.SetParent(world.transform, false);
        Volume volume = volumeGo.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 1f;
        volume.sharedProfile = Profile;

        if (sun != null)
        {
            sun.name = "Sun and Moon";
            sun.transform.SetParent(world.transform, true);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.9f;
        }

        WorldLighting lighting = world.AddComponent<WorldLighting>();
        SetRef(lighting, "settings", WorldLightingSettings);
        SetRef(lighting, "sky", sun);
        SetRef(lighting, "skybox", Mat("Sky"));
        SetRef(lighting, "volume", volume);
        SetRef(lighting, "starMaterial", Mat("Fx_Stars"));
        SetRefArray(lighting, "windows", windows);
        RenderSettings.skybox = Mat("Sky");
        if (sun != null) RenderSettings.sun = sun;

        GameObject fx = new GameObject("World FX");
        fx.transform.SetParent(world.transform, false);
        WorldFx worldFx = fx.AddComponent<WorldFx>();
        SetRef(worldFx, "dustMaterial", Mat("Fx_Dust"));
        SetRef(worldFx, "glowMaterial", Mat("Fx_Glow"));

        GameObject amb = new GameObject("Ambience");
        amb.transform.SetParent(world.transform, false);
        AmbienceAudio ambience = amb.AddComponent<AmbienceAudio>();
        SetRef(ambience, "sounds", AmbienceSounds);

        AddWeather(world.transform, windows);
        AddLook(world.transform);

        GameObject keeper = new GameObject("Mess Keeper");
        keeper.transform.SetParent(world.transform, false);
        MessKeeper mk = keeper.AddComponent<MessKeeper>();
        SetRef(mk, "settings", MessSettings);

        GameObject rep = new GameObject("Reputation");
        rep.transform.SetParent(world.transform, false);
        ShopReputation reputation = rep.AddComponent<ShopReputation>();
        SetRef(reputation, "settings", ReputationSettings);
    }

    // ---------------------------------------------------------------- weather, the painted look, the gramophone box

    private static readonly Color RainTint = new Color(0.8f, 0.86f, 0.96f, 0.55f);

    // rain, lightning and thunder (Weather) under the World object, the rain on the window panes and the dust the
    // thunder shakes out of the ceiling
    public static Weather AddWeather(Transform world, Renderer[] windows = null)
    {
        ImportArt();
        ImportSounds();
        Material rain = Particles("Fx_Rain", "rain_streak", false, true, RainTint);

        GameObject go = new GameObject("Weather");
        go.transform.SetParent(world, false);
        Light bolt = new GameObject("Lightning").AddComponent<Light>();
        bolt.transform.SetParent(go.transform, false);
        bolt.type = LightType.Directional;
        bolt.color = new Color(0.722f, 0.831f, 1f); // #B8D4FF
        bolt.intensity = 0f;
        bolt.shadows = LightShadows.None;
        bolt.enabled = false;

        Weather weather = go.AddComponent<Weather>();
        SetRef(weather, "rainMaterial", rain);
        SetRef(weather, "lightning", bolt);
        SetRef(weather, "rainOutside", Clip(AudioWorld, "rain_outside"));
        SetRef(weather, "rainOnRoof", Clip(AudioWorld, "rain_roof"));
        SetRef(weather, "rainOnGlass", Clip(AudioWorld, "rain_window"));
        SetRefArray(weather, "thunderNear", Clips(AudioWorld, "thunder_near"));
        SetRefArray(weather, "thunderFar", Join(Clips(AudioWorld, "thunder_mid"), Clips(AudioWorld, "thunder_far")));
        if (windows != null) SetRefArray(weather, "windows", windows);

        // the building with its roof and porch keeps the rain out
        ShopInterior interior = Object.FindFirstObjectByType<ShopInterior>();
        Transform shell = interior != null ? interior.transform.Find("Shell") : null;
        if (shell != null)
        {
            Bounds b = BoundsOf(shell.gameObject);
            b.Expand(0.2f);
            SerializedObject so = new SerializedObject(weather);
            so.FindProperty("shelter").boundsValue = b;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        if (windows != null && windows.Length > 0)
        {
            RainOnGlass panes = new GameObject("Rain On Glass").AddComponent<RainOnGlass>();
            panes.transform.SetParent(world, false);
            SetRef(panes, "dropsMaterial", ShaderMat("Fx_RainOnGlass", "Osama/Shop/Rain On Glass"));
            SetRefArray(panes, "panes", windows);
            if (interior != null) SetRef(panes, "inside", interior.transform);
        }

        ThunderDust dust = new GameObject("Thunder Dust").AddComponent<ThunderDust>();
        dust.transform.SetParent(world, false);
        Material dustMat = LitParticles("Fx_CeilingDust", "soft_dot", Color.white);
        // a little light of its own: specks of dust show against the dark beams even where no lamp reaches
        dustMat.EnableKeyword("_EMISSION");
        dustMat.SetColor("_EmissionColor", new Color(0.07f, 0.06f, 0.05f));
        SetRef(dust, "dustMaterial", dustMat);
        return weather;
    }

    // the painted look (Lampblack, look A) over the whole shop while playing. Skipped when its files are missing
    public static void AddLook(Transform world)
    {
        LampblackLookSO look = AssetDatabase.LoadAssetAtPath<LampblackLookSO>(Root + "/Data/Lampblack/Look_A_Oil.asset");
        Shader lit = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/Lampblack/LampblackLit.shader");
        if (look == null || lit == null) return;

        GameObject go = new GameObject("Painted Look");
        go.transform.SetParent(world, false);
        LampblackLook painter = go.AddComponent<LampblackLook>();
        SetRef(painter, "look", look);
        SetRef(painter, "postShader", AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/Lampblack/LampblackPost.shader"));
        SetRef(painter, "paintShader", lit);
        SerializedObject so = new SerializedObject(painter);
        so.FindProperty("paintTheScene").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // a plain box where the gramophone goes until the 3D model comes: the record turns and the waltz plays (E).
    // A prefab, so the model can go into it later and every scene gets it
    public static GameObject AddGramophoneStandIn(Transform parent)
    {
        string path = Root + "/Prefabs/Shop/Gramophone_StandIn.prefab";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            GameObject g = new GameObject("Gramophone_StandIn");

            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "Box";
            box.transform.SetParent(g.transform, false);
            box.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            box.transform.localScale = new Vector3(0.5f, 0.9f, 0.45f);
            box.GetComponent<Renderer>().sharedMaterial = ModelMat("Gramophone_Wood");

            GameObject record = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            record.name = "Record";
            Object.DestroyImmediate(record.GetComponent<Collider>());
            record.transform.SetParent(g.transform, false);
            record.transform.localPosition = new Vector3(0f, 0.905f, 0f);
            record.transform.localScale = new Vector3(0.36f, 0.004f, 0.36f);
            record.GetComponent<Renderer>().sharedMaterial = ModelMat("Gramophone_Shellac");

            // customers walk around it, no new navmesh needed
            NavMeshObstacle obstacle = g.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = new Vector3(0f, 0.45f, 0f);
            obstacle.size = new Vector3(0.5f, 0.9f, 0.45f);
            obstacle.carving = true;

            Gramophone gp = g.AddComponent<Gramophone>();
            SetRef(gp, "record", record.transform);
            SetRef(gp, "music", Clip(AudioShop, "gramophone"));
            SetRef(gp, "needle", Clip(AudioItems, "place_shelf"));

            prefab = PrefabUtility.SaveAsPrefabAsset(g, path);
            Object.DestroyImmediate(g);
        }

        // against the back wall, between the left shelf and the floor candle by the curtained doorway
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(new Vector3(-2.2f, 0f, 5.6f), Quaternion.Euler(0f, 180f, 0f));
        return go;
    }

    // the broom and rag in the hands, and the clink of what is carried
    public static void DressPlayer(GameObject player)
    {
        if (player.GetComponent<CarryAudio>() == null) player.AddComponent<CarryAudio>();
        CleaningHands hands = player.GetComponent<CleaningHands>();
        if (hands == null) hands = player.AddComponent<CleaningHands>();
        SetRef(hands, "broomModel", Model(StoreDir, "Broom"));
        SetRef(hands, "ragModel", Model(StoreDir, "Rag"));

        // the look of the world (grading, bloom on the lamps, grain) only shows on a camera that renders post fx
        foreach (Camera cam in player.GetComponentsInChildren<Camera>(true))
        {
            UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
            if (data == null || data.renderType != CameraRenderType.Base) continue;
            data.renderPostProcessing = true;
            data.renderShadows = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            EditorUtility.SetDirty(data);
        }
    }

    // the counter and till models in place of the plain boxes
    public static void DressCounter(GameObject counter)
    {
        GameObject model = Model(FurnishDir, "ShopCounter");
        if (model == null) return;

        foreach (string n in new[] { "Counter", "Register" })
        {
            Transform old = counter.transform.Find(n);
            if (old != null) Object.DestroyImmediate(old.gameObject);
        }

        GameObject c = (GameObject)PrefabUtility.InstantiatePrefab(model);
        c.name = "Counter";
        c.transform.SetParent(counter.transform, false);
        c.transform.localRotation = ModelFix;
        BoxCollider box = counter.GetComponent<BoxCollider>();
        if (box == null) box = counter.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.49f, 0f);
        box.size = new Vector3(2.4f, 0.98f, 0.65f);

        GameObject till = Model(FurnishDir, "CashRegister");
        if (till != null)
        {
            GameObject t = (GameObject)PrefabUtility.InstantiatePrefab(till);
            t.name = "Register";
            t.transform.SetParent(counter.transform, false);
            // keys towards the shopkeeper behind the counter
            t.transform.localPosition = new Vector3(0.62f, 0.98f, 0.1f);
            t.transform.localRotation = Quaternion.identity;
            CashRegister reg = t.AddComponent<CashRegister>();
            SetRef(reg, "drawer", Find(t, "Drawer"));
            SetRefArray(reg, "ring", Clips(AudioShop, "cash_register"));
        }
    }

    // ================================================================ ledger photos

    // a photo for every level of every upgrade: materials on a little corner of floor and wall, models on their
    // own against a dark wall, like the shelf photos. Needs a graphics device
    private static void RenderUpgradePreviews()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
        Scene before = SceneManager.GetActiveScene();
        bool untitled = string.IsNullOrEmpty(before.path);
        if (untitled && !Application.isBatchMode) return;

        Scene stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, untitled ? NewSceneMode.Single : NewSceneMode.Additive);
        SceneManager.SetActiveScene(stage);
        AmbientMode modeBefore = RenderSettings.ambientMode;
        Color ambientBefore = RenderSettings.ambientLight;
        bool fogBefore = RenderSettings.fog;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.3f, 0.28f, 0.26f);
        RenderSettings.fog = false;

        try
        {
            GameObject set = new GameObject("PhotoSet");
            Light key = new GameObject("Key").AddComponent<Light>();
            key.transform.SetParent(set.transform, false);
            key.type = LightType.Directional;
            key.intensity = 1.3f;
            key.color = new Color(1f, 0.88f, 0.74f);
            key.transform.rotation = Quaternion.Euler(38f, -35f, 0f);
            key.shadows = LightShadows.Soft;

            Camera cam = new GameObject("Cam").AddComponent<Camera>();
            cam.transform.SetParent(set.transform, false);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.1f, 0.09f);
            cam.nearClipPlane = 0.02f;

            // materials: a floor tile and a wall tile meeting in a corner
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Quad);
            floor.transform.SetParent(set.transform, false);
            floor.transform.SetPositionAndRotation(new Vector3(0f, 0f, 0f), Quaternion.Euler(90f, 0f, 0f));
            floor.transform.localScale = new Vector3(2f, 2f, 1f);
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Quad);
            wall.transform.SetParent(set.transform, false);
            wall.transform.SetPositionAndRotation(new Vector3(0f, 1f, 1f), Quaternion.identity);
            wall.transform.localScale = new Vector3(2f, 2f, 1f);
            Renderer fr = floor.GetComponent<Renderer>(), wr = wall.GetComponent<Renderer>();
            Material neutralFloor = ModelMat("Shop_Floor_L1") ?? new Material(Shader.Find("Universal Render Pipeline/Lit"));
            Material neutralWall = ModelMat("Shop_Wall_L1") ?? new Material(Shader.Find("Universal Render Pipeline/Lit"));

            void Surface(string file, Material f, Material w, Vector3 camPos, Vector3 look, int level)
            {
                if (f == null && w == null) return;
                floor.SetActive(true);
                wall.SetActive(true);
                fr.sharedMaterial = f != null ? f : neutralFloor;
                wr.sharedMaterial = w != null ? w : neutralWall;
                cam.fieldOfView = 40f;
                cam.transform.position = camPos;
                cam.transform.LookAt(look);
                Shoot(cam, PreviewDir + "/upgrade_" + file + "_" + level + ".png");
            }

            for (int i = 0; i < 4; i++)
            {
                Surface("floor", ModelMat("Shop_Floor_L" + i), null, new Vector3(0f, 1.3f, -1.1f), new Vector3(0f, 0f, 0.1f), i);
                Surface("walls", null, ModelMat("Shop_Wall_L" + i), new Vector3(0f, 1.1f, -1.0f), new Vector3(0f, 1.0f, 1f), i);
            }
            for (int i = 0; i < 3; i++)
                Surface("facade", null, ModelMat("Exterior_Siding_L" + i), new Vector3(0f, 1.1f, -1.0f), new Vector3(0f, 1.0f, 1f), i);

            floor.SetActive(false);
            wall.SetActive(false);
            GameObject backdrop = GameObject.CreatePrimitive(PrimitiveType.Quad);
            backdrop.transform.SetParent(set.transform, false);
            backdrop.transform.SetPositionAndRotation(new Vector3(0f, 1f, 2.5f), Quaternion.identity);
            backdrop.transform.localScale = new Vector3(12f, 8f, 1f);
            Material dark = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.2f, 0.17f, 0.15f) };
            backdrop.GetComponent<Renderer>().sharedMaterial = dark;

            void Thing(string file, int level, params string[] models)
            {
                List<GameObject> spawned = new List<GameObject>();
                float x = 0f;
                foreach (string m in models)
                {
                    GameObject prefab = Model(FurnishDir, m);
                    if (prefab == null) continue;
                    GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, stage);
                    go.transform.SetPositionAndRotation(new Vector3(x, 0f, 0f), ModelFix);
                    if (m.StartsWith("Sign_L")) SetSlotMaterial(go, "Sign_Face_L" + level, Mat("Sign_Face_L" + level));
                    spawned.Add(go);
                    x += 1.2f;
                }
                if (spawned.Count == 0) return;

                Bounds b = BoundsOf(spawned[0]);
                foreach (GameObject go in spawned) b.Encapsulate(BoundsOf(go));
                float r = b.extents.magnitude;
                cam.fieldOfView = 30f;
                cam.transform.position = b.center + new Vector3(-0.35f, 0.3f, -1f).normalized * (r / Mathf.Tan(15f * Mathf.Deg2Rad)) * 1.05f;
                cam.transform.LookAt(b.center);
                Shoot(cam, PreviewDir + "/upgrade_" + file + "_" + level + ".png");
                foreach (GameObject go in spawned) Object.DestroyImmediate(go);
            }

            Thing("windows", 0, "WindowBoards_Wide");
            Thing("windows", 2, "Curtains_Window");
            for (int i = 0; i < 4; i++) Thing("sign", i, "Sign_L" + i);
            Thing("lighting", 0, "Lamp_Candle");
            Thing("lighting", 1, "Lamp_Hanging");
            Thing("lighting", 2, "Lamp_Sconce");
            Thing("lighting", 3, "Lamp_Chandelier");
            Thing("rug", 1, "Rug_Runner");
            Thing("clock", 1, "GrandfatherClock");
            Thing("gramophone", 1, "Gramophone");
            Thing("paintings", 1, "PictureFrame_Tall", "PictureFrame_Wide");
            Thing("flowers", 1, "Vase_DriedFlowers");

            // the storeroom rack, so its rows in the ledger get a picture like the shop shelves have
            GameObject rackModel = Model(StoreDir, "StorageRack");
            if (rackModel != null)
            {
                GameObject rackGo = (GameObject)PrefabUtility.InstantiatePrefab(rackModel, stage);
                rackGo.transform.rotation = ModelFix;
                Bounds rb = BoundsOf(rackGo);
                cam.fieldOfView = 30f;
                cam.transform.position = rb.center + new Vector3(-0.35f, 0.3f, -1f).normalized * (rb.extents.magnitude / Mathf.Tan(15f * Mathf.Deg2Rad)) * 1.05f;
                cam.transform.LookAt(rb.center);
                Shoot(cam, PreviewDir + "/upgrade_rack_0.png");
                Object.DestroyImmediate(rackGo);
            }
            // new panes: a side window of the building itself, seen from outside
            GameObject shellModel = Model(BuildingDir, "ShopBuilding");
            if (shellModel != null)
            {
                GameObject shellGo = (GameObject)PrefabUtility.InstantiatePrefab(shellModel, stage);
                shellGo.transform.rotation = ModelFix;
                Transform win = Find(shellGo, "Window_SideR");
                Renderer glassR = R(shellGo, "Glass_SideR");
                if (glassR != null) glassR.sharedMaterial = ModelMat("Window_Glass");
                if (win != null)
                {
                    Bounds wb = BoundsOf(win.gameObject);
                    backdrop.SetActive(false);
                    cam.fieldOfView = 34f;
                    cam.transform.position = wb.center + new Vector3(2.6f, 0.15f, -0.5f);
                    cam.transform.LookAt(wb.center);
                    Shoot(cam, PreviewDir + "/upgrade_windows_1.png");
                    backdrop.SetActive(true);
                }
                Object.DestroyImmediate(shellGo);
            }

            Object.DestroyImmediate(dark);
        }
        finally
        {
            RenderSettings.ambientMode = modeBefore;
            RenderSettings.ambientLight = ambientBefore;
            RenderSettings.fog = fogBefore;
            if (!untitled)
            {
                if (before.IsValid() && before.isLoaded) SceneManager.SetActiveScene(before);
                EditorSceneManager.CloseScene(stage, true);
            }
            AssetDatabase.Refresh();
        }

        // make them sprites and hand them to the upgrade assets
        foreach (string guid in AssetDatabase.FindAssets("upgrade_ t:Texture2D", new[] { PreviewDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null || ti.textureType == TextureImporterType.Sprite) continue;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.SaveAndReimport();
        }
        ShelfTypeSO rackType = AssetDatabase.LoadAssetAtPath<ShelfTypeSO>(StorageRackTypePath);
        Sprite rackPicture = AssetDatabase.LoadAssetAtPath<Sprite>(PreviewDir + "/upgrade_rack_0.png");
        if (rackType != null && rackPicture != null)
        {
            if (rackType.icon == null) rackType.icon = rackPicture;
            if (rackType.levels != null)
                foreach (ShelfTypeSO.Level level in rackType.levels)
                    if (level != null && level.preview == null) level.preview = rackPicture;
            EditorUtility.SetDirty(rackType);
        }

        foreach (string file in new[] { "Floor", "Walls", "Windows", "Lighting", "Sign", "Facade", "Rug", "Clock", "Gramophone", "Paintings", "Flowers" })
        {
            ShopUpgradeSO up = Upgrade(file);
            if (up == null) continue;
            for (int i = 0; i < up.levels.Length; i++)
            {
                Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(PreviewDir + "/upgrade_" + file.ToLowerInvariant() + "_" + i + ".png");
                if (s != null) up.levels[i].preview = s;
            }
            EditorUtility.SetDirty(up);
        }
    }

    private static void Shoot(Camera cam, string path)
    {
        const int W = 640, H = 720;
        RenderTexture rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
        cam.targetTexture = rt;
        RenderPipeline.StandardRequest request = new RenderPipeline.StandardRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
        else cam.Render();

        Texture2D tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = previous;
        File.WriteAllBytes(path, tex.EncodeToPNG());

        cam.targetTexture = null;
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
    }

    // ================================================================ helpers

    // a model from a folder, its Blender front (-Y) turned by yaw: 0 faces -Z, 180 faces +Z, -90 faces +X
    private static GameObject Place(string folder, string name, Transform parent, Vector3 at, float yaw)
    {
        GameObject prefab = Model(folder, name);
        if (prefab == null)
        {
            Debug.LogWarning("ShopWorld: model missing " + folder + "/" + name + ".fbx");
            return null;
        }
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f) * ModelFix);
        return go;
    }

    private static Vector3 Anchor(GameObject shell, string name, Vector3 fallback)
    {
        Transform t = shell != null ? Find(shell, name) : null;
        return t != null ? t.position : fallback;
    }

    private static Transform Find(GameObject root, string name) => root != null ? ModelLibrary.Find(root.transform, name) : null;

    private static Renderer R(GameObject root, string name)
    {
        Transform t = Find(root, name);
        return t != null ? t.GetComponent<Renderer>() : null;
    }

    private static int Slot(Renderer r, string material)
    {
        Material[] mats = r.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
            if (mats[i] != null && mats[i].name.StartsWith(material)) return i;
        return 0;
    }

    private static void SetSlotMaterial(GameObject root, string slotName, Material mat)
    {
        if (mat == null) return;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || !mats[i].name.StartsWith(slotName)) continue;
                mats[i] = mat;
                changed = true;
            }
            if (changed) r.sharedMaterials = mats;
        }
    }

    private static Transform Child(GameObject parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        return go.transform;
    }

    private static void WoodTag(GameObject go)
    {
        try { go.tag = "Wood"; }
        catch (UnityException) { }
    }

    private static void IgnoreNav(Transform t)
    {
        if (t == null) return;
        NavMeshModifier m = t.GetComponent<NavMeshModifier>();
        if (m == null) m = t.gameObject.AddComponent<NavMeshModifier>();
        m.ignoreFromBuild = true;
    }

    private static Bounds BoundsOf(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.3f);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    // a box around the whole model, so you can't walk through furniture
    private static void Collide(GameObject go)
    {
        Bounds b = BoundsOf(go);
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.center = go.transform.InverseTransformPoint(b.center);
        Vector3 s = go.transform.InverseTransformVector(b.size);
        box.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
    }

    public static GameObject SaveBuildingPrefab(GameObject root)
    {
        EnsureFolder(PrefabDir);
        return PrefabUtility.SaveAsPrefabAssetAndConnect(root, BuildingPrefabPath, InteractionMode.AutomatedAction);
    }

    private static T LoadOrCreate<T>(string path, out bool created) where T : ScriptableObject
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        created = asset == null;
        if (!created) return asset;
        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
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
        SerializedProperty p = so.FindProperty(field);
        if (p == null)
        {
            if (value != null) Debug.LogWarning("No field " + field + " on " + target.GetType().Name);
            return;
        }
        if (p.propertyType != SerializedPropertyType.ObjectReference) return;
        p.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetRefArray(Object target, string field, Object[] values)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null || !p.isArray)
        {
            Debug.LogWarning("No array field " + field + " on " + target.GetType().Name);
            return;
        }
        p.arraySize = values != null ? values.Length : 0;
        for (int i = 0; i < p.arraySize; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetFloat(Object target, string field, float value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null) { Debug.LogWarning("No field " + field + " on " + target.GetType().Name); return; }
        p.floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetBool(Object target, string field, bool value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null) { Debug.LogWarning("No field " + field + " on " + target.GetType().Name); return; }
        p.boolValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetEnum(Object target, string field, int value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null) { Debug.LogWarning("No field " + field + " on " + target.GetType().Name); return; }
        p.enumValueIndex = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
