using UnityEngine;

// tuning for the appraisal desk, and the price change each stamp gives (ShopSettings reads that part)
[CreateAssetMenu(fileName = "AppraisalSettings", menuName = "Shop/Minigames/Appraisal Settings")]
public class AppraisalSettingsSO : ScriptableObject
{
    [Header("What a stamp does to the price")]
    [Tooltip("called genuine and it was")]
    [Min(0f)] public float certifiedMultiplier = 1.35f;
    [Tooltip("caught a fake. It still sells, as a replica")]
    [Min(0f)] public float forgeryMultiplier = 0.4f;
    [Tooltip("wrong call either way")]
    [Min(0f)] public float doubtfulMultiplier = 0.6f;
    [Tooltip("paid right away when you catch a forgery, as a part of what it would have sold for")]
    [Range(0f, 2f)] public float bountyFraction = 0.5f;

    [Header("Marks on the item")]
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

    [Header("Lens")]
    [Min(1f)] public float lensZoom = 3.5f;
    [Tooltip("seconds the lens has to rest on a mark to note it down")]
    [Min(0f)] public float dwellSeconds = 0.35f;

    [Header("Sound")]
    public AudioClip found;
    public AudioClip stampGenuine;
    public AudioClip stampFake;
    public AudioClip wrongCall;
    public AudioClip coins;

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
