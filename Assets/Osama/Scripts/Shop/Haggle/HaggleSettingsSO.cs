using System;
using UnityEngine;

// tuning for haggling at the till. How far a customer will go is rolled per customer from their
// CustomerType; this asset holds the rules and the faces
[CreateAssetMenu(fileName = "HaggleSettings", menuName = "Shop/Minigames/Haggle Settings")]
public class HaggleSettingsSO : ScriptableObject
{
    [Serializable]
    public class Mood
    {
        public string name = "Calm";
        public Sprite portrait;
        [Tooltip("one is picked at random. {offer} becomes their offer")]
        [TextArea] public string[] lines;
        public AudioClip sound;
    }

    [Header("Faces, best to worst")]
    public Mood pleased;
    public Mood calm;
    public Mood uneasy;
    public Mood annoyed;
    public Mood angry;

    [Header("Rules")]
    [Tooltip("their first offer, as a part of the shelf price")]
    public Vector2 openingOffer = new Vector2(0.65f, 0.85f);
    [Tooltip("how much one press of +/- moves your price, as a part of the shelf price")]
    [Range(0.01f, 0.25f)] public float step = 0.05f;
    [Tooltip("asking up to this much over their limit only makes them uneasy")]
    [Min(1f)] public float uneasyUpTo = 1.1f;
    [Tooltip("above this they are angry and lose patience twice as fast")]
    [Min(1f)] public float angryAbove = 1.3f;
    [Tooltip("how many refusals they put up with")]
    public Vector2Int patience = new Vector2Int(3, 5);
    [Tooltip("how far their offer moves toward their limit after each refusal")]
    [Range(0.05f, 1f)] public float counterStep = 0.4f;

    [Header("Sound")]
    public AudioClip coins;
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
