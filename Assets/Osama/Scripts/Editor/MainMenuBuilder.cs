using System.Linq;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Builds the main menu scene: Tools > Menu > Build Main Menu.
// The scene is the front of the shop on a stormy night, built only for the menu (Models/Menu/Set): the wall, the
// door with its CLOSED board, a lantern on a chain, the shop's name in gilded letters and the Appraiser mask in a
// glazed case. The menu's words are on the wall itself, and each cloth is pulled out of an open joint in the boards.
// The scene is made new every time. The materials are only made once, so what you tune on them stays
public static class MainMenuBuilder
{
    private const string Root = "Assets/Osama";
    public const string ScenePath = Root + "/Scenes/MainMenu.unity";
    private const string MatDir = Root + "/Materials/Menu";
    private const string SetDir = Root + "/Models/Menu/Set";
    private const string SetTex = SetDir + "/textures/";
    private const string MaskDir = Root + "/Models/Menu";
    private const string FurnishDir = Root + "/Models/Furnish";
    // the game's models are exported from Blender facing the other way
    private static readonly Quaternion ModelFix = Quaternion.Euler(0f, 180f, 0f);
    private const string AudioDir = Root + "/Audio";

    private static readonly Color Bone = new Color(0.93f, 0.87f, 0.74f, 1f);

    // where things stand. the wall's face is z = 0 and looks at -z, the camera stands out in the yard.
    // the set's models were made for these places, so they only move together with the models
    private static readonly Vector3 CameraAt = new Vector3(0f, 1.5f, -6f);
    private const float CameraTilt = 3.8f;       // looking a little down, to see the wet deck
    private const float CameraFov = 25.2f;
    private static readonly Vector3 Hinge = new Vector3(0.283f, 0.005f, 0.03f);
    private const float DoorWide = 0.914f;
    private const float DoorMiddle = 0.74f;      // of the opening
    private const float CurtainHalf = 0.8f;      // from there out to where each half of the curtain is fixed
    private static readonly Vector3 Nail = new Vector3(DoorWide * 0.5f, 1.955f, -0.003f);     // in the door's top rail, measured from the hinge
    private static readonly Vector3 Flame = new Vector3(1.45f, 2f, -0.75f);
    private const float Chain = 0.8f;            // from the flame up to the hook
    private static readonly Vector3 MaskAt = new Vector3(1.75f, 1.515f, -0.0175f);
    private const float MaskSize = 1.1f;
    // the case is drawn where it was first made, right of the door. it hangs inside, in the middle of the back wall, a bit bigger
    private static readonly Vector3 PrizeAt = new Vector3(0.74f, 1.5f, 3.3f - 0.0175f);
    private const float PrizeSize = 1.3f;
    private const float BaseBoard = 0.18f;       // the siding starts above this
    private const float BoardTall = 0.15f;       // and every board shows this much
    // the words are on the wall: one canvas pixel is this many metres, the canvas's middle is here
    private const float Pixel = 0.0025f;
    private static readonly Vector3 WordsAt = new Vector3(0f, 1f, -0.035f);
    private const float WordsLeft = -1.66f;      // metres: where the words start

    // the three options: word, cloth material, the joint in the wall it comes out of, and how that cloth behaves
    private struct Cloth
    {
        public string word;
        public string material;
        public float jointX;        // metres: where the open joint is
        public int board;           // which board the word is written on, counted up from the base board
        public float gravity, slack, creases, stiffness, held, draught, pullTime, backTime;
        public int threads, seed;
        public Vector2 threadLength;
    }

    private static readonly Cloth[] Options =
    {
        // oxblood velvet: heavy, slow, a long confident pull
        new Cloth { word = "PLAY", material = "Fabric_Play", jointX = -1.03f, board = 6, gravity = 1500f, slack = 1.03f, creases = 9f, stiffness = 0.35f, held = 0.5f,
                    draught = 0.35f, pullTime = 0.75f, backTime = 0.5f, threads = 9, seed = 1, threadLength = new Vector2(14f, 80f) },
        // bottle green baize: felted and springy, short threads
        new Cloth { word = "SETTINGS", material = "Fabric_Settings", jointX = -0.53f, board = 4, gravity = 1700f, slack = 1.025f, creases = 5f, stiffness = 0.55f, held = 0.55f,
                    draught = 0.3f, pullTime = 0.65f, backTime = 0.45f, threads = 7, seed = 2, threadLength = new Vector2(10f, 55f) },
        // black mourning crepe: limp, droops low, long threads
        new Cloth { word = "QUIT", material = "Fabric_Quit", jointX = -0.98f, board = 2, gravity = 1300f, slack = 1.04f, creases = 11f, stiffness = 0.2f, held = 0.4f,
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
        Pictures();

        Material rainMat = LoadOrCreate(MatDir + "/MenuRain.mat", "Osama/Menu/Rain", m => { });
        Material labelMat = MakeLabelMaterial(font);
        Material[] clothMats =
        {
            LoadOrCreate(MatDir + "/Fabric_Play.mat", "Osama/Menu/Fabric", Velvet),
            LoadOrCreate(MatDir + "/Fabric_Settings.mat", "Osama/Menu/Fabric", Baize),
            LoadOrCreate(MatDir + "/Fabric_Quit.mat", "Osama/Menu/Fabric", Crepe),
        };
        VolumeProfile look = Look();
        AssetDatabase.SaveAssets();

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---------- the night: almost no light of its own, a thin wet haze
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.012f, 0.016f, 0.024f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.018f;
        RenderSettings.fogColor = new Color(0.010f, 0.014f, 0.022f);

        // ---------- camera and input
        GameObject camGo = new GameObject("MenuCamera", typeof(Camera), typeof(AudioListener));
        camGo.tag = "MainCamera";
        Camera cam = camGo.GetComponent<Camera>();
        cam.orthographic = false;
        cam.fieldOfView = CameraFov;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.006f, 0.008f, 0.012f);
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 40f;
        cam.allowHDR = true;
        camGo.transform.SetPositionAndRotation(CameraAt, Quaternion.Euler(CameraTilt, 0f, 0f));
        UniversalAdditionalCameraData camData = camGo.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;
        camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        camData.antialiasingQuality = AntialiasingQuality.High;
        camData.dithering = true;

        // the film look: the lantern blooms, the corners fall away, a little grain
        GameObject lookGo = new GameObject("Look", typeof(Volume));
        Volume volume = lookGo.GetComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = look;

        GameObject eventsGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        eventsGo.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();

        // ---------- the shop, the storm, the words
        Storm storm = MakeStorm();
        ShopFront front = MakeShop(cam, storm);
        MainMenu menu = MakeWords(cam, font, labelMat, rainMat, clothMats);
        SetRef(menu, "shopFront", front);
        Reflections(front.gameObject);

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("Main menu built: " + ScenePath);
    }

    // ---------------------------------------------------------------- the storm

    private static Storm MakeStorm()
    {
        GameObject go = new GameObject("Storm", typeof(Storm));
        Storm storm = go.GetComponent<Storm>();

        // one cold light does two jobs: a faint glow of the night sky, and the lightning.
        // it comes low from the left, so everything that stands off the wall throws a long shadow in the flash
        GameObject lightGo = new GameObject("Lightning", typeof(Light));
        lightGo.transform.SetParent(go.transform, false);
        lightGo.transform.rotation = Quaternion.LookRotation(new Vector3(0.8f, -0.45f, 0.6f));
        Light flash = lightGo.GetComponent<Light>();
        flash.type = LightType.Directional;
        flash.color = new Color(0.72f, 0.82f, 1f);
        flash.intensity = 0.07f;
        flash.shadows = LightShadows.Soft;

        Loop(go, Clip("World/rain_outside"), 0.55f, true);
        Loop(go, Clip("World/rain_roof"), 0.28f, true);
        AudioSource thunder = go.AddComponent<AudioSource>();
        thunder.playOnAwake = false;
        thunder.volume = 0.55f;

        SetRef(storm, "flashLight", flash);
        SetRef(storm, "thunder", thunder);
        SetRefArray(storm, "thunderClips", new Object[] { Clip("World/thunder_far"), Clip("World/thunder_far_1"), Clip("World/thunder_mid"), Clip("World/thunder_near") });
        return storm;
    }

    // ---------------------------------------------------------------- the shop front

    private static ShopFront MakeShop(Camera cam, Storm storm)
    {
        GameObject shop = new GameObject("Shop front");

        // ---------- every material the set wears, by the name its part has in the model
        Material velvet = Lit("Menu_Velvet", "MenuVelvet", false, m => m.SetFloat("_Cull", (float)CullMode.Off));
        Material darkWood = Lit("Menu_DarkWood", "MenuDarkWood", false);
        Material brass = Lit("Menu_Brass", "MenuBrass", false);
        Material glass = Lit("Menu_Glass", "MenuGlass", false, Glass);
        Material lampGlass = LoadOrCreate(MatDir + "/Menu_LampGlass.mat", "Universal Render Pipeline/Lit", LampGlass);
        Material iron = LoadOrCreate(MatDir + "/Menu_Iron.mat", "Universal Render Pipeline/Lit", m =>
        {
            m.SetColor("_BaseColor", new Color(0.045f, 0.04f, 0.038f));
            m.SetFloat("_Metallic", 0.85f);
            m.SetFloat("_Smoothness", 0.42f);
        });
        Material blackness = LoadOrCreate(MatDir + "/Menu_Void.mat", "Universal Render Pipeline/Unlit", m => m.SetColor("_BaseColor", Color.black));
        // brighter than white on purpose: the bloom turns it into a glow
        Material fire = LoadOrCreate(MatDir + "/Menu_Flame.mat", "Universal Render Pipeline/Unlit", m => m.SetColor("_BaseColor", new Color(9f, 4.6f, 1.3f)));
        Material deck = Lit("Menu_Deck", "MenuDeck", true);
        Material door = Lit("Menu_Door", "MenuDoor", true);
        Dictionary<string, Material> wear = new Dictionary<string, Material>
        {
            { "Wall", Lit("Menu_Wall", "MenuWall", true) },
            { "Void", blackness },
            { "Trim", Lit("Menu_Paint", "MenuPaint", false) },
            { "Sill", darkWood },
            { "Deck", deck },
            { "Floor", deck },
            { "Door", door },
            { "DoorEdge", door },
            { "Brass", brass },
            { "Iron", iron },
            { "Glass", glass },
            { "LampGlass", lampGlass },
            { "Flame", fire },
            { "DarkWood", darkWood },
            { "Velvet", velvet },
            { "CurtainLeft", velvet },
            { "CurtainRight", velvet },
            { "Plaque", Lit("Menu_Plaque", "MenuPlaque", true) },
            { "Fascia", Lit("Menu_Fascia", "MenuFascia", true) },
            { "SignClosed", Lit("Menu_SignClosed", "MenuSign_Closed", true) },
            { "SignOpen", Lit("Menu_SignOpen", "MenuSign_Open", true) },
            { "Cord", LoadOrCreate(MatDir + "/Menu_Cord.mat", "Universal Render Pipeline/Lit", m =>
                {
                    m.SetColor("_BaseColor", new Color(0.42f, 0.35f, 0.24f));
                    m.SetFloat("_Smoothness", 0.1f);
                }) },
        };

        // ---------- the pieces that never move
        foreach (string piece in new[] { "MenuWall", "MenuTrim", "MenuDeck", "MenuCase", "MenuFascia", "MenuCurtain" })
            Dress(Spawn(SetDir + "/" + piece + ".obj", piece.Substring(4), shop.transform), wear);

        // each half of the curtain gets a handle at its outer edge: squeezed toward it, the half is drawn aside
        Transform[] curtains = new Transform[2];
        for (int i = 0; i < curtains.Length; i++)
        {
            curtains[i] = new GameObject(i == 0 ? "Curtain left" : "Curtain right").transform;
            curtains[i].SetParent(shop.transform, false);
            curtains[i].position = new Vector3(DoorMiddle + (i == 0 ? -CurtainHalf : CurtainHalf), 0f, 0f);
            Transform half = shop.transform.Find("Curtain/" + (i == 0 ? "CurtainLeft" : "CurtainRight"));
            if (half != null) half.SetParent(curtains[i], true);
        }

        // ---------- the door on its hinge, shut. the board hangs on it from a nail by two cords, ShopFront moves all three
        Transform hinge = new GameObject("Door hinge").transform;
        hinge.SetParent(shop.transform, false);
        hinge.position = Hinge;
        Dress(Spawn(SetDir + "/MenuDoor.obj", "Door", hinge), wear);
        Transform nail = Shape(PrimitiveType.Sphere, "Nail", hinge, Nail, Quaternion.identity, new Vector3(0.012f, 0.012f, 0.009f), iron).transform;
        GameObject board = Spawn(SetDir + "/MenuSign.obj", "Board", hinge);
        Dress(board, wear);
        Transform[] cords = new Transform[2];
        for (int i = 0; i < cords.Length; i++)
        {
            GameObject cord = Spawn(SetDir + "/MenuCord.obj", "Cord " + (i + 1), hinge);
            Dress(cord, wear);
            cords[i] = cord.transform;
        }

        // ---------- the lantern: hooked above the picture, it swings from the hook and its flame is the light out here
        Transform hook = new GameObject("Lantern").transform;
        hook.SetParent(shop.transform, false);
        hook.position = Flame + Vector3.up * Chain;
        GameObject lanternModel = Spawn(SetDir + "/MenuLantern.obj", "Model", hook);
        lanternModel.transform.localPosition = Vector3.down * Chain;
        Dress(lanternModel, wear);
        // the flame is inside it: its own cage would throw huge hard shadows over the whole wall
        foreach (Renderer r in lanternModel.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
        Light lamp = NewLight("Flame light", hook, LightType.Point, new Color(1f, 0.62f, 0.3f), 5f, 10f);
        lamp.transform.localPosition = Vector3.down * Chain + new Vector3(0f, 0.012f, 0f);
        lamp.shadowNearPlane = 0.05f;
        lamp.shadowBias = 0.02f;
        lamp.shadowStrength = 0.9f;
        // its glow coming back off the wet boards: weak, no shadows, so the dark side of things is not pure black
        Light glow = NewLight("Lantern glow", shop.transform, LightType.Point, new Color(1f, 0.6f, 0.32f), 0.5f, 8f);
        glow.transform.position = new Vector3(0.9f, 0.5f, -2.2f);
        glow.shadows = LightShadows.None;

        // ---------- inside, behind the curtain: a lamp and the shop's back wall. all that gets out is what comes through the gap
        Light inside = NewLight("Light inside", shop.transform, LightType.Point, new Color(1f, 0.64f, 0.34f), 4.5f, 9f);
        // and what the room throws back onto the front of the curtain, or the half the lantern cannot reach is a black hole
        Light onCurtain = NewLight("Light on the curtain", shop.transform, LightType.Point, new Color(1f, 0.56f, 0.3f), 0.8f, 2.4f);
        onCurtain.transform.position = new Vector3(DoorMiddle + 0.25f, 1.6f, 0.2f);
        onCurtain.shadows = LightShadows.None;
        // over by the cabinet, off to the side of the mask: straight in front of it, its glass would show the lamp as a white smear
        inside.transform.position = new Vector3(-0.3f, 1.9f, 2.1f);
        Material panelling = Lit("Menu_Inside", "MenuDarkWood", false, m =>
        {
            m.SetTextureScale("_BaseMap", new Vector2(9f, 5.6f));
            m.SetColor("_BaseColor", new Color(0.62f, 0.5f, 0.42f));
        });
        Shape(PrimitiveType.Quad, "Back wall", shop.transform, new Vector3(0.74f, 1.4f, 3.3f), Quaternion.identity, new Vector3(4.5f, 2.8f, 1f), panelling);
        Shape(PrimitiveType.Quad, "Floor inside", shop.transform, new Vector3(0.74f, 0.004f, 2.15f), Quaternion.Euler(90f, 0f, 0f), new Vector3(4.5f, 2.4f, 1f), panelling);

        // ---------- the shop itself, glimpsed through the curtain: the game's own cabinet and goods, its clock and its gramophone.
        // the clock ticking and the waltz you hear once the door opens come from these
        // the mask hangs in the middle of the back wall, so the cabinet stands to its left
        GameObject cabinet = Furnish(Root + "/Prefabs/Shop/ShelfLooks/ShelfLook_3.prefab", "Cabinet", shop.transform, new Vector3(DoorMiddle - 1.2f, 0f, 3.04f), Quaternion.identity);
        // the dearest piece in the game after the mask, the King's Mirror, in the middle of the top board
        string[] goods = { "OldJar", "RustyCan", "Bandages", "OldJar", "Amethyst", "SnakeVenom", "PistolAmmo", "KingsMirror", "Amethyst" };
        for (int i = 0; i < goods.Length; i++)
        {
            // the cabinet's own slots: three boards, three to a board
            Vector3 slot = new Vector3((i % 3 - 1) * 0.5f, new[] { 0.09f, 0.6f, 1.2f }[i / 3], 0f);
            Furnish(Root + "/Prefabs/Shop/Items/" + goods[i] + ".prefab", goods[i], cabinet.transform, cabinet.transform.TransformPoint(slot), cabinet.transform.rotation);
        }
        Furnish(FurnishDir + "/GrandfatherClock.fbx", "Clock", shop.transform, new Vector3(2.5f, 0f, 3.0f), Quaternion.Euler(0f, -15f, 0f) * ModelFix);
        Furnish(FurnishDir + "/SideTable.fbx", "Side table", shop.transform, new Vector3(1.85f, 0f, 2.55f), Quaternion.Euler(0f, -30f, 0f) * ModelFix);
        GameObject gramophone = Furnish(FurnishDir + "/Gramophone.fbx", "Gramophone", shop.transform, new Vector3(1.85f, 0.72f, 2.55f), Quaternion.Euler(0f, -30f, 0f) * ModelFix);
        Transform record = gramophone.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Record");

        // ---------- a second lamp, out of the picture up on the left, for the shop's name: gold only shines when it has a light to throw back
        Light sign = NewLight("Sign light", shop.transform, LightType.Spot, new Color(1f, 0.74f, 0.46f), 8f, 7f);
        sign.transform.position = new Vector3(-0.955f, 3.3f, -0.92f);
        sign.transform.LookAt(new Vector3(-0.955f, 1.5f, -0.02f));
        sign.spotAngle = 74f;
        sign.innerSpotAngle = 30f;

        // ---------- the mask in its case: the shop's prize, waiting inside in the middle, straight through the door
        GameObject mask = Spawn(MaskDir + "/AppraiserMask.obj", "Appraiser mask", shop.transform);
        mask.transform.SetPositionAndRotation(MaskAt, Quaternion.Euler(0f, 180f, 0f));
        mask.transform.localScale = Vector3.one * MaskSize;
        Material porcelain = LoadOrCreate(MatDir + "/AppraiserMask.mat", "Universal Render Pipeline/Lit", m => Mapped(m, MaskDir + "/textures/AppraiserMask", "_MetalSmooth", true));
        Material loupe = LoadOrCreate(MatDir + "/AppraiserBrass.mat", "Universal Render Pipeline/Lit", m => Mapped(m, MaskDir + "/textures/AppraiserBrass", "_MetalSmooth", false));
        Material lens = LoadOrCreate(MatDir + "/AppraiserLens.mat", "Universal Render Pipeline/Lit", Lens);
        Dress(mask, new Dictionary<string, Material> { { "Porcelain", porcelain }, { "Brass", loupe }, { "Lens", lens } });
        // the eye behind the loupe glows red. ShopFront sets how bright, and a small light lets the red fall on the porcelain
        Renderer eye = mask.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.sharedMaterial == lens);
        Light eyeLight = NewLight("Eye light", shop.transform, LightType.Point, new Color(1f, 0.08f, 0.03f), 0f, 0.5f);
        if (eye != null) eyeLight.transform.position = eye.bounds.center + Vector3.back * 0.035f;
        eyeLight.shadows = LightShadows.None;
        Transform prize = new GameObject("Mask case").transform;
        prize.SetParent(shop.transform, false);
        prize.position = MaskAt;
        foreach (Transform part in new[] { shop.transform.Find("Case"), mask.transform, eyeLight.transform })
            if (part != null) part.SetParent(prize, true);
        prize.position = PrizeAt;
        prize.localScale = Vector3.one * PrizeSize;
        eyeLight.range *= PrizeSize;

        // ---------- the rain landing on the boards. kept out of the reflection picture: a ring frozen in it would never go away
        Material splashMat = LoadOrCreate(MatDir + "/MenuSplash.mat", "Osama/Menu/Splash", m => { });
        GameObject splashes = Shape(PrimitiveType.Quad, "Rain on the deck", shop.transform, new Vector3(-0.2f, 0.006f, -1.4f), Quaternion.Euler(90f, 0f, 0f), new Vector3(5.6f, 2.8f, 1f), splashMat);
        splashes.layer = 1;
        splashes.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        // things light has to stop at, whichever side it comes from; and things it must not stop at
        foreach (Renderer r in shop.GetComponentsInChildren<Renderer>())
        {
            Material m = r.sharedMaterial;
            if (m == blackness || m == velvet) r.shadowCastingMode = ShadowCastingMode.TwoSided;
            if (m == glass || m == fire || m == lampGlass) r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // the camera ends its walk a step from the doorway, still walking. the screen is dark by then
        Transform closeUp = new GameObject("Close up").transform;
        closeUp.SetParent(shop.transform, false);
        closeUp.position = new Vector3(DoorMiddle, 1.5f, -0.9f);

        // ---------- sound
        AudioSource sound = shop.AddComponent<AudioSource>();
        sound.playOnAwake = false;
        AudioSource knock = shop.AddComponent<AudioSource>();
        knock.playOnAwake = false;
        AudioSource wind = Loop(shop, Clip("Menu/gust"), 0.8f, false);
        wind.loop = false;
        // the shop inside: the room itself, the clock, and the gramophone playing its waltz
        Object[] indoors =
        {
            Loop(shop, Clip("World/amb_indoor"), 1f, false),
            Loop(shop, Clip("Shop/clock_tick"), 0.9f, false),
            Loop(shop, Clip("Shop/gramophone"), 0.7f, false),
        };

        ShopFront front = shop.AddComponent<ShopFront>();
        SetRef(front, "board", board.transform);
        SetRef(front, "nail", nail);
        SetRefArray(front, "cords", cords);
        SetRef(front, "hinge", hinge);
        SetRefArray(front, "curtains", curtains);
        SetRef(front, "lantern", hook);
        SetRef(front, "lamp", lamp);
        // the cabinet's picture light comes on with the rest of the shop
        // and a little light of its own on the mask, the way a shop shows off its best piece
        Light onMask = NewLight("Light on the mask", shop.transform, LightType.Spot, new Color(1f, 0.86f, 0.66f), 3f, 2.6f);
        onMask.transform.position = new Vector3(DoorMiddle, 2.45f, 2.2f);
        onMask.transform.LookAt(PrizeAt);
        onMask.spotAngle = 34f;
        onMask.innerSpotAngle = 16f;
        onMask.shadows = LightShadows.Soft;
        SetRefArray(front, "inside", new Object[] { inside, onCurtain, onMask }.Concat(cabinet.GetComponentsInChildren<Light>()).ToArray());
        SetRef(front, "record", record);
        SetRef(front, "view", cam);
        SetRef(front, "closeUp", closeUp);
        SetRef(front, "storm", storm);
        SetRef(front, "sound", sound);
        SetRef(front, "knock", knock);
        SetRef(front, "knockClip", Clip("Menu/sign_clack"));
        SetRef(front, "wind", wind);
        SetRef(front, "latchClip", Clip("Menu/door_latch"));
        SetRef(front, "doorClip", Clip("Menu/door_creak"));
        SetRef(front, "bellClip", Clip("Menu/door_bell"));
        SetRef(front, "eyeClip", Clip("Menu/eye_wake"));
        Object[] steps = new Object[8];
        for (int i = 0; i < steps.Length; i++) steps[i] = Clip("Footsteps/footstep_wood_0" + (i + 1));
        SetRefArray(front, "stepClips", steps);
        SetRefArray(front, "indoors", indoors);
        SetRefArray(front, "outdoors", storm.GetComponents<AudioSource>().Where(s => s.loop).Cast<Object>().ToArray());
        SetRef(front, "eye", eye);
        SetRef(front, "eyeLight", eyeLight);
        // hang the board where it rests, so the scene is right before Play too
        front.PoseBoard();
        return front;
    }

    // what wet and shiny things mirror: the scene itself, seen once from the middle of the porch and kept as a picture.
    // without it the puddles, the glass and the gold would have nothing to show
    private static void Reflections(GameObject shop)
    {
        // a new scene mirrors Unity's blue day sky wherever no reflection picture reaches. here that must be the night:
        // black while the pictures are made, and the porch's picture from then on
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = Night();
        Texture porch = Reflect(shop, "Reflections", new Vector3(-0.2f, 1.3f, -1.4f), new Vector3(5.8f, 2.7f, 2.9f), "MenuReflection");
        if (porch != null) RenderSettings.customReflectionTexture = porch;
        // and the shop inside has its own, or the mask's glass would show the porch out in the rain
        Reflect(shop, "Reflections inside", new Vector3(0.74f, 1.4f, 2.15f), new Vector3(4.5f, 2.8f, 2.4f), "MenuReflectionInside");
    }

    private static Texture Reflect(GameObject shop, string name, Vector3 at, Vector3 size, string file)
    {
        GameObject go = new GameObject(name, typeof(ReflectionProbe));
        go.transform.SetParent(shop.transform, false);
        go.transform.position = at;
        ReflectionProbe probe = go.GetComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Custom;
        probe.size = size;
        probe.boxProjection = true;
        probe.resolution = 512;
        probe.hdr = true;
        probe.nearClipPlane = 0.05f;
        probe.farClipPlane = 30f;
        probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
        probe.backgroundColor = new Color(0.006f, 0.008f, 0.012f);
        probe.cullingMask = ~((1 << 5) | (1 << 1));      // not the words, not the rain on the deck
        probe.renderDynamicObjects = true;

        string path = MatDir + "/" + file + ".exr";
        if (!Lightmapping.BakeReflectionProbe(probe, path))
        {
            Debug.LogWarning("Main menu: the reflection picture could not be made: " + name);
            return null;
        }
        Texture picture = AssetDatabase.LoadAssetAtPath<Texture>(path);
        probe.customBakedTexture = picture;
        return picture;
    }

    private static Cubemap Night()
    {
        string path = MatDir + "/MenuNight.cubemap";
        Cubemap cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
        if (cube != null) return cube;
        cube = new Cubemap(16, TextureFormat.RGBA32, false);
        Color[] dark = new Color[16 * 16];
        for (int i = 0; i < dark.Length; i++) dark[i] = new Color(0.004f, 0.005f, 0.008f, 1f);
        for (int face = 0; face < 6; face++) cube.SetPixels(dark, (CubemapFace)face);
        cube.Apply();
        AssetDatabase.CreateAsset(cube, path);
        return cube;
    }

    // ---------------------------------------------------------------- the words

    private static MainMenu MakeWords(Camera cam, TMP_FontAsset font, Material labelMat, Material rainMat, Material[] clothMats)
    {
        GameObject menuGo = new GameObject("MainMenu", typeof(MainMenu));
        MainMenu menu = menuGo.GetComponent<MainMenu>();
        AdditionalCanvasShaderChannels channels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;

        // ---------- the words: a canvas lying on the wall, so they stay on their boards when the camera moves.
        // it fades away when the door opens
        GameObject wordsGo = new GameObject("Words", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(CanvasGroup));
        wordsGo.layer = 5;
        wordsGo.transform.SetParent(menuGo.transform, false);
        Canvas words = wordsGo.GetComponent<Canvas>();
        words.renderMode = RenderMode.WorldSpace;
        words.worldCamera = cam;
        words.additionalShaderChannels = channels;
        RectTransform wordsRect = wordsGo.GetComponent<RectTransform>();
        wordsRect.sizeDelta = new Vector2(1920f, 1080f);
        wordsRect.position = WordsAt;
        wordsRect.localScale = Vector3.one * Pixel;

        // the cloths, on their own canvas so their mesh changing every frame does not rebuild the words
        GameObject clothsGo = new GameObject("Cloths", typeof(RectTransform), typeof(Canvas));
        clothsGo.layer = 5;
        clothsGo.transform.SetParent(wordsGo.transform, false);
        Stretch(clothsGo.GetComponent<RectTransform>());
        clothsGo.GetComponent<Canvas>().additionalShaderChannels = channels;

        GameObject listGo = new GameObject("Options", typeof(RectTransform));
        listGo.layer = 5;
        listGo.transform.SetParent(wordsGo.transform, false);
        Stretch(listGo.GetComponent<RectTransform>());

        MenuOption[] made = new MenuOption[Options.Length];
        Button[] buttons = new Button[Options.Length];
        float left = (WordsLeft - WordsAt.x) / Pixel;
        for (int i = 0; i < Options.Length; i++)
        {
            Cloth o = Options[i];
            // each word is written on one board of the wall
            float boardMiddle = BaseBoard + (o.board + 0.5f) * BoardTall;
            float y = (boardMiddle - WordsAt.y) / Pixel - 2f;

            GameObject optionGo = new GameObject(o.word, typeof(RectTransform), typeof(Image), typeof(Button), typeof(MenuOption));
            optionGo.layer = 5;
            optionGo.transform.SetParent(listGo.transform, false);
            Place(optionGo.GetComponent<RectTransform>(), new Vector2(left, y), new Vector2(520f, 104f));
            Image hit = optionGo.GetComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);   // invisible, only catches the mouse
            Button button = optionGo.GetComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = hit;

            TMP_Text label = Text(optionGo.transform, "Label", o.word, font, labelMat, 66f, 10f, Vector2.zero, new Vector2(700f, 104f));
            label.raycastTarget = false;

            GameObject fabricGo = new GameObject("Cloth_" + o.word, typeof(RectTransform), typeof(CanvasRenderer), typeof(FabricStrip));
            fabricGo.layer = 5;
            fabricGo.transform.SetParent(clothsGo.transform, false);
            RectTransform fabricRect = fabricGo.GetComponent<RectTransform>();
            Place(fabricRect, new Vector2(left + 468f, y), new Vector2(560f, 140f));
            fabricRect.pivot = new Vector2(1f, 0.5f);
            FabricStrip fabric = fabricGo.GetComponent<FabricStrip>();
            fabric.material = clothMats[i];
            fabric.raycastTarget = false;
            // the cloth comes out of the open joint in this board: measure how far that is from the word's end
            label.ForceMeshUpdate();
            float wordEnd = clothsGo.transform.InverseTransformPoint(label.transform.TransformPoint(new Vector3(label.textBounds.max.x, 0f, 0f))).x;
            float joint = (o.jointX - WordsAt.x) / Pixel;
            SetFabric(fabric, o, joint - wordEnd);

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

        // ---------- what lies over the whole picture: the rain, and the black cover for the fades
        GameObject screenGo = new GameObject("Screen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        screenGo.layer = 5;
        screenGo.transform.SetParent(menuGo.transform, false);
        Canvas screen = screenGo.GetComponent<Canvas>();
        screen.renderMode = RenderMode.ScreenSpaceCamera;
        screen.worldCamera = cam;
        screen.planeDistance = 0.3f;
        screen.sortingOrder = 10;
        CanvasScaler scaler = screenGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject rainGo = new GameObject("Rain", typeof(RectTransform), typeof(RawImage));
        rainGo.layer = 5;
        rainGo.transform.SetParent(screenGo.transform, false);
        Stretch(rainGo.GetComponent<RectTransform>());
        RawImage rain = rainGo.GetComponent<RawImage>();
        rain.material = rainMat;
        rain.raycastTarget = false;

        GameObject coverGo = new GameObject("Blackout", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        coverGo.layer = 5;
        coverGo.transform.SetParent(screenGo.transform, false);
        Stretch(coverGo.GetComponent<RectTransform>());
        coverGo.GetComponent<Image>().color = Color.black;
        CanvasGroup cover = coverGo.GetComponent<CanvasGroup>();
        cover.alpha = 1f;
        cover.blocksRaycasts = false;
        cover.interactable = false;

        SetRefArray(menu, "options", made);
        SetRef(menu, "first", made[0]);
        SetRef(menu, "words", wordsGo.GetComponent<CanvasGroup>());
        SetRef(menu, "blackout", cover);
        return menu;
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
        SignLit(m);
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
        SignLit(m);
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
        SignLit(m);
        m.SetColor("_ThreadColor", new Color(0.6f, 0.58f, 0.56f));
    }

    // the cloths hang under the lamp that lights the shop's name: light from above, a little from the left
    private static void SignLit(Material m)
    {
        m.SetVector("_LightDir", new Vector4(-0.2f, 0.8f, 0.55f, 0f));
        m.SetFloat("_Fill", 0.62f);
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

    private static void SetFabric(FabricStrip fabric, Cloth o, float tail)
    {
        SerializedObject so = new SerializedObject(fabric);
        so.FindProperty("tail").floatValue = tail;
        so.FindProperty("lift").floatValue = 2f;
        // the joint is one board tall, so the cloth leaves the wall gathered that small
        so.FindProperty("pinch").floatValue = 0.45f;
        // the wall has a real gap there, nothing to draw
        so.FindProperty("slitOpen").floatValue = 0f;
        so.FindProperty("gravity").floatValue = o.gravity;
        so.FindProperty("slack").floatValue = o.slack;
        so.FindProperty("creases").floatValue = o.creases;
        so.FindProperty("stiffness").floatValue = o.stiffness;
        so.FindProperty("held").floatValue = o.held;
        so.FindProperty("draught").floatValue = o.draught;
        so.FindProperty("pullTime").floatValue = o.pullTime;
        so.FindProperty("backTime").floatValue = o.backTime;
        so.FindProperty("threads").intValue = o.threads;
        so.FindProperty("threadLength").vector2Value = o.threadLength;
        so.FindProperty("seed").intValue = o.seed;
        // the lamp over the shop's name is above the words, so the cloth's shadow falls straight down
        so.FindProperty("shadowOffset").vector2Value = new Vector2(2f, -13f);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------------------------------------------------------- pictures and materials (materials only when new)

    // every picture has to come in as what it is: a bump map, plain numbers, or colour
    private static void Pictures()
    {
        string maskTex = MaskDir + "/textures/";
        foreach (string n in new[] { "AppraiserMask", "AppraiserBrass" })
        {
            Picture(maskTex + n + "_Albedo.png", 'c', true, false);
            Picture(maskTex + n + "_Normal.png", 'n', true, false);
            // metal, shade and gloss packed in one picture. left as it is: squeezed, the metal bleeds into the glaze
            Picture(maskTex + n + "_MetalSmooth.png", 'd', true, true);
        }
        Picture(maskTex + "AppraiserLens_Albedo.png", 'c', true, false);
        Picture(maskTex + "AppraiserLens_Glow.png", 'c', true, false);

        // the set. the big ones are painted for one place each and must not repeat, the small ones do
        foreach (string n in new[] { "MenuWall", "MenuDeck", "MenuDoor", "MenuFascia", "MenuPlaque", "MenuSign_Closed", "MenuSign_Open" }) SetPictures(n, true, n == "MenuFascia" || n == "MenuPlaque");
        foreach (string n in new[] { "MenuPaint", "MenuDarkWood", "MenuBrass", "MenuVelvet", "MenuGlass" }) SetPictures(n, false, n == "MenuBrass");
        Picture(SetTex + "MenuLampGlass_Albedo.png", 'c', true, false);
        Picture(SetTex + "MenuLampGlass_Glow.png", 'c', true, false);
    }

    private static void SetPictures(string name, bool once, bool raw)
    {
        Picture(SetTex + name + "_Albedo.png", 'c', once, false);
        Picture(SetTex + name + "_Normal.png", 'n', once, false);
        Picture(SetTex + name + "_Mask.png", 'd', once, raw);
    }

    // kind: c colour, n bump map, d plain numbers. once: the picture is not repeated. raw: not squeezed
    private static void Picture(string path, char kind, bool once, bool raw)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning("Main menu: missing " + path);
            return;
        }
        TextureImporterType type = kind == 'n' ? TextureImporterType.NormalMap : TextureImporterType.Default;
        TextureImporterCompression squeeze = raw ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
        TextureWrapMode wrap = once ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        bool colour = kind == 'c';
        if (importer.textureType == type && importer.sRGBTexture == colour && importer.textureCompression == squeeze && importer.wrapMode == wrap
            && importer.anisoLevel == 8 && importer.maxTextureSize == 4096) return;
        importer.textureType = type;
        importer.sRGBTexture = colour;
        importer.textureCompression = squeeze;
        importer.wrapMode = wrap;
        importer.maxTextureSize = 4096;
        importer.mipmapEnabled = true;
        importer.anisoLevel = 8;
        importer.SaveAndReimport();
    }

    // one of the set's materials: colour, bumps and the packed picture, all named after it
    private static Material Lit(string name, string pictures, bool shade, System.Action<Material> more = null)
    {
        return LoadOrCreate(MatDir + "/" + name + ".mat", "Universal Render Pipeline/Lit", m =>
        {
            Mapped(m, SetTex + pictures, "_Mask", shade);
            if (more != null) more(m);
        });
    }

    // colour, bumps and one packed picture: red = metal, green = shade in the creases, alpha = gloss
    private static void Mapped(Material m, string pictures, string packedName, bool shade)
    {
        Texture2D packed = AssetDatabase.LoadAssetAtPath<Texture2D>(pictures + packedName + ".png");
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(pictures + "_Albedo.png"));
        m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(pictures + "_Normal.png"));
        m.EnableKeyword("_NORMALMAP");
        m.SetTexture("_MetallicGlossMap", packed);
        m.EnableKeyword("_METALLICSPECGLOSSMAP");
        m.SetFloat("_Smoothness", 1f);
        if (!shade) return;
        m.SetTexture("_OcclusionMap", packed);
        m.SetFloat("_OcclusionStrength", 1f);
        m.EnableKeyword("_OCCLUSIONMAP");
    }

    // glass: nearly nothing to see of it, except what it mirrors and the rain on it
    private static void Glass(Material m)
    {
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_BlendModePreserveSpecular", 1f);
        m.SetFloat("_SrcBlend", (float)BlendMode.One);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", (float)CullMode.Off);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetShaderPassEnabled("ShadowCaster", false);
        m.SetShaderPassEnabled("DepthOnly", false);
        m.SetColor("_BaseColor", new Color(0.75f, 0.8f, 0.82f, 1f));
    }

    // the lantern's panes: hardly there, but the flame behind makes them glow, and the bloom spreads that round the lantern
    private static void LampGlass(Material m)
    {
        Glass(m);
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(SetTex + "MenuLampGlass_Albedo.png"));
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", 0.85f);
        m.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(SetTex + "MenuLampGlass_Glow.png"));
        m.SetColor("_EmissionColor", new Color(3.2f, 3.2f, 3.2f));
        m.EnableKeyword("_EMISSION");
        // not None: with None the pipeline takes the glow for switched off and drops it when the material is saved
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
    }

    // the eye behind the loupe's glass: glossy, and it keeps a little light of its own so it is seen in the dark
    private static void Lens(Material m)
    {
        string dir = MaskDir + "/textures/";
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "AppraiserLens_Albedo.png"));
        m.SetColor("_BaseColor", new Color(0.22f, 0.2f, 0.2f));
        // the whole glass glows, no picture: it is an eye, not a lamp
        m.SetColor("_EmissionColor", new Color(1f, 0.015f, 0.008f) * 0.9f);
        m.EnableKeyword("_EMISSION");
        // not None: with None the pipeline takes the glow for switched off and drops it when the material is saved
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Smoothness", 0.96f);
    }

    // the film look, kept as an asset so it can be tuned by hand afterwards
    private static VolumeProfile Look()
    {
        string path = MatDir + "/MenuLook.asset";
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile != null) return profile;
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);

        Tonemapping tone = Part<Tonemapping>(profile);
        tone.mode.Override(TonemappingMode.ACES);
        Bloom bloom = Part<Bloom>(profile);
        bloom.threshold.Override(0.95f);
        bloom.intensity.Override(1f);
        bloom.scatter.Override(0.75f);
        bloom.tint.Override(new Color(1f, 0.86f, 0.7f));
        bloom.highQualityFiltering.Override(true);
        ColorAdjustments grade = Part<ColorAdjustments>(profile);
        grade.postExposure.Override(0.9f);
        grade.contrast.Override(8f);
        grade.saturation.Override(-6f);
        SplitToning split = Part<SplitToning>(profile);
        split.shadows.Override(new Color(0.42f, 0.5f, 0.6f));
        split.highlights.Override(new Color(0.6f, 0.52f, 0.42f));
        split.balance.Override(-20f);
        Vignette vignette = Part<Vignette>(profile);
        vignette.intensity.Override(0.3f);
        vignette.smoothness.Override(0.5f);
        FilmGrain grain = Part<FilmGrain>(profile);
        grain.type.Override(FilmGrainLookup.Medium1);
        grain.intensity.Override(0.26f);
        grain.response.Override(0.75f);

        EditorUtility.SetDirty(profile);
        return profile;
    }

    private static T Part<T>(VolumeProfile profile) where T : VolumeComponent
    {
        T part = profile.Add<T>(false);
        part.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(part, profile);
        return part;
    }

    // ---------------------------------------------------------------- helpers

    // a model from the project, as plain objects in the scene (so its parts can be moved about)
    // one of the game's own prefabs or models, set down where it goes
    private static GameObject Furnish(string path, string name, Transform parent, Vector3 at, Quaternion facing)
    {
        GameObject go = Spawn(path, name, parent);
        go.transform.SetPositionAndRotation(at, facing);
        return go;
    }

    private static GameObject Spawn(string path, string name, Transform parent)
    {
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (model == null)
        {
            Debug.LogError("Main menu: missing " + path);
            GameObject empty = new GameObject(name);
            if (parent != null) empty.transform.SetParent(parent, false);
            return empty;
        }
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(model);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.name = name;
        if (parent != null) go.transform.SetParent(parent, false);
        return go;
    }

    // give every part of a model its material: by the part's name, or by the name its own material came in with
    private static void Dress(GameObject go, Dictionary<string, Material> wear)
    {
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            Material[] slots = r.sharedMaterials;
            for (int i = 0; i < slots.Length; i++)
            {
                Material found = null;
                foreach (KeyValuePair<string, Material> pair in wear)
                {
                    bool match = r.name == pair.Key || (slots[i] != null && slots[i].name == pair.Key);
                    if (match) found = pair.Value;
                }
                if (found == null) Debug.LogWarning("Main menu: no material for " + go.name + "/" + r.name);
                else slots[i] = found;
            }
            r.sharedMaterials = slots;
        }
    }

    private static GameObject Shape(PrimitiveType type, string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private static Light NewLight(string name, Transform parent, LightType type, Color color, float intensity, float range)
    {
        GameObject go = new GameObject(name, typeof(Light));
        go.transform.SetParent(parent, false);
        Light light = go.GetComponent<Light>();
        light.type = type;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.Soft;
        return light;
    }

    private static AudioSource Loop(GameObject on, AudioClip clip, float volume, bool playNow)
    {
        AudioSource source = on.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.volume = volume;
        source.playOnAwake = playNow;
        return source;
    }

    private static AudioClip Clip(string name)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/" + name + ".wav");
        if (clip == null) Debug.LogWarning("Main menu: missing sound " + name);
        return clip;
    }

    private static TMP_Text Text(Transform parent, string name, string text, TMP_FontAsset font, Material mat, float size, float spacing, Vector2 pos, Vector2 box)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = box;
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

    // pos: canvas pixels from the canvas's middle to the rect's left edge
    private static void Place(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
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

    private static void SetRefArray(Object target, string field, Object[] values)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty list = so.FindProperty(field);
        list.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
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
