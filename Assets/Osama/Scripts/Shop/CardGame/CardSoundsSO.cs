using UnityEngine;

// every sound of the card table. Lists are picked from at random, empty ones just stay quiet
[CreateAssetMenu(fileName = "CardSounds", menuName = "Shop/Cards/Sounds")]
public class CardSoundsSO : ScriptableObject
{
    [Header("Cards")]
    [Tooltip("The deck being shuffled before the deal")]
    public AudioClip shuffle;
    [Tooltip("A card leaving the deck")]
    public AudioClip[] draw;
    [Tooltip("A card sliding over the leather")]
    public AudioClip[] slide;
    [Tooltip("A card turned over")]
    public AudioClip[] flip;
    [Tooltip("A card put down")]
    public AudioClip[] place;
    [Tooltip("A card in your hand rising as the mouse goes over it")]
    public AudioClip[] hover;
    [Tooltip("How loud that is next to the other sounds, 0..1")]
    [Range(0f, 1f)] public float hoverVolume = 0.45f;
    [Tooltip("A fake burning")]
    public AudioClip burn;

    [Header("Table")]
    [Tooltip("The player sits down")]
    public AudioClip sit;
    [Tooltip("The player gets up")]
    public AudioClip stand;
    [Tooltip("Coins dropped on the table: the stake, and a prize")]
    public AudioClip coinsDrop;
    [Tooltip("Coins pushed over the table")]
    public AudioClip coinsPush;
    [Tooltip("The lens picked up and moved")]
    public AudioClip lens;
    [Tooltip("The bell somebody rings to pass")]
    public AudioClip bell;
    [Tooltip("A hand hitting the table: that card is a fake!")]
    public AudioClip accuse;
    [Tooltip("The opponent's fingers on the table")]
    public AudioClip[] tap;

    [Header("Candles and spells")]
    [Tooltip("The candles are lit for a new round")]
    public AudioClip candleLight;
    [Tooltip("A candle burns down a little, for every card played")]
    public AudioClip candleSpend;
    [Tooltip("A candle blazes up, charged")]
    public AudioClip candleCharge;
    [Tooltip("A candle goes out, its owner passed")]
    public AudioClip candleSnuff;
    [Tooltip("The blood moon rises over the table")]
    public AudioClip moon;
    [Tooltip("The black fog rolls over the table")]
    public AudioClip fog;
    [Tooltip("The beak mask protects its side")]
    public AudioClip ward;

    [Header("How it went")]
    [Tooltip("The player takes an antique")]
    public AudioClip roundWin;
    [Tooltip("The opponent takes an antique")]
    public AudioClip roundLose;
    [Tooltip("The player wins the match")]
    public AudioClip matchWin;
    [Tooltip("The player loses the match")]
    public AudioClip matchLose;

    [Tooltip("Volume of all of them together, 0..1")]
    [Range(0f, 1f)] public float volume = 0.8f;
}
