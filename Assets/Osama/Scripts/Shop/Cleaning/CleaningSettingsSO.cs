using System;
using UnityEngine;

// tuning for the cleaning bench. One asset, every number in here is safe to play with
[CreateAssetMenu(fileName = "CleaningSettings", menuName = "Shop/Minigames/Cleaning Settings")]
public class CleaningSettingsSO : ScriptableObject
{
    [Serializable]
    public class Grade
    {
        [Tooltip("the condition this row is for: how long the bench gives it and how much grime it carries")]
        public ConditionSO condition;
        [Min(5f)] public float seconds = 30f;
        [Tooltip("how much of the surface starts dirty")]
        [Range(0.1f, 1f)] public float coverage = 0.8f;
        [Tooltip("how many passes of the brush the thickest grime needs")]
        [Min(0.2f)] public float thickness = 1.5f;
        public Color dirtColor = new Color(0.27f, 0.2f, 0.13f);
    }

    [Serializable]
    public class Tool
    {
        public string displayName = "Brush";
        public Sprite icon;
        [Tooltip("old: size as a part of the texture. Only used when Size is 0")]
        [Range(0.005f, 0.3f)] public float radius = 0.045f;
        [Tooltip("how far the tool reaches around the point it is on, in metres")]
        [Range(0f, 0.2f)] public float size = 0.025f;
        [Tooltip("grime removed per second right under the tool")]
        [Min(0f)] public float strength = 3f;
        [Tooltip("1 = same strength to the edge, 0 = soft edge")]
        [Range(0f, 1f)] public float hardness = 0.55f;
        [Tooltip("a spray bottle: wets the grime instead of scrubbing it")]
        public bool sprays;
        [Tooltip("how well it gets crusted patches off, 1 = fully. A soft rag barely moves them, that is the brush's job")]
        [Range(0f, 1f)] public float onCrust = 1f;
        [Tooltip("one line on what it is for, shown under the tools and on the help card")]
        public string tip;
        [Tooltip("the sound while this tool works on the item. Empty = the bench's scrub loop")]
        public AudioClip loop;
        [Range(0f, 1f)] public float loopVolume = 0.45f;
    }

    public Grade[] grades;
    [Tooltip("key 1, 2, 3... in order")]
    public Tool[] tools;

    [Header("Water")]
    [Tooltip("how fast grime comes off when it is dry, as a part of the tool's strength")]
    [Range(0.05f, 1f)] public float dryScrub = 0.18f;
    [Tooltip("and when it is soaked. Spray first, then scrub: about four times faster")]
    [Min(1f)] public float wetScrub = 1.8f;
    [Tooltip("seconds a soaked spot takes to dry again")]
    [Min(1f)] public float drySeconds = 12f;
    [Tooltip("how far one spritz spreads over the item, in metres from where it lands")]
    [Range(0.01f, 0.3f)] public float sprayRadius = 0.08f;
    [Tooltip("spritzes per second while the button is held")]
    [Min(1f)] public float sprayRate = 6f;
    public AudioClip[] spraySounds;
    [Tooltip("water dripping off a soaked item now and then")]
    public AudioClip[] dripSounds;
    public Material mistMaterial;

    [Tooltip("scrubbing this much of the grime off counts as spotless (100%). The last specks sit in creases")]
    [Range(0.5f, 1f)] public float cleanEnough = 0.85f;
    [Tooltip("texture size of the grime layer. 256 is plenty")]
    [Min(64)] public int dirtResolution = 256;
    [Tooltip("how far the grime layer floats off the model, in metres")]
    [Min(0.0001f)] public float dirtOffset = 0.0012f;
    [Tooltip("degrees per second when turning the item with A/D")]
    public float turnSpeed = 120f;

    [Header("Look")]
    [Tooltip("URP Lit, transparent. Its base map is replaced by the grime of each item")]
    public Material dirtMaterial;
    [Tooltip("bubbles where the tool scrubs. Optional")]
    public Material foamMaterial;

    [Header("Sound")]
    public AudioClip scrubLoop;
    public AudioClip finished;
    public AudioClip failed;
    [Tooltip("a small tink for every 10% that comes off, a little higher each time")]
    public AudioClip stepChime;
    [Tooltip("putting one tool down for the other")]
    public AudioClip toolSwitch;
    [Tooltip("the turntable under the item while it turns")]
    public AudioClip turnLoop;

    public Grade GradeFor(ConditionSO condition)
    {
        if (grades == null || condition == null) return null;
        foreach (Grade g in grades)
            if (g != null && g.condition == condition) return g;
        return null;
    }
}
