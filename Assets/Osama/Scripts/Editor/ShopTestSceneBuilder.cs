using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

// Builds the whole shop test scene from nothing: sample products, customer types, prefabs,
// the scene itself and the navmesh. Tools > Shop > Build Test Scene.
// Safe to run again, it only touches the generated stuff under Assets/Osama
public static class ShopTestSceneBuilder
{
    private const string Root = "Assets/Osama";
    private const string FootstepsDir = Root + "/Audio/Footsteps";
    private const string DataDir = Root + "/Data";
    private const string ProductsDir = DataDir + "/Products";
    private const string CustomersDir = DataDir + "/Customers";
    private const string PrefabDir = Root + "/Prefabs";
    private const string ProductPrefabDir = PrefabDir + "/Products";
    private const string MaterialDir = Root + "/Materials";
    private const string SceneDir = Root + "/Scenes";
    private const string ScenePath = SceneDir + "/ShopTest.unity";
    private const string NavMeshDir = SceneDir + "/ShopTest";
    private const string PlayerActionsPath = "Assets/Ali/playerMapController/Player.inputactions";
    private const string ArtDir = Root + "/Art/HUD";
    private const string NoticeFontPath = Root + "/Art/Fonts/NoticeArabic SDF.asset";
    private const string AliScenePath = "Assets/Scenes/AliS.unity";
    private const string AliPlayerName = "Player";
    // under the head of the front door (2.3 m up), middle of the wall
    internal static readonly Vector3 ShopSignSpot = new Vector3(0f, 2.3f, -4f);

    private class Materials
    {
        public Material grass, floor, wall, wood, darkWood, metal, body, mask, lamp, window, leaves, rock, bed;
        public Dictionary<string, Material> products = new Dictionary<string, Material>();
    }

    private struct ProductDef
    {
        public string name;
        public ProductCategory category;
        public int tier; // 0 Common, 1 Rare, 2 Epic, 3 Legendary
        public int basePrice;
        public Color color;
        public PrimitiveType shape;
        public Vector3 size;
        public float yaw;

        public ProductDef(string name, ProductCategory category, int tier, int basePrice,
            Color color, PrimitiveType shape, Vector3 size, float yaw = 0f)
        {
            this.name = name;
            this.category = category;
            this.tier = tier;
            this.basePrice = basePrice;
            this.color = color;
            this.shape = shape;
            this.size = size;
            this.yaw = yaw;
        }
    }

    // sample products, a few of them are the quest items from the GDD
    private static readonly ProductDef[] ProductDefs =
    {
        new ProductDef("Old Jar", ProductCategory.Junk, 0, 10, new Color(0.72f, 0.48f, 0.30f), PrimitiveType.Cylinder, new Vector3(0.22f, 0.30f, 0.22f)),
        new ProductDef("Rusty Can", ProductCategory.Junk, 0, 5, new Color(0.45f, 0.38f, 0.32f), PrimitiveType.Cylinder, new Vector3(0.14f, 0.20f, 0.14f)),
        new ProductDef("Bandages", ProductCategory.Medicine, 1, 20, new Color(0.92f, 0.92f, 0.88f), PrimitiveType.Cube, new Vector3(0.25f, 0.12f, 0.18f)),
        new ProductDef("Snake Venom", ProductCategory.Medicine, 2, 30, new Color(0.25f, 0.75f, 0.30f), PrimitiveType.Sphere, new Vector3(0.18f, 0.18f, 0.18f)),
        new ProductDef("Pistol Ammo", ProductCategory.Ammo, 1, 12, new Color(0.35f, 0.40f, 0.25f), PrimitiveType.Cube, new Vector3(0.20f, 0.14f, 0.14f)),
        new ProductDef("Amethyst", ProductCategory.Material, 3, 40, new Color(0.60f, 0.30f, 0.85f), PrimitiveType.Cube, new Vector3(0.16f, 0.24f, 0.16f), 45f),
        new ProductDef("King's Mirror", ProductCategory.Relic, 4, 100, new Color(0.95f, 0.80f, 0.35f), PrimitiveType.Cube, new Vector3(0.30f, 0.40f, 0.04f)),
    };

    // only the player: copies Ali's latest player again without touching ShopTest.unity
    [MenuItem("Tools/Shop/Rebuild Player Only")]
    public static void RebuildPlayerOnly()
    {
        BuildPlayerPrefab();
        AssetDatabase.SaveAssets();
        Debug.Log("ShopPlayer rebuilt from Ali's player");
    }

    [MenuItem("Tools/Shop/Build Test Scene")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Stop play mode first");
            return;
        }
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        EnsureFolder(Root);
        EnsureFolder(DataDir);
        EnsureFolder(ProductsDir);
        EnsureFolder(CustomersDir);
        EnsureFolder(PrefabDir);
        EnsureFolder(ProductPrefabDir);
        EnsureFolder(MaterialDir);
        EnsureFolder(SceneDir);
        EnsureFolder(NavMeshDir);

        // rarities, conditions, the shelf and its four looks, the ledger. Goes first because it saves
        // and reimports a lot, and everything below reads those assets fresh from disk anyway
        // the building, its furniture, the mess, lamps, upgrades, sounds and the day/night data.
        // First, because the ledger below uses its star pictures
        ShopWorldBuilder.BuildAssets();
        ShopContentBuilder.BuildAll();
        MinigameBuilder.BuildAll();

        // the cup game writes its own settings asset and materials, get that out of the way first
        // for the same reason as the font right below
        CupGameBuilder.BuildAssets();
        BuildNoticeFont();

        // the font first: making it saves assets, and saving mid-build reloads the ScriptableObjects
        // we'd still be holding references to (they come back as null in the scene)
        // one type for the whole shop: IM Fell small caps on the HUD too (Ghost Shadow only if IM Fell is missing)
        TMP_FontAsset hudFont = ShopFonts.Header != null ? ShopFonts.Header : BuildHudFont();
        Material hudTextMaterial = BuildHudTextMaterial(hudFont);

        Materials mats = BuildMaterials();
        List<ProductSO> products = BuildProducts(mats);
        ShopSettingsSO settings = BuildSettings();
        DaySettingsSO daySettings = BuildDaySettings();
        List<CustomerTypeSO> types = BuildCustomerTypes(products);

        GameObject customerPrefab = BuildCustomerPrefab(mats);
        GameObject checkoutPrefab = BuildCheckoutPrefab(mats);
        GameObject playerPrefab = BuildPlayerPrefab();
        GameObject hudPrefab = BuildDayHudPrefab(hudFont, hudTextMaterial);

        BuildScene(mats, products, settings, daySettings, types, customerPrefab, checkoutPrefab, playerPrefab, hudPrefab, hudFont, hudTextMaterial);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Shop test scene built at " + ScenePath);
    }

    // Unity.exe -batchmode -quit -projectPath <project> -executeMethod ShopTestSceneBuilder.BuildBatch
    public static void BuildBatch()
    {
        Build();
    }

    // TMP needs its essential resources (default font etc) before any label renders.
    // Same thing as Window > TextMeshPro > Import TMP Essential Resources
    public static void ImportTmpEssentials()
    {
        if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro"))
        {
            Debug.Log("TMP essentials already imported");
            return;
        }

        string package = null;
        string cache = Path.Combine(Directory.GetCurrentDirectory(), "Library/PackageCache");
        if (Directory.Exists(cache))
        {
            foreach (string dir in Directory.GetDirectories(cache, "com.unity.ugui*"))
            {
                string candidate = Path.Combine(dir, "Package Resources/TMP Essential Resources.unitypackage");
                if (File.Exists(candidate))
                {
                    package = candidate;
                    break;
                }
            }
        }

        if (package == null)
        {
            Debug.LogError("Could not find TMP Essential Resources.unitypackage in Library/PackageCache");
            return;
        }

        AssetDatabase.ImportPackage(package, false);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Imported TMP essentials from " + package);
    }

    // ---------------------------------------------------------------- materials

    private static Materials BuildMaterials()
    {
        Materials m = new Materials
        {
            grass = MakeMaterial("Grass", new Color(0.29f, 0.31f, 0.19f)), // dry, tired grass, not lawn green
            floor = MakeMaterial("ShopFloor", new Color(0.42f, 0.32f, 0.22f)),
            wall = MakeMaterial("ShopWall", new Color(0.60f, 0.56f, 0.50f)),
            wood = MakeMaterial("ShelfWood", new Color(0.55f, 0.40f, 0.25f)),
            darkWood = MakeMaterial("CounterWood", new Color(0.30f, 0.20f, 0.12f)),
            metal = MakeMaterial("Metal", new Color(0.25f, 0.25f, 0.28f), 0.7f),
            body = MakeMaterial("CustomerBody", new Color(0.45f, 0.45f, 0.50f)),
            mask = MakeMaterial("CustomerMask", new Color(0.90f, 0.90f, 0.85f)),
            lamp = MakeMaterial("Lamp", new Color(1f, 0.95f, 0.8f), 0.5f, new Color(1f, 0.85f, 0.55f) * 2f),
            window = MakeMaterial("Window", new Color(0.12f, 0.16f, 0.22f), 0.9f),
            leaves = MakeMaterial("Leaves", new Color(0.15f, 0.2f, 0.12f)),
            rock = MakeMaterial("Rock", new Color(0.36f, 0.36f, 0.37f), 0.2f),
            bed = MakeMaterial("Bed", new Color(0.45f, 0.12f, 0.12f)),
        };

        foreach (ProductDef def in ProductDefs)
            m.products[def.name] = MakeMaterial("Product_" + SafeName(def.name), def.color, def.tier >= 2 ? 0.7f : 0.3f);

        return m;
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

    // ---------------------------------------------------------------- data

    private static List<ProductSO> BuildProducts(Materials mats)
    {
        List<ProductSO> list = new List<ProductSO>();

        foreach (ProductDef def in ProductDefs)
        {
            string safe = SafeName(def.name);

            // display prefab: empty root + model as a child so the origin sits at the bottom of the model
            GameObject root = new GameObject(safe);
            GameObject model = GameObject.CreatePrimitive(def.shape);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = new Vector3(0f, def.size.y * 0.5f, 0f);
            model.transform.localRotation = Quaternion.Euler(0f, def.yaw, 0f);
            model.transform.localScale = ScaleFor(def.shape, def.size);
            StripCollider(model);
            model.GetComponent<Renderer>().sharedMaterial = mats.products[def.name];
            GameObject prefab = SavePrefab(root, ProductPrefabDir + "/" + safe + ".prefab");

            GameObject modelled = MinigameBuilder.ItemPrefab(safe);
            if (modelled != null) prefab = modelled;

            // the numbers are only written when the file is new. After that whatever someone typed in the
            // inspector stays, a rebuild only fills what is empty (and swaps our grey placeholder for the real model)
            ProductSO so = ShopContentBuilder.LoadOrCreate<ProductSO>(ProductsDir + "/" + safe + ".asset", out bool created);
            if (created)
            {
                so.productName = def.name;
                so.category = def.category;
                so.basePrice = def.basePrice;
                so.fakeChance = def.tier >= 3 ? 0.4f : def.tier >= 1 ? 0.25f : 0.1f;
                ShopWorldBuilder.SoundOf(so);
            }
            if (so.rarity == null) so.rarity = ShopContentBuilder.Rarity(def.tier);
            if (so.displayPrefab == null || AssetDatabase.GetAssetPath(so.displayPrefab).StartsWith(ProductPrefabDir + "/"))
                so.displayPrefab = prefab;
            // which maker's stamp the appraisal desk expects
            if (so.hallmark == null)
                so.hallmark = MinigameBuilder.Hallmark(def.tier >= 3 ? "Crown" : def.category == ProductCategory.Medicine ? "Serpent" : "Sun");
            EditorUtility.SetDirty(so);
            list.Add(so);
        }

        return list;
    }

    private static Vector3 ScaleFor(PrimitiveType shape, Vector3 size)
    {
        // cylinder and capsule meshes are 2 units tall, the others are 1
        if (shape == PrimitiveType.Cylinder || shape == PrimitiveType.Capsule)
            return new Vector3(size.x, size.y * 0.5f, size.z);
        return size;
    }

    private static ShopSettingsSO BuildSettings()
    {
        ShopSettingsSO s = ShopContentBuilder.LoadOrCreate<ShopSettingsSO>(DataDir + "/ShopSettings.asset", out bool created);
        if (created)
        {
            s.currencySymbol = "$";
            s.startingMoney = 50; // enough to sit down at the cup table right away
        }
        // the price multipliers live on the Rarity and Condition assets now, these are only the fallbacks
        if (s.defaultRarity == null) s.defaultRarity = ShopContentBuilder.Rarity(0);
        if (s.defaultCondition == null) s.defaultCondition = ShopContentBuilder.Condition(2);
        if (s.appraisal == null) s.appraisal = MinigameBuilder.AppraisalSettings;
        if (s.itemSounds == null) s.itemSounds = ShopWorldBuilder.ItemSounds;
        EditorUtility.SetDirty(s);
        return s;
    }

    private static DaySettingsSO BuildDaySettings()
    {
        DaySettingsSO s = ShopContentBuilder.LoadOrCreate<DaySettingsSO>(DataDir + "/DaySettings.asset", out bool created);
        if (!created) return s; // someone may have tuned the day already, leave it

        s.realSecondsPerHour = 30f; // quick days for testing, a full day is 12 real minutes
        s.startDay = 1;
        s.startHour = 8f;
        s.wakeUpHour = 8f;
        s.morningStart = 6f;
        s.dayStart = 10f;
        s.eveningStart = 17f;
        s.nightStart = 20f;
        // light tints so the stone disc in the HUD keeps its texture
        s.morningSky = new Color(1f, 0.86f, 0.70f);
        s.daySky = new Color(0.78f, 0.90f, 1f);
        s.eveningSky = new Color(1f, 0.62f, 0.45f);
        s.nightSky = new Color(0.36f, 0.42f, 0.62f);
        EditorUtility.SetDirty(s);
        return s;
    }

    private static List<CustomerTypeSO> BuildCustomerTypes(List<ProductSO> products)
    {
        List<CustomerTypeSO> list = new List<CustomerTypeSO>();
        // same rule as the products: numbers only go in when the file is new, later rebuilds leave them alone

        CustomerTypeSO villager = ShopContentBuilder.LoadOrCreate<CustomerTypeSO>(CustomersDir + "/Villager.asset", out bool villagerNew);
        if (villagerNew)
        {
            villager.displayName = "Villager";
            villager.isSpecial = false;
            villager.spawnWeight = 3f;
            villager.moveSpeed = 2.5f;
            villager.minItems = 1;
            villager.maxItems = 2;
            villager.pickDelay = 1f;
            villager.patience = 60f;
            villager.wantedProducts = new ProductSO[0];
            villager.bodyColor = new Color(0.45f, 0.45f, 0.50f);
            villager.maskColor = new Color(0.90f, 0.90f, 0.85f);
            villager.haggleChance = 0.45f;
            villager.maxPay = new Vector2(0.95f, 1.25f);
            villager.hagglePatienceBonus = 0;
            villager.lightFootsteps = true;
            villager.voicePitch = 1.06f;
        }
        if (villager.visualPrefab == null) villager.visualPrefab = ShopWorldBuilder.CustomerModel("Customer_Villager");
        EditorUtility.SetDirty(villager);
        list.Add(villager);

        CustomerTypeSO stranger = ShopContentBuilder.LoadOrCreate<CustomerTypeSO>(CustomersDir + "/MaskedStranger.asset", out bool strangerNew);
        if (strangerNew)
        {
            stranger.displayName = "Masked Stranger";
            stranger.isSpecial = false;
            stranger.spawnWeight = 1.5f;
            stranger.moveSpeed = 3.2f;
            stranger.minItems = 1;
            stranger.maxItems = 3;
            stranger.pickDelay = 0.6f;
            stranger.patience = 40f;
            stranger.wantedProducts = new ProductSO[0];
            stranger.bodyColor = new Color(0.15f, 0.15f, 0.18f);
            stranger.maskColor = new Color(0.60f, 0.10f, 0.10f);
            stranger.haggleChance = 0.7f;
            stranger.maxPay = new Vector2(0.85f, 1.45f);
            stranger.hagglePatienceBonus = -1;
            stranger.lightFootsteps = false;
            stranger.voicePitch = 0.9f;
        }
        if (stranger.visualPrefab == null) stranger.visualPrefab = ShopWorldBuilder.CustomerModel("Customer_Stranger");
        EditorUtility.SetDirty(stranger);
        list.Add(stranger);

        // the old man from the GDD, only comes for the mirror
        CustomerTypeSO oldMan = ShopContentBuilder.LoadOrCreate<CustomerTypeSO>(CustomersDir + "/OldMan.asset", out bool oldManNew);
        ProductSO mirror = products.Find(p => p.productName == "King's Mirror");
        if (oldManNew)
        {
            oldMan.displayName = "Old Man";
            oldMan.isSpecial = true;
            oldMan.spawnWeight = 0.7f;
            oldMan.moveSpeed = 1.6f;
            oldMan.minItems = 1;
            oldMan.maxItems = 1;
            oldMan.pickDelay = 2f;
            oldMan.patience = 120f;
            oldMan.wantedProducts = mirror != null ? new[] { mirror } : new ProductSO[0];
            oldMan.bodyColor = new Color(0.35f, 0.30f, 0.25f);
            oldMan.maskColor = new Color(0.80f, 0.70f, 0.50f);
            oldMan.haggleChance = 0.3f;
            oldMan.maxPay = new Vector2(1.1f, 1.6f);
            oldMan.hagglePatienceBonus = 2;
            oldMan.lightFootsteps = false;
            oldMan.voicePitch = 0.84f;
        }
        if (oldMan.visualPrefab == null) oldMan.visualPrefab = ShopWorldBuilder.CustomerModel("Customer_OldMan");
        EditorUtility.SetDirty(oldMan);
        list.Add(oldMan);

        return list;
    }

    // ---------------------------------------------------------------- prefabs

    // the shelf lives in ShopContentBuilder now (Prefabs/Shop/Shelf), with its four looks

    private static GameObject BuildCustomerPrefab(Materials mats)
    {
        GameObject go = new GameObject("Customer");

        NavMeshAgent agent = go.AddComponent<NavMeshAgent>();
        agent.radius = 0.35f;
        agent.height = 1.8f;
        agent.speed = 2.5f;
        agent.angularSpeed = 360f;
        agent.acceleration = 8f;
        agent.stoppingDistance = 0.2f;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;

        CapsuleCollider col = go.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 0.9f, 0f);
        col.height = 1.8f;
        col.radius = 0.35f;

        GameObject visual = new GameObject("Visual");
        visual.transform.SetParent(go.transform, false);

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        body.transform.SetParent(visual.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        body.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
        StripCollider(body);
        body.GetComponent<Renderer>().sharedMaterial = mats.body;

        GameObject mask = GameObject.CreatePrimitive(PrimitiveType.Cube);
        mask.name = "Mask";
        mask.transform.SetParent(visual.transform, false);
        mask.transform.localPosition = new Vector3(0f, 1.5f, 0.38f);
        mask.transform.localScale = new Vector3(0.36f, 0.42f, 0.06f);
        StripCollider(mask);
        mask.GetComponent<Renderer>().sharedMaterial = mats.mask;

        GameObject hand = new GameObject("HandPoint");
        hand.transform.SetParent(go.transform, false);
        hand.transform.localPosition = new Vector3(0.38f, 1.0f, 0.35f);

        go.AddComponent<NavMeshCustomerMover>();
        Customer customer = go.AddComponent<Customer>();
        go.AddComponent<HaggleOffer>();
        CustomerAudio voice = go.AddComponent<CustomerAudio>();
        SetRef(voice, "sounds", AssetDatabase.LoadAssetAtPath<CustomerSoundsSO>(ShopWorldBuilder.CustomerSoundsPath));
        go.AddComponent<CustomerBody>();
        CustomerBreath breath = go.AddComponent<CustomerBreath>();
        SetRef(breath, "breathMaterial", ShopWorldBuilder.LitParticles("Fx_Breath", "soft_dot", Color.white));
        CustomerBadge badge = go.AddComponent<CustomerBadge>();
        SetRef(badge, "disc", ShopWorldBuilder.Sprite("badge_disc"));
        SetRef(badge, "coins", ShopWorldBuilder.Sprite("badge_coins"));
        SetRef(badge, "ring", ShopWorldBuilder.Sprite("hold_ring"));
        SetRef(badge, "bubble", ShopWorldBuilder.Sprite("badge_bubble"));
        SetRef(badge, "question", ShopWorldBuilder.Sprite("badge_question"));
        SetRef(customer, "handPoint", hand.transform);
        SetRef(customer, "visualRoot", visual.transform);
        SetRef(customer, "bodyRenderer", body.GetComponent<Renderer>());
        SetRef(customer, "maskRenderer", mask.GetComponent<Renderer>());

        return SavePrefab(go, PrefabDir + "/Customer.prefab");
    }

    private static GameObject BuildCheckoutPrefab(Materials mats)
    {
        GameObject go = new GameObject("CheckoutCounter");
        Box(go, "Counter", new Vector3(0f, 0.5f, 0f), new Vector3(2f, 1f, 0.8f), mats.darkWood);
        Box(go, "Register", new Vector3(0.6f, 1.15f, 0f), new Vector3(0.4f, 0.3f, 0.3f), mats.metal);

        GameObject points = new GameObject("QueuePoints");
        points.transform.SetParent(go.transform, false);

        Transform[] queue = new Transform[3];
        for (int i = 0; i < queue.Length; i++)
        {
            GameObject p = new GameObject("Queue_" + i);
            p.transform.SetParent(points.transform, false);
            p.transform.localPosition = new Vector3(0f, 0f, -1.0f - 1.2f * i);
            queue[i] = p.transform;
        }

        CheckoutCounter counter = go.AddComponent<CheckoutCounter>();
        SetRefArray(counter, "queuePoints", queue);
        ShopWorldBuilder.DressCounter(go);

        return SavePrefab(go, PrefabDir + "/CheckoutCounter.prefab");
    }

    // the top-left clock: a stone medallion (sky window with the sun / moon inside a bone ring) hanging on the left end
    // of a wooden plank that carries the day, time and phase. Uses the art from Art/HUD, built-in sprites if a file is missing
    private static GameObject BuildDayHudPrefab(TMP_FontAsset hudFont, Material textMaterial)
    {
        Sprite background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
        Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        Sprite plain = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        Sprite panelArt = LoadHudSprite("hud_panel.png", true);
        Sprite skyArt = LoadHudSprite("hud_sky.png", false);
        Sprite frameArt = LoadHudSprite("hud_sky_frame.png", false);
        Sprite sunArt = LoadHudSprite("sun.png", false);
        Sprite moonArt = LoadHudSprite("moon.png", false);
        Sprite[] phaseArt =
        {
            LoadHudSprite("phase_morning.png", false), LoadHudSprite("phase_day.png", false),
            LoadHudSprite("phase_evening.png", false), LoadHudSprite("phase_night.png", false),
        };
        Color woodText = new Color(0.93f, 0.82f, 0.60f);

        // layout numbers (1080p reference): medallion centre, plank rect, text column
        const float medallionX = 76f;
        const float skySize = 112f;
        const float frameSize = 152f;
        const float plankLeft = 80f;
        const float plankWidth = 350f;
        const float plankHeight = 124f;
        const float textLeft = 158f;
        const float textRight = 340f;

        GameObject root = new GameObject("DayTimeHUD", typeof(RectTransform));
        Anchor(root.GetComponent<RectTransform>(), new Vector2(0f, 1f), Vector2.zero, new Vector2(440f, 160f));

        GameObject plankGo = new GameObject("Plank", typeof(RectTransform), typeof(Image));
        plankGo.transform.SetParent(root.transform, false);
        Anchor(plankGo.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(plankLeft, -2f), new Vector2(plankWidth, plankHeight));
        Image panel = plankGo.GetComponent<Image>();
        panel.sprite = panelArt != null ? panelArt : background;
        panel.type = Image.Type.Sliced;
        panel.color = panelArt != null ? Color.white : new Color(0.10f, 0.08f, 0.07f, 0.85f);
        panel.raycastTarget = false;

        // sky window. Masked, so the sun / moon disappear under the horizon.
        // With the art this is the stone disc and the code tints it with the phase colour
        GameObject skyGo = new GameObject("Sky", typeof(RectTransform), typeof(Image), typeof(Mask));
        skyGo.transform.SetParent(root.transform, false);
        RectTransform skyRt = skyGo.GetComponent<RectTransform>();
        skyRt.anchorMin = skyRt.anchorMax = new Vector2(0f, 0.5f);
        skyRt.pivot = new Vector2(0.5f, 0.5f);
        skyRt.anchoredPosition = new Vector2(medallionX, 0f);
        skyRt.sizeDelta = new Vector2(skySize, skySize);
        Image skyImage = skyGo.GetComponent<Image>();
        skyImage.sprite = skyArt != null ? skyArt : knob;
        skyImage.color = new Color(0.45f, 0.70f, 0.95f);
        skyImage.raycastTarget = false;
        skyGo.GetComponent<Mask>().showMaskGraphic = true;

        GameObject horizon = MakeIcon(skyGo.transform, "Horizon", plain, new Color(0f, 0f, 0f, 0.35f), skySize);
        horizon.GetComponent<RectTransform>().sizeDelta = new Vector2(skySize, 2f);
        horizon.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -20f);
        horizon.SetActive(skyArt == null);
        GameObject sun = MakeIcon(skyGo.transform, "Sun", sunArt != null ? sunArt : knob, sunArt != null ? Color.white : new Color(1f, 0.85f, 0.30f), sunArt != null ? 44f : 26f);
        GameObject moon = MakeIcon(skyGo.transform, "Moon", moonArt != null ? moonArt : knob, moonArt != null ? Color.white : new Color(0.85f, 0.90f, 1f), moonArt != null ? 36f : 22f);

        // bone ring over the sky window
        GameObject skyFrame = MakeIcon(root.transform, "SkyFrame", frameArt, frameArt != null ? Color.white : new Color(1f, 1f, 1f, 0f), frameSize);
        RectTransform frameRt = skyFrame.GetComponent<RectTransform>();
        frameRt.anchorMin = frameRt.anchorMax = new Vector2(0f, 0.5f);
        frameRt.pivot = new Vector2(0.5f, 0.5f);
        frameRt.anchoredPosition = new Vector2(medallionX, 1f);
        frameRt.sizeDelta = new Vector2(frameSize, frameSize);

        // small phase badge on the right end of the plank, off by default (DayTimeHUD.showPhaseIcon)
        GameObject phaseIconGo = MakeIcon(root.transform, "PhaseIcon", null, Color.white, 44f);
        RectTransform iconRt = phaseIconGo.GetComponent<RectTransform>();
        iconRt.anchorMin = iconRt.anchorMax = new Vector2(0f, 0.5f);
        iconRt.pivot = new Vector2(0.5f, 0.5f);
        iconRt.anchoredPosition = new Vector2(plankLeft + plankWidth - 40f, -2f);
        iconRt.sizeDelta = new Vector2(44f, 44f);
        phaseIconGo.GetComponent<Image>().enabled = false;

        // one header line "DAY 3 ....... 14:30" and the phase name centred under it.
        // The Ghost Shadow glyphs are almost twice as tall as the point size, so the lines are spread out
        TextMeshProUGUI dayText = MakeUiText(root.transform, "DayText", 26f, TextAlignmentOptions.MidlineLeft);
        Anchor(dayText.rectTransform, new Vector2(0f, 0.5f), new Vector2(textLeft, 20f), new Vector2(120f, 40f));
        dayText.text = "DAY 1";

        TextMeshProUGUI timeText = MakeUiText(root.transform, "TimeText", 26f, TextAlignmentOptions.MidlineRight);
        RectTransform timeRt = timeText.rectTransform;
        timeRt.anchorMin = timeRt.anchorMax = new Vector2(0f, 0.5f);
        timeRt.pivot = new Vector2(1f, 0.5f);
        timeRt.anchoredPosition = new Vector2(textRight, 20f);
        timeRt.sizeDelta = new Vector2(110f, 40f);
        timeText.text = "08:00";

        TextMeshProUGUI phaseText = MakeUiText(root.transform, "PhaseText", 18f, TextAlignmentOptions.Center);
        RectTransform phaseRt = phaseText.rectTransform;
        phaseRt.anchorMin = phaseRt.anchorMax = new Vector2(0f, 0.5f);
        phaseRt.pivot = new Vector2(0.5f, 0.5f);
        phaseRt.anchoredPosition = new Vector2((textLeft + textRight) * 0.5f, -30f);
        phaseRt.sizeDelta = new Vector2(textRight - textLeft, 32f);
        phaseText.text = "MORNING";

        foreach (TextMeshProUGUI t in new[] { dayText, timeText, phaseText })
        {
            if (hudFont != null) t.font = hudFont;
            if (hudFont != null && hudFont.name.StartsWith("IMFell")) t.fontSize *= 1.2f; // sizes were picked for Ghost Shadow; the clock line is tight, so a little less
            if (textMaterial != null) t.fontSharedMaterial = textMaterial;
            t.color = woodText;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
        }
        if (hudFont == null) dayText.fontStyle = FontStyles.Bold;
        phaseText.color = new Color(0.85f, 0.78f, 0.62f);

        DayTimeHUD hud = root.AddComponent<DayTimeHUD>();
        SetRef(hud, "dayText", dayText);
        SetRef(hud, "timeText", timeText);
        SetRef(hud, "phaseText", phaseText);
        SetRef(hud, "sky", skyImage);
        SetRef(hud, "sun", sun.GetComponent<RectTransform>());
        SetRef(hud, "moon", moon.GetComponent<RectTransform>());
        SetRef(hud, "phaseIcon", phaseIconGo.GetComponent<Image>());
        SetRefArray(hud, "phaseSprites", phaseArt);
        SerializedObject hso = new SerializedObject(hud);
        hso.FindProperty("arcCenter").vector2Value = new Vector2(0f, -20f);
        hso.FindProperty("arcRadius").floatValue = 30f;
        hso.ApplyModifiedPropertiesWithoutUndo();

        return SavePrefab(root, PrefabDir + "/DayTimeHUD.prefab");
    }

    // TMP font asset from the ttf in Art/Fonts (Ghost Shadow). Made once, then reused
    private static TMP_FontAsset BuildHudFont()
    {
        string ttf = Root + "/Art/Fonts/GhostShadow.ttf";
        string assetPath = Root + "/Art/Fonts/GhostShadow SDF.asset";
        if (!File.Exists(ttf)) return null;

        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        if (existing != null) return existing;

        Font font = AssetDatabase.LoadAssetAtPath<Font>(ttf);
        if (font == null)
        {
            AssetDatabase.ImportAsset(ttf);
            font = AssetDatabase.LoadAssetAtPath<Font>(ttf);
        }
        if (font == null) return null;

        // big atlas: the glyphs of this font are very tall, at 1024 they spilled into a second atlas that never got saved
        TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(font, 64, 6, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
        if (fontAsset == null) return null;
        fontAsset.name = "GhostShadow SDF";

        // bake every printable ascii character so the atlas is fixed and works in a build
        string chars = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~";
        fontAsset.TryAddCharacters(chars, out string missing);
        if (!string.IsNullOrEmpty(missing)) Debug.LogWarning("GhostShadow is missing: " + missing);
        fontAsset.atlasPopulationMode = AtlasPopulationMode.Static;

        AssetDatabase.CreateAsset(fontAsset, assetPath);
        fontAsset.material.name = fontAsset.name + " Material";
        AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
        Texture2D[] atlases = fontAsset.atlasTextures;
        for (int i = 0; i < atlases.Length; i++)
        {
            if (atlases[i] == null) continue;
            atlases[i].name = fontAsset.name + " Atlas " + i;
            AssetDatabase.AddObjectToAsset(atlases[i], fontAsset);
        }
        Debug.Log("GhostShadow font asset: " + fontAsset.characterTable.Count + " characters in " + atlases.Length + " atlas texture(s)");
        AssetDatabase.SaveAssets();
        return fontAsset;
    }

    // GhostShadow has no arabic letters in it, so the test notice gets its own font. We copy a system
    // font in, bake the arabic block into an atlas and delete the ttf again - only the baked asset stays
    private static TMP_FontAsset BuildNoticeFont()
    {
        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(NoticeFontPath);
        if (existing != null) return existing;

        string system = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Fonts), "arial.ttf");
        if (!File.Exists(system))
        {
            Debug.LogWarning("No arabic capable system font found, the test notice falls back to english");
            return null;
        }

        string temp = Root + "/Art/Fonts/_NoticeSource.ttf";
        File.Copy(system, temp, true);
        AssetDatabase.ImportAsset(temp);

        Font font = AssetDatabase.LoadAssetAtPath<Font>(temp);
        if (font == null)
        {
            AssetDatabase.DeleteAsset(temp);
            return null;
        }

        // small point size and a 1024 atlas on purpose: SDF text stays sharp when it is scaled up and
        // the whole arabic block at 64 made an 8 MB asset, which has no business sitting in the repo
        TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(font, 36, 4, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
        if (fontAsset == null)
        {
            AssetDatabase.DeleteAsset(temp);
            return null;
        }
        fontAsset.name = "NoticeArabic SDF";

        // the arabic letters themselves plus the joined shapes TextMeshPro picks from while writing
        System.Text.StringBuilder chars = new System.Text.StringBuilder(" !?.,-");
        for (int c = 0x0600; c <= 0x06FF; c++) chars.Append((char)c);
        for (int c = 0xFE70; c <= 0xFEFF; c++) chars.Append((char)c);

        fontAsset.TryAddCharacters(chars.ToString(), out string _);
        fontAsset.atlasPopulationMode = AtlasPopulationMode.Static;

        AssetDatabase.CreateAsset(fontAsset, NoticeFontPath);
        fontAsset.material.name = fontAsset.name + " Material";
        AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);

        Texture2D[] atlases = fontAsset.atlasTextures;
        for (int i = 0; i < atlases.Length; i++)
        {
            if (atlases[i] == null) continue;
            atlases[i].name = fontAsset.name + " Atlas " + i;
            AssetDatabase.AddObjectToAsset(atlases[i], fontAsset);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.DeleteAsset(temp); // the font file itself has no business sitting in the repo
        Debug.Log("Notice font: " + fontAsset.characterTable.Count + " characters in " + atlases.Length + " atlas texture(s)");
        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(NoticeFontPath);
    }

    // imports a png from Art/HUD as a UI sprite. Returns null when the file isn't there yet
    private static Sprite LoadHudSprite(string file, bool sliced)
    {
        string path = ArtDir + "/" + file;
        if (!File.Exists(path)) return null;

        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            AssetDatabase.ImportAsset(path);
            importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return null;
        }

        bool changed = false;
        if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
        if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
        if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
        if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
        if (importer.maxTextureSize < 2048) { importer.maxTextureSize = 2048; changed = true; }

        if (sliced)
        {
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null)
            {
                // left, bottom, right, top. Iron band on the left and the torn end on the right stay fixed, the middle stretches
                Vector4 border = new Vector4(tex.width * 0.24f, tex.height * 0.22f, tex.width * 0.30f, tex.height * 0.22f);
                if ((importer.spriteBorder - border).sqrMagnitude > 1f) { importer.spriteBorder = border; changed = true; }
            }
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            if (settings.spriteMeshType != SpriteMeshType.FullRect)
            {
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                changed = true;
            }
        }

        if (changed) importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // the HUD font with a dark outline so the numbers read on any background
    private static Material BuildHudTextMaterial(TMP_FontAsset font)
    {
        if (font == null) font = TMP_Settings.defaultFontAsset;
        if (font == null || font.material == null) return null;

        EnsureFolder(ArtDir);
        string path = ArtDir + "/HudText.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(font.material);
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.shader = font.material.shader;
        mat.SetTexture(ShaderUtilities.ID_MainTex, font.material.GetTexture(ShaderUtilities.ID_MainTex));
        mat.EnableKeyword(ShaderUtilities.Keyword_Outline);
        mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.12f);
        mat.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0.06f, 0.04f, 0.02f, 1f));
        mat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.02f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static GameObject MakeIcon(Transform parent, string name, Sprite sprite, Color color, float size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Anchor(go.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));

        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        image.preserveAspect = true;
        return go;
    }

    // copies Ali's player out of AliS.unity (arms, gun, movement, input) and adds the shop bits on top.
    // AliS itself is never saved. Falls back to a bare player if his scene or the Player object isn't there
    private static GameObject BuildPlayerPrefab()
    {
        if (!File.Exists(AliScenePath))
        {
            Debug.LogWarning("AliS.unity not found, building a bare player instead");
            return BuildBarePlayer();
        }

        Scene aliScene = EditorSceneManager.OpenScene(AliScenePath, OpenSceneMode.Additive);
        GameObject source = null;
        foreach (GameObject root in aliScene.GetRootGameObjects())
        {
            if (root.name == AliPlayerName && root.GetComponent<Movement>() != null)
            {
                source = root;
                break;
            }
        }

        GameObject prefab;
        if (source == null)
        {
            Debug.LogWarning("No '" + AliPlayerName + "' with Movement in AliS.unity, building a bare player instead");
            prefab = BuildBarePlayer();
        }
        else
        {
            GameObject player = Object.Instantiate(source);
            player.name = "ShopPlayer";
            player.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            AddShopComponents(player);
            prefab = SavePrefab(player, PrefabDir + "/ShopPlayer.prefab");
        }

        // close without saving, we only borrowed the player
        EditorSceneManager.CloseScene(aliScene, true);
        return prefab;
    }

    // PlayerInteraction + PlayerCarry, and the Interact action moved off Ali's handler (Movement.OnInteract in his
    // older player, InteractWithOther.OnInteract in the newer one) onto PlayerInteraction.OnInteract
    private static void AddShopComponents(GameObject player)
    {
        Movement movement = player.GetComponent<Movement>();
        Camera cam = null;
        if (movement != null)
        {
            SerializedProperty camProp = new SerializedObject(movement).FindProperty("mainCamera");
            if (camProp != null) cam = camProp.objectReferenceValue as Camera;
        }
        if (cam == null) cam = player.GetComponentInChildren<Camera>();

        PlayerInteraction interaction = player.GetComponent<PlayerInteraction>();
        if (interaction == null) interaction = player.AddComponent<PlayerInteraction>();
        SetRef(interaction, "playerCamera", cam);

        if (player.GetComponent<PlayerCarry>() == null) player.AddComponent<PlayerCarry>();
        ShopWorldBuilder.DressPlayer(player);

        RemoveGun(player);
        SwitchOffAliHud(player);
        UseShopFootsteps(player);

        foreach (PlayerInput input in player.GetComponentsInChildren<PlayerInput>(true))
        {
            // read the asset through the serialized field, the actions getter would clone it
            InputActionAsset asset = new SerializedObject(input).FindProperty("m_Actions").objectReferenceValue as InputActionAsset;
            if (asset == null) continue;

            InputAction interact = asset.FindAction("Movement_Normal/Interact", false);
            if (interact == null) continue;

            string id = interact.id.ToString();
            foreach (PlayerInput.ActionEvent e in input.actionEvents)
            {
                if (e.actionId != id) continue;

                for (int i = e.GetPersistentEventCount() - 1; i >= 0; i--)
                    UnityEventTools.RemovePersistentListener(e, i);

                if (input.defaultActionMap == "Movement_Normal")
                    UnityEventTools.AddPersistentListener(e, (UnityAction<InputAction.CallbackContext>)interaction.OnInteract);
            }
            EditorUtility.SetDirty(input);
        }
    }

    // the shop player doesn't walk around with a pistol in his hands. The gun hangs in the hand of the
    // arms rig under the camera, so we climb up from it and throw the whole rig out of OUR copy of the
    // player (Ali's scene and prefab are not touched, this only runs on the ShopPlayer prefab)
    private static void RemoveGun(GameObject player)
    {
        foreach (MonoBehaviour weapon in player.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (weapon == null) continue;
            if (!(weapon is MasterGun || weapon is Melee || weapon is Knife)) continue;

            Transform rig = weapon.transform;
            while (rig.parent != null && rig.parent != player.transform && rig.parent.GetComponent<Camera>() == null)
                rig = rig.parent;

            Object.DestroyImmediate(rig.gameObject);
        }

        // the camera recoil and the hand sway only work with a gun in hand, without one they throw every frame
        foreach (NewRecoil recoil in player.GetComponentsInChildren<NewRecoil>(true))
            Object.DestroyImmediate(recoil);
        foreach (GunSwayAndBob sway in player.GetComponentsInChildren<GunSwayAndBob>(true))
            Object.DestroyImmediate(sway);
    }

    // Ali's health and stamina bars fill sliders on the HUD canvas of his own scene, which is not copied along,
    // so on our copy they would throw every frame. Health goes, stamina only switches off (Movement listens to it).
    // Found by name so this compiles with or without his scripts
    private static void SwitchOffAliHud(GameObject player)
    {
        foreach (MonoBehaviour behaviour in player.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (behaviour == null) continue;
            string type = behaviour.GetType().Name;
            if (type == "HPBar") Object.DestroyImmediate(behaviour);
            else if (type == "STBar") behaviour.enabled = false;
        }
    }

    // Ali's player brings his own three steps at volume 0.1, too quiet to hear over the shop's rain and ambience.
    // Swap in the shop's floorboard and yard steps (Audio/Footsteps) at full volume, his metal steps stay
    private static void UseShopFootsteps(GameObject player)
    {
        Movement movement = player.GetComponent<Movement>();
        if (movement == null) return;

        SerializedObject so = new SerializedObject(movement);
        FillSteps(so.FindProperty("woodClips"), "footstep_wood_");
        FillSteps(so.FindProperty("grassClips"), "footstep_grass_");
        so.ApplyModifiedPropertiesWithoutUndo();

        SerializedProperty source = so.FindProperty("footStepAudioSource");
        AudioSource steps = source != null ? source.objectReferenceValue as AudioSource : null;
        if (steps != null) steps.volume = 1f;
    }

    // every clip in Audio/Footsteps whose name starts with prefix, in name order. Leaves the list alone if there are none
    private static void FillSteps(SerializedProperty list, string prefix)
    {
        if (list == null || !AssetDatabase.IsValidFolder(FootstepsDir)) return;

        List<string> paths = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { FootstepsDir }))
        {
            string clipPath = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileName(clipPath).StartsWith(prefix)) paths.Add(clipPath);
        }
        if (paths.Count == 0) return;
        paths.Sort();

        list.arraySize = paths.Count;
        for (int i = 0; i < paths.Count; i++)
            list.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(paths[i]);
    }

    // fallback: same idea as Ali's player (Movement + PlayerInput with unity events) minus the arms and gun
    private static GameObject BuildBarePlayer()
    {
        GameObject player = new GameObject("ShopPlayer");

        CharacterController cc = player.AddComponent<CharacterController>();
        cc.height = 2f;
        cc.radius = 0.5f;
        cc.center = Vector3.zero;
        cc.slopeLimit = 45f;
        cc.stepOffset = 0.3f;
        cc.skinWidth = 0.08f;
        cc.minMoveDistance = 0.001f;

        GameObject camGo = new GameObject("PlayerCamera");
        camGo.transform.SetParent(player.transform, false);
        camGo.transform.localPosition = new Vector3(0f, 0.7f, 0f);
        camGo.tag = "MainCamera";
        Camera cam = camGo.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        camGo.AddComponent<AudioListener>();

        AudioSource footsteps = player.AddComponent<AudioSource>();
        footsteps.playOnAwake = false;

        Movement movement = player.AddComponent<Movement>();
        SerializedObject so = new SerializedObject(movement);
        SetProp(so, "mainCamera", cam);
        SetProp(so, "footStepAudioSource", footsteps);
        SerializedProperty jump = so.FindProperty("jumpForce");
        if (jump != null) jump.floatValue = 8f;
        SetClips(so, "woodClips", "Assets/Ali/Sounds/Wood");
        SetClips(so, "metalClips", "Assets/Ali/Sounds/Metal");
        SetClips(so, "grassClips", "Assets/Ali/Sounds/Grass");
        so.ApplyModifiedPropertiesWithoutUndo();

        PlayerInteraction interaction = player.AddComponent<PlayerInteraction>();
        SetRef(interaction, "playerCamera", cam);
        player.AddComponent<PlayerCarry>();

        InputActionAsset actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(PlayerActionsPath);
        if (actions != null)
        {
            PlayerInput input = player.AddComponent<PlayerInput>();
            input.actions = actions;
            input.defaultActionMap = "Movement_Normal";
            input.notificationBehavior = PlayerNotifications.InvokeUnityEvents;

            // same list the inspector builds, one event per action
            List<PlayerInput.ActionEvent> events = new List<PlayerInput.ActionEvent>();
            foreach (InputActionMap map in actions.actionMaps)
                foreach (InputAction action in map.actions)
                    events.Add(new PlayerInput.ActionEvent(action));

            Wire(events, actions, "Movement_Normal", "Move", movement.OnMove);
            Wire(events, actions, "Movement_Normal", "Look", movement.OnLook);
            Wire(events, actions, "Movement_Normal", "Jump", movement.OnJump);
            Wire(events, actions, "Movement_Normal", "Sprint", movement.OnSprint);
            Wire(events, actions, "Movement_Normal", "Crouch", movement.OnCrouch);
            Wire(events, actions, "Movement_Normal", "Interact", interaction.OnInteract);

            input.actionEvents = new ReadOnlyArray<PlayerInput.ActionEvent>(events.ToArray());
            EditorUtility.SetDirty(input);
        }
        else
        {
            Debug.LogWarning("Player.inputactions not found at " + PlayerActionsPath + ", the test player has no input");
        }

        return SavePrefab(player, PrefabDir + "/ShopPlayer.prefab");
    }

    private static void Wire(List<PlayerInput.ActionEvent> events, InputActionAsset asset, string mapName, string actionName,
        UnityAction<InputAction.CallbackContext> call)
    {
        InputActionMap map = asset.FindActionMap(mapName);
        InputAction action = map != null ? map.FindAction(actionName) : null;
        if (action == null)
        {
            Debug.LogWarning("No input action " + mapName + "/" + actionName);
            return;
        }

        string id = action.id.ToString();
        foreach (PlayerInput.ActionEvent e in events)
        {
            if (e.actionId != id) continue;
            UnityEventTools.AddPersistentListener(e, call);
            return;
        }
    }

    private static void SetClips(SerializedObject so, string field, string folder)
    {
        SerializedProperty prop = so.FindProperty(field);
        if (prop == null || !AssetDatabase.IsValidFolder(folder)) return;

        string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { folder });
        prop.arraySize = guids.Length;
        for (int i = 0; i < guids.Length; i++)
            prop.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guids[i]));
    }

    // ---------------------------------------------------------------- scene

    private static void BuildScene(Materials mats, List<ProductSO> products, ShopSettingsSO settings, DaySettingsSO daySettings,
        List<CustomerTypeSO> types, GameObject customerPrefab, GameObject checkoutPrefab, GameObject playerPrefab,
        GameObject hudPrefab, TMP_FontAsset hudFont, Material hudTextMaterial)
    {
        // re-fetch the data assets from disk. If anything got saved and reimported on the way here the
        // objects we were handed are dead and would serialize as null
        settings = AssetDatabase.LoadAssetAtPath<ShopSettingsSO>(DataDir + "/ShopSettings.asset");
        daySettings = AssetDatabase.LoadAssetAtPath<DaySettingsSO>(DataDir + "/DaySettings.asset");
        for (int i = 0; i < products.Count; i++)
            products[i] = AssetDatabase.LoadAssetAtPath<ProductSO>(ProductsDir + "/" + SafeName(ProductDefs[i].name) + ".asset");
        string[] typeFiles = { "Villager", "MaskedStranger", "OldMan" };
        for (int i = 0; i < types.Count && i < typeFiles.Length; i++)
            types[i] = AssetDatabase.LoadAssetAtPath<CustomerTypeSO>(CustomersDir + "/" + typeFiles[i] + ".asset");

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // light fog so the outside reads a bit more like the village and less like a test grid
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.01f;
        RenderSettings.fogColor = new Color(0.55f, 0.6f, 0.65f);

        // the player brings his own camera
        Camera defaultCam = Object.FindFirstObjectByType<Camera>();
        if (defaultCam != null) Object.DestroyImmediate(defaultCam.gameObject);
        // the default directional light becomes the sun (and the moon at night)
        Light sun = null;
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) sun = l;
        bool world = ShopWorldBuilder.HasBuilding;
        ShopWorldBuilder.Built built = null;

        // ---- environment, everything under here gets baked into the navmesh ----
        GameObject env = new GameObject("Environment");

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.SetParent(env.transform, false);
        ground.transform.localScale = new Vector3(8f, 1f, 8f);
        if (ShopWorldBuilder.HasBuilding) ground.transform.localPosition = new Vector3(0f, -0.03f, 0f);
        ground.GetComponent<Renderer>().sharedMaterial = mats.grass;
        SetTag(ground, "Grass");

        if (world)
        {
            built = ShopWorldBuilder.BuildInScene(env.transform);
        }

        // 12 x 10 room, door in the middle of the front wall (-z side). Only when the Blender building is missing
        GameObject building = new GameObject(world ? "OldBoxes" : "ShopBuilding");
        building.transform.SetParent(env.transform, false);
        if (!world)
        {
        Box(building, "Floor", new Vector3(0f, 0.01f, 1f), new Vector3(12f, 0.02f, 10f), mats.floor, "Wood");
        Box(building, "WallBack", new Vector3(0f, 1.5f, 6f), new Vector3(12.2f, 3f, 0.2f), mats.wall);
        // left wall has a doorway through to the storeroom, z 4 to 5.2
        Box(building, "WallLeft", new Vector3(-6f, 1.5f, 0f), new Vector3(0.2f, 3f, 8f), mats.wall);
        Box(building, "WallLeftBack", new Vector3(-6f, 1.5f, 5.6f), new Vector3(0.2f, 3f, 0.8f), mats.wall);
        Box(building, "StoreDoorTop", new Vector3(-6f, 2.6f, 4.6f), new Vector3(0.2f, 0.8f, 1.2f), mats.wall);
        Box(building, "WallRight", new Vector3(6f, 1.5f, 1f), new Vector3(0.2f, 3f, 10f), mats.wall);
        Box(building, "WallFrontLeft", new Vector3(-3.6f, 1.5f, -4f), new Vector3(4.8f, 3f, 0.2f), mats.wall);
        Box(building, "WallFrontRight", new Vector3(3.6f, 1.5f, -4f), new Vector3(4.8f, 3f, 0.2f), mats.wall);
        Box(building, "DoorFrame", new Vector3(0f, 2.6f, -4f), new Vector3(2.4f, 0.8f, 0.2f), mats.wall);
        Box(building, "Roof", new Vector3(0f, 3.1f, 1f), new Vector3(12.2f, 0.2f, 10.2f), mats.wall);
        Box(building, "RoofTrim", new Vector3(0f, 3.15f, 1f), new Vector3(12.6f, 0.15f, 10.6f), mats.darkWood);
        Box(building, "WindowLeft", new Vector3(-3.6f, 1.7f, -4.11f), new Vector3(1.8f, 1.1f, 0.02f), mats.window);
        Box(building, "WindowRight", new Vector3(3.6f, 1.7f, -4.11f), new Vector3(1.8f, 1.1f, 0.02f), mats.window);
        Box(building, "Porch", new Vector3(0f, 0.02f, -4.9f), new Vector3(3.2f, 0.04f, 1.6f), mats.darkWood);
        }

        // some trees and rocks so the outside isn't a bare plane. Trunks and rocks block the navmesh, fine
        GameObject nature = new GameObject("Nature");
        nature.transform.SetParent(env.transform, false);
        Vector3[] treeSpots =
        {
            new Vector3(-10f, 0f, -8f), new Vector3(10f, 0f, -8f), new Vector3(-12f, 0f, 2f), new Vector3(12f, 0f, 3f),
            new Vector3(-9f, 0f, -16f), new Vector3(9f, 0f, -17f), new Vector3(-15f, 0f, -12f), new Vector3(15f, 0f, -11f),
            new Vector3(-6f, 0f, 10f), new Vector3(6f, 0f, 10f), new Vector3(0f, 0f, 12f), new Vector3(-4f, 0f, -20f),
            new Vector3(5f, 0f, -21f), new Vector3(-13f, 0f, -3f), new Vector3(13f, 0f, -2f),
        };
        for (int i = 0; i < treeSpots.Length; i++)
            Tree(nature, treeSpots[i], 0.8f + 0.1f * (i % 5), mats);

        Vector3[] rockSpots = { new Vector3(-7f, 0f, -5f), new Vector3(8f, 0f, -14f), new Vector3(-2f, 0f, -18f), new Vector3(7.5f, 0f, -6f) };
        for (int i = 0; i < rockSpots.Length; i++)
        {
            GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            rock.name = "Rock";
            rock.transform.SetParent(nature.transform, false);
            rock.transform.localPosition = rockSpots[i] + Vector3.up * 0.15f;
            rock.transform.localRotation = Quaternion.Euler(0f, i * 50f, 0f);
            rock.transform.localScale = new Vector3(1.3f, 0.7f, 1.0f) * (0.8f + 0.15f * i);
            rock.GetComponent<Renderer>().sharedMaterial = mats.rock;
        }

        if (!world)
        {
        // a few warm ceiling lights since the roof blocks the sun
        GameObject lights = new GameObject("Lights");
        lights.transform.SetParent(building.transform, false);
        Vector3[] lightSpots =
        {
            new Vector3(-3f, 2.85f, -1.5f), new Vector3(3f, 2.85f, -1.5f),
            new Vector3(-3f, 2.85f, 3.5f), new Vector3(3f, 2.85f, 3.5f),
        };
        foreach (Vector3 spot in lightSpots)
        {
            GameObject lamp = new GameObject("CeilingLight");
            lamp.transform.SetParent(lights.transform, false);
            lamp.transform.localPosition = spot;

            Light light = lamp.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 8f;
            light.intensity = 2.5f;
            light.color = new Color(1f, 0.9f, 0.75f);
            light.shadows = LightShadows.None;

            GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bulb.name = "Bulb";
            bulb.transform.SetParent(lamp.transform, false);
            bulb.transform.localScale = Vector3.one * 0.25f;
            StripCollider(bulb);
            bulb.GetComponent<Renderer>().sharedMaterial = mats.lamp;
        }

        TextMeshPro sign = MakeWorldText(building.transform, "Sign", new Vector3(0f, 2.6f, -4.13f), new Vector2(4f, 0.8f), 6f);
        sign.text = "STORE";
        sign.color = new Color(0.75f, 0.12f, 0.12f);
        sign.fontStyle = FontStyles.Bold;

        // bed in the back corner, look at it and press E to skip the day / sleep
        GameObject bed = new GameObject("Bed");
        bed.transform.SetParent(building.transform, false);
        bed.transform.localPosition = new Vector3(5.3f, 0f, 3.5f);
        Box(bed, "Mattress", new Vector3(0f, 0.15f, 0f), new Vector3(1.0f, 0.3f, 2.0f), mats.bed);
        Box(bed, "Pillow", new Vector3(0f, 0.36f, 0.7f), new Vector3(0.6f, 0.12f, 0.4f), mats.mask);
        bed.AddComponent<SleepSpot>();
        }
        else
        {
            Object.DestroyImmediate(building);
            // the floors of the real building are wood for Ali's footsteps
            foreach (Transform t in built.root.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Floor_") || t.name == "Porch_Deck") SetTag(t.gameObject, "Wood");
            // sleep in the cot in the storeroom
            if (built.bedPoint != null) built.bedPoint.gameObject.AddComponent<SleepSpot>();
        }

        // ---- shelf spots. Owned ones put their shelf up on Start, the rest wait in the ledger.
        // kept out of Environment on purpose: shelves cut themselves out of the navmesh at runtime,
        // so one bought in the middle of a day still blocks the customers properly
        GameObject spotRoot = new GameObject("ShelfSpots");
        if (world)
        {
            // the doorway to the storeroom is in the middle of the back wall, so one shelf each side of it
            MakeSpot(spotRoot, "Back wall, left", new Vector3(-3.6f, 0f, 5.6f), Quaternion.identity, true);
            MakeSpot(spotRoot, "Back wall, right", new Vector3(3.6f, 0f, 5.6f), Quaternion.identity, true);
            MakeSpot(spotRoot, "Left wall, front", new Vector3(-5.6f, 0f, 0.5f), Quaternion.Euler(0f, -90f, 0f), false);
            MakeSpot(spotRoot, "Left wall, back", new Vector3(-5.6f, 0f, 2.5f), Quaternion.Euler(0f, -90f, 0f), false);
            MakeSpot(spotRoot, "Right wall, back", new Vector3(5.6f, 0f, 3.75f), Quaternion.Euler(0f, 90f, 0f), false);

            if (ShopContentBuilder.LedgerBookPrefab != null && built.deskTop != null)
            {
                GameObject book = (GameObject)PrefabUtility.InstantiatePrefab(ShopContentBuilder.LedgerBookPrefab);
                book.transform.SetParent(built.root.transform, false);
                book.transform.position = built.deskTop.position + Vector3.up * 0.025f;
                book.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // pages towards the doorway
            }

            // the OPEN / CLOSED board hangs from the head of the front door, in the middle of the wall
            if (ShopContentBuilder.ShopSignPrefab != null)
            {
                GameObject sign = (GameObject)PrefabUtility.InstantiatePrefab(ShopContentBuilder.ShopSignPrefab);
                sign.transform.SetParent(built.root.transform, false);
                sign.transform.position = ShopSignSpot;

                // the board hangs 1.98 m over the threshold, just under the customers' 2 m. Left in the bake it can
                // close the doorway and they stop on the porch
                NavMeshModifier keepOut = sign.AddComponent<NavMeshModifier>();
                keepOut.ignoreFromBuild = true;
            }
        }
        else
        {
            MakeSpot(spotRoot, "Back wall, left", new Vector3(-3.5f, 0f, 5.6f), Quaternion.identity, true);
            MakeSpot(spotRoot, "Back wall, middle", new Vector3(0f, 0f, 5.6f), Quaternion.identity, true);
            MakeSpot(spotRoot, "Back wall, right", new Vector3(3.5f, 0f, 5.6f), Quaternion.identity, false);
            MakeSpot(spotRoot, "Left wall, front", new Vector3(-5.6f, 0f, 0.5f), Quaternion.Euler(0f, -90f, 0f), false);
            MakeSpot(spotRoot, "Left wall, back", new Vector3(-5.6f, 0f, 2.5f), Quaternion.Euler(0f, -90f, 0f), false);
            BuildStoreroom(env, mats);
        }

        // counter on the right, the line forms along the room towards the door
        GameObject checkoutGo = Place(checkoutPrefab, env.transform, new Vector3(4.3f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f));

        // ---- points ----
        GameObject points = new GameObject("Points");
        Transform spawn = MakePoint(points.transform, "CustomerSpawn", new Vector3(0f, 0f, -12f));
        Transform entrance = MakePoint(points.transform, "ShopEntrance", new Vector3(0f, 0f, -2.2f));

        // ---- managers ----
        GameObject dayGo = new GameObject("DayManager");
        DayManager dayManager = dayGo.AddComponent<DayManager>();
        SetRef(dayManager, "settings", daySettings);

        GameObject managerGo = new GameObject("ShopManager");
        ShopManager manager = managerGo.AddComponent<ShopManager>();
        SetRef(manager, "settings", settings);
        SetRef(manager, "checkout", checkoutGo.GetComponent<CheckoutCounter>());

        GameObject spawnerGo = new GameObject("CustomerSpawner");
        CustomerSpawner spawner = spawnerGo.AddComponent<CustomerSpawner>();
        SetRef(spawner, "customerPrefab", customerPrefab.GetComponent<Customer>());
        SetRefArray(spawner, "customerTypes", types.ToArray());
        SetRef(spawner, "spawnPoint", spawn);
        SetRef(spawner, "entrancePoint", entrance);
        SetRef(spawner, "exitPoint", spawn);

        // ---- stuff lying around outside ----
        GameObject pickups = new GameObject("Pickups");
        Vector2[] spots =
        {
            new Vector2(-3f, -7f), new Vector2(-5f, -9f), new Vector2(-6.5f, -12f), new Vector2(-2.5f, -11f),
            new Vector2(-4f, -13.5f), new Vector2(3f, -7f), new Vector2(5f, -9f), new Vector2(6.5f, -12f),
            new Vector2(2.5f, -11f), new Vector2(4f, -13.5f), new Vector2(-1.8f, -15f), new Vector2(1.8f, -15f),
        };
        // what got dragged back from the night: mostly filthy or dirty. Three dirty jars on purpose,
        // so the stacking on an upgraded shelf can be tried straight away. Product index into the
        // list above, then the condition grade (0 Filthy, 1 Dirty, 2 Clean, 3 Pristine)
        int[,] loot =
        {
            { 0, 1 }, { 0, 1 }, { 0, 1 },   // Old Jar, dirty x3
            { 1, 0 }, { 1, 0 },             // Rusty Can, filthy x2
            { 2, 2 },                       // Bandages, clean
            { 3, 1 },                       // Snake Venom, dirty
            { 4, 0 }, { 4, 0 },             // Pistol Ammo, filthy x2
            { 5, 1 },                       // Amethyst, dirty
            { 6, 0 },                       // King's Mirror, filthy (a legendary nobody cleaned)
            { 0, 3 },                       // one pristine jar, does not stack with the dirty ones
        };

        for (int i = 0; i < spots.Length && i < loot.GetLength(0); i++)
        {
            ProductSO product = products[loot[i, 0]];
            GameObject go = new GameObject(product.DisplayName);
            go.transform.SetParent(pickups.transform, false);
            go.transform.position = new Vector3(spots[i].x, 0f, spots[i].y);
            go.transform.rotation = Quaternion.Euler(0f, i * 37f, 0f);

            PickupItem pickup = go.AddComponent<PickupItem>();
            SetRef(pickup, "product", product);
            SetRef(pickup, "condition", ShopContentBuilder.Condition(loot[i, 1]));
            pickup.BuildVisual();
        }

        // ---- the cup game, outside next to the door. The dealer has his back to the shop wall and
        // the player plays facing the shop. Off to the left so the way in stays clear for the customers ----
        CupGameTable cupGame = CupGameBuilder.Build(env.transform, new Vector3(-4.2f, 0f, -5.5f), Quaternion.identity);

        // ---- player, outside facing the door ----
        Place(playerPrefab, null, new Vector3(0f, 1f, -8f), Quaternion.identity);

        BuildUi(hudPrefab, hudFont, hudTextMaterial, cupGame);

        // ---- mini-games ----
        MinigameBuilder.FillLoot(products, new[] { 3f, 3f, 2f, 1.2f, 2f, 0.8f, 0.25f });
        if (MinigameBuilder.BenchPrefab != null)
        {
            // the workbench lives in the storeroom, against its left wall
            if (world) Place(MinigameBuilder.BenchPrefab, env.transform, new Vector3(-5.45f, 0f, 8.2f), Quaternion.Euler(0f, -90f, 0f));
            else Place(MinigameBuilder.BenchPrefab, env.transform, new Vector3(-7.55f, 0f, 5.55f), Quaternion.identity);
        }
        if (MinigameBuilder.DeskPrefab != null)
            Place(MinigameBuilder.DeskPrefab, env.transform, new Vector3(5.25f, 0f, -2.7f), Quaternion.Euler(0f, 90f, 0f)); // front (-Z) faces into the room
        if (MinigameBuilder.LockboxPrefab != null)
        {
            Place(MinigameBuilder.LockboxPrefab, null, new Vector3(-0.9f, 0f, -10.6f), Quaternion.Euler(0f, 180f, 0f));
            Place(MinigameBuilder.LockboxPrefab, null, new Vector3(1.4f, 0f, -13.4f), Quaternion.Euler(0f, 160f, 0f));
        }
        if (MinigameBuilder.ScreensPrefab != null)
            PrefabUtility.InstantiatePrefab(MinigameBuilder.ScreensPrefab);

        // ---- the ledger: full screen book, opened from the LedgerBook in the storeroom ----
        if (ShopContentBuilder.LedgerPrefab != null)
            PrefabUtility.InstantiatePrefab(ShopContentBuilder.LedgerPrefab);

        if (world)
        {
            ShopWorldBuilder.AddSystems(sun, built.windows);

            // the test scene storms from the first second, so the rain, lightning and thunder show without waiting
            // for a rainy night. Untick Always Storm on World > Weather to get the game's random weather back
            Weather weather = Object.FindFirstObjectByType<Weather>();
            if (weather != null) SetBool(weather, "alwaysStorm", true);
            ShopWorldBuilder.SaveBuildingPrefab(built.root);
        }

        // ---- navmesh ----
        NavMeshSurface surface = env.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.RenderMeshes;
        surface.BuildNavMesh();
        if (surface.navMeshData != null)
            AssetDatabase.CreateAsset(surface.navMeshData, NavMeshDir + "/NavMesh-Environment.asset");
        else
            Debug.LogWarning("NavMesh bake failed, bake it by hand on the Environment object");

        EditorSceneManager.SaveScene(scene, ScenePath);
    }

    private static ShelfSpot MakeSpot(GameObject root, string label, Vector3 position, Quaternion rotation, bool owned)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(ShopContentBuilder.ShelfSpotPrefab);
        go.name = "Spot - " + label;
        go.transform.SetParent(root.transform, false);
        go.transform.SetPositionAndRotation(position, rotation);

        ShelfSpot spot = go.GetComponent<ShelfSpot>();
        SetString(spot, "label", label);
        SetBool(spot, "ownedAtStart", owned);
        return spot;
    }

    // a small back room off the left wall: crates, a lamp, and the desk with the ledger on it
    private static void BuildStoreroom(GameObject env, Materials mats)
    {
        GameObject room = new GameObject("Storeroom");
        room.transform.SetParent(env.transform, false);

        Box(room, "Floor", new Vector3(-7.9f, 0.01f, 4.3f), new Vector3(3.8f, 0.02f, 3.4f), mats.floor, "Wood");
        Box(room, "WallBack", new Vector3(-7.9f, 1.5f, 6f), new Vector3(4f, 3f, 0.2f), mats.wall);
        Box(room, "WallFront", new Vector3(-7.9f, 1.5f, 2.6f), new Vector3(4f, 3f, 0.2f), mats.wall);
        Box(room, "WallFar", new Vector3(-9.9f, 1.5f, 4.3f), new Vector3(0.2f, 3f, 3.6f), mats.wall);
        Box(room, "Roof", new Vector3(-7.9f, 3.1f, 4.3f), new Vector3(4.2f, 0.2f, 3.8f), mats.wall);

        // crates stacked in the corners, so it reads as a storeroom
        Box(room, "Crate", new Vector3(-9.4f, 0.3f, 5.5f), new Vector3(0.6f, 0.6f, 0.6f), mats.darkWood);
        Box(room, "Crate", new Vector3(-8.75f, 0.25f, 5.55f), new Vector3(0.5f, 0.5f, 0.5f), mats.darkWood);
        Box(room, "Crate", new Vector3(-9.4f, 0.8f, 5.45f), new Vector3(0.45f, 0.4f, 0.45f), mats.darkWood);
        Box(room, "Crate", new Vector3(-9.35f, 0.3f, 3.1f), new Vector3(0.6f, 0.6f, 0.6f), mats.darkWood);

        // the desk against the far wall, the player walks up to it from the doorway
        GameObject desk = new GameObject("Desk");
        desk.transform.SetParent(room.transform, false);
        desk.transform.localPosition = new Vector3(-9.3f, 0f, 4.3f);
        Box(desk, "Top", new Vector3(0f, 0.78f, 0f), new Vector3(0.75f, 0.05f, 1.4f), mats.darkWood);
        foreach (float x in new[] { -0.3f, 0.3f })
            foreach (float z in new[] { -0.62f, 0.62f })
                Box(desk, "Leg", new Vector3(x, 0.38f, z), new Vector3(0.05f, 0.76f, 0.05f), mats.darkWood);

        if (ShopContentBuilder.LedgerBookPrefab != null)
        {
            GameObject book = (GameObject)PrefabUtility.InstantiatePrefab(ShopContentBuilder.LedgerBookPrefab);
            book.transform.SetParent(desk.transform, false);
            book.transform.localPosition = new Vector3(0.02f, 0.805f, 0f);
            book.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); // pages face the doorway
        }

        GameObject lamp = new GameObject("StoreroomLight");
        lamp.transform.SetParent(room.transform, false);
        lamp.transform.localPosition = new Vector3(-8.2f, 2.7f, 4.3f);
        Light light = lamp.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 6f;
        light.intensity = 2.2f;
        light.color = new Color(1f, 0.86f, 0.68f);
        light.shadows = LightShadows.None;

        GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bulb.name = "Bulb";
        bulb.transform.SetParent(lamp.transform, false);
        bulb.transform.localScale = Vector3.one * 0.22f;
        StripCollider(bulb);
        bulb.GetComponent<Renderer>().sharedMaterial = mats.lamp;
    }

    private static void BuildUi(GameObject hudPrefab, TMP_FontAsset hudFont, Material hudTextMaterial, CupGameTable cupGame)
    {
        GameObject canvasGo = new GameObject("ShopUI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.layer = LayerMask.NameToLayer("UI");
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject cross = new GameObject("Crosshair", typeof(RectTransform), typeof(Image));
        cross.transform.SetParent(canvasGo.transform, false);
        Anchor(cross.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f));
        cross.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.8f);
        cross.GetComponent<Image>().raycastTarget = false;

        GameObject panel = new GameObject("PromptPanel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvasGo.transform, false);
        Anchor(panel.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(760f, 100f));
        panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);
        panel.GetComponent<Image>().raycastTarget = false;

        TextMeshProUGUI prompt = MakeUiText(panel.transform, "PromptText", 30f, TextAlignmentOptions.Center);
        ShopType(prompt, false);
        prompt.rectTransform.anchorMin = Vector2.zero;
        prompt.rectTransform.anchorMax = Vector2.one;
        prompt.rectTransform.offsetMin = new Vector2(16f, 8f);
        prompt.rectTransform.offsetMax = new Vector2(-16f, -8f);

        // what fades out while a station (bench, appraisal desk, lockbox) has the screen
        List<Object> walkingHud = new List<Object>();

        // day / time clock top-left, money right under it
        if (hudPrefab != null)
        {
            GameObject hudGo = (GameObject)PrefabUtility.InstantiatePrefab(hudPrefab);
            hudGo.transform.SetParent(canvasGo.transform, false);
            hudGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(24f, -24f);
            walkingHud.Add(hudGo);
        }

        // money sits under the plank, to the right of the medallion
        TextMeshProUGUI money = MakeUiText(canvasGo.transform, "MoneyText", 34f, TextAlignmentOptions.TopLeft);
        ShopType(money, true);
        Anchor(money.rectTransform, new Vector2(0f, 1f), new Vector2(182f, -190f), new Vector2(400f, 56f));
        if (hudFont != null) money.font = hudFont;
        if (hudTextMaterial != null) money.fontSharedMaterial = hudTextMaterial;
        money.color = new Color(0.93f, 0.82f, 0.60f);
        money.textWrappingMode = TextWrappingModes.NoWrap;

        TextMeshProUGUI carry = MakeUiText(canvasGo.transform, "CarryText", 26f, TextAlignmentOptions.BottomRight);
        ShopType(carry, false);
        Anchor(carry.rectTransform, new Vector2(1f, 0f), new Vector2(-24f, 24f), new Vector2(800f, 80f));
        walkingHud.Add(money.gameObject);
        walkingHud.Add(carry.gameObject);

        InteractionPromptUI promptUi = canvasGo.AddComponent<InteractionPromptUI>();
        SetRef(promptUi, "panel", panel);
        SetRef(promptUi, "promptText", prompt);

        // a ring around the crosshair that fills while you hold E on dirt
        Sprite ringSprite = ShopWorldBuilder.Sprite("hold_ring");
        if (ringSprite != null)
        {
            Image ringBack = new GameObject("HoldRingBack", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            ringBack.transform.SetParent(canvasGo.transform, false);
            Anchor(ringBack.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54f, 54f));
            ringBack.sprite = ringSprite;
            ringBack.color = new Color(1f, 1f, 1f, 0.18f);
            ringBack.raycastTarget = false;

            Image ring = new GameObject("HoldRing", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            ring.transform.SetParent(canvasGo.transform, false);
            Anchor(ring.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54f, 54f));
            ring.sprite = ringSprite;
            ring.type = Image.Type.Filled;
            ring.fillMethod = Image.FillMethod.Radial360;
            ring.fillOrigin = (int)Image.Origin360.Top;
            ring.fillClockwise = true;
            ring.color = new Color(0.95f, 0.85f, 0.6f, 0.95f);
            ring.raycastTarget = false;
            ring.gameObject.SetActive(false);
            ringBack.gameObject.SetActive(false);
            SetRef(promptUi, "holdRing", ring);
            SetRef(promptUi, "holdRingBack", ringBack);
        }

        ShopHUD hud = canvasGo.AddComponent<ShopHUD>();
        SetRef(hud, "moneyText", money);
        SetRef(hud, "carryText", carry);

        // the shop's name in the village: five stars under the money, the title next to them
        Sprite starFull = ShopWorldBuilder.Sprite("star_gilt_full");
        Sprite starEmpty = ShopWorldBuilder.Sprite("star_gilt_empty");
        if (starFull != null)
        {
            Image[] fills = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                Image back = new GameObject("Star" + i, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                back.transform.SetParent(canvasGo.transform, false);
                Anchor(back.rectTransform, new Vector2(0f, 1f), new Vector2(184f + i * 34f, -246f), new Vector2(30f, 30f));
                back.sprite = starEmpty;
                back.raycastTarget = false;

                Image fill = new GameObject("Fill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                fill.transform.SetParent(back.transform, false);
                fill.rectTransform.anchorMin = Vector2.zero;
                fill.rectTransform.anchorMax = Vector2.one;
                fill.rectTransform.offsetMin = Vector2.zero;
                fill.rectTransform.offsetMax = Vector2.zero;
                fill.sprite = starFull;
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = (int)Image.OriginHorizontal.Left;
                fill.raycastTarget = false;
                fills[i] = fill;
                walkingHud.Add(back.gameObject);
            }
            SetRefArray(hud, "starFills", fills);

            TextMeshProUGUI title = MakeUiText(canvasGo.transform, "ReputationTitle", 22f, TextAlignmentOptions.MidlineLeft);
            ShopType(title, true);
            Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(184f + 5 * 34f + 10f, -246f), new Vector2(360f, 34f));
            title.color = new Color(0.86f, 0.76f, 0.56f);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            SetRef(hud, "reputationTitle", title);
            walkingHud.Add(title.gameObject);
        }

        TextMeshProUGUI notice = MakeUiText(canvasGo.transform, "NoticeText", 28f, TextAlignmentOptions.Top);
        ShopType(notice, true);
        Anchor(notice.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -146f), new Vector2(1100f, 50f));
        notice.textWrappingMode = TextWrappingModes.NoWrap;
        SetRef(hud, "noticeText", notice);

        TextMeshProUGUI state = MakeUiText(canvasGo.transform, "ShopStateText", 30f, TextAlignmentOptions.TopRight);
        ShopType(state, true);
        Anchor(state.rectTransform, new Vector2(1f, 1f), new Vector2(-32f, -44f), new Vector2(400f, 50f));
        if (hudFont != null) state.font = hudFont;
        if (hudTextMaterial != null) state.fontSharedMaterial = hudTextMaterial;
        state.color = new Color(0.93f, 0.82f, 0.60f);
        state.textWrappingMode = TextWrappingModes.NoWrap;
        SetRef(hud, "shopStateText", state);
        walkingHud.Add(state.gameObject);

        TextMeshProUGUI sale = MakeUiText(canvasGo.transform, "SaleText", 34f, TextAlignmentOptions.Top);
        ShopType(sale, true);
        Anchor(sale.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(800f, 60f));
        sale.color = new Color(0.55f, 1f, 0.55f);
        SetRef(hud, "saleText", sale);

        TextMeshProUGUI hint = MakeUiText(canvasGo.transform, "ControlsHint", 18f, TextAlignmentOptions.Top);
        ShopType(hint, false);
        Anchor(hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(1100f, 40f));
        hint.color = new Color(1f, 1f, 1f, 0.5f);
        hint.text = "WASD move   |   Mouse look   |   E interact (hold E to clean)   |   Shift run   |   C crouch";
        walkingHud.Add(hint.gameObject);
        SetRefArray(hud, "hideAtStations", walkingHud.ToArray());

        BuildDaySummary(canvasGo);

        // the dealer's lines, the round result and the pick hint. Hidden until the player starts a round
        if (cupGame != null) CupGameBuilder.BuildUi(canvasGo.transform, cupGame, hudFont, hudTextMaterial);

        BuildTestNotice(canvasGo.transform, cupGame);
    }

    // the closing card: a page of the shop's books laid over the screen when the shop shuts for the night
    private static void BuildDaySummary(GameObject canvasGo)
    {
        Sprite paper = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Osama/Art/Minigames/UI/ui_card.png");
        GameObject cardGo = new GameObject("DaySummary", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        cardGo.transform.SetParent(canvasGo.transform, false);
        Anchor((RectTransform)cardGo.transform, new Vector2(1f, 0.5f), new Vector2(-48f, 40f), new Vector2(660f, 520f));
        Image img = cardGo.GetComponent<Image>();
        img.sprite = paper;
        img.type = paper != null ? Image.Type.Sliced : Image.Type.Simple;
        img.color = paper != null ? Color.white : new Color(0.9f, 0.86f, 0.75f);
        img.raycastTarget = false;
        CanvasGroup group = cardGo.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        Color ink = new Color(0.25f, 0.18f, 0.12f);
        TextMeshProUGUI title = MakeUiText(cardGo.transform, "Title", 30f, TextAlignmentOptions.Top);
        ShopType(title, true);
        title.enableAutoSizing = true;
        title.fontSizeMin = 16f;
        title.fontSizeMax = title.fontSize;
        title.color = new Color(0.55f, 0.16f, 0.1f);
        title.rectTransform.anchorMin = new Vector2(0f, 1f);
        title.rectTransform.anchorMax = new Vector2(1f, 1f);
        title.rectTransform.pivot = new Vector2(0.5f, 1f);
        title.rectTransform.anchoredPosition = new Vector2(0f, -38f);
        title.rectTransform.sizeDelta = new Vector2(-96f, 56f);
        title.textWrappingMode = TextWrappingModes.NoWrap;

        TextMeshProUGUI body = MakeUiText(cardGo.transform, "Body", 25f, TextAlignmentOptions.TopLeft);
        ShopType(body, false);
        body.color = ink;
        body.lineSpacing = 12f;
        body.rectTransform.anchorMin = new Vector2(0f, 0f);
        body.rectTransform.anchorMax = new Vector2(1f, 1f);
        body.rectTransform.offsetMin = new Vector2(52f, 86f);
        body.rectTransform.offsetMax = new Vector2(-46f, -104f);
        body.textWrappingMode = TextWrappingModes.NoWrap;
        body.enableAutoSizing = true;
        body.fontSizeMin = 16f;
        body.fontSizeMax = body.fontSize;

        TextMeshProUGUI footer = MakeUiText(cardGo.transform, "Footer", 22f, TextAlignmentOptions.Bottom);
        footer.font = ShopFonts.Italic != null ? ShopFonts.Italic : footer.font;
        footer.color = new Color(0.42f, 0.33f, 0.24f);
        footer.rectTransform.anchorMin = new Vector2(0f, 0f);
        footer.rectTransform.anchorMax = new Vector2(1f, 0f);
        footer.rectTransform.pivot = new Vector2(0.5f, 0f);
        footer.rectTransform.anchoredPosition = new Vector2(0f, 40f);
        footer.rectTransform.sizeDelta = new Vector2(-80f, 40f);

        DaySummary summary = canvasGo.AddComponent<DaySummary>();
        SetRef(summary, "card", group);
        SetRef(summary, "title", title);
        SetRef(summary, "body", body);
        SetRef(summary, "footer", footer);
        SetRef(summary, "openSound", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Osama/Audio/Ledger/ledger_open.wav"));
    }

    // the red "this is only a test" line, it flashes when the player sits down at the cup table.
    // Its own object so switching it off takes nothing else with it
    private static void BuildTestNotice(Transform canvas, CupGameTable cupGame)
    {
        GameObject notice = new GameObject("TestNotice", typeof(RectTransform));
        notice.transform.SetParent(canvas, false);
        Anchor((RectTransform)notice.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100f, 100f));

        // sits in the upper half so the cups stay visible under it
        TextMeshProUGUI text = MakeUiText(notice.transform, "NoticeText", 46f, TextAlignmentOptions.Center);
        Anchor(text.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(1500f, 320f));
        text.color = new Color(0.9f, 0.12f, 0.12f);
        text.fontStyle = FontStyles.Bold;

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(NoticeFontPath);
        if (font != null) text.font = font;

        TestNoticeUI ui = notice.AddComponent<TestNoticeUI>();
        SetRef(ui, "text", text);
        SetRef(ui, "table", cupGame);

        // without an arabic font the atlas has no letters to show, so say it in english instead
        SetString(ui, "message", font != null
            ? "هذا فقط تجريبي، ما راح تكون كذا في اللعبة"
            : "This is only a test, the game will not look like this");
        SetBool(ui, "rightToLeft", font != null);
    }

    // ---------------------------------------------------------------- helpers

    private static GameObject Box(GameObject parent, string name, Vector3 localPos, Vector3 size, Material mat, string tag = null)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!string.IsNullOrEmpty(tag)) SetTag(go, tag);
        return go;
    }

    private static void Tree(GameObject parent, Vector3 position, float scale, Materials mats)
    {
        GameObject tree = new GameObject("Tree");
        tree.transform.SetParent(parent.transform, false);
        tree.transform.localPosition = position;
        tree.transform.localScale = Vector3.one * scale;

        GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        trunk.name = "Trunk";
        trunk.transform.SetParent(tree.transform, false);
        trunk.transform.localPosition = new Vector3(0f, 1.5f, 0f);
        trunk.transform.localScale = new Vector3(0.4f, 1.5f, 0.4f);
        trunk.GetComponent<Renderer>().sharedMaterial = mats.wood;

        GameObject crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        crown.name = "Crown";
        crown.transform.SetParent(tree.transform, false);
        crown.transform.localPosition = new Vector3(0f, 3.7f, 0f);
        crown.transform.localScale = new Vector3(2.8f, 2.6f, 2.8f);
        StripCollider(crown);
        crown.GetComponent<Renderer>().sharedMaterial = mats.leaves;
    }

    private static void SetTag(GameObject go, string tag)
    {
        // Movement.cs picks footstep sounds by tag, skip quietly if the project doesn't have it
        foreach (string t in UnityEditorInternal.InternalEditorUtility.tags)
        {
            if (t != tag) continue;
            go.tag = tag;
            return;
        }
    }

    private static void StripCollider(GameObject go)
    {
        Collider col = go.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
    }

    private static Transform MakePoint(Transform parent, string name, Vector3 position)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        return go.transform;
    }

    private static GameObject Place(GameObject prefab, Transform parent, Vector3 position, Quaternion rotation)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        if (parent != null) go.transform.SetParent(parent, true);
        go.transform.SetPositionAndRotation(position, rotation);
        return go;
    }

    private static GameObject SavePrefab(GameObject temp, string path)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, path);
        Object.DestroyImmediate(temp);
        return prefab;
    }


    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string name = Path.GetFileName(path);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    private static string SafeName(string name)
    {
        char[] chars = name.ToCharArray();
        string result = "";
        foreach (char c in chars)
            if (char.IsLetterOrDigit(c)) result += c;
        return result;
    }

    private static TextMeshPro MakeWorldText(Transform parent, string name, Vector3 localPos, Vector2 size, float fontSize)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;

        TextMeshPro text = go.AddComponent<TextMeshPro>();
        text.rectTransform.sizeDelta = size;
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.black;
        text.text = "";
        return text;
    }

    // the shop's own type (IM Fell) on the shop HUD, so it matches the ledger, the mini-games and the price cards
    private static void ShopType(TextMeshProUGUI text, bool header)
    {
        TMP_FontAsset font = header ? ShopFonts.Header : ShopFonts.Body;
        if (font == null) return;
        text.font = font;
        text.fontSize *= header ? ShopFonts.HeaderScale : ShopFonts.BodyScale;
    }

    private static TextMeshProUGUI MakeUiText(Transform parent, string name, float fontSize, TextAlignmentOptions alignment)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.text = "";
        text.raycastTarget = false;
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

    private static void SetRef(Object target, string field, Object value)
    {
        SerializedObject so = new SerializedObject(target);
        SetProp(so, field, value);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetString(Object target, string field, string value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty prop = so.FindProperty(field);
        if (prop == null)
        {
            Debug.LogWarning("No field " + field + " on " + target.GetType().Name);
            return;
        }

        prop.stringValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetBool(Object target, string field, bool value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty prop = so.FindProperty(field);
        if (prop == null)
        {
            Debug.LogWarning("No field " + field + " on " + target.GetType().Name);
            return;
        }

        prop.boolValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetProp(SerializedObject so, string field, Object value)
    {
        SerializedProperty prop = so.FindProperty(field);
        if (prop == null)
        {
            Debug.LogWarning("No field " + field + " on " + so.targetObject.GetType().Name);
            return;
        }
        prop.objectReferenceValue = value;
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
