using System;
using UnityEngine;

// tuning for haggling at the till. How far a customer will go is rolled per customer from their
// CustomerType; this asset holds the rules and the faces
[CreateAssetMenu(fileName = "HaggleSettings", menuName = "Shop/Minigames/Haggle Settings")]
public class HaggleSettingsSO : ScriptableObject
{
    // one face of the customer at the haggle table: the picture, what they say and a sound
    [Serializable]
    public class Mood
    {
        [Tooltip("just a label for this face, nothing reads it")]
        public string name = "Calm";
        [Tooltip("the customer's face on the haggle screen in this mood")]
        public Sprite portrait;
        [Tooltip("one is picked at random. {offer} becomes their offer")]
        [TextArea] public string[] lines;
        [Tooltip("plays when they switch to this mood")]
        public AudioClip sound;
    }

    [Header("Faces, best to worst")]
    [Tooltip("you took their offer, or settled well under the most they would pay")]
    public Mood pleased;
    [Tooltip("how they open, and a deal close to the most they would pay")]
    public Mood calm;
    [Tooltip("you asked a little over the most they would pay (up to Uneasy Up To)")]
    public Mood uneasy;
    [Tooltip("you asked well over their limit, said no deal, or this is the last refusal before they leave")]
    public Mood annoyed;
    [Tooltip("you asked way over their limit (above Angry Above). Also the face they walk out with")]
    public Mood angry;

    [Header("Rules")]
    [Tooltip("their first offer, as a part of the shelf price")]
    public Vector2 openingOffer = new Vector2(0.65f, 0.85f);
    [Tooltip("how much one press of +/- moves your price, as a part of the shelf price")]
    [Range(0.01f, 0.25f)] public float step = 0.05f;
    [Tooltip("asking up to this much over their limit only makes them uneasy, as a multiple of it. 1.1 = 10% over")]
    [Min(1f)] public float uneasyUpTo = 1.1f;
    [Tooltip("above this they are angry and lose patience twice as fast, as a multiple of their limit. 1.3 = 30% over")]
    [Min(1f)] public float angryAbove = 1.3f;
    [Tooltip("how many refusals they put up with, rolled between x and y (plus the customer type's bonus)")]
    public Vector2Int patience = new Vector2Int(3, 5);
    [Tooltip("how far their offer moves toward their limit after each refusal")]
    [Range(0.05f, 1f)] public float counterStep = 0.4f;

    [Header("Sound")]
    [Tooltip("the deal is struck and the money changes hands")]
    public AudioClip coins;
    [Tooltip("they give up and leave without buying")]
    public AudioClip walkOut;
    [Tooltip("one click per step of the price, a random one of these")]
    public AudioClip[] priceTick;
    [Tooltip("putting your price to them")]
    public AudioClip[] ask;

    public string Line(Mood mood, int offer)
    {
        if (mood == null || mood.lines == null || mood.lines.Length == 0) return "";
        string line = mood.lines[UnityEngine.Random.Range(0, mood.lines.Length)];
        return line.Replace("{offer}", ShopManager.FormatMoney(offer));
    }
}
