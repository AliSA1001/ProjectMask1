using UnityEngine;

// tuning for the appraisal desk, and the price change each stamp gives (ShopSettings reads that part)
[CreateAssetMenu(fileName = "AppraisalSettings", menuName = "Shop/Minigames/Appraisal Settings")]
public class AppraisalSettingsSO : ScriptableObject
{
    [Header("What a stamp does to the price")]
    [Tooltip("price multiplier when you called it genuine and it was. 1.35 = sells for 35% more")]
    [Min(0f)] public float certifiedMultiplier = 1.35f;
    [Tooltip("price multiplier when you caught a fake. It still sells, as a replica")]
    [Min(0f)] public float forgeryMultiplier = 0.4f;
    [Tooltip("price multiplier after a wrong call either way")]
    [Min(0f)] public float doubtfulMultiplier = 0.6f;
    [Tooltip("paid right away when you catch a forgery, as a part of what it would have sold for")]
    [Range(0f, 2f)] public float bountyFraction = 0.5f;

    [Header("Marks on the item")]
    [Tooltip("how many marks go on each item, the maker's stamp included. More = more to look for with the lens")]
    [Min(1)] public int marksPerItem = 3;
    [Tooltip("most tells a forgery can have")]
    [Min(1)] public int maxFakeTells = 2;
    [Tooltip("chance that a forgery carries a wrong hallmark (the hard tell) instead of only the easy ones")]
    [Range(0f, 1f)] public float fakeHallmarkChance = 0.65f;
    [Tooltip("how big a mark is on the item, in metres. Small enough to need the lens")]
    [Min(0.002f)] public float markSize = 0.016f;
    [Tooltip("used when a product has no hallmark of its own")]
    public HallmarkSO defaultHallmark;
    [Tooltip("honest details a real piece has: date letters, assay marks, initials")]
    public Sprite[] genuineDetails;
    [Tooltip("giveaways of a forgery: glue, mould seams, a REPLICA print")]
    public Sprite[] fakeTells;

    [Header("What the notes call each mark once the lens finds it")]
    [Tooltip("the maker's stamp, real or a forger's copy. Same words as the reference card, so the player compares the two")]
    public string stampName = "MAKER'S MARK";
    [Tooltip("one per Genuine Details sprite, same order")]
    public string[] genuineDetailNames = { "DATE LETTER", "INITIALS", "ASSAY MARK" };
    [Tooltip("one per Fake Tells sprite, same order")]
    public string[] fakeTellNames = { "REPLICA PRINT", "GLUE", "MOULD SEAM" };

    [Header("Lens")]
    [Tooltip("the marks are too small to make out by eye: only the lens shows them, until the call is made")]
    public bool marksOnlyInLens = true;
    [Tooltip("how much the lens magnifies. Higher = bigger marks but a smaller patch seen at once")]
    [Min(1f)] public float lensZoom = 3.5f;
    [Tooltip("a mark is noted down when the player clicks with it this close to the middle of the lens (share of the lens radius). Higher = more forgiving")]
    [Range(0.1f, 1f)] public float noteRadius = 0.45f;
    [Tooltip("How soft everything outside the lens goes while searching. 0 = all sharp")]
    [Range(0f, 1f)] public float focusBlur = 0.55f;

    [Header("Tilting into the lamp")]
    [Tooltip("What the marks are drawn with: a faint dent that flashes up when the item is tilted so the desk lamp glances off it (Osama/Shop/Hallmark). Empty = flat pictures, always clear")]
    public Material markMaterial;
    [Tooltip("How far the item tilts each way while the right mouse button is held, in degrees")]
    [Range(0f, 60f)] public float tiltLimit = 38f;
    [Tooltip("Degrees the item tilts for each pixel the mouse moves. Higher = quicker")]
    [Min(0f)] public float tiltPerPixel = 0.2f;

    [Header("Sound")]
    [Tooltip("the lens finding a mark")]
    public AudioClip found;
    [Tooltip("the pencil noting a mark down, right after the find. A random one of these")]
    public AudioClip[] noteScribble;
    [Tooltip("the last mark found")]
    public AudioClip allFound;
    [Tooltip("the brass rim of the lens on the felt, louder the faster it moves")]
    public AudioClip lensSlide;
    [Tooltip("the CERTIFIED stamp coming down")]
    public AudioClip stampGenuine;
    [Tooltip("the FORGERY stamp coming down")]
    public AudioClip stampFake;
    [Tooltip("the WRONG CALL stamp, when the player got it wrong either way")]
    public AudioClip wrongCall;
    [Tooltip("the bounty paid out for catching a forgery")]
    public AudioClip coins;

    // the name written under a found mark. The stamp is never told apart from its copies here: that is the game
    public string NameOf(Sprite mark, bool isStamp)
    {
        if (mark == null) return "";
        if (isStamp) return stampName;
        string named = Lookup(mark, genuineDetails, genuineDetailNames) ?? Lookup(mark, fakeTells, fakeTellNames);
        if (!string.IsNullOrEmpty(named)) return named;
        // no name given: make one from the file, detail_dateletter -> DATELETTER
        string n = mark.name;
        int cut = n.IndexOf('_');
        if (cut >= 0 && cut < n.Length - 1) n = n.Substring(cut + 1);
        return n.Replace('_', ' ').ToUpperInvariant();
    }

    private static string Lookup(Sprite mark, Sprite[] sprites, string[] names)
    {
        if (sprites == null || names == null) return null;
        for (int i = 0; i < sprites.Length && i < names.Length; i++)
            if (sprites[i] == mark) return names[i];
        return null;
    }

    public float PriceMultiplier(Appraisal stamp)
    {
        switch (stamp)
        {
            case Appraisal.Certified: return certifiedMultiplier;
            case Appraisal.Forgery: return forgeryMultiplier;
            case Appraisal.Doubtful: return doubtfulMultiplier;
            default: return 1f;
        }
    }
}
