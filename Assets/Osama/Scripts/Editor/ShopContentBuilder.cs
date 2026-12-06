using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// builds everything the shop needs that is NOT a scene: the rarity and condition assets, the shelf with
// its four looks, the ledger prefabs and the picture of every shelf level for the ledger.
//
// Tools > Shop > Build Shop Content. Safe to run again, it only rewrites its own files.
// someone building their own shop room (Sultan's) only needs this, then drags in the prefabs from
// Prefabs/Shop: ShelfSpot, LedgerBook and Ledger. Nothing else to wire
public static class ShopContentBuilder
{
    public const string Root = "Assets/Osama";
    public const string RarityDir = Root + "/Data/Rarities";
    public const string ConditionDir = Root + "/Data/Conditions";
    public const string ShelfTypeDir = Root + "/Data/ShelfTypes";
    public const string ShopPrefabDir = Root + "/Prefabs/Shop";
    public const string LookDir = ShopPrefabDir + "/ShelfLooks";
    public const string MaterialDir = Root + "/Materials/Shop";
    public const string ArtRarity = Root + "/Art/Rarity";
    public const string ArtCondition = Root + "/Art/Condition";
    public const string ArtLedger = Root + "/Art/Ledger";
    public const string ArtTextures = Root + "/Art/Textures";
    public const string PreviewDir = ArtLedger + "/Previews";

    public const string WoodenShelfPath = ShelfTypeDir + "/WoodenShelf.asset";
    public const string ShelfPrefabPath = ShopPrefabDir + "/Shelf.prefab";
    public const string ShelfSpotPrefabPath = ShopPrefabDir + "/ShelfSpot.prefab";
    public const string LedgerPrefabPath = ShopPrefabDir + "/Ledger.prefab";
    public const string LedgerBookPrefabPath = ShopPrefabDir + "/LedgerBook.prefab";
    public const string ShopSignPrefabPath = ShopPrefabDir + "/ShopSign.prefab";

    internal const string HeaderFontPath = ShopFonts.HeaderPath;

    // tier order, so index = tier everywhere
    private static readonly string[] RarityNames = { "Common", "Uncommon", "Rare", "Epic", "Legendary" };
    private static readonly string[] ConditionNames = { "Filthy", "Dirty", "Clean", "Pristine" };
    private static readonly string[] LevelNames = { "Plain Shelf", "Braced Shelf", "Merchant's Shelf", "Collector's Cabinet" };

    // the slots sit at these spots no matter which look is on, so an upgrade never moves the stock
    private static readonly float[] SlotRows = { 0.62f, 1.22f };
    private static readonly float[] SlotCols = { -0.5f, 0f, 0.5f };

    private class LookMaterials
    {
        public Material plain, stained, varnished, lacquer, iron, brass, velvet, lampGlow;

        // the names the Blender shelves use for their slots
        public Dictionary<string, Material> ByName()
        {
            return new Dictionary<string, Material>
            {
                { "Shelf_Plain", plain }, { "Shelf_Stained", stained }, { "Shelf_Varnished", varnished }, { "Shelf_Lacquer", lacquer },
                { "Shelf_Iron", iron }, { "Shelf_Brass", brass }, { "Shelf_Velvet", velvet }, { "Shelf_LampGlow", lampGlow },
            };
        }
    }

    public static string ShelfFbx(int level) => ModelLibrary.Root + "/Shelves/ShelfLevel_" + level + ".fbx";
    public const string PriceCardFbx = ModelLibrary.Root + "/Products/PriceCard.fbx";

    // ---------------------------------------------------------------- entry points

    [MenuItem("Tools/Shop/Build Shop Content (rarities, shelves, ledger)")]
    public static void BuildAllMenu()
    {
        BuildAll();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Shop content built. Drag ShelfSpot, LedgerBook and Ledger from " + ShopPrefabDir + " into your room");
    }

    // the order matters. Importing art and saving reloads ScriptableObjects, and anything we were still
    // holding comes back as null. So: art first, then the assets, and every getter re-reads from disk
    public static void BuildAll()
    {
        foreach (string dir in new[] { RarityDir, ConditionDir, ShelfTypeDir, ShopPrefabDir, LookDir, MaterialDir, ArtRarity, ArtCondition, ArtLedger, ArtTextures, PreviewDir })
            EnsureFolder(dir);
        ShopFonts.EnsureAll();

        ImportArt();

        BuildRarities();
        BuildConditions();
        AssetDatabase.SaveAssets();

        LookMaterials mats = BuildLookMaterials();

        // Blender models: the shelves wear the shared shelf materials above, the price card comes with the items
        ModelLibrary.ImportFolder(ModelLibrary.Root + "/Shelves", false, mats.ByName());
        ModelLibrary.ImportFolder(ModelLibrary.Root + "/Products", true);
        BuildPriceCardMaterials();
        AssetDatabase.SaveAssets();

        GameObject[] looks = BuildShelfLooks(mats);
        GameObject shelf = BuildShelfPrefab();

        RenderPreviews(looks);
        ImportFolder(PreviewDir);

        BuildShelfType(shelf, looks);
        AssetDatabase.SaveAssets();

        BuildShelfSpotPrefab();
        BuildLedgerBookPrefab(mats);
        BuildLedgerPrefab();
        BuildShopSignPrefab(mats);
        AssetDatabase.SaveAssets();
    }

    // ---------------------------------------------------------------- getters, always fresh from disk

    public static RaritySO Rarity(int tier)
    {
        tier = Mathf.Clamp(tier, 0, RarityNames.Length - 1);
        return AssetDatabase.LoadAssetAtPath<RaritySO>(RarityDir + "/" + RarityNames[tier] + ".asset");
    }

    public static ConditionSO Condition(int grade)
    {
        grade = Mathf.Clamp(grade, 0, ConditionNames.Length - 1);
        return AssetDatabase.LoadAssetAtPath<ConditionSO>(ConditionDir + "/" + ConditionNames[grade] + ".asset");
    }

    public static ShelfTypeSO WoodenShelf => AssetDatabase.LoadAssetAtPath<ShelfTypeSO>(WoodenShelfPath);
    public static GameObject ShelfSpotPrefab => AssetDatabase.LoadAssetAtPath<GameObject>(ShelfSpotPrefabPath);
    public static GameObject LedgerPrefab => AssetDatabase.LoadAssetAtPath<GameObject>(LedgerPrefabPath);
    public static GameObject LedgerBookPrefab => AssetDatabase.LoadAssetAtPath<GameObject>(LedgerBookPrefabPath);
    public static GameObject ShopSignPrefab => AssetDatabase.LoadAssetAtPath<GameObject>(ShopSignPrefabPath);

    // ---------------------------------------------------------------- art import

    private static void ImportArt()
    {
        ImportFolder(ArtRarity);
        ImportFolder(ArtCondition);
        ImportFolder(ArtLedger);
        ImportTextures(ArtTextures);
    }

    // sprites that live in the 3D world need a real size, the rest are UI and 100 is fine.
    // shelf tags: 1200 px a metre, so a 384 px tag is about 32 cm. Chalk outline: 400, so it matches the shelf
    internal static float PixelsPerUnit(string file)
    {
        if (file.StartsWith("tag_")) return 1200f;
        if (file.StartsWith("chalk_")) return 400f;
        return 100f;
    }

    // every png in the folder becomes a sprite
    internal static void ImportFolder(string folder)
    {
        if (!AssetDatabase.IsValidFolder(folder)) return;

        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetDirectoryName(path).Replace('\\', '/') != folder) continue; // only this folder, not sub folders

            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) continue;

            float ppu = PixelsPerUnit(Path.GetFileName(path));

            bool changed = importer.textureType != TextureImporterType.Sprite
                           || importer.spriteImportMode != SpriteImportMode.Single
                           || !importer.alphaIsTransparency
                           || importer.mipmapEnabled
                           || !Mathf.Approximately(importer.spritePixelsPerUnit, ppu)
                           || importer.maxTextureSize < 2048
                           || importer.textureCompression != TextureImporterCompression.Uncompressed;

            if (!changed) continue;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.spritePixelsPerUnit = ppu;
            importer.maxTextureSize = 2048;
            // the art is mostly soft gradients and paper grain, compression turns that into blocks
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
    }

    private static void ImportTextures(string folder)
    {
        if (!AssetDatabase.IsValidFolder(folder)) return;

        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) continue;

            if (importer.textureType == TextureImporterType.Default && importer.wrapMode == TextureWrapMode.Repeat && importer.mipmapEnabled)
                continue;

            importer.textureType = TextureImporterType.Default;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
        }
    }

    internal static Sprite Art(string folder, string file)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(folder + "/" + file);
    }

    internal static Texture2D Tex(string file)
    {
        return AssetDatabase.LoadAssetAtPath<Texture2D>(ArtTextures + "/" + file);
    }

    // ---------------------------------------------------------------- rarity and condition

    private static void BuildRarities()
    {
        // colour, price multiplier, colour of the price written on its shelf tag
        Color[] colors =
        {
            new Color(0.73f, 0.70f, 0.64f), // pewter
            new Color(0.45f, 0.78f, 0.45f), // verdigris green
            new Color(0.36f, 0.62f, 0.95f), // cobalt
            new Color(0.70f, 0.42f, 0.95f), // amethyst
            new Color(0.96f, 0.69f, 0.27f), // old gold
        };
        float[] multipliers = { 1f, 1.25f, 1.6f, 2.6f, 4.5f };
        Color[] tagText =
        {
            new Color(0.17f, 0.12f, 0.08f),
            new Color(0.12f, 0.24f, 0.13f),
            new Color(0.10f, 0.15f, 0.28f),
            new Color(0.96f, 0.90f, 1.00f),
            new Color(1.00f, 0.86f, 0.55f),
        };

        for (int i = 0; i < RarityNames.Length; i++)
        {
            string key = RarityNames[i].ToLowerInvariant();
            RaritySO r = LoadOrCreate<RaritySO>(RarityDir + "/" + RarityNames[i] + ".asset", out bool created);

            // numbers only on a fresh asset: whatever someone tuned in the inspector stays tuned
            // the order is structure, not tuning: Uncommon slid in at 1, so the tiers always follow the list
            r.tier = i;
            if (created)
            {
                r.displayName = RarityNames[i];
                r.color = colors[i];
                r.priceMultiplier = multipliers[i];
                r.tagTextColor = tagText[i];
            }

            // pictures only where the slot is empty, so a swapped sprite is kept
            if (r.frame == null) r.frame = Art(ArtRarity, "frame_" + key + ".png");
            if (r.badge == null) r.badge = Art(ArtRarity, "badge_" + key + ".png");
            if (r.shelfTag == null) r.shelfTag = Art(ArtRarity, "tag_" + key + ".png");
            EditorUtility.SetDirty(r);
        }
    }

    private static void BuildConditions()
    {
        float[] multipliers = { 0.45f, 0.7f, 1f, 1.35f };
        Color[] colors =
        {
            new Color(0.49f, 0.36f, 0.22f),
            new Color(0.66f, 0.53f, 0.33f),
            new Color(0.80f, 0.77f, 0.69f),
            new Color(0.94f, 0.90f, 0.76f),
        };
        float[] tint = { 0.55f, 0.3f, 0f, 0f };

        ConditionSO[] made = new ConditionSO[ConditionNames.Length];
        bool[] fresh = new bool[ConditionNames.Length];
        for (int i = 0; i < ConditionNames.Length; i++)
        {
            ConditionSO c = LoadOrCreate<ConditionSO>(ConditionDir + "/" + ConditionNames[i] + ".asset", out fresh[i]);
            if (fresh[i])
            {
                c.displayName = ConditionNames[i];
                c.grade = i;
                c.priceMultiplier = multipliers[i];
                c.color = colors[i];
                c.modelTint = new Color(0.26f, 0.19f, 0.12f);
                c.tintStrength = tint[i];
            }
            if (c.icon == null) c.icon = Art(ArtCondition, "condition_" + ConditionNames[i].ToLowerInvariant() + ".png");
            made[i] = c;
        }

        // filthy > dirty > clean > pristine. A cleaning minigame just follows this chain
        for (int i = 0; i < made.Length; i++)
        {
            if (fresh[i]) made[i].cleansInto = i + 1 < made.Length ? made[i + 1] : null;
            EditorUtility.SetDirty(made[i]);
        }
    }

    // ---------------------------------------------------------------- shelf looks

    private static LookMaterials BuildLookMaterials()
    {
        return new LookMaterials
        {
            plain = Mat("Shelf_Plain", Tex("wood_plain.png"), new Color(1f, 1f, 1f), 0.18f, 0f),
            stained = Mat("Shelf_Stained", Tex("wood_stained.png"), Color.white, 0.25f, 0f),
            varnished = Mat("Shelf_Varnished", Tex("wood_varnished.png"), Color.white, 0.32f, 0f),
            lacquer = Mat("Shelf_Lacquer", Tex("wood_lacquer.png"), new Color(0.55f, 0.55f, 0.55f), 0.38f, 0f), // darker: reads as black lacquer
            iron = Mat("Shelf_Iron", Tex("iron.png"), Color.white, 0.38f, 0.85f),
            brass = Mat("Shelf_Brass", Tex("brass.png"), Color.white, 0.62f, 1f),
            velvet = Mat("Shelf_Velvet", Tex("velvet.png"), Color.white, 0.12f, 0f),
            lampGlow = Mat("Shelf_LampGlow", null, new Color(1f, 0.85f, 0.6f), 0.5f, 0f, new Color(1f, 0.72f, 0.4f) * 3f),
        };
    }

    internal static Material Mat(string name, Texture2D tex, Color tint, float smoothness, float metallic, Color? emission = null)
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
        mat.shader = shader;

        // with no texture yet the colour stands in, so it still reads as wood or brass
        Color fallback = name.Contains("Brass") ? new Color(0.78f, 0.6f, 0.3f)
            : name.Contains("Iron") ? new Color(0.22f, 0.22f, 0.24f)
            : name.Contains("Velvet") ? new Color(0.4f, 0.06f, 0.09f)
            : name.Contains("Lacquer") ? new Color(0.24f, 0.11f, 0.07f)
            : name.Contains("Varnish") ? new Color(0.52f, 0.31f, 0.16f)
            : name.Contains("Stain") ? new Color(0.36f, 0.24f, 0.15f)
            : new Color(0.66f, 0.52f, 0.36f);

        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        mat.mainTexture = tex;
        // glowing stuff and textured stuff use their own colour, only an untextured surface falls back
        mat.color = tex != null || emission.HasValue ? tint : fallback;
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);

        if (emission.HasValue && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            mat.SetColor("_EmissionColor", emission.Value);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    // four looks for the same 1.6 x 1.8 x 0.45 shelf. Boards always at the same heights so the slots
    // line up on every one of them. Each level keeps what the one before had and adds to it
    private static GameObject[] BuildShelfLooks(LookMaterials m)
    {
        GameObject[] looks = new GameObject[4];

        for (int level = 0; level < 4; level++)
        {
            // the Blender shelf when there is one, the box version below otherwise
            GameObject model = ModelLibrary.Model(ShelfFbx(level));
            if (model != null)
            {
                looks[level] = BuildModelLook(level, model);
                continue;
            }

            GameObject root = new GameObject("Look_" + level);
            Material wood = level == 0 ? m.plain : level == 1 ? m.stained : level == 2 ? m.varnished : m.lacquer;

            // the carcass every level has
            float side = level >= 2 ? 0.07f : 0.05f;
            Box(root, "SideL", new Vector3(-0.8f, 0.9f, 0f), new Vector3(side, 1.8f, 0.45f), wood);
            Box(root, "SideR", new Vector3(0.8f, 0.9f, 0f), new Vector3(side, 1.8f, 0.45f), wood);
            Box(root, "Base", new Vector3(0f, 0.03f, 0f), new Vector3(1.6f, 0.06f, 0.45f), wood);
            Box(root, "Board1", new Vector3(0f, 0.60f, 0f), new Vector3(1.6f, 0.04f, 0.45f), wood);
            Box(root, "Board2", new Vector3(0f, 1.20f, 0f), new Vector3(1.6f, 0.04f, 0.45f), wood);
            Box(root, "Top", new Vector3(0f, 1.79f, 0f), new Vector3(1.62f, 0.04f, 0.46f), wood);

            // back: bare planks on the cheap one, a full panel after that, velvet on the cabinet
            if (level == 0)
            {
                for (int p = 0; p < 4; p++)
                    Box(root, "BackPlank" + p, new Vector3(0f, 0.25f + p * 0.44f, 0.21f), new Vector3(1.56f, 0.18f, 0.025f), wood);
            }
            else
            {
                Box(root, "Back", new Vector3(0f, 0.9f, 0.215f), new Vector3(1.56f, 1.76f, 0.025f), level == 3 ? m.velvet : wood);
            }

            if (level >= 1)
            {
                // iron L brackets under every board, both ends
                foreach (float y in new[] { 0.6f, 1.2f })
                {
                    foreach (float x in new[] { -0.74f, 0.74f })
                    {
                        Box(root, "Bracket", new Vector3(x, y - 0.07f, -0.17f), new Vector3(0.03f, 0.12f, 0.03f), m.iron);
                        Box(root, "BracketArm", new Vector3(x, y - 0.025f, -0.1f), new Vector3(0.03f, 0.02f, 0.16f), m.iron);
                    }
                }

                // corner straps on the front edges, with a rivet head at each end
                foreach (float x in new[] { -0.8f, 0.8f })
                {
                    foreach (float y in new[] { 0.12f, 1.68f })
                    {
                        Box(root, "Strap", new Vector3(x, y, -0.226f), new Vector3(side + 0.02f, 0.16f, 0.012f), m.iron);
                        Box(root, "Rivet", new Vector3(x, y, -0.234f), new Vector3(0.025f, 0.025f, 0.01f), m.iron);
                    }
                }
            }

            if (level >= 2)
            {
                // brass lip along every board front, it also gives the price tags something to hang from
                foreach (float y in new[] { 0.06f, 0.6f, 1.2f })
                    Box(root, "BrassLip", new Vector3(0f, y + 0.012f, -0.228f), new Vector3(1.58f, 0.03f, 0.012f), m.brass);

                // a thicker crown board and a small brass name plate in the middle
                Box(root, "Crown", new Vector3(0f, 1.85f, -0.01f), new Vector3(1.7f, 0.08f, 0.5f), wood);
                Box(root, "NamePlate", new Vector3(0f, 1.85f, -0.262f), new Vector3(0.34f, 0.055f, 0.01f), m.brass);
            }

            if (level >= 3)
            {
                // pediment, turned feet, brass corner caps and a little lamp hanging off the crown
                Box(root, "Pediment", new Vector3(0f, 1.95f, -0.02f), new Vector3(1.1f, 0.12f, 0.42f), wood);
                Box(root, "PedimentTop", new Vector3(0f, 2.02f, -0.02f), new Vector3(0.5f, 0.06f, 0.38f), wood);

                foreach (float x in new[] { -0.76f, 0.76f })
                {
                    Box(root, "Foot", new Vector3(x, -0.04f, -0.16f), new Vector3(0.1f, 0.08f, 0.1f), m.brass);
                    Box(root, "Foot", new Vector3(x, -0.04f, 0.16f), new Vector3(0.1f, 0.08f, 0.1f), m.brass);
                    Box(root, "CornerCap", new Vector3(x, 1.86f, -0.24f), new Vector3(0.11f, 0.11f, 0.03f), m.brass);
                }

                GameObject lamp = new GameObject("Lamp");
                lamp.transform.SetParent(root.transform, false);
                lamp.transform.localPosition = new Vector3(0f, 1.74f, -0.2f);
                Box(lamp, "Shade", new Vector3(0f, 0.02f, 0f), new Vector3(0.5f, 0.035f, 0.1f), m.brass);
                Box(lamp, "Bulb", new Vector3(0f, -0.015f, 0f), new Vector3(0.42f, 0.02f, 0.05f), m.lampGlow);

                Light light = lamp.AddComponent<Light>();
                light.type = LightType.Spot;
                light.spotAngle = 120f;
                light.range = 2.2f;
                light.intensity = 2.2f;
                light.color = new Color(1f, 0.82f, 0.6f);
                light.shadows = LightShadows.None;
                lamp.transform.localRotation = Quaternion.Euler(70f, 0f, 0f);
            }

            looks[level] = SavePrefab(root, LookDir + "/ShelfLook_" + level + ".prefab");
        }

        return looks;
    }

    private static GameObject BuildModelLook(int level, GameObject model)
    {
        GameObject root = new GameObject("Look_" + level);
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
        instance.transform.SetParent(root.transform, false);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = ModelFix;

        // the collector's cabinet has a picture light: the model marks the spot, the light is ours
        Transform lampPoint = ModelLibrary.Find(instance.transform, "LampLight");
        if (lampPoint != null)
        {
            GameObject lamp = new GameObject("Lamp");
            lamp.transform.SetParent(root.transform, false);
            lamp.transform.position = lampPoint.position;
            lamp.transform.rotation = Quaternion.Euler(80f, 0f, 0f);
            Light light = lamp.AddComponent<Light>();
            light.type = LightType.Spot;
            light.spotAngle = 125f;
            light.range = 2.3f;
            light.intensity = 2.4f;
            light.color = new Color(1f, 0.82f, 0.6f);
            light.shadows = LightShadows.Soft;
        }

        return SavePrefab(root, LookDir + "/ShelfLook_" + level + ".prefab");
    }

    // turns a Blender export so its front faces the shop (-Z). Set once after checking an import
    internal static readonly Quaternion ModelFix = Quaternion.Euler(0f, 180f, 0f); // Blender front (-Y) lands on Unity +Z with our FBX settings

    // ---------------------------------------------------------------- price cards

    // the card's face wears the rarity's tag art: one material per rarity
    private static void BuildPriceCardMaterials()
    {
        for (int i = 0; i < RarityNames.Length; i++)
        {
            RaritySO r = Rarity(i);
            if (r == null) continue;
            Texture2D tex = r.shelfTag != null ? r.shelfTag.texture : AssetDatabase.LoadAssetAtPath<Texture2D>(ArtRarity + "/tag_" + RarityNames[i].ToLowerInvariant() + ".png");
            Material m = ModelLibrary.MakeLit(MaterialDir + "/PriceCard_" + RarityNames[i] + ".mat", tex, Color.white, 0.12f, 0f, null, null, false, true);
            if (r.priceCardMaterial == null)
            {
                r.priceCardMaterial = m;
                EditorUtility.SetDirty(r);
            }
        }
    }

    // a small folded card standing on the board in front of the item, the price printed on its face
    private static GameObject BuildPriceCard(Transform slot, TMP_FontAsset font, out Renderer renderer, out int faceIndex, out TextMeshPro label)
    {
        GameObject card = new GameObject("PriceCard");
        card.transform.SetParent(slot, false);
        card.transform.localPosition = new Vector3(0f, 0f, -0.185f);

        Vector3 faceCenter, faceNormal;
        GameObject model = ModelLibrary.Model(PriceCardFbx);
        if (model != null)
        {
            GameObject body = (GameObject)PrefabUtility.InstantiatePrefab(model);
            body.transform.SetParent(card.transform, false);
            renderer = body.GetComponentInChildren<Renderer>();
            faceIndex = FaceIndex(renderer);

            // whatever way the card was exported, turn it so the printed face looks out of the shelf
            FaceFrame(renderer, faceIndex, out faceCenter, out faceNormal);
            Vector3 flat = Vector3.ProjectOnPlane(faceNormal, Vector3.up);
            // turn about the vertical only, so the card never ends up on its back
            if (flat.sqrMagnitude > 1e-6f) body.transform.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(flat.normalized, Vector3.back, Vector3.up), Vector3.up) * body.transform.rotation;
            FaceFrame(renderer, faceIndex, out faceCenter, out faceNormal);
        }
        else
        {
            // no model yet: a plain leaning card
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(card.transform, false);
            body.transform.localScale = new Vector3(0.096f, 0.036f, 1f);
            body.transform.localPosition = new Vector3(0f, 0.018f, 0f);
            body.transform.localRotation = Quaternion.Euler(15f, 0f, 0f);
            renderer = body.GetComponent<Renderer>();
            RaritySO common = Rarity(0);
            if (common != null) renderer.sharedMaterial = common.priceCardMaterial;
            faceIndex = 0;
            faceCenter = body.transform.position;
            faceNormal = body.transform.rotation * Vector3.back;
        }
        renderer.shadowCastingMode = ShadowCastingMode.On;

        GameObject textGo = new GameObject("Price");
        textGo.transform.SetParent(card.transform, false);
        textGo.transform.position = faceCenter + faceNormal * 0.0006f;
        Vector3 up = Vector3.ProjectOnPlane(Vector3.up, faceNormal);
        textGo.transform.rotation = Quaternion.LookRotation(-faceNormal, up.sqrMagnitude > 1e-6f ? up.normalized : Vector3.up);

        label = textGo.AddComponent<TextMeshPro>();
        if (font != null) label.font = font;
        label.rectTransform.sizeDelta = new Vector2(0.074f, 0.022f);
        label.enableAutoSizing = true;
        label.fontSizeMin = 0.05f;
        label.fontSizeMax = 0.24f;
        label.fontSize = 0.24f;
        label.fontStyle = FontStyles.Normal;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.text = "";
        return card;
    }

    private static int FaceIndex(Renderer r)
    {
        if (r == null) return 0;
        Material[] mats = r.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
            if (mats[i] != null && mats[i].name.Contains("Face")) return i;
        return 0;
    }

    // middle and outward direction of one material's part of a mesh, in world space
    private static void FaceFrame(Renderer r, int sub, out Vector3 center, out Vector3 normal)
    {
        center = r.transform.position;
        normal = Vector3.back;
        MeshFilter mf = r.GetComponent<MeshFilter>();
        Mesh mesh = mf != null ? mf.sharedMesh : null;
        if (mesh == null || sub >= mesh.subMeshCount) return;

        Vector3[] v = mesh.vertices;
        int[] tris = mesh.GetTriangles(sub);
        Vector3 sum = Vector3.zero, n = Vector3.zero;
        float area = 0f;
        for (int i = 0; i + 2 < tris.Length; i += 3)
        {
            Vector3 a = r.transform.TransformPoint(v[tris[i]]);
            Vector3 b = r.transform.TransformPoint(v[tris[i + 1]]);
            Vector3 c = r.transform.TransformPoint(v[tris[i + 2]]);
            Vector3 cross = Vector3.Cross(b - a, c - a);
            float w = cross.magnitude;
            sum += (a + b + c) / 3f * w;
            n += cross;
            area += w;
        }
        if (area <= 0f) return;
        center = sum / area;
        // the side of the face that points away from the middle of the card is the printed one
        normal = n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.back;
        Vector3 bodyCenter = r.bounds.center;
        if (Vector3.Dot(normal, center - bodyCenter) < 0f) normal = -normal;
    }

    // ---------------------------------------------------------------- the shelf itself

    // logic only: the Shelf, its nine slots, the customer spot and an empty Look Root.
    // the frame comes from the ShelfType's levels, so the same prefab wears all four looks
    private static GameObject BuildShelfPrefab()
    {
        GameObject shelf = new GameObject("Shelf");
        Shelf shelfComp = shelf.AddComponent<Shelf>();

        // carved out of the navmesh at runtime, so a shelf bought mid game still blocks the customers
        NavMeshObstacle obstacle = shelf.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.center = new Vector3(0f, 0.9f, 0f);
        obstacle.size = new Vector3(1.7f, 1.8f, 0.55f);
        obstacle.carving = true;

        GameObject look = new GameObject("Look");
        look.transform.SetParent(shelf.transform, false);

        GameObject slots = new GameObject("Slots");
        slots.transform.SetParent(shelf.transform, false);

        TMP_FontAsset font = ShopFonts.Header != null ? ShopFonts.Header : TMP_Settings.defaultFontAsset;
        int index = 0;
        // the shelf models have three boards: the low one by the floor (top at 0.09, 48 cm clear above it,
        // the same on all four levels) and the two display boards at 0.60 and 1.20
        float[] rows = ModelLibrary.Model(ShelfFbx(0)) != null ? new[] { 0.09f, 0.60f, 1.20f } : SlotRows;
        foreach (float y in rows)
        {
            foreach (float x in SlotCols)
            {
                GameObject slotGo = new GameObject("Slot_" + index++);
                slotGo.transform.SetParent(slots.transform, false);
                slotGo.transform.localPosition = new Vector3(x, y, 0f);

                // trigger so it never blocks anyone, the raycast still hits it
                BoxCollider trigger = slotGo.AddComponent<BoxCollider>();
                trigger.isTrigger = true;
                trigger.center = new Vector3(0f, 0.25f, 0f);
                trigger.size = new Vector3(0.45f, 0.5f, 0.4f);

                GameObject anchor = new GameObject("Anchor");
                anchor.transform.SetParent(slotGo.transform, false);

                // a small price card on the board in front of the item; details only when the player looks at it
                GameObject card = BuildPriceCard(slotGo.transform, font, out Renderer cardRenderer, out int faceIndex, out TextMeshPro label);

                ShelfSlot slot = slotGo.AddComponent<ShelfSlot>();
                SetRef(slot, "anchor", anchor.transform);
                SetRef(slot, "priceCard", card);
                SetRef(slot, "priceCardRenderer", cardRenderer);
                SetInt(slot, "priceCardFaceIndex", faceIndex);
                SetRef(slot, "priceLabel", label);
            }
        }

        GameObject stand = new GameObject("CustomerStandPoint");
        stand.transform.SetParent(shelf.transform, false);
        stand.transform.localPosition = new Vector3(0f, 0f, -0.9f);

        SetRef(shelfComp, "customerStandPoint", stand.transform);
        SetRef(shelfComp, "lookRoot", look.transform);

        return SavePrefab(shelf, ShelfPrefabPath);
    }

    private static void BuildShelfType(GameObject shelf, GameObject[] looks)
    {
        // rendering the previews refreshed the asset database, read everything back from disk
        // rather than trust what we were holding before that
        shelf = AssetDatabase.LoadAssetAtPath<GameObject>(ShelfPrefabPath);
        for (int i = 0; i < looks.Length; i++)
            looks[i] = AssetDatabase.LoadAssetAtPath<GameObject>(LookDir + "/ShelfLook_" + i + ".prefab");

        ShelfTypeSO type = LoadOrCreate<ShelfTypeSO>(WoodenShelfPath, out bool created);
        if (created)
        {
            type.displayName = "Wooden Shelf";
            type.description = "Nine slots for whatever you dragged back from the night.";
        }
        if (type.prefab == null) type.prefab = shelf;

        string[] features =
        {
            "Nine slots on three boards\nHolds 1 item per slot",
            "Holds 2 of the same item per slot\nIron brackets under every board",
            "Holds 3 of the same item per slot\nBrass lips to hang the price tags\nVarnished wood, looks like a real shop",
            "Holds 4 of the same item per slot\nVelvet back and a lamp over the stock\nThe kind of shelf rich people buy from",
        };
        int[] stack = { 1, 2, 3, 4 };
        int[] cost = { 120, 90, 200, 420 };

        // the levels are written once. After that, prices, texts and how many levels there are belong to
        // whoever balances the game; this only fills a look or a picture that was left empty
        if (created || type.levels == null || type.levels.Length == 0)
        {
            type.levels = new ShelfTypeSO.Level[4];
            for (int i = 0; i < 4; i++)
            {
                type.levels[i] = new ShelfTypeSO.Level
                {
                    name = LevelNames[i],
                    features = features[i],
                    stackSize = stack[i],
                    cost = cost[i],
                };
            }
        }

        for (int i = 0; i < type.levels.Length && i < looks.Length; i++)
        {
            if (type.levels[i] == null) continue;
            if (type.levels[i].look == null) type.levels[i].look = looks[i];
            if (type.levels[i].preview == null)
                type.levels[i].preview = AssetDatabase.LoadAssetAtPath<Sprite>(PreviewDir + "/shelf_level_" + i + ".png");
        }

        if (type.icon == null && type.levels.Length > 0) type.icon = type.levels[0].preview;
        EditorUtility.SetDirty(type);
    }

    // ---------------------------------------------------------------- previews for the ledger

    // photographs every look against a plain dark wall, the way a catalogue would. Needs a graphics device,
    // so a -nographics batch run skips it and keeps whatever pictures are already there
    private static void RenderPreviews(GameObject[] looks)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
        {
            Debug.Log("no graphics device, keeping the shelf previews that are already on disk");
            return;
        }

        // grab the active scene before making the new one, it may become active on its own
        Scene before = SceneManager.GetActiveScene();

        // Unity can't add a scene next to an untitled one. From the command line nothing is lost, so the photo
        // set simply replaces it. In the editor we never throw away someone's unsaved scene: keep the old photos
        bool untitled = string.IsNullOrEmpty(before.path);
        if (untitled && !Application.isBatchMode)
        {
            Debug.LogWarning("Shelf previews not refreshed: save the open scene first, then run the menu again.");
            return;
        }

        Scene stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, untitled ? NewSceneMode.Single : NewSceneMode.Additive);
        SceneManager.SetActiveScene(stage);

        Color ambientBefore = RenderSettings.ambientLight;
        AmbientMode modeBefore = RenderSettings.ambientMode;
        bool fogBefore = RenderSettings.fog;
        float reflectionBefore = RenderSettings.reflectionIntensity;
        // the empty photo scene reflects the default blue sky, which turns polished wood grey. Keep it low
        RenderSettings.reflectionIntensity = 0.3f;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.34f, 0.31f, 0.29f);
        RenderSettings.fog = false;

        try
        {
            GameObject set = new GameObject("PhotoSet");
            SceneManager.MoveGameObjectToScene(set, stage);

            Material wall = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.22f, 0.19f, 0.17f) };
            Material floor = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.17f, 0.13f, 0.1f) };
            Box(set, "Wall", new Vector3(0f, 1.5f, 0.55f), new Vector3(6f, 4f, 0.1f), wall);
            Box(set, "Floor", new Vector3(0f, -0.06f, -1f), new Vector3(6f, 0.1f, 4f), floor);

            Light key = new GameObject("Key").AddComponent<Light>();
            key.transform.SetParent(set.transform, false);
            key.type = LightType.Directional;
            key.intensity = 1.35f;
            key.color = new Color(1f, 0.9f, 0.78f);
            key.transform.rotation = Quaternion.Euler(32f, -38f, 0f);
            key.shadows = LightShadows.Soft;

            Light fill = new GameObject("Fill").AddComponent<Light>();
            fill.transform.SetParent(set.transform, false);
            fill.type = LightType.Point;
            fill.range = 6f;
            fill.intensity = 1.4f;
            fill.color = new Color(0.62f, 0.7f, 0.9f);
            fill.transform.localPosition = new Vector3(2.2f, 1.6f, -1.6f);

            Camera cam = new GameObject("Cam").AddComponent<Camera>();
            cam.transform.SetParent(set.transform, false);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.1f, 0.09f);
            cam.fieldOfView = 28f;
            cam.nearClipPlane = 0.05f;
            cam.transform.position = new Vector3(-1.15f, 1.35f, -4.7f);
            cam.transform.LookAt(new Vector3(0f, 0.98f, 0f));

            const int W = 640;
            const int H = 720;

            for (int i = 0; i < looks.Length; i++)
            {
                GameObject look = (GameObject)PrefabUtility.InstantiatePrefab(looks[i], stage);
                look.transform.position = Vector3.zero;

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

                File.WriteAllBytes(PreviewDir + "/shelf_level_" + i + ".png", tex.EncodeToPNG());

                cam.targetTexture = null;
                Object.DestroyImmediate(tex);
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(look);
            }

            Object.DestroyImmediate(wall);
            Object.DestroyImmediate(floor);
        }
        finally
        {
            RenderSettings.ambientMode = modeBefore;
            RenderSettings.ambientLight = ambientBefore;
            RenderSettings.fog = fogBefore;
            RenderSettings.reflectionIntensity = reflectionBefore;

            if (!untitled)
            {
                if (before.IsValid() && before.isLoaded) SceneManager.SetActiveScene(before);
                EditorSceneManager.CloseScene(stage, true);
            }
            AssetDatabase.Refresh();
        }
    }

    // ---------------------------------------------------------------- drop-in prefabs

    private static void BuildShelfSpotPrefab()
    {
        GameObject spot = new GameObject("ShelfSpot");
        ShelfSpot comp = spot.AddComponent<ShelfSpot>();

        // a faint chalk rectangle on the floor while the spot is still for sale
        GameObject marker = new GameObject("ChalkOutline");
        marker.transform.SetParent(spot.transform, false);
        marker.transform.localPosition = new Vector3(0f, 0.035f, 0f); // above a 2 cm floor slab
        marker.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        SpriteRenderer chalk = marker.AddComponent<SpriteRenderer>();
        chalk.sprite = Art(ArtLedger, "chalk_outline.png");
        chalk.color = new Color(1f, 1f, 1f, 0.75f);

        SetRef(comp, "shelfType", WoodenShelf);
        SetRef(comp, "lockedMarker", marker);

        SavePrefab(spot, ShelfSpotPrefabPath);
    }

    private static void BuildLedgerBookPrefab(LookMaterials m)
    {
        GameObject book = new GameObject("LedgerBook");

        // a thick account book lying open on whatever it is put on
        Material leather = Mat("Ledger_Leather", Tex("leather.png"), Color.white, 0.32f, 0f);
        Material paper = Mat("Ledger_Paper", Tex("paper.png"), Color.white, 0.08f, 0f);
        Box(book, "CoverL", new Vector3(-0.17f, 0.012f, 0f), new Vector3(0.33f, 0.024f, 0.44f), leather);
        Box(book, "CoverR", new Vector3(0.17f, 0.012f, 0f), new Vector3(0.33f, 0.024f, 0.44f), leather);
        Box(book, "PagesL", new Vector3(-0.165f, 0.034f, 0f), new Vector3(0.3f, 0.022f, 0.41f), paper);
        Box(book, "PagesR", new Vector3(0.165f, 0.034f, 0f), new Vector3(0.3f, 0.022f, 0.41f), paper);
        Box(book, "Spine", new Vector3(0f, 0.022f, 0f), new Vector3(0.03f, 0.04f, 0.44f), leather);
        Box(book, "Ribbon", new Vector3(0.05f, 0.046f, -0.06f), new Vector3(0.018f, 0.004f, 0.36f), m.velvet);

        // bigger than the book and a trigger (nothing bumps into it): looking anywhere at the desk top opens it
        BoxCollider hit = book.AddComponent<BoxCollider>();
        hit.isTrigger = true;
        hit.center = new Vector3(0f, 0.15f, 0f);
        hit.size = new Vector3(1f, 0.4f, 0.75f);
        book.AddComponent<LedgerBook>();

        SavePrefab(book, LedgerBookPrefabPath);
    }

    // the OPEN / CLOSED board for the doorway: an iron hook at the top (the prefab's pivot, put it under the door head),
    // a bar and two short chains, and a framed board with the word painted on both faces. Everything under the hook turns
    private static void BuildShopSignPrefab(LookMaterials m)
    {
        GameObject sign = new GameObject("ShopSign");
        Box(sign, "Hook", new Vector3(0f, -0.01f, 0f), new Vector3(0.05f, 0.02f, 0.04f), m.iron);

        GameObject turn = new GameObject("Board");
        turn.transform.SetParent(sign.transform, false);
        Box(turn, "Bar", new Vector3(0f, -0.026f, 0f), new Vector3(0.42f, 0.012f, 0.012f), m.iron);
        Box(turn, "ChainL", new Vector3(-0.19f, -0.066f, 0f), new Vector3(0.008f, 0.08f, 0.008f), m.iron);
        Box(turn, "ChainR", new Vector3(0.19f, -0.066f, 0f), new Vector3(0.008f, 0.08f, 0.008f), m.iron);

        const float y = -0.215f;
        Box(turn, "Plank", new Vector3(0f, y, 0f), new Vector3(0.5f, 0.22f, 0.024f), m.plain);
        Box(turn, "FrameTop", new Vector3(0f, y + 0.101f, 0f), new Vector3(0.5f, 0.018f, 0.03f), m.stained);
        Box(turn, "FrameBottom", new Vector3(0f, y - 0.101f, 0f), new Vector3(0.5f, 0.018f, 0.03f), m.stained);
        Box(turn, "FrameLeft", new Vector3(-0.241f, y, 0f), new Vector3(0.018f, 0.22f, 0.03f), m.stained);
        Box(turn, "FrameRight", new Vector3(0.241f, y, 0f), new Vector3(0.018f, 0.22f, 0.03f), m.stained);

        // one word on each face, both always say the same thing
        TMP_FontAsset font = ShopFonts.Header != null ? ShopFonts.Header : TMP_Settings.defaultFontAsset;
        TextMeshPro inside = SignFace(turn, "Word (inside)", new Vector3(0f, y, 0.0126f), Quaternion.Euler(0f, 180f, 0f), font);
        TextMeshPro outside = SignFace(turn, "Word (street)", new Vector3(0f, y, -0.0126f), Quaternion.identity, font);

        // a bigger box than the board, so a glance at it is enough. A trigger: people walk under it
        BoxCollider hit = sign.AddComponent<BoxCollider>();
        hit.isTrigger = true;
        hit.center = new Vector3(0f, -0.18f, 0f);
        hit.size = new Vector3(0.6f, 0.38f, 0.3f);

        ShopSign shopSign = sign.AddComponent<ShopSign>();
        SerializedObject so = new SerializedObject(shopSign);
        so.FindProperty("board").objectReferenceValue = turn.transform;
        SerializedProperty faces = so.FindProperty("faces");
        faces.arraySize = 2;
        faces.GetArrayElementAtIndex(0).objectReferenceValue = inside;
        faces.GetArrayElementAtIndex(1).objectReferenceValue = outside;
        so.ApplyModifiedPropertiesWithoutUndo();

        SavePrefab(sign, ShopSignPrefabPath);
    }

    private static TextMeshPro SignFace(GameObject parent, string name, Vector3 at, Quaternion facing, TMP_FontAsset font)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = at;
        go.transform.localRotation = facing;

        TextMeshPro t = go.AddComponent<TextMeshPro>();
        if (font != null) t.font = font;
        t.rectTransform.sizeDelta = new Vector2(0.42f, 0.16f);
        t.enableAutoSizing = true;
        t.fontSizeMin = 0.2f;
        t.fontSizeMax = 1.4f;
        t.fontSize = 1.4f;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.text = "CLOSED";
        t.color = new Color(0.5f, 0.12f, 0.08f);
        return t;
    }

    // the full screen book. Everything on the pages is placed in the book art's own coordinates
    // (0..1 across the picture), and the picture keeps its shape and covers the screen, so the text
    // stays on the pages on any screen size
    private static void BuildLedgerPrefab()
    {
        TMP_FontAsset header = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HeaderFontPath);
        Color ink = new Color(0.2f, 0.13f, 0.08f);
        Color redInk = new Color(0.56f, 0.13f, 0.1f);
        Color fadedInk = new Color(0.42f, 0.33f, 0.24f);

        GameObject canvasGo = new GameObject("Ledger", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.layer = LayerMask.NameToLayer("UI");
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200; // over the HUD and the prompt
        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject book = Ui("Book", canvasGo.transform);
        Stretch(book);

        Image dim = book.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.82f);

        GameObject spread = Ui("Spread", book.transform);
        Stretch(spread);
        Image spreadImage = spread.AddComponent<Image>();
        spreadImage.sprite = Art(ArtLedger, "ledger_spread.png");
        spreadImage.color = spreadImage.sprite != null ? Color.white : new Color(0.86f, 0.8f, 0.66f);
        spreadImage.raycastTarget = true;
        AspectRatioFitter fitter = spread.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = 16f / 9f;

        // page areas, in the book picture's own 0..1 space
        RectTransform left = Area("LeftPage", spread.transform, 0.085f, 0.1f, 0.475f, 0.9f);
        RectTransform right = Area("RightPage", spread.transform, 0.53f, 0.1f, 0.915f, 0.9f);

        // ---- left page: what you own and what is for sale
        TextMeshProUGUI title = Text("Title", left, "SHOP LEDGER", 50f, ink, TextAlignmentOptions.TopLeft, header);
        Place(title.rectTransform, 0f, 0.9f, 1f, 1f);

        TextMeshProUGUI money = Text("Money", left, "$0", 34f, ink, TextAlignmentOptions.TopRight, header);
        Place(money.rectTransform, 0.5f, 0.9f, 1f, 0.985f);

        // two tabs: the shelves, and things to order for the shop itself
        Button shelvesTab = Tab("ShelvesTab", left, "SHELVES", 0f, 0.3f, ink, header, out TextMeshProUGUI shelvesLabel, out GameObject shelvesMark, redInk);
        Button shopTab = Tab("ShopTab", left, "THE SHOP", 0.32f, 0.66f, ink, header, out TextMeshProUGUI shopLabel, out GameObject shopMark, redInk);

        TextMeshProUGUI colItem = Text("ColItem", left, "SHELF", 22f, redInk, TextAlignmentOptions.BottomLeft, header);
        Place(colItem.rectTransform, 0.02f, 0.79f, 0.6f, 0.83f);
        TextMeshProUGUI colCost = Text("ColCost", left, "COST", 22f, redInk, TextAlignmentOptions.BottomRight, header);
        Place(colCost.rectTransform, 0.6f, 0.79f, 0.98f, 0.83f);

        // the list scrolls inside its part of the page: a masked view, the entries as its content
        RectTransform view = Area("EntriesView", left, 0f, 0.1f, 1f, 0.785f);
        view.gameObject.AddComponent<RectMask2D>();
        Image viewHit = view.gameObject.AddComponent<Image>();
        viewHit.color = new Color(0f, 0f, 0f, 0f);
        GameObject listGo = Ui("Entries", view);
        RectTransform list = (RectTransform)listGo.transform;
        list.anchorMin = new Vector2(0f, 1f);
        list.anchorMax = new Vector2(1f, 1f);
        list.pivot = new Vector2(0.5f, 1f);
        list.offsetMin = Vector2.zero;
        list.offsetMax = Vector2.zero;
        ContentSizeFitter fit = listGo.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        ScrollRect scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = view;
        scroll.content = list;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;
        VerticalLayoutGroup layout = listGo.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 6f;
        layout.childControlWidth = true;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        layout.padding = new RectOffset(0, 0, 4, 4);

        LedgerEntryView template = BuildEntryTemplate(list, ink, header);

        TextMeshProUGUI empty = Text("Empty", left, "Nothing here. Put some ShelfSpots in the room.", 26f, fadedInk, TextAlignmentOptions.Center, null);
        Place(empty.rectTransform, 0f, 0.4f, 1f, 0.6f);

        TextMeshProUGUI keys = Text("Keys", left, "W S  move     A D  turn the page     E  buy     ESC  close", 20f, fadedInk, TextAlignmentOptions.BottomLeft, header);
        Place(keys.rectTransform, 0f, 0f, 1f, 0.045f);

        // how the village sees the shop: five pen stars and the title
        Image[] repStars = new Image[5];
        Sprite inkFull = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/World/star_ink_full.png");
        Sprite inkEmpty = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/World/star_ink_empty.png");
        for (int i = 0; i < 5; i++)
        {
            Image back = Ui("RepStar" + i, left).AddComponent<Image>();
            back.sprite = inkEmpty;
            back.color = inkEmpty != null ? Color.white : new Color(0f, 0f, 0f, 0f);
            back.preserveAspect = true;
            back.raycastTarget = false;
            Place(back.rectTransform, i * 0.052f, 0.052f, i * 0.052f + 0.048f, 0.094f);
            Image fill = Ui("Fill", back.transform).AddComponent<Image>();
            Stretch(fill.gameObject);
            fill.sprite = inkFull;
            fill.color = inkFull != null ? Color.white : redInk;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.preserveAspect = true;
            fill.raycastTarget = false;
            repStars[i] = fill;
        }
        TextMeshProUGUI repText = Text("Reputation", left, "", 24f, ink, TextAlignmentOptions.MidlineLeft, header);
        Place(repText.rectTransform, 0.275f, 0.05f, 1f, 0.096f);
        repText.richText = true;

        // ---- right page: now, next, perks, price
        TextMeshProUGUI detailTitle = Text("DetailTitle", right, "", 46f, ink, TextAlignmentOptions.TopLeft, header);
        Place(detailTitle.rectTransform, 0f, 0.9f, 0.86f, 1f);

        // two photographs taped to the page: how it looks now, and the upgrade
        Image nowPhoto;
        TextMeshProUGUI nowName;
        Photo("Now", right, 0.02f, 0.5f, 0.44f, 0.88f, "NOW", ink, redInk, header, out nowPhoto, out nowName);

        GameObject nextGroup = Ui("NextGroup", right);
        Stretch(nextGroup);
        Image arrow = Ui("Arrow", nextGroup.transform).AddComponent<Image>();
        arrow.sprite = Art(ArtLedger, "ledger_arrow.png");
        arrow.preserveAspect = true;
        arrow.color = arrow.sprite != null ? Color.white : redInk;
        arrow.raycastTarget = false;
        Place(arrow.rectTransform, 0.445f, 0.63f, 0.555f, 0.75f);

        Image nextPhoto;
        TextMeshProUGUI nextName;
        Photo("Next", nextGroup.transform, 0.56f, 0.5f, 0.98f, 0.88f, "NEXT", ink, redInk, header, out nextPhoto, out nextName);

        TextMeshProUGUI perksHead = Text("PerksHead", right, "WHAT YOU GET", 24f, redInk, TextAlignmentOptions.TopLeft, header);
        Place(perksHead.rectTransform, 0.02f, 0.38f, 1f, 0.43f);
        TextMeshProUGUI features = Text("Features", right, "", 27f, ink, TextAlignmentOptions.TopLeft, null);
        features.lineSpacing = 18f;
        Place(features.rectTransform, 0.02f, 0.15f, 1f, 0.38f);

        TextMeshProUGUI price = Text("Price", right, "", 44f, ink, TextAlignmentOptions.MidlineLeft, header);
        Place(price.rectTransform, 0.02f, 0.01f, 0.4f, 0.13f);

        Button buy = MakeButton("Buy", right, 0.5f, 0.0f, 0.98f, 0.13f, "ledger_button.png", "UPGRADE", 34f, header, out TextMeshProUGUI buyLabel);

        TextMeshProUGUI status = Text("Status", right, "", 24f, redInk, TextAlignmentOptions.MidlineLeft, null);
        Place(status.rectTransform, 0.02f, 0.13f, 0.98f, 0.17f);

        Button close = MakeButton("Close", right, 0.9f, 0.92f, 1f, 1f, "ledger_close.png", "", 1f, header, out _);

        // ---- wire it
        LedgerUI ui = canvasGo.AddComponent<LedgerUI>();
        SetRef(ui, "book", book);
        SetRef(ui, "moneyText", money);
        SetRef(ui, "closeButton", close);
        SetRef(ui, "entryList", list);
        SetRef(ui, "entryScroll", scroll);
        SetRef(ui, "entryTemplate", template);
        SetRef(ui, "emptyText", empty);
        SetRef(ui, "detailTitle", detailTitle);
        SetRef(ui, "nowPreview", nowPhoto);
        SetRef(ui, "nowName", nowName);
        SetRef(ui, "nextGroup", nextGroup);
        SetRef(ui, "nextPreview", nextPhoto);
        SetRef(ui, "nextName", nextName);
        SetRef(ui, "featuresText", features);
        SetRef(ui, "priceText", price);
        SetRef(ui, "buyButton", buy);
        SetRef(ui, "buyLabel", buyLabel);
        SetRef(ui, "statusText", status);
        SetRef(ui, "emptySpotPicture", Art(ArtLedger, "ledger_empty_spot.png"));
        SetRef(ui, "shelvesTab", shelvesTab);
        SetRef(ui, "shopTab", shopTab);
        SetRef(ui, "shelvesTabLabel", shelvesLabel);
        SetRef(ui, "shopTabLabel", shopLabel);
        SetRef(ui, "shelvesTabMark", shelvesMark);
        SetRef(ui, "shopTabMark", shopMark);
        SetRef(ui, "columnName", colItem);
        SetRef(ui, "reputationText", repText);
        SerializedObject uiSo = new SerializedObject(ui);
        SerializedProperty starsProp = uiSo.FindProperty("reputationStars");
        starsProp.arraySize = repStars.Length;
        for (int i = 0; i < repStars.Length; i++) starsProp.GetArrayElementAtIndex(i).objectReferenceValue = repStars[i];
        uiSo.ApplyModifiedPropertiesWithoutUndo();
        AudioClip order = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/Shop/upgrade_build.wav");
        if (order != null) SetRef(ui, "orderSound", order);
        foreach (string clip in new[] { "open", "page", "buy", "close" })
        {
            AudioClip c = null;
            foreach (string ext in new[] { ".wav", ".mp3", ".ogg" })
                if (c == null) c = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/Ledger/ledger_" + clip + ext);
            if (c != null) SetRef(ui, clip + "Sound", c);
        }

        book.SetActive(false);
        SavePrefab(canvasGo, LedgerPrefabPath);
    }

    // a tab heading written on the page, with a pen line under it when it is the open one
    private static Button Tab(string name, Transform page, string text, float x0, float x1, Color ink, TMP_FontAsset font,
        out TextMeshProUGUI label, out GameObject mark, Color markInk)
    {
        GameObject go = Ui(name, page);
        Place((RectTransform)go.transform, x0, 0.84f, x1, 0.895f);
        Image hit = go.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        Button button = go.AddComponent<Button>();
        button.targetGraphic = hit;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1f, 1f, 1f, 0.06f);
        button.colors = colors;

        label = Text("Label", go.transform, text, 30f, ink, TextAlignmentOptions.BottomLeft, font);
        Stretch(label.gameObject);
        label.textWrappingMode = TextWrappingModes.NoWrap;

        Image line = Ui("Mark", go.transform).AddComponent<Image>();
        line.color = markInk;
        line.raycastTarget = false;
        line.rectTransform.anchorMin = new Vector2(0f, 0f);
        line.rectTransform.anchorMax = new Vector2(0.92f, 0f);
        line.rectTransform.offsetMin = new Vector2(0f, -3f);
        line.rectTransform.offsetMax = new Vector2(0f, 0f);
        mark = line.gameObject;
        return button;
    }

    private static LedgerEntryView BuildEntryTemplate(RectTransform list, Color ink, TMP_FontAsset header)
    {
        GameObject row = Ui("Row", list);
        RectTransform rt = (RectTransform)row.transform;
        rt.sizeDelta = new Vector2(0f, 86f);

        Image bg = row.AddComponent<Image>();
        bg.color = Color.white;
        bg.type = Image.Type.Sliced;
        Button button = row.AddComponent<Button>();
        button.targetGraphic = bg;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.96f, 0.88f);
        colors.pressedColor = new Color(0.9f, 0.84f, 0.74f);
        button.colors = colors;

        // little photo of the shelf on the left of the row
        Image thumbFrame = Ui("ThumbFrame", row.transform).AddComponent<Image>();
        thumbFrame.sprite = Art(ArtLedger, "ledger_thumb_frame.png");
        thumbFrame.color = thumbFrame.sprite != null ? Color.white : new Color(0.95f, 0.92f, 0.85f);
        thumbFrame.raycastTarget = false;
        PlacePx(thumbFrame.rectTransform, 0f, 0.5f, new Vector2(8f, 0f), new Vector2(72f, 78f));

        Image icon = Ui("Icon", thumbFrame.transform).AddComponent<Image>();
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        Place(icon.rectTransform, 0.12f, 0.1f, 0.88f, 0.9f);

        TextMeshProUGUI name = Text("Name", row.transform, "Shelf", 30f, ink, TextAlignmentOptions.MidlineLeft, null);
        name.rectTransform.anchorMin = new Vector2(0f, 0f);
        name.rectTransform.anchorMax = new Vector2(0.72f, 1f);
        name.rectTransform.offsetMin = new Vector2(96f, 0f);
        name.rectTransform.offsetMax = Vector2.zero;

        TextMeshProUGUI cost = Text("Cost", row.transform, "$0", 30f, ink, TextAlignmentOptions.MidlineRight, header);
        Place(cost.rectTransform, 0.72f, 0f, 0.98f, 1f);

        LedgerEntryView view = row.AddComponent<LedgerEntryView>();
        SetRef(view, "button", button);
        SetRef(view, "background", bg);
        SetRef(view, "icon", icon);
        SetRef(view, "nameText", name);
        SetRef(view, "priceText", cost);
        SetRef(view, "normalSprite", Art(ArtLedger, "ledger_row.png"));
        SetRef(view, "selectedSprite", Art(ArtLedger, "ledger_row_selected.png"));

        row.SetActive(false);
        return view;
    }

    // a photo with a white border taped to the page, a caption under it and a small label over it
    private static void Photo(string name, Transform parent, float x0, float y0, float x1, float y1, string tag,
        Color ink, Color redInk, TMP_FontAsset header, out Image picture, out TextMeshProUGUI caption)
    {
        GameObject frameGo = Ui(name + "Photo", parent);
        Image frame = frameGo.AddComponent<Image>();
        frame.sprite = Art(ArtLedger, "ledger_photo_frame.png");
        frame.color = frame.sprite != null ? Color.white : new Color(0.96f, 0.94f, 0.88f);
        frame.preserveAspect = true;
        frame.raycastTarget = false;
        Place((RectTransform)frameGo.transform, x0, y0 + 0.08f, x1, y1);

        picture = Ui("Picture", frameGo.transform).AddComponent<Image>();
        picture.preserveAspect = true;
        picture.raycastTarget = false;
        // the photo window inside the frame art
        Place(picture.rectTransform, 0.1f, 0.1f, 0.9f, 0.9f);

        TextMeshProUGUI label = Text(name + "Tag", parent, tag, 22f, redInk, TextAlignmentOptions.BottomLeft, header);
        Place(label.rectTransform, x0, y1, x1, y1 + 0.045f);

        caption = Text(name + "Name", parent, "", 28f, ink, TextAlignmentOptions.Top, null);
        Place(caption.rectTransform, x0, y0, x1, y0 + 0.08f);
    }

    internal static Button MakeButton(string name, Transform parent, float x0, float y0, float x1, float y1, string art,
        string text, float size, TMP_FontAsset font, out TextMeshProUGUI label)
    {
        GameObject go = Ui(name, parent);
        Image image = go.AddComponent<Image>();
        image.sprite = Art(ArtLedger, art);
        image.color = image.sprite != null ? Color.white : new Color(0.55f, 0.38f, 0.18f);
        image.preserveAspect = true;
        Place((RectTransform)go.transform, x0, y0, x1, y1);

        Button button = go.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1f, 0.95f, 0.82f);
        colors.pressedColor = new Color(0.82f, 0.74f, 0.62f);
        colors.disabledColor = new Color(0.62f, 0.6f, 0.58f, 0.7f);
        button.colors = colors;

        label = Text("Label", go.transform, text, size, new Color(0.18f, 0.1f, 0.04f), TextAlignmentOptions.Center, font);
        Stretch(label.gameObject);
        return button;
    }

    // ---------------------------------------------------------------- small helpers

    internal static GameObject Ui(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(parent, false);
        return go;
    }

    internal static void Stretch(GameObject go)
    {
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    internal static RectTransform Area(string name, Transform parent, float x0, float y0, float x1, float y1)
    {
        RectTransform rt = (RectTransform)Ui(name, parent).transform;
        Place(rt, x0, y0, x1, y1);
        return rt;
    }

    // anchors as fractions of the parent, no pixel offsets, so it scales with the book
    internal static void Place(RectTransform rt, float x0, float y0, float x1, float y1)
    {
        rt.anchorMin = new Vector2(x0, y0);
        rt.anchorMax = new Vector2(x1, y1);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    internal static void PlacePx(RectTransform rt, float anchorX, float anchorY, Vector2 position, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(anchorX, anchorY);
        rt.pivot = new Vector2(anchorX, anchorY);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    internal static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color,
        TextAlignmentOptions alignment, TMP_FontAsset font)
    {
        TextMeshProUGUI t = Ui(name, parent).AddComponent<TextMeshProUGUI>();
        // no font given = reading text in the shop's roman; the small caps header gets its own size scale
        if (font == null)
        {
            font = ShopFonts.Body;
            size *= ShopFonts.BodyScale;
        }
        else if (font.name.StartsWith("IMFell"))
        {
            size *= ShopFonts.HeaderScale;
        }
        if (font != null) t.font = font;
        if (font != null && font.name.Contains("GhostShadow"))
        {
            // the old title font had no lower case and hair-thin spaces
            t.fontStyle |= FontStyles.UpperCase;
            t.wordSpacing = 45f;
        }
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = alignment;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        // a title a touch too tall for its box still shows; long reading text gets an ellipsis instead
        t.overflowMode = font != null && font == ShopFonts.Body ? TextOverflowModes.Ellipsis : TextOverflowModes.Overflow;
        return t;
    }

    internal static GameObject Box(GameObject parent, string name, Vector3 localPos, Vector3 size, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;

        // looks are pure decoration, the shelf prefab has its own obstacle and the slots their own triggers
        Collider c = go.GetComponent<Collider>();
        if (c != null) Object.DestroyImmediate(c);
        return go;
    }

    internal static GameObject SavePrefab(GameObject temp, string path)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, path);
        Object.DestroyImmediate(temp);
        return prefab;
    }

    internal static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        return LoadOrCreate<T>(path, out _);
    }

    internal static T LoadOrCreate<T>(string path, out bool created) where T : ScriptableObject
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        created = asset == null;
        if (created)
        {
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
        }
        return asset;
    }

    internal static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    internal static void SetInt(Object target, string field, int value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty prop = so.FindProperty(field);
        if (prop == null)
        {
            Debug.LogWarning("No field " + field + " on " + target);
            return;
        }
        prop.intValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    internal static void SetRef(Object target, string field, Object value)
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
}
