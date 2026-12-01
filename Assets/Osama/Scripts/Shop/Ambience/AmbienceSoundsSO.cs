using System;
using UnityEngine;

// the sound bed of the world (Assets > Create > Shop > Ambience Sounds): one loop per part of the day outside,
// one loop for inside the shop, and the odd sounds that turn up now and then (a crow, an owl, a creaking beam,
// mice when the shop is filthy)
[CreateAssetMenu(fileName = "AmbienceSounds", menuName = "Shop/Ambience Sounds")]
public class AmbienceSoundsSO : ScriptableObject
{
    [Header("Loops outside, by part of the day")]
    public AudioClip morning;
    public AudioClip day;
    public AudioClip evening;
    public AudioClip night;
    [Range(0f, 1f)] public float outsideVolume = 0.5f;
    [Tooltip("hours it takes one loop to fade into the next")]
    public float crossfadeHours = 0.75f;

    [Header("Dawn")]
    [Tooltip("a rooster somewhere in the village, once each morning, and a farther one answering")]
    public AudioClip dawnCall;
    [Tooltip("the hour it crows")]
    public float dawnHour = 6.2f;
    [Range(0f, 1f)] public float dawnVolume = 0.65f;

    [Header("Inside the shop")]
    public AudioClip inside;
    [Range(0f, 1f)] public float insideVolume = 0.35f;
    [Tooltip("the world outside through the walls: quieter and duller")]
    [Range(0f, 1f)] public float outsideThroughWalls = 0.45f;
    public float wallCutoff = 1100f;

    [Serializable]
    public class Spot
    {
        public string name = "Crow";
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 0.6f;
        [Tooltip("seconds between two, picked between x and y")]
        public Vector2 every = new Vector2(25f, 70f);
        [Header("When")]
        public bool morning = true;
        public bool day = true;
        public bool evening = true;
        public bool night = true;
        [Tooltip("only while the player is inside / outside")]
        public bool whenInside = true;
        public bool whenOutside = true;
        [Tooltip("only while the shop is dirtier than this (0 = always). Mice like a filthy shop")]
        [Range(0f, 1f)] public float onlyWhenDirtierThan;
        [Header("Where")]
        [Tooltip("comes from a random spot inside the shop instead of somewhere around the player")]
        public bool fromInsideTheShop;
        public float distance = 14f;
    }

    public Spot[] spots;
}
