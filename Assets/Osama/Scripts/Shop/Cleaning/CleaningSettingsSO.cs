using System;
using UnityEngine;

// tuning for the cleaning bench. One asset, every number in here is safe to play with
[CreateAssetMenu(fileName = "CleaningSettings", menuName = "Shop/Minigames/Cleaning Settings")]
public class CleaningSettingsSO : ScriptableObject
{
    // one row per condition: how long the bench gives an item in that state and what its grime looks like
    [Serializable]
    public class Grade
    {
        [Tooltip("the condition this row is for: how long the bench gives it and how much grime it carries")]
        public ConditionSO condition;
        [Tooltip("seconds on the bench clock for an item in this condition. When it runs out, whatever came off still counts")]
        [Min(5f)] public float seconds = 30f;
        [Tooltip("how much of the surface starts dirty")]
        [Range(0.1f, 1f)] public float coverage = 0.8f;
        [Tooltip("how many passes of the brush the thickest grime needs")]
        [Min(0.2f)] public float thickness = 1.5f;
        [Tooltip("colour of the grime painted over the item")]
        public Color dirtColor = new Color(0.27f, 0.2f, 0.13f);
    }

    // one cleaning tool the player can switch to at the bench (brush, rag, spray bottle)
    [Serializable]
    public class Tool
    {
        [Tooltip("name in the tool bar and on the help card, shown in capitals")]
        public string displayName = "Brush";
        [Tooltip("picture in the tool bar, on the help card and as the mouse cursor while this tool is held")]
        public Sprite icon;
        [Header("Scrubbing")]
        [Tooltip("old: size as a part of the texture. Only used when Size is 0")]
        [Range(0.005f, 0.3f)] public float radius = 0.045f;
        [Tooltip("how far the tool reaches around the point it is on, in metres")]
        [Range(0f, 0.2f)] public float size = 0.025f;
        [Tooltip("grime one full pass takes off right under the middle of the tool. A tool only works while it moves: "
               + "the work is the distance rubbed over the surface")]
        [Min(0f)] public float strength = 1.5f;
        [Tooltip("1 = same strength to the edge, 0 = soft edge")]
        [Range(0f, 1f)] public float hardness = 0.55f;
        [Header("Crust and mud")]
        [Tooltip("a spray bottle: wets the grime instead of scrubbing it")]
        public bool sprays;
        [Tooltip("how well it gets crusted patches off, 1 = fully. A soft rag barely moves them, that is the brush's job")]
        [Range(0f, 1f)] public float onCrust = 1f;
        [Tooltip("how much of the mud under it one pass lifts: 2 takes most of it (a rag), 0.3 only pushes it about (a brush)")]
        [Min(0f)] public float pickUp = 0.3f;
        [Tooltip("of the soaked grime it scrapes loose, the share left behind on the item as mud. A brush churns, a rag soaks it up")]
        [Range(0f, 1f)] public float churn;
        [Header("Look and sound")]
        [Tooltip("width of the lines it leaves in the grime, in metres: bristle lines, wipe marks. 0 = an even wipe")]
        [Range(0f, 0.02f)] public float streak;
        [Tooltip("how strongly those lines show. 0 = hardly at all, 1 = deep stripes")]
        [Range(0f, 1f)] public float streakContrast = 0.4f;
        [Tooltip("one line on what it is for, shown under the tools and on the help card")]
        public string tip;
        [Tooltip("the sound while this tool works on the item. Empty = the bench's scrub loop")]
        public AudioClip loop;
        [Tooltip("volume of that sound at a brisk scrub, 0..1. Slower rubbing plays it quieter")]
        [Range(0f, 1f)] public float loopVolume = 0.45f;
    }

    [Tooltip("one row per condition (Filthy, Dirty...). A condition with no row here can't go on the bench")]
    public Grade[] grades;
    [Tooltip("the tools at the bench, picked with keys 1, 2, 3... in this order")]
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
    [Tooltip("one spritz of the spray bottle, a random one of these")]
    public AudioClip[] spraySounds;
    [Tooltip("water dripping off a soaked item now and then")]
    public AudioClip[] dripSounds;
    [Tooltip("particle material for the water beads off a spritz. Empty = a plain soft dot (only when Foam Material is set)")]
    public Material mistMaterial;

    [Header("Bench")]
    [Tooltip("scrubbing this much of the grime off counts as spotless (100%). The last specks sit in creases")]
    [Range(0.5f, 1f)] public float cleanEnough = 0.85f;
    [Tooltip("texture size of the grime layer. 512 keeps the edges of the dirt smooth up close, 256 is lighter")]
    [Min(64)] public int dirtResolution = 512;
    [Tooltip("how far the grime layer floats off the model, in metres")]
    [Min(0.0001f)] public float dirtOffset = 0.0012f;
    [Tooltip("degrees per second when turning the item with A/D")]
    public float turnSpeed = 120f;
    [Tooltip("bookkeeping for the builder: which round of default numbers this asset has had. Leave it alone, lowering it lets the builder overwrite the tool numbers")]
    public int tuning;

    [Header("Look")]
    [Tooltip("URP Lit, transparent. Its base map is replaced by the grime of each item")]
    public Material dirtMaterial;
    [Tooltip("bubbles where the tool scrubs. Optional")]
    public Material foamMaterial;

    [Header("Sound")]
    [Tooltip("scrubbing sound for any tool without a Loop of its own")]
    public AudioClip scrubLoop;
    [Tooltip("done at the bench and some grime came off, even if the clock ran out")]
    public AudioClip finished;
    [Tooltip("done at the bench and nothing came off")]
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
