using System;
using UnityEngine;

// the sound bed of the world (Assets > Create > Shop > Shop World > Ambience Sounds): one loop per part of the day outside,
// one loop for inside the shop, and the odd sounds that turn up now and then (a crow, an owl, a creaking beam,
// mice when the shop is filthy)
[CreateAssetMenu(fileName = "AmbienceSounds", menuName = "Shop/Shop World/Ambience Sounds")]
public class AmbienceSoundsSO : ScriptableObject
{
    [Header("Loops outside, by part of the day")]
    [Tooltip("outside loop for the morning (Morning Start to Day Start in DaySettings)")]
    public AudioClip morning;
    [Tooltip("outside loop for the afternoon (Day Start to Evening Start in DaySettings)")]
    public AudioClip day;
    [Tooltip("outside loop for the evening (Evening Start to Night Start in DaySettings)")]
    public AudioClip evening;
    [Tooltip("outside loop for the night (Night Start to the next Morning Start in DaySettings)")]
    public AudioClip night;
    [Tooltip("volume of the outside loops while standing outside, 0..1")]
    [Range(0f, 1f)] public float outsideVolume = 0.5f;
    [Tooltip("in-game hours it takes one loop to fade into the next. Higher = softer change")]
    [Min(0f)] public float crossfadeHours = 0.75f;

    [Header("Dawn")]
    [Tooltip("a rooster somewhere in the village, once each morning, and a farther one answering")]
    public AudioClip dawnCall;
    [Tooltip("the hour it crows, hour of the day (0..24)")]
    public float dawnHour = 6.2f;
    [Tooltip("volume of the near rooster, 0..1. The far one answering is about half as loud")]
    [Range(0f, 1f)] public float dawnVolume = 0.65f;

    [Header("Inside the shop")]
    [Tooltip("room tone loop for inside the shop, fades in as the player walks in")]
    public AudioClip inside;
    [Tooltip("volume of the inside loop, 0..1")]
    [Range(0f, 1f)] public float insideVolume = 0.35f;
    [Tooltip("the world outside through the walls: quieter and duller")]
    [Range(0f, 1f)] public float outsideThroughWalls = 0.45f;
    [Tooltip("how muffled the outside loops sound from inside, in Hz. Lower = duller. 22000 = not muffled at all")]
    public float wallCutoff = 1100f;

    // one odd sound that turns up now and then on its own timer (a crow, an owl, a creak, mice)
    [Serializable]
    public class Spot
    {
        [Tooltip("just a label for this row in the list, nothing reads it")]
        public string name = "Crow";
        [Tooltip("a random one of these plays each time")]
        public AudioClip[] clips;
        [Tooltip("volume 0..1. Sounds from outside heard from inside also get Outside Through Walls")]
        [Range(0f, 1f)] public float volume = 0.6f;
        [Tooltip("seconds between two, picked between x and y")]
        public Vector2 every = new Vector2(25f, 70f);
        [Header("When")]
        [Tooltip("can play in the morning")]
        public bool morning = true;
        [Tooltip("can play in the afternoon")]
        public bool day = true;
        [Tooltip("can play in the evening")]
        public bool evening = true;
        [Tooltip("can play at night")]
        public bool night = true;
        [Tooltip("can play while the player is inside the shop")]
        public bool whenInside = true;
        [Tooltip("can play while the player is outside")]
        public bool whenOutside = true;
        [Tooltip("only while the shop is dirtier than this (0 = always). Mice like a filthy shop")]
        [Range(0f, 1f)] public float onlyWhenDirtierThan;
        [Header("Where")]
        [Tooltip("comes from a random spot inside the shop instead of somewhere around the player")]
        public bool fromInsideTheShop;
        [Tooltip("metres from the player it sounds, a bit nearer or farther each time (not used with From Inside The Shop). It can be heard up to 2.5 times this far")]
        public float distance = 14f;
    }

    [Tooltip("the odd sounds that turn up now and then, each row on its own timer")]
    public Spot[] spots;
}
