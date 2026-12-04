using UnityEngine;

// the numbers behind the shop's reputation (Assets > Create > Shop > Shop World > Reputation Settings).
// The score runs 0..100 and is made of three parts:
//   clean     - how much dust, cobwebs and rubbish are left (cleaning the shop)
//   comfort   - what has been bought for the shop in the ledger (floors, walls, lamps, sign...)
//   goodwill  - how customers were treated (sales, fair haggles, people storming out, forgeries)
// 5 stars = 100 points
[CreateAssetMenu(fileName = "ReputationSettings", menuName = "Shop/Shop World/Reputation Settings")]
public class ReputationSettingsSO : ScriptableObject
{
    [Header("Where the 100 points come from")]
    [Tooltip("points a spotless shop gives. A dirtier shop gets a share of them")]
    [Min(0f)] public float cleanPoints = 30f;
    [Tooltip("points the upgrades bought in the ledger can give, all of them at Prestige For Full Comfort")]
    [Min(0f)] public float comfortPoints = 40f;
    [Tooltip("points goodwill can give at most. Goodwill never goes above this or below 0")]
    [Min(0f)] public float goodwillPoints = 30f;
    [Tooltip("prestige needed from the upgrades for the full comfort points")]
    [Min(1f)] public float prestigeForFullComfort = 40f;

    [Header("Goodwill (word gets around)")]
    [Tooltip("where goodwill starts, and where it slowly drifts back to every night")]
    public float startGoodwill = 8f;
    [Tooltip("part of the way back to the start value every new day, so it needs looking after")]
    [Range(0f, 1f)] public float nightlyDrift = 0.12f;
    [Tooltip("goodwill points for every sale")]
    public float perSale = 0.6f;
    [Tooltip("extra per sale for every item over the first")]
    public float perExtraItem = 0.2f;
    [Tooltip("goodwill points when a haggle ends with the customer pleased")]
    public float hagglePleased = 1.2f;
    [Tooltip("goodwill points when a haggle ends in a fair deal")]
    public float haggleFair = 0.3f;
    [Tooltip("goodwill points when a customer storms out of a haggle. Minus = lost")]
    public float stormedOut = -2.5f;
    [Tooltip("came in, found nothing they wanted and left")]
    public float leftEmptyHanded = -0.8f;
    [Tooltip("waited too long at the counter")]
    public float gaveUpWaiting = -1.5f;
    [Tooltip("sold a forgery you stamped as genuine")]
    public float soldCertifiedForgery = -4f;
    [Tooltip("the buyer of a forgery you never checked comes back the next morning. Lost per rarity step above "
             + "Uncommon: Rare x1, Epic x2, Legendary x3")]
    public float soldUncheckedForgery = -2.5f;
    [Tooltip("that buyer also wants their money back")]
    public bool refundFoundForgeries = true;
    [Tooltip("sold something you had checked and stamped genuine (and it was)")]
    public float soldCertifiedGenuine = 0.4f;

    [Header("Names for each star")]
    [Tooltip("the shop's title by stars: first entry = 0 stars, then 1, 2... up to 5 stars")]
    public string[] titles = { "Junk Hole", "Dusty Corner", "Honest Shop", "Fine Establishment", "Renowned Emporium", "Talk of the Village" };

    [Header("What a good name does")]
    [Tooltip("time between customers is multiplied by this at 0 stars")]
    public float spawnIntervalAtWorst = 1.15f;
    [Tooltip("and by this at 5 stars")]
    public float spawnIntervalAtBest = 0.72f;
    [Tooltip("how much more customers are willing to pay, at 0 and at 5 stars")]
    public Vector2 payMultiplier = new Vector2(0.88f, 1.3f);
    [Tooltip("extra haggling patience at 5 stars")]
    public int patienceAtBest = 2;

    [Header("Sounds (optional)")]
    [Tooltip("the reputation went up by half a star")]
    public AudioClip starUp;
    [Tooltip("the reputation went down by half a star")]
    public AudioClip starDown;
    [Tooltip("volume of both star sounds, 0..1")]
    [Range(0f, 1f)] public float volume = 0.7f;

    public string TitleFor(float stars)
    {
        if (titles == null || titles.Length == 0) return "";
        return titles[Mathf.Clamp(Mathf.FloorToInt(stars), 0, titles.Length - 1)];
    }
}
