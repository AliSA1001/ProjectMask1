using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// builds everything the four shop mini-games need: their data assets, the bench / desk / lockbox prefabs
// from the Blender models, the item prefabs, and one MinigameScreens prefab that holds all four screens.
// like the shop content builder: numbers are written only when an asset is new, after that only empty
// fields get filled, so tuning done in the inspector survives a rebuild
public static class MinigameBuilder
{
    private const string Root = ShopContentBuilder.Root;
    public const string ArtDir = Root + "/Art/Minigames";
    public const string MarksDir = ArtDir + "/Marks";
    public const string UiDir = ArtDir + "/UI";
    public const string IconDir = ArtDir + "/Icons";
    public const string HaggleArtDir = Root + "/Art/Haggle";
    public const string DataDir = Root + "/Data/Minigames";
    public const string PrefabDir = Root + "/Prefabs/Minigames";
    public const string ItemPrefabDir = Root + "/Prefabs/Shop/Items";
    public const string MaterialDir = Root + "/Materials/Minigames";
    public const string AudioDir = Root + "/Audio/Minigames";
    public const string ProductModels = ModelLibrary.Root + "/Products";
    public const string PropModels = ModelLibrary.Root + "/Props";

    public const string ScreensPrefabPath = PrefabDir + "/MinigameScreens.prefab";
    public const string BenchPrefabPath = PrefabDir + "/CleaningBench.prefab";
    public const string DeskPrefabPath = PrefabDir + "/AppraisalDesk.prefab";
    public const string LockboxPrefabPath = PrefabDir + "/Lockbox.prefab";

    private const float ItemScale = 1.2f;

    private static readonly Color Ink = new Color(0.2f, 0.13f, 0.08f);
    private static readonly Color RedInk = new Color(0.56f, 0.13f, 0.1f);
    private static readonly Color Faded = new Color(0.42f, 0.33f, 0.24f);
    private static readonly Color Cream = new Color(0.94f, 0.89f, 0.77f);

    [MenuItem("Tools/Shop/Build Minigames (cleaning, appraisal, haggle, lockpick)")]
    public static void BuildAllMenu()
    {
        BuildAll();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Minigames built. Drag MinigameScreens (once), CleaningBench, AppraisalDesk and Lockbox from " + PrefabDir);
    }

    public static void BuildAll()
    {
        foreach (string dir in new[] { ArtDir, MarksDir, UiDir, IconDir, HaggleArtDir, DataDir, PrefabDir, ItemPrefabDir, MaterialDir, AudioDir })
            ShopContentBuilder.EnsureFolder(dir);

        ImportSprites();
        ModelLibrary.ImportFolder(ProductModels, true);
        ModelLibrary.ImportFolder(PropModels, false);
        AssetDatabase.SaveAssets();

        BuildItemPrefabs();
        HallmarkSO[] hallmarks = BuildHallmarks();
        BuildAppraisalSettings(hallmarks);
        BuildCleaningSettings();
        BuildHaggleSettings();
        BuildLockpickSettings();
        BuildLoot();
        AssetDatabase.SaveAssets();

        BuildBenchPrefab();
        BuildDeskPrefab();
        BuildLockboxPrefab();
        BuildScreensPrefab();
        AssetDatabase.SaveAssets();
    }

    // ---------------------------------------------------------------- getters (fresh from disk)

    public static GameObject ScreensPrefab => AssetDatabase.LoadAssetAtPath<GameObject>(ScreensPrefabPath);
    public static GameObject BenchPrefab => AssetDatabase.LoadAssetAtPath<GameObject>(BenchPrefabPath);
    public static GameObject DeskPrefab => AssetDatabase.LoadAssetAtPath<GameObject>(DeskPrefabPath);
    public static GameObject LockboxPrefab => AssetDatabase.LoadAssetAtPath<GameObject>(LockboxPrefabPath);
    public static AppraisalSettingsSO AppraisalSettings => AssetDatabase.LoadAssetAtPath<AppraisalSettingsSO>(DataDir + "/AppraisalSettings.asset");
    public static HallmarkSO Hallmark(string key) => AssetDatabase.LoadAssetAtPath<HallmarkSO>(DataDir + "/Hallmark_" + key + ".asset");

    // the shop item prefab made from a Blender model, or null when that model is not there
    public static GameObject ItemPrefab(string safeName) => AssetDatabase.LoadAssetAtPath<GameObject>(ItemPrefabDir + "/" + safeName + ".prefab");

    private static Sprite Sprite(string folder, string file) => AssetDatabase.LoadAssetAtPath<Sprite>(folder + "/" + file);

    // nothing usable in it: missing, empty, or only empty entries (left over when a single clip became a list)
    private static bool NoClips(AudioClip[] clips)
    {
        if (clips == null) return true;
        foreach (AudioClip c in clips) if (c != null) return false;
        return true;
    }

    // name, or name_1, name_2 ... when the sound comes in a few takes
    private static AudioClip[] ClipSet(string name)
    {
        var list = new List<AudioClip>();
        AudioClip single = Clip(name);
        if (single != null) list.Add(single);
        for (int i = 1; i < 10; i++)
        {
            AudioClip c = Clip(name + "_" + i);
            if (c != null) list.Add(c);
        }
        return list.ToArray();
    }

    private static AudioClip Clip(string name)
    {
        foreach (string ext in new[] { ".wav", ".mp3", ".ogg" })
        {
            AudioClip c = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/" + name + ext);
            if (c != null) return c;
        }
        return null;
    }

    // ---------------------------------------------------------------- art

    private static void ImportSprites()
    {
        foreach (string dir in new[] { MarksDir, UiDir, IconDir, HaggleArtDir }) ShopContentBuilder.ImportFolder(dir);

        // nine-sliced pieces
        SetBorder(UiDir + "/ui_card.png", new Vector4(44, 44, 44, 44));
        SetBorder(UiDir + "/ui_bar_frame.png", new Vector4(28, 20, 28, 20));
        FullRect(MarksDir);
    }

    // the marks need their whole square drawn, not just the inked part: the lamp's shine spreads around the stamp
    private static void FullRect(string dir)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
        {
            TextureImporter ti = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
            if (ti == null) continue;
            TextureImporterSettings set = new TextureImporterSettings();
            ti.ReadTextureSettings(set);
            if (set.spriteMeshType == SpriteMeshType.FullRect) continue;
            set.spriteMeshType = SpriteMeshType.FullRect;
            ti.SetTextureSettings(set);
            ti.SaveAndReimport();
        }
    }

    // a material on one of our own shaders, made once in the materials folder. Numbers tuned on it stay on a rebuild
    private static Material ShaderMaterial(string name, string shaderName)
    {
        string path = MaterialDir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogWarning("Shader " + shaderName + " not found, " + name + " not made");
            return null;
        }
        m = new Material(shader);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    private static void SetBorder(string path, Vector4 border)
    {
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null || ti.spriteBorder == border) return;
        ti.spriteBorder = border;
        ti.SaveAndReimport();
    }

    // ---------------------------------------------------------------- items

    // every FBX in Models/Products except the price card becomes Prefabs/Shop/Items/<name>.prefab
    private static void BuildItemPrefabs()
    {
        if (!AssetDatabase.IsValidFolder(ProductModels)) return;
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { ProductModels }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string name = Path.GetFileNameWithoutExtension(path);
            if (name == "PriceCard") continue;

            GameObject model = ModelLibrary.Model(path);
            if (model == null) continue;

            GameObject root = new GameObject(name);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            instance.transform.SetParent(root.transform, false);
            instance.transform.localRotation = ShopContentBuilder.ModelFix;
            // modelled at real size; a touch bigger reads better on a 1.8 m shelf from across the shop
            instance.transform.localScale = Vector3.one * ItemScale;
            foreach (Renderer r in instance.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            ShopContentBuilder.SavePrefab(root, ItemPrefabDir + "/" + name + ".prefab");
        }
    }

    // ---------------------------------------------------------------- appraisal

    private static HallmarkSO[] BuildHallmarks()
    {
        return new[]
        {
            Hallmark("Crown", "Crown & Shield", "hallmark_crown", "Three points on the crown, three dots beneath it."),
            Hallmark("Serpent", "The Serpent", "hallmark_serpent", "One serpent, head at the top, looking right."),
            Hallmark("Sun", "Sun Wheel", "hallmark_sun", "Eight rays and a dot in the middle."),
        };
    }

    private static HallmarkSO Hallmark(string key, string title, string file, string note)
    {
        HallmarkSO h = ShopContentBuilder.LoadOrCreate<HallmarkSO>(DataDir + "/Hallmark_" + key + ".asset", out bool created);
        if (created)
        {
            h.displayName = title;
            h.note = note;
        }
        if (h.genuine == null) h.genuine = Sprite(MarksDir, file + ".png");
        if (h.fakes == null || h.fakes.Length == 0 || h.fakes[0] == null)
            h.fakes = new[] { Sprite(MarksDir, file + "_fake1.png"), Sprite(MarksDir, file + "_fake2.png") };
        EditorUtility.SetDirty(h);
        return h;
    }

    private static void BuildAppraisalSettings(HallmarkSO[] hallmarks)
    {
        AppraisalSettingsSO s = ShopContentBuilder.LoadOrCreate<AppraisalSettingsSO>(DataDir + "/AppraisalSettings.asset");
        if (s.defaultHallmark == null) s.defaultHallmark = hallmarks[0];
        if (s.genuineDetails == null || s.genuineDetails.Length == 0)
            s.genuineDetails = new[] { Sprite(MarksDir, "detail_dateletter.png"), Sprite(MarksDir, "detail_initials.png"), Sprite(MarksDir, "detail_assay.png") };
        if (s.fakeTells == null || s.fakeTells.Length == 0)
            s.fakeTells = new[] { Sprite(MarksDir, "tell_replica.png"), Sprite(MarksDir, "tell_glue.png"), Sprite(MarksDir, "tell_seam.png") };
        if (s.found == null) s.found = Clip("appraise_found");
        if (s.stampGenuine == null) s.stampGenuine = Clip("stamp_genuine");
        if (s.stampFake == null) s.stampFake = Clip("stamp_fake");
        if (s.wrongCall == null) s.wrongCall = Clip("appraise_wrong");
        if (s.coins == null) s.coins = Clip("coins");
        if (NoClips(s.noteScribble)) s.noteScribble = ClipSet("note_scribble");
        if (s.allFound == null) s.allFound = Clip("all_found");
        if (s.lensSlide == null) s.lensSlide = Clip("lens_slide");
        if (s.markMaterial == null) s.markMaterial = ShaderMaterial("Hallmark", "Osama/Shop/Hallmark");
        EditorUtility.SetDirty(s);
    }

    // ---------------------------------------------------------------- cleaning

    private static void BuildCleaningSettings()
    {
        CleaningSettingsSO s = ShopContentBuilder.LoadOrCreate<CleaningSettingsSO>(DataDir + "/CleaningSettings.asset", out bool created);
        if (created || s.grades == null || s.grades.Length == 0)
        {
            s.grades = new[]
            {
                new CleaningSettingsSO.Grade { condition = ShopContentBuilder.Condition(0), seconds = 40f, coverage = 0.95f, thickness = 2.2f, dirtColor = new Color(0.3f, 0.23f, 0.15f) },
                new CleaningSettingsSO.Grade { condition = ShopContentBuilder.Condition(1), seconds = 30f, coverage = 0.8f, thickness = 1.3f, dirtColor = new Color(0.38f, 0.31f, 0.22f) },
                new CleaningSettingsSO.Grade { condition = ShopContentBuilder.Condition(2), seconds = 22f, coverage = 0.6f, thickness = 0.6f, dirtColor = new Color(0.62f, 0.6f, 0.55f) },
            };
        }
        if (created || s.tools == null || s.tools.Length == 0)
        {
            s.tools = new[]
            {
                new CleaningSettingsSO.Tool { displayName = "Brush", radius = 0.04f, size = 0.025f, strength = 9.5f, hardness = 0.6f },
                new CleaningSettingsSO.Tool { displayName = "Rag", radius = 0.085f, size = 0.05f, strength = 4.2f, hardness = 0.15f },
                new CleaningSettingsSO.Tool { displayName = "Spray", radius = 0.11f, strength = 0f, hardness = 0.3f, sprays = true },
            };
        }
        if (s.tools.Length > 0 && s.tools[0].icon == null) s.tools[0].icon = Sprite(IconDir, "icon_brush.png");
        if (s.tools.Length > 1 && s.tools[1].icon == null) s.tools[1].icon = Sprite(IconDir, "icon_rag.png");

        if (s.dirtMaterial == null)
            s.dirtMaterial = ModelLibrary.MakeLit(MaterialDir + "/Grime.mat", null, Color.white, 0.08f, 0f, null, null, true, false);
        if (s.foamMaterial == null) s.foamMaterial = FoamMaterial();
        if (s.scrubLoop == null) s.scrubLoop = Clip("scrub_loop");
        if (s.finished == null) s.finished = Clip("clean_done");
        if (s.failed == null) s.failed = Clip("clean_fail");
        if (s.stepChime == null) s.stepChime = Clip("clean_step");
        // the spray bottle came later: add it to benches made before it
        bool hasSpray = false;
        if (s.tools != null) foreach (CleaningSettingsSO.Tool t in s.tools) if (t != null && t.sprays) hasSpray = true;
        if (!hasSpray)
        {
            var list = new List<CleaningSettingsSO.Tool>(s.tools ?? new CleaningSettingsSO.Tool[0]);
            list.Add(new CleaningSettingsSO.Tool { displayName = "Spray", radius = 0.11f, strength = 0f, hardness = 0.3f, sprays = true });
            s.tools = list.ToArray();
        }
        foreach (CleaningSettingsSO.Tool t in s.tools)
        {
            if (t == null) continue;
            if (t.sprays && t.icon == null) t.icon = Sprite(IconDir, "icon_spray.png");
            if (string.IsNullOrEmpty(t.tip))
                t.tip = t.sprays ? "Wets the grime. Wet grime comes off about four times faster: spray first, then scrub"
                      : t.displayName == "Rag" ? "Wide and soft. Wipes the thin film off fast, barely touches crusted patches"
                      : "Small and stiff. The one for crusted patches the rag cannot shift";
            if (t.displayName == "Rag" && t.onCrust >= 0.999f) t.onCrust = 0.3f;
            if (t.loop != null || t.sprays) continue;
            t.loop = Clip(t.displayName == "Rag" ? "rag_wipe" : "brush_scrub");
        }
        if (NoClips(s.spraySounds)) s.spraySounds = ClipSet("spray");
        if (NoClips(s.dripSounds)) s.dripSounds = ClipSet("drips");
        if (s.toolSwitch == null) s.toolSwitch = Clip("tool_switch");
        if (s.turnLoop == null) s.turnLoop = Clip("turntable");
        RealCleaning(s);
        GrimeShine(s.dirtMaterial);
        EditorUtility.SetDirty(s);
    }

    // round 2 of the cleaning numbers: the tools work by the distance rubbed, not by the second, and each does its
    // own job (the brush churns soaked crust into mud, the rag lifts mud and dust, the spray softens crust).
    // Written once into an asset that had the old numbers; after that the asset is yours to tune
    private const int CleaningTuning = 7;

    private static void RealCleaning(CleaningSettingsSO s)
    {
        if (s.tuning >= CleaningTuning || s.tools == null) return;
        foreach (CleaningSettingsSO.Tool t in s.tools)
        {
            if (t == null) continue;
            if (t.sprays)
            {
                t.tip = "Water. Soaks into dried crust in about a second and softens it. Dirty water runs down, so work from the top";
                continue;
            }
            if (t.displayName == "Rag")
            {
                t.size = 0.05f;
                t.strength = 1.3f;
                t.hardness = 0.5f;
                t.onCrust = 0.15f;
                t.pickUp = 2.2f;
                t.churn = 0f;
                t.streak = 0.009f;
                t.streakContrast = 0.25f;
                t.tip = "Soft and wide. Wipes off dust, film and the mud the brush leaves. Hardly moves dried crust";
            }
            else
            {
                t.size = 0.025f;
                t.strength = 1.8f;
                t.hardness = 0.7f;
                t.onCrust = 1f;
                t.pickUp = 0.3f;
                t.churn = 0.75f;
                t.streak = 0.004f;
                t.streakContrast = 0.35f;
                t.tip = "Stiff bristles for crusted dirt. Dry, it only knocks off crumbs. Soaked, it churns the crust into mud in a few strokes";
            }
        }
        s.idlePasses = 0.3f;
        s.fastestRub = 0.9f;
        s.dryScrub = 0.08f;
        s.wetScrub = 1.8f;
        s.filmDryScrub = 0.6f;
        s.filmWetScrub = 1.4f;
        s.soakSeconds = 1f;
        s.drySeconds = 12f;
        s.mudFlow = 6f;
        s.mudSets = 0.35f;
        s.dirtResolution = 512;
        // the real way takes a little longer than wiping did: spray, let it soak, brush, wipe, turn
        if (s.grades != null)
            foreach (CleaningSettingsSO.Grade g in s.grades)
            {
                if (g == null || g.condition == null) continue;
                if (g.condition.grade == 0) g.seconds = 48f;
                else if (g.condition.grade == 1) g.seconds = 36f;
            }
        s.tuning = CleaningTuning;
    }

    // the grime material reads its shine from a map the bench writes at run time (wet = glossy, dry = matte).
    // The map is switched on in the asset itself, so a game build keeps that shader variant
    private static void GrimeShine(Material m)
    {
        if (m == null || !m.HasProperty("_MetallicGlossMap")) return;
        if (m.GetTexture("_MetallicGlossMap") == null)
        {
            string path = UiDir + "/grime_gloss.png";
            if (!File.Exists(path))
            {
                // matte, not metal: black with a low alpha (the alpha is the smoothness)
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                var px = new Color32[16];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, 20);
                tex.SetPixels32(px);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
                if (AssetImporter.GetAtPath(path) is TextureImporter imp)
                {
                    imp.sRGBTexture = false;
                    imp.mipmapEnabled = false;
                    imp.alphaSource = TextureImporterAlphaSource.FromInput;
                    imp.SaveAndReimport();
                }
            }
            m.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        }
        m.EnableKeyword("_METALLICSPECGLOSSMAP");
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 1f);
        EditorUtility.SetDirty(m);
    }

    private static Material FoamMaterial()
    {
        string path = MaterialDir + "/Foam.mat";
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) return null;
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        Texture2D bubble = AssetDatabase.LoadAssetAtPath<Texture2D>(UiDir + "/bubble.png");
        mat.SetTexture("_BaseMap", bubble);
        mat.SetColor("_BaseColor", Color.white);
        ModelLibrary.SetSurface(mat, true, false);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---------------------------------------------------------------- haggle

    private static void BuildHaggleSettings()
    {
        HaggleSettingsSO s = ShopContentBuilder.LoadOrCreate<HaggleSettingsSO>(DataDir + "/HaggleSettings.asset", out bool created);
        if (created || s.calm == null || s.calm.lines == null || s.calm.lines.Length == 0)
        {
            s.pleased = new HaggleSettingsSO.Mood { name = "Pleased", lines = new[] { "Done. A fair price for a fair piece.", "Yes. Wrap it.", "I was hoping you'd say that." } };
            s.calm = new HaggleSettingsSO.Mood { name = "Calm", lines = new[] { "I'll give you {offer} for it.", "{offer}. That is what it is worth.", "Shall we say {offer}?" } };
            s.uneasy = new HaggleSettingsSO.Mood { name = "Uneasy", lines = new[] { "Hm. {offer}, and that is generous.", "You are close. {offer}.", "I could stretch to {offer}." } };
            s.annoyed = new HaggleSettingsSO.Mood { name = "Annoyed", lines = new[] { "Do not test me. {offer}.", "{offer}. My patience is thinner than your shelves.", "That is robbery. {offer}, last time." } };
            s.angry = new HaggleSettingsSO.Mood { name = "Angry", lines = new[] { "Keep your junk.", "Thief. I'm done here.", "Enough." } };
        }
        Face(s.pleased, "mask_pleased", "haggle_pleased");
        Face(s.calm, "mask_calm", null);
        Face(s.uneasy, "mask_uneasy", "haggle_uneasy");
        Face(s.annoyed, "mask_annoyed", "haggle_annoyed");
        Face(s.angry, "mask_angry", "haggle_angry");
        if (s.coins == null) s.coins = Clip("coins");
        if (s.walkOut == null) s.walkOut = Clip("haggle_walkout");
        if (NoClips(s.priceTick)) s.priceTick = ClipSet("price_tick");
        if (NoClips(s.ask)) s.ask = ClipSet("haggle_ask");
        EditorUtility.SetDirty(s);
    }

    private static void Face(HaggleSettingsSO.Mood mood, string sprite, string clip)
    {
        if (mood == null) return;
        if (mood.portrait == null) mood.portrait = Sprite(HaggleArtDir, sprite + ".png");
        if (mood.sound == null && clip != null) mood.sound = Clip(clip);
    }

    // ---------------------------------------------------------------- lockpick

    private static void BuildLockpickSettings()
    {
        LockpickSettingsSO s = ShopContentBuilder.LoadOrCreate<LockpickSettingsSO>(DataDir + "/LockpickSettings.asset");
        if (s.pickModel == null) s.pickModel = ModelLibrary.Model(PropModels + "/Lockpick.fbx");
        if (s.wrenchModel == null) s.wrenchModel = ModelLibrary.Model(PropModels + "/TensionWrench.fbx");
        if (s.tick == null) s.tick = Clip("lock_tick");
        if (s.pinSet == null) s.pinSet = Clip("lock_set");
        if (s.strainLoop == null) s.strainLoop = Clip("lock_strain");
        if (s.snap == null) s.snap = Clip("lock_snap");
        if (s.unlock == null) s.unlock = Clip("lock_open");
        if (s.lidOpen == null) s.lidOpen = Clip("chest_open");
        EditorUtility.SetDirty(s);
    }

    private static void BuildLoot()
    {
        LootTableSO loot = ShopContentBuilder.LoadOrCreate<LootTableSO>(DataDir + "/NightLoot.asset", out bool created);
        if (created || loot.conditions == null || loot.conditions.Length == 0)
        {
            loot.itemCount = new Vector2Int(2, 4);
            loot.conditions = new[]
            {
                new LootTableSO.ConditionChance { condition = ShopContentBuilder.Condition(0), weight = 3f },
                new LootTableSO.ConditionChance { condition = ShopContentBuilder.Condition(1), weight = 4f },
                new LootTableSO.ConditionChance { condition = ShopContentBuilder.Condition(2), weight = 1.5f },
                new LootTableSO.ConditionChance { condition = ShopContentBuilder.Condition(3), weight = 0.3f },
            };
        }
        EditorUtility.SetDirty(loot);

        LockboxSO box = ShopContentBuilder.LoadOrCreate<LockboxSO>(DataDir + "/Strongbox.asset", out bool boxCreated);
        if (boxCreated) box.displayName = "Iron-bound Strongbox";
        if (box.loot == null) box.loot = loot;
        EditorUtility.SetDirty(box);
    }

    // the test builder fills the loot table once its products exist
    public static void FillLoot(IList<ProductSO> products, float[] weights)
    {
        LootTableSO loot = AssetDatabase.LoadAssetAtPath<LootTableSO>(DataDir + "/NightLoot.asset");
        if (loot == null || (loot.entries != null && loot.entries.Length > 0)) return;
        var entries = new List<LootTableSO.Entry>();
        for (int i = 0; i < products.Count; i++)
            entries.Add(new LootTableSO.Entry { product = products[i], weight = weights != null && i < weights.Length ? weights[i] : 1f });
        loot.entries = entries.ToArray();
        EditorUtility.SetDirty(loot);
    }

    // ---------------------------------------------------------------- stations

    private static GameObject PlaceModel(GameObject root, string fbx)
    {
        GameObject model = ModelLibrary.Model(fbx);
        if (model == null) return null;
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
        instance.transform.SetParent(root.transform, false);
        instance.transform.localRotation = ShopContentBuilder.ModelFix;
        return instance;
    }

    private static Bounds RenderBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.5f);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    private static void FitCollider(GameObject root)
    {
        Bounds b = RenderBounds(root);
        BoxCollider box = root.AddComponent<BoxCollider>();
        box.center = root.transform.InverseTransformPoint(b.center);
        box.size = b.size;
    }

    // the station's camera: at the model's CameraPoint (or a fallback), off until a game starts
    private static Camera StationCamera(GameObject root, Transform point, Vector3 fallback, Vector3 lookAt, float fov)
    {
        GameObject go = new GameObject("ViewCamera");
        go.transform.SetParent(root.transform, false);
        go.transform.position = point != null ? point.position : root.transform.TransformPoint(fallback);
        go.transform.rotation = Quaternion.LookRotation(lookAt - go.transform.position, Vector3.up);
        Camera cam = go.AddComponent<Camera>();
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.02f;
        cam.enabled = false;
        return cam;
    }

    private static Transform Point(GameObject root, GameObject model, string name, Vector3 fallback)
    {
        Transform found = model != null ? ModelLibrary.Find(model.transform, name) : null;
        if (found != null) return found;
        GameObject go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.transform.localPosition = fallback;
        return go.transform;
    }

    private static void BuildBenchPrefab()
    {
        GameObject root = new GameObject("CleaningBench");
        GameObject model = PlaceModel(root, PropModels + "/CleaningBench.fbx");
        if (model == null)
        {
            Material wood = ModelLibrary.MakeLit(MaterialDir + "/Fallback_Wood.mat", null, new Color(0.36f, 0.25f, 0.16f), 0.2f, 0f);
            ShopContentBuilder.Box(root, "Top", new Vector3(0f, 0.82f, 0f), new Vector3(1.2f, 0.06f, 0.6f), wood);
            ShopContentBuilder.Box(root, "Legs", new Vector3(0f, 0.4f, 0f), new Vector3(1.1f, 0.78f, 0.5f), wood);
        }

        Transform item = Point(root, model, "ItemPoint", new Vector3(0f, 0.86f, 0f));
        Transform camPoint = model != null ? ModelLibrary.Find(model.transform, "CameraPoint") : null;
        Camera cam = StationCamera(root, camPoint, new Vector3(0f, 1.42f, -0.48f), item.position + Vector3.up * 0.1f, 42f);
        WorkLight(root, item.position + Vector3.up * 0.7f, 1.4f);
        FitCollider(root);

        CleaningStation station = root.AddComponent<CleaningStation>();
        ShopContentBuilder.SetRef(station, "settings", AssetDatabase.LoadAssetAtPath<CleaningSettingsSO>(DataDir + "/CleaningSettings.asset"));
        ShopContentBuilder.SetRef(station, "itemPoint", item);
        ShopContentBuilder.SetRef(station, "viewCamera", cam);
        ShopContentBuilder.SavePrefab(root, BenchPrefabPath);
    }

    private static void BuildDeskPrefab()
    {
        GameObject root = new GameObject("AppraisalDesk");
        GameObject model = PlaceModel(root, PropModels + "/AppraisalDesk.fbx");
        if (model == null)
        {
            Material wood = ModelLibrary.MakeLit(MaterialDir + "/Fallback_Wood.mat", null, new Color(0.36f, 0.25f, 0.16f), 0.2f, 0f);
            ShopContentBuilder.Box(root, "Top", new Vector3(0f, 0.75f, 0f), new Vector3(1f, 0.05f, 0.6f), wood);
            ShopContentBuilder.Box(root, "Legs", new Vector3(0f, 0.37f, 0f), new Vector3(0.9f, 0.72f, 0.5f), wood);
        }

        Transform item = Point(root, model, "ItemPoint", new Vector3(0f, 0.79f, 0f));
        Transform camPoint = model != null ? ModelLibrary.Find(model.transform, "CameraPoint") : null;
        Camera cam = StationCamera(root, camPoint, new Vector3(0f, 1.3f, -0.42f), item.position + Vector3.up * 0.1f, 38f);

        // the desk lamp: the model marks the bulb, the light is ours
        Transform bulb = model != null ? ModelLibrary.Find(model.transform, "LampLight") : null;
        // a cone from the lamp's head onto the velvet: the item sits in a pool of light, the rest of the desk falls
        // off into the room. A bare point light at the bulb burnt the felt next to the lamp white
        WorkLight(root, bulb != null ? bulb.position : item.position + new Vector3(-0.3f, 0.5f, 0.1f), 1.5f, item.position);
        FitCollider(root);

        AppraisalStation station = root.AddComponent<AppraisalStation>();
        ShopContentBuilder.SetRef(station, "settings", AppraisalSettings);
        ShopContentBuilder.SetRef(station, "itemPoint", item);
        ShopContentBuilder.SetRef(station, "viewCamera", cam);
        ShopContentBuilder.SavePrefab(root, DeskPrefabPath);
    }

    private static void WorkLight(GameObject root, Vector3 position, float intensity, Vector3? aimAt = null)
    {
        GameObject go = new GameObject("WorkLight");
        go.transform.SetParent(root.transform, false);
        go.transform.position = position;
        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 1.6f;
        if (aimAt.HasValue)
        {
            light.type = LightType.Spot;
            go.transform.rotation = Quaternion.LookRotation(aimAt.Value - position, Vector3.up);
            light.range = 2.4f;
            light.spotAngle = 80f;
            light.innerSpotAngle = 38f;
        }
        light.intensity = intensity;
        light.color = new Color(1f, 0.86f, 0.68f);
        // a shadowed point light draws everything around it six more times, the work lamp does fine without
        light.shadows = LightShadows.None;
    }

    private static void BuildLockboxPrefab()
    {
        GameObject root = new GameObject("Lockbox");
        GameObject model = PlaceModel(root, PropModels + "/Lockbox.fbx");
        Transform lid, padlock, shackle;
        if (model != null)
        {
            lid = ModelLibrary.Find(model.transform, "Lid");
            padlock = ModelLibrary.Find(model.transform, "Padlock");
            shackle = ModelLibrary.Find(model.transform, "Shackle");
        }
        else
        {
            Material iron = ModelLibrary.MakeLit(MaterialDir + "/Fallback_Iron.mat", null, new Color(0.2f, 0.2f, 0.21f), 0.4f, 0.8f);
            Material wood = ModelLibrary.MakeLit(MaterialDir + "/Fallback_Wood.mat", null, new Color(0.36f, 0.25f, 0.16f), 0.2f, 0f);
            ShopContentBuilder.Box(root, "Body", new Vector3(0f, 0.15f, 0f), new Vector3(0.6f, 0.3f, 0.4f), wood);
            GameObject hinge = new GameObject("Lid");
            hinge.transform.SetParent(root.transform, false);
            hinge.transform.localPosition = new Vector3(0f, 0.3f, 0.2f);
            ShopContentBuilder.Box(hinge, "LidBoard", new Vector3(0f, 0.04f, -0.2f), new Vector3(0.6f, 0.08f, 0.4f), wood);
            GameObject lockGo = new GameObject("Padlock");
            lockGo.transform.SetParent(root.transform, false);
            lockGo.transform.localPosition = new Vector3(0f, 0.22f, -0.22f);
            ShopContentBuilder.Box(lockGo, "LockBody", Vector3.zero, new Vector3(0.08f, 0.09f, 0.03f), iron);
            GameObject shackleGo = new GameObject("Shackle");
            shackleGo.transform.SetParent(lockGo.transform, false);
            ShopContentBuilder.Box(shackleGo, "Bar", new Vector3(0f, 0.065f, 0f), new Vector3(0.06f, 0.04f, 0.012f), iron);
            GameObject key = new GameObject("KeyholePoint");
            key.transform.SetParent(lockGo.transform, false);
            key.transform.localPosition = new Vector3(0f, -0.01f, -0.016f);
            lid = hinge.transform;
            padlock = lockGo.transform;
            shackle = shackleGo.transform;
        }

        Transform keyhole = ModelLibrary.Find(root.transform, "KeyholePoint");
        Transform loot = Point(root, model, "LootPoint", new Vector3(0f, 0.2f, 0f));
        Transform camPoint = model != null ? ModelLibrary.Find(model.transform, "CameraPoint") : null;
        Vector3 aim = keyhole != null ? keyhole.position : root.transform.position + Vector3.up * 0.22f;
        Camera cam = StationCamera(root, camPoint, new Vector3(0f, 0.3f, -0.55f), aim, 34f);
        FitCollider(root);

        Lockbox lockbox = root.AddComponent<Lockbox>();
        ShopContentBuilder.SetRef(lockbox, "box", AssetDatabase.LoadAssetAtPath<LockboxSO>(DataDir + "/Strongbox.asset"));
        ShopContentBuilder.SetRef(lockbox, "settings", AssetDatabase.LoadAssetAtPath<LockpickSettingsSO>(DataDir + "/LockpickSettings.asset"));
        ShopContentBuilder.SetRef(lockbox, "lid", lid);
        ShopContentBuilder.SetRef(lockbox, "padlock", padlock);
        ShopContentBuilder.SetRef(lockbox, "shackle", shackle);
        ShopContentBuilder.SetRef(lockbox, "keyhole", keyhole);
        ShopContentBuilder.SetRef(lockbox, "viewCamera", cam);
        ShopContentBuilder.SetRef(lockbox, "lootPoint", loot);
        ShopContentBuilder.SavePrefab(root, LockboxPrefabPath);
    }

    // ---------------------------------------------------------------- the screens

    private static TMP_FontAsset header;

    private static void BuildScreensPrefab()
    {
        header = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ShopContentBuilder.HeaderFontPath);

        GameObject canvasGo = new GameObject("MinigameScreens", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.layer = LayerMask.NameToLayer("UI");
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 150;
        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        BuildCleaningScreen(canvasGo.transform);
        BuildAppraisalScreen(canvasGo.transform);
        BuildLockpickScreen(canvasGo.transform);
        BuildHaggleScreen(canvasGo.transform);

        ShopContentBuilder.SavePrefab(canvasGo, ScreensPrefabPath);
    }

    // a screen object (holds the component, always on) with a Root child that shows and hides
    private static GameObject Screen(Transform canvas, string name, out RectTransform root)
    {
        GameObject go = ShopContentBuilder.Ui(name, canvas);
        ShopContentBuilder.Stretch(go);
        root = (RectTransform)ShopContentBuilder.Ui("Root", go.transform).transform;
        ShopContentBuilder.Stretch(root.gameObject);
        return go;
    }

    private static Image Card(Transform parent, string name, float ax, float ay, Vector2 pos, Vector2 size)
    {
        Image img = ShopContentBuilder.Ui(name, parent).AddComponent<Image>();
        img.sprite = Sprite(UiDir, "ui_card.png");
        img.type = Image.Type.Sliced;
        img.color = img.sprite != null ? Color.white : new Color(0.93f, 0.88f, 0.76f);
        img.raycastTarget = false;
        ShopContentBuilder.PlacePx(img.rectTransform, ax, ay, pos, size);
        return img;
    }

    private static Image Bar(Transform parent, string name, float ax, float ay, Vector2 pos, Vector2 size)
    {
        Image frame = ShopContentBuilder.Ui(name, parent).AddComponent<Image>();
        frame.sprite = Sprite(UiDir, "ui_bar_frame.png");
        frame.type = Image.Type.Sliced;
        frame.raycastTarget = false;
        ShopContentBuilder.PlacePx(frame.rectTransform, ax, ay, pos, size);

        Image fill = ShopContentBuilder.Ui("Fill", frame.transform).AddComponent<Image>();
        fill.sprite = Sprite(UiDir, "ui_white.png");
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillAmount = 0.5f;
        fill.raycastTarget = false;
        RectTransform rt = fill.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(14f, 13f);
        rt.offsetMax = new Vector2(-14f, -13f);
        return fill;
    }

    private static Image Slot(Transform parent, string name, float ax, float ay, Vector2 pos, float size, out Image frame)
    {
        frame = ShopContentBuilder.Ui(name, parent).AddComponent<Image>();
        frame.sprite = Sprite(UiDir, "ui_slot.png");
        frame.raycastTarget = false;
        ShopContentBuilder.PlacePx(frame.rectTransform, ax, ay, pos, new Vector2(size, size));

        Image icon = ShopContentBuilder.Ui("Icon", frame.transform).AddComponent<Image>();
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        ShopContentBuilder.Place(icon.rectTransform, 0.16f, 0.16f, 0.84f, 0.84f);
        return icon;
    }

    private static TextMeshProUGUI Hint(Transform parent)
    {
        Image strip = ShopContentBuilder.Ui("HintStrip", parent).AddComponent<Image>();
        strip.color = new Color(0.05f, 0.03f, 0.02f, 0.62f);
        strip.raycastTarget = false;
        ShopContentBuilder.PlacePx(strip.rectTransform, 0.5f, 0f, Vector2.zero, new Vector2(1920f, 56f));
        strip.rectTransform.anchorMin = new Vector2(0f, 0f);
        strip.rectTransform.anchorMax = new Vector2(1f, 0f);
        strip.rectTransform.sizeDelta = new Vector2(0f, 56f);

        TextMeshProUGUI t = ShopContentBuilder.Text("Hint", strip.transform, "", 24f, Cream, TextAlignmentOptions.Center, header);
        ShopContentBuilder.Stretch(t.gameObject);
        return t;
    }

    private static TextMeshProUGUI Stamp(Transform parent)
    {
        TextMeshProUGUI t = ShopContentBuilder.Text("Stamp", parent, "", 150f, RedInk, TextAlignmentOptions.Center, header);
        ShopContentBuilder.PlacePx(t.rectTransform, 0.5f, 0.5f, new Vector2(0f, 40f), new Vector2(1500f, 260f));
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.gameObject.SetActive(false);
        return t;
    }

    // title card in the top left: big name, a line under it
    private static void TitleCard(Transform root, float width, out TextMeshProUGUI title, out TextMeshProUGUI info)
    {
        Image card = Card(root, "TitleCard", 0f, 1f, new Vector2(36f, -32f), new Vector2(width, 184f));
        title = ShopContentBuilder.Text("Title", card.transform, "", 44f, Ink, TextAlignmentOptions.MidlineLeft, header);
        ShopContentBuilder.Place(title.rectTransform, 0.07f, 0.46f, 0.95f, 0.9f);
        title.overflowMode = TextOverflowModes.Overflow;
        // one line, shrinking for long names (CLEANING BENCH) instead of wrapping into the line below
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.enableAutoSizing = true;
        title.fontSizeMin = 24f;
        title.fontSizeMax = title.fontSize;
        info = ShopContentBuilder.Text("Info", card.transform, "", 26f, Ink, TextAlignmentOptions.MidlineLeft, null);
        info.richText = true;
        info.enableAutoSizing = true;
        info.fontSizeMin = 16f;
        info.fontSizeMax = info.fontSize;
        ShopContentBuilder.Place(info.rectTransform, 0.07f, 0.14f, 0.95f, 0.44f);
    }

    private static void Timer(Transform root, out Image fill, out TextMeshProUGUI number)
    {
        fill = Bar(root, "Timer", 1f, 1f, new Vector2(-110f, -48f), new Vector2(460f, 56f));
        number = ShopContentBuilder.Text("Seconds", root, "", 38f, Cream, TextAlignmentOptions.Center, header);
        ShopContentBuilder.PlacePx(number.rectTransform, 1f, 1f, new Vector2(-28f, -42f), new Vector2(76f, 76f));
        number.overflowMode = TextOverflowModes.Overflow;
    }

    private static void WireScreen(MinigameScreen screen, RectTransform root, TMP_Text title, TMP_Text info, TMP_Text hint, Image timerFill, TMP_Text timerText, TMP_Text stamp)
    {
        ShopContentBuilder.SetRef(screen, "root", root.gameObject);
        ShopContentBuilder.SetRef(screen, "titleText", title);
        ShopContentBuilder.SetRef(screen, "infoText", info);
        ShopContentBuilder.SetRef(screen, "hintText", hint);
        ShopContentBuilder.SetRef(screen, "timerFill", timerFill);
        ShopContentBuilder.SetRef(screen, "timerText", timerText);
        ShopContentBuilder.SetRef(screen, "resultText", stamp);
    }

    private static void BuildCleaningScreen(Transform canvas)
    {
        GameObject go = Screen(canvas, "Cleaning", out RectTransform root);
        TitleCard(root, 700f, out TextMeshProUGUI title, out TextMeshProUGUI info);
        Timer(root, out Image timerFill, out TextMeshProUGUI timerText);

        Image progress = Bar(root, "Progress", 0.5f, 0f, new Vector2(0f, 96f), new Vector2(820f, 60f));
        TextMeshProUGUI progressText = ShopContentBuilder.Text("ProgressText", root, "0% CLEAN", 34f, Cream, TextAlignmentOptions.Center, header);
        ShopContentBuilder.PlacePx(progressText.rectTransform, 0.5f, 0f, new Vector2(0f, 160f), new Vector2(820f, 50f));

        // tools down the left side
        var icons = new List<Image>();
        var labels = new List<TMP_Text>();
        for (int i = 0; i < 3; i++)
        {
            Image icon = Slot(root, "Tool" + (i + 1), 0f, 0.5f, new Vector2(60f, 120f - i * 190f), 140f, out Image frame);
            icons.Add(icon);
            TextMeshProUGUI label = ShopContentBuilder.Text("Label", frame.transform, "", 22f, Cream, TextAlignmentOptions.Top, header);
            ShopContentBuilder.PlacePx(label.rectTransform, 0.5f, 0f, new Vector2(0f, -8f), new Vector2(220f, 36f));
            label.rectTransform.pivot = new Vector2(0.5f, 1f);
            labels.Add(label);
        }

        // what the selected tool is for, under the column
        TextMeshProUGUI tip = ShopContentBuilder.Text("ToolTip", root, "", 20f, Cream, TextAlignmentOptions.TopLeft, null);
        ShopContentBuilder.PlacePx(tip.rectTransform, 0f, 0.5f, new Vector2(24f, -408f), new Vector2(330f, 110f));
        tip.rectTransform.pivot = new Vector2(0f, 1f);
        tip.textWrappingMode = TextWrappingModes.Normal;
        tip.enableAutoSizing = true;
        tip.fontSizeMin = 14f;
        tip.fontSizeMax = 20f;

        // the patch the tool works on, a thin ring at the mouse
        Image ring = ShopContentBuilder.Ui("Footprint", root).AddComponent<Image>();
        ring.sprite = Sprite(UiDir, "ui_ring_thin.png");
        ring.color = new Color(0.98f, 0.92f, 0.75f, 0.55f);
        ring.raycastTarget = false;
        ring.rectTransform.sizeDelta = new Vector2(80f, 80f);
        ring.gameObject.SetActive(false);

        TextMeshProUGUI hint = Hint(root);
        TextMeshProUGUI stamp = Stamp(root);

        Image cursor = ShopContentBuilder.Ui("Cursor", root).AddComponent<Image>();
        cursor.preserveAspect = true;
        cursor.raycastTarget = false;
        cursor.rectTransform.sizeDelta = new Vector2(150f, 150f);
        cursor.rectTransform.pivot = new Vector2(0.25f, 0.2f); // the business end of the tool sits on the mouse
        cursor.gameObject.SetActive(false);

        CleaningUI ui = go.AddComponent<CleaningUI>();
        WireScreen(ui, root, title, info, hint, timerFill, timerText, stamp);
        ShopContentBuilder.SetRef(ui, "progressFill", progress);
        ShopContentBuilder.SetRef(ui, "progressText", progressText);
        SetArray(ui, "toolIcons", icons.ToArray());
        SetArray(ui, "toolLabels", labels.ToArray());
        ShopContentBuilder.SetRef(ui, "cursor", cursor);
        ShopContentBuilder.SetRef(ui, "toolTip", tip);
        ShopContentBuilder.SetRef(ui, "footprint", ring);
        BuildCleaningHelp(root, ui);
    }

    // the help card: the three tools, what each is for, and the way to use them. Opens the first time, H after that
    private static void BuildCleaningHelp(RectTransform root, CleaningUI ui)
    {
        RectTransform help = (RectTransform)ShopContentBuilder.Ui("Help", root).transform;
        ShopContentBuilder.Stretch(help.gameObject);
        Image shade = help.gameObject.AddComponent<Image>();
        shade.color = new Color(0.03f, 0.02f, 0.015f, 0.72f);
        shade.raycastTarget = false;

        Image card = Card(help, "Card", 0.5f, 0.5f, new Vector2(0f, 10f), new Vector2(1080f, 760f));
        TextMeshProUGUI head = ShopContentBuilder.Text("Head", card.transform, "THE CLEANING BENCH", 40f, RedInk, TextAlignmentOptions.Center, header);
        ShopContentBuilder.PlacePx(head.rectTransform, 0.5f, 1f, new Vector2(0f, -40f), new Vector2(900f, 64f));
        TextMeshProUGUI how = ShopContentBuilder.Text("How", card.transform,
            "Rub back and forth: a tool only cleans while it moves. Turn the item with A / D.\nEvery 10% you get off adds 10% to its price: spotless sells for double.",
            24f, Ink, TextAlignmentOptions.Center, null);
        ShopContentBuilder.PlacePx(how.rectTransform, 0.5f, 1f, new Vector2(0f, -112f), new Vector2(940f, 90f));

        var icons = new List<Image>();
        var names = new List<TMP_Text>();
        var texts = new List<TMP_Text>();
        for (int i = 0; i < 3; i++)
        {
            float y = -230f - i * 150f;
            Image icon = Slot(card.transform, "Tool" + (i + 1), 0f, 1f, new Vector2(70f, y), 124f, out Image frame);
            icons.Add(icon);
            TextMeshProUGUI name = ShopContentBuilder.Text("Name", card.transform, "", 30f, RedInk, TextAlignmentOptions.MidlineLeft, header);
            ShopContentBuilder.PlacePx(name.rectTransform, 0f, 1f, new Vector2(220f, y - 8f), new Vector2(780f, 44f));
            names.Add(name);
            TextMeshProUGUI text = ShopContentBuilder.Text("Text", card.transform, "", 23f, Ink, TextAlignmentOptions.TopLeft, null);
            ShopContentBuilder.PlacePx(text.rectTransform, 0f, 1f, new Vector2(220f, y - 52f), new Vector2(820f, 76f));
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            texts.Add(text);
        }

        TextMeshProUGUI go = ShopContentBuilder.Text("Go", card.transform, "CLICK OR SPACE TO START      H  OPENS THIS AGAIN", 22f, Faded, TextAlignmentOptions.Center, header);
        ShopContentBuilder.PlacePx(go.rectTransform, 0.5f, 0f, new Vector2(0f, 34f), new Vector2(940f, 44f));

        help.gameObject.SetActive(false);
        ShopContentBuilder.SetRef(ui, "helpRoot", help.gameObject);
        SetArray(ui, "helpIcons", icons.ToArray());
        SetArray(ui, "helpNames", names.ToArray());
        SetArray(ui, "helpTexts", texts.ToArray());
    }

    private static void BuildAppraisalScreen(Transform canvas)
    {
        GameObject go = Screen(canvas, "Appraisal", out RectTransform root);
        TitleCard(root, 700f, out TextMeshProUGUI title, out TextMeshProUGUI info);

        // reference card on the right: the maker's genuine stamp
        Image refCard = Card(root, "Reference", 1f, 0.5f, new Vector2(-40f, 90f), new Vector2(380f, 520f));
        TextMeshProUGUI refHead = ShopContentBuilder.Text("Head", refCard.transform, "MAKER'S MARK", 26f, RedInk, TextAlignmentOptions.Center, header);
        ShopContentBuilder.Place(refHead.rectTransform, 0.08f, 0.83f, 0.92f, 0.93f);
        Image refImage = ShopContentBuilder.Ui("Mark", refCard.transform).AddComponent<Image>();
        refImage.preserveAspect = true;
        refImage.raycastTarget = false;
        ShopContentBuilder.Place(refImage.rectTransform, 0.18f, 0.36f, 0.82f, 0.84f);
        TextMeshProUGUI refName = ShopContentBuilder.Text("Name", refCard.transform, "", 30f, Ink, TextAlignmentOptions.Center, header);
        ShopContentBuilder.Place(refName.rectTransform, 0.08f, 0.25f, 0.92f, 0.35f);
        refName.enableAutoSizing = true;
        refName.fontSizeMin = 14f;
        refName.fontSizeMax = 30f;
        TextMeshProUGUI refNote = ShopContentBuilder.Text("Note", refCard.transform, "", 22f, Faded, TextAlignmentOptions.Top, null);
        ShopContentBuilder.Place(refNote.rectTransform, 0.1f, 0.06f, 0.9f, 0.25f);

        // notes: what the lens found
        Image notesCard = Card(root, "Notes", 0f, 0f, new Vector2(36f, 84f), new Vector2(560f, 230f));
        TextMeshProUGUI notesHead = ShopContentBuilder.Text("Head", notesCard.transform, "FOUND", 24f, RedInk, TextAlignmentOptions.MidlineLeft, header);
        ShopContentBuilder.Place(notesHead.rectTransform, 0.07f, 0.72f, 0.9f, 0.88f);
        var noteImages = new List<Image>();
        var noteLabels = new List<TMP_Text>();
        for (int i = 0; i < 3; i++)
        {
            Image icon = Slot(notesCard.transform, "Note" + (i + 1), 0f, 0f, new Vector2(46f + i * 168f, 58f), 116f, out Image frame);
            noteImages.Add(icon);
            TextMeshProUGUI label = ShopContentBuilder.Text("Label", frame.transform, "?", 22f, Faded, TextAlignmentOptions.Center, header);
            RectTransform rt = label.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -2f);
            rt.sizeDelta = new Vector2(150f, 34f);
            label.overflowMode = TextOverflowModes.Overflow;
            noteLabels.Add(label);
        }

        // verdict buttons, bottom right
        Button genuine = PlateButton(root, "Genuine", 1f, 0f, new Vector2(-430f, 84f), "G  GENUINE");
        Button fake = PlateButton(root, "Fake", 1f, 0f, new Vector2(-40f, 84f), "F  FAKE");

        // the lens: ring art over a round window that shows the zoomed camera
        RectTransform lens = (RectTransform)ShopContentBuilder.Ui("Lens", root).transform;
        lens.sizeDelta = new Vector2(560f, 560f);
        lens.pivot = new Vector2(0.42f, 0.58f); // the middle of the glass, so the glass sits on the mouse
        Image mask = ShopContentBuilder.Ui("Glass", lens).AddComponent<Image>();
        mask.sprite = Sprite(UiDir, "lens_mask.png");
        mask.raycastTarget = false;
        ShopContentBuilder.Stretch(mask.gameObject);
        mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        RawImage view = ShopContentBuilder.Ui("View", mask.transform).AddComponent<RawImage>();
        view.raycastTarget = false;
        // bends the picture like a real convex glass, see the shader
        view.material = ShaderMaterial("LoupeGlass", "Osama/UI/Loupe Glass");
        ShopContentBuilder.Place(view.rectTransform, 0.09f, 0.25f, 0.75f, 0.91f);
        Image ring = ShopContentBuilder.Ui("Ring", lens).AddComponent<Image>();
        ring.sprite = Sprite(UiDir, "lens_ring.png");
        ring.raycastTarget = false;
        ShopContentBuilder.Stretch(ring.gameObject);
        lens.gameObject.SetActive(false);

        TextMeshProUGUI hint = Hint(root);
        TextMeshProUGUI stamp = Stamp(root);

        AppraisalUI ui = go.AddComponent<AppraisalUI>();
        WireScreen(ui, root, title, info, hint, null, null, stamp);
        ShopContentBuilder.SetRef(ui, "referenceImage", refImage);
        ShopContentBuilder.SetRef(ui, "referenceName", refName);
        ShopContentBuilder.SetRef(ui, "referenceNote", refNote);
        SetArray(ui, "noteImages", noteImages.ToArray());
        SetArray(ui, "noteLabels", noteLabels.ToArray());
        ShopContentBuilder.SetRef(ui, "lens", lens);
        ShopContentBuilder.SetRef(ui, "lensView", view);
        ShopContentBuilder.SetRef(ui, "genuineButton", genuine);
        ShopContentBuilder.SetRef(ui, "fakeButton", fake);
    }

    private static void BuildLockpickScreen(Transform canvas)
    {
        GameObject go = Screen(canvas, "Lockpick", out RectTransform root);
        TitleCard(root, 640f, out TextMeshProUGUI title, out TextMeshProUGUI info);

        Image card = Card(root, "PinsCard", 0.5f, 0f, new Vector2(0f, 84f), new Vector2(640f, 200f));
        TextMeshProUGUI pinsHead = ShopContentBuilder.Text("Head", card.transform, "PINS", 24f, RedInk, TextAlignmentOptions.MidlineLeft, header);
        ShopContentBuilder.Place(pinsHead.rectTransform, 0.07f, 0.7f, 0.5f, 0.86f);
        var pins = new List<Image>();
        for (int i = 0; i < 6; i++)
        {
            Image pin = ShopContentBuilder.Ui("Pin" + (i + 1), card.transform).AddComponent<Image>();
            pin.sprite = Sprite(UiDir, "ui_pin.png");
            pin.raycastTarget = false;
            ShopContentBuilder.PlacePx(pin.rectTransform, 0f, 1f, new Vector2(48f + i * 62f, -64f), new Vector2(50f, 50f));
            pins.Add(pin);
        }
        TextMeshProUGUI picks = ShopContentBuilder.Text("Picks", card.transform, "", 28f, Ink, TextAlignmentOptions.MidlineRight, header);
        ShopContentBuilder.Place(picks.rectTransform, 0.5f, 0.55f, 0.93f, 0.85f);
        picks.enableAutoSizing = true;
        picks.fontSizeMin = 14f;
        picks.fontSizeMax = 28f;
        TextMeshProUGUI strainHead = ShopContentBuilder.Text("StrainHead", card.transform, "STRAIN", 22f, RedInk, TextAlignmentOptions.MidlineLeft, header);
        ShopContentBuilder.Place(strainHead.rectTransform, 0.07f, 0.12f, 0.3f, 0.36f);
        Image strain = Bar(card.transform, "Strain", 0f, 0f, new Vector2(170f, 22f), new Vector2(430f, 50f));

        TextMeshProUGUI hint = Hint(root);
        TextMeshProUGUI stamp = Stamp(root);

        LockpickUI ui = go.AddComponent<LockpickUI>();
        WireScreen(ui, root, title, info, hint, null, null, stamp);
        SetArray(ui, "pinDots", pins.ToArray());
        ShopContentBuilder.SetRef(ui, "picksText", picks);
        ShopContentBuilder.SetRef(ui, "strainFill", strain);
    }

    private static void BuildHaggleScreen(Transform canvas)
    {
        GameObject go = Screen(canvas, "Haggle", out RectTransform root);

        Image dim = root.gameObject.AddComponent<Image>();
        dim.color = new Color(0.03f, 0.02f, 0.015f, 0.8f);
        dim.raycastTarget = true;

        TextMeshProUGUI title = ShopContentBuilder.Text("Title", root, "HAGGLE", 64f, Cream, TextAlignmentOptions.TopLeft, header);
        ShopContentBuilder.PlacePx(title.rectTransform, 0f, 1f, new Vector2(70f, -70f), new Vector2(700f, 130f));

        // the customer: a taped photo, his name, what he says
        Image photo = ShopContentBuilder.Ui("Photo", root).AddComponent<Image>();
        photo.sprite = Sprite(ShopContentBuilder.ArtLedger, "ledger_photo_frame.png");
        photo.preserveAspect = true;
        photo.raycastTarget = false;
        ShopContentBuilder.PlacePx(photo.rectTransform, 0f, 0.5f, new Vector2(90f, 40f), new Vector2(560f, 630f));
        Image portrait = ShopContentBuilder.Ui("Portrait", photo.transform).AddComponent<Image>();
        portrait.preserveAspect = true;
        portrait.raycastTarget = false;
        ShopContentBuilder.Place(portrait.rectTransform, 0.1f, 0.1f, 0.9f, 0.9f);
        TextMeshProUGUI name = ShopContentBuilder.Text("Name", root, "", 40f, Cream, TextAlignmentOptions.Top, header);
        ShopContentBuilder.PlacePx(name.rectTransform, 0f, 0.5f, new Vector2(90f, -330f), new Vector2(560f, 80f));

        Image bubble = Card(root, "Speech", 0f, 0.5f, new Vector2(680f, 230f), new Vector2(490f, 190f));
        TextMeshProUGUI speech = ShopContentBuilder.Text("Line", bubble.transform, "", 30f, Ink, TextAlignmentOptions.MidlineLeft, null);
        // a real italic face, not a slanted roman
        if (ShopFonts.Italic != null) speech.font = ShopFonts.Italic;
        ShopContentBuilder.Place(speech.rectTransform, 0.08f, 0.1f, 0.92f, 0.9f);

        // the deal
        // laid out top to bottom in pixels: the header font draws about twice its size, so it gets tall boxes
        Image deal = Card(root, "Deal", 1f, 0.5f, new Vector2(-80f, 10f), new Vector2(640f, 800f));
        TextMeshProUGUI itemsHead = Row(deal.transform, "ItemsHead", "IN THE BASKET", 24f, RedInk, header, TextAlignmentOptions.MidlineLeft, 34f, 56f);
        TextMeshProUGUI items = Row(deal.transform, "Items", "", 24f, Ink, null, TextAlignmentOptions.TopLeft, 96f, 150f);
        items.richText = true;
        TextMeshProUGUI list = Row(deal.transform, "List", "", 26f, Faded, null, TextAlignmentOptions.TopLeft, 252f, 40f);
        TextMeshProUGUI offer = Row(deal.transform, "Offer", "", 34f, Ink, header, TextAlignmentOptions.MidlineLeft, 300f, 90f);
        TextMeshProUGUI askHead = Row(deal.transform, "AskHead", "YOUR PRICE", 24f, RedInk, header, TextAlignmentOptions.Center, 392f, 44f);
        TextMeshProUGUI ask = Row(deal.transform, "Ask", "", 72f, Ink, header, TextAlignmentOptions.Center, 486f, 124f);
        TextMeshProUGUI diff = Row(deal.transform, "Diff", "", 22f, Faded, null, TextAlignmentOptions.Top, 616f, 34f);
        Button minus = RoundButton(deal.transform, "Minus", new Vector2(0.14f, 1f - 548f / 800f), "-");
        Button plus = RoundButton(deal.transform, "Plus", new Vector2(0.86f, 1f - 548f / 800f), "+");

        Button askButton = PlateButton(deal.transform, "AskButton", 0.5f, 0f, new Vector2(-150f, 40f), "E  ASK", 280f);
        Button take = PlateButton(deal.transform, "TakeOffer", 0.5f, 0f, new Vector2(150f, 40f), "T  TAKE", 280f);
        Button refuse = ShopContentBuilder.MakeButton("NoDeal", root, 0.9f, 0.86f, 0.97f, 0.97f, "ledger_close.png", "", 1f, header, out _);

        TextMeshProUGUI hint = Hint(root);
        TextMeshProUGUI stamp = Stamp(root);

        HaggleGame game = go.AddComponent<HaggleGame>();
        WireScreen(game, root, title, null, hint, null, null, stamp);
        ShopContentBuilder.SetRef(game, "settings", AssetDatabase.LoadAssetAtPath<HaggleSettingsSO>(DataDir + "/HaggleSettings.asset"));
        ShopContentBuilder.SetRef(game, "portrait", portrait);
        ShopContentBuilder.SetRef(game, "nameText", name);
        ShopContentBuilder.SetRef(game, "speechText", speech);
        ShopContentBuilder.SetRef(game, "itemsText", items);
        ShopContentBuilder.SetRef(game, "listText", list);
        ShopContentBuilder.SetRef(game, "offerText", offer);
        ShopContentBuilder.SetRef(game, "askText", ask);
        ShopContentBuilder.SetRef(game, "diffText", diff);
        ShopContentBuilder.SetRef(game, "minusButton", minus);
        ShopContentBuilder.SetRef(game, "plusButton", plus);
        ShopContentBuilder.SetRef(game, "askButton", askButton);
        ShopContentBuilder.SetRef(game, "takeButton", take);
        ShopContentBuilder.SetRef(game, "refuseButton", refuse);
    }

    // a brass plate button with a label, placed in pixels
    private static Button PlateButton(Transform parent, string name, float ax, float ay, Vector2 pos, string text, float width = 360f)
    {
        Button b = ShopContentBuilder.MakeButton(name, parent, 0f, 0f, 1f, 1f, "ledger_button.png", text, 32f, header, out _);
        b.GetComponent<Image>().preserveAspect = true;
        RectTransform rt = (RectTransform)b.transform;
        rt.pivot = new Vector2(ax, ay);
        rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(width, width / 3.2f);
        return b;
    }

    private static Button RoundButton(Transform parent, string name, Vector2 anchor, string text)
    {
        Image img = ShopContentBuilder.Ui(name, parent).AddComponent<Image>();
        img.sprite = Sprite(UiDir, "ui_slot.png");
        ShopContentBuilder.PlacePx(img.rectTransform, anchor.x, anchor.y, Vector2.zero, new Vector2(96f, 96f));
        Button b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        // plain bold font: the header font's minus sign is a smudge
        TextMeshProUGUI label = ShopContentBuilder.Text("Label", img.transform, text, 56f, Cream, TextAlignmentOptions.Center, null);
        label.fontStyle = FontStyles.Bold;
        ShopContentBuilder.Stretch(label.gameObject);
        return b;
    }

    // a text row inside a card, measured from the card's top edge in pixels
    private static TextMeshProUGUI Row(Transform card, string name, string text, float size, Color color, TMP_FontAsset font,
        TextAlignmentOptions align, float top, float height)
    {
        TextMeshProUGUI t = ShopContentBuilder.Text(name, card, text, size, color, align, font);
        RectTransform rt = t.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(48f, -top - height);
        rt.offsetMax = new Vector2(-48f, -top);
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    private static void SetArray(Object target, string field, Object[] values)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty prop = so.FindProperty(field);
        if (prop == null)
        {
            Debug.LogWarning("No field " + field + " on " + target);
            return;
        }
        prop.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
