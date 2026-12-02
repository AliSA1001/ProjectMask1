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
        [Tooltip("grime one full pass takes off right under the middle of the tool. A tool only works while it moves: "
               + "the work is the distance rubbed over the surface")]
        [Min(0f)] public float strength = 1.5f;
        [Tooltip("1 = same strength to the edge, 0 = soft edge")]
        [Range(0f, 1f)] public float hardness = 0.55f;
        [Tooltip("a spray bottle: wets the grime instead of scrubbing it")]
        public bool sprays;
        [Tooltip("how well it gets crusted patches off, 1 = fully. A soft rag barely moves them, that is the brush's job")]
        [Range(0f, 1f)] public float onCrust = 1f;
        [Tooltip("how much of the mud under it one pass lifts: 2 takes most of it (a rag), 0.3 only pushes it about (a brush)")]
        [Min(0f)] public float pickUp = 0.3f;
        [Tooltip("of the soaked grime it scrapes loose, the share left behind on the item as mud. A brush churns, a rag soaks it up")]
        [Range(0f, 1f)] public float churn;
        [Tooltip("width of the lines it leaves in the grime, in metres: bristle lines, wipe marks. 0 = an even wipe")]
        [Range(0f, 0.02f)] public float streak;
        [Range(0f, 1f)] public float streakContrast = 0.4f;
        [Tooltip("one line on what it is for, shown under the tools and on the help card")]
        public string tip;
        [Tooltip("the sound while this tool works on the item. Empty = the bench's scrub loop")]
        public AudioClip loop;
        [Range(0f, 1f)] public float loopVolume = 0.45f;
    }

    public Grade[] grades;
    [Tooltip("key 1, 2, 3... in order")]
    public Tool[] tools;

    [Header("Rubbing")]
    [Tooltip("holding the button down without moving still grinds a little: passes per second")]
    [Min(0f)] public float idlePasses = 0.3f;
    [Tooltip("metres per second of a brisk scrub. Faster than that the tool skims and each bit of speed counts for less")]
    [Min(0.1f)] public float fastestRub = 0.9f;

    [Header("Water")]
    [Tooltip("how fast dried crust comes off dry, as a part of the tool's strength")]
    [Range(0.02f, 1f)] public float dryScrub = 0.08f;
    [Tooltip("and soaked. Spray it, give it a moment, then scrub: about twenty times faster")]
    [Min(1f)] public float wetScrub = 1.8f;
    [Tooltip("the thin film of dust and grease, dry. A dry rag does shift it")]
    [Range(0.05f, 2f)] public float filmDryScrub = 0.6f;
    [Tooltip("and wet")]
    [Min(0.1f)] public float filmWetScrub = 1.4f;
    [Tooltip("seconds water takes to soak into dried crust and soften it")]
    [Min(0.05f)] public float soakSeconds = 1f;
    [Tooltip("seconds a soaked spot takes to dry again")]
    [Min(1f)] public float drySeconds = 12f;
    [Tooltip("how fast wet mud runs down the item")]
    [Min(0f)] public float mudFlow = 6f;
    [Tooltip("how fast mud left to dry sets back into a stain")]
    [Min(0f)] public float mudSets = 0.35f;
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
    [Tooltip("texture size of the grime layer. 512 keeps the edges of the dirt smooth up close, 256 is lighter")]
    [Min(64)] public int dirtResolution = 512;
    [Tooltip("how far the grime layer floats off the model, in metres")]
    [Min(0.0001f)] public float dirtOffset = 0.0012f;
    [Tooltip("degrees per second when turning the item with A/D")]
    public float turnSpeed = 120f;
    [Tooltip("bookkeeping for the builder: which round of default numbers this asset has had")]
    public int tuning;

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
