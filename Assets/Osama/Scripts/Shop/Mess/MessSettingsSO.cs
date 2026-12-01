using System;
using UnityEngine;

public enum MessKind
{
    Dust,
    Cobweb,
    Litter,
    Stain,
    Grime,
    Mud
}

// where the mess sits. Buying a new floor clears what lies on the floor, new walls clear the stains etc
public enum MessSurface
{
    None,
    Floor,
    Wall,
    Window,
    Ceiling
}

// what the player holds while cleaning it
public enum CleaningTool
{
    Broom,
    Rag,
    Hands
}

// how every kind of mess behaves: what the prompt says, how long it takes, what it sounds like and how fast it
// comes back. One asset for the whole shop (Assets > Create > Shop > Mess Settings)
[CreateAssetMenu(fileName = "MessSettings", menuName = "Shop/Mess Settings")]
public class MessSettingsSO : ScriptableObject
{
    [Serializable]
    public class Kind
    {
        public MessKind kind;
        [Tooltip("what the prompt calls it: Dust, Cobweb, Rubbish ...")]
        public string label = "Dust";
        [Tooltip("the action in the prompt: sweep, brush away, pick up ...")]
        public string verb = "Sweep";
        public CleaningTool tool = CleaningTool.Broom;
        [Tooltip("seconds of holding the key on a fully dirty spot")]
        [Min(0.2f)] public float cleanSeconds = 2.5f;
        [Tooltip("how much it counts against the cleanliness of the shop")]
        [Min(0f)] public float weight = 1f;

        [Header("Sound")]
        [Tooltip("plays while the key is held (broom strokes, a squeaky rag)")]
        public AudioClip loop;
        [Range(0f, 1f)] public float loopVolume = 0.6f;
        [Tooltip("short bits played as it goes (paper crunching as it gets picked up)")]
        public AudioClip[] bits;
        [Tooltip("seconds between two bits")]
        public float bitEvery = 0.6f;

        [Header("Look")]
        public Color puff = new Color(0.55f, 0.5f, 0.44f, 0.55f);

        [Header("Coming back")]
        [Tooltip("added back every new day on spots that regrow, picked between x and y")]
        public Vector2 regrowPerDay = new Vector2(0.15f, 0.35f);
    }

    public Kind[] kinds =
    {
        new Kind { kind = MessKind.Dust, label = "Dusty floor", verb = "Sweep", tool = CleaningTool.Broom, cleanSeconds = 2.6f, weight = 1f },
        new Kind { kind = MessKind.Cobweb, label = "Cobweb", verb = "Brush away", tool = CleaningTool.Broom, cleanSeconds = 1.4f, weight = 0.8f },
        new Kind { kind = MessKind.Litter, label = "Rubbish", verb = "Pick up", tool = CleaningTool.Hands, cleanSeconds = 1.8f, weight = 1.2f },
        new Kind { kind = MessKind.Stain, label = "Stain", verb = "Scrub", tool = CleaningTool.Rag, cleanSeconds = 3.2f, weight = 0.7f },
        new Kind { kind = MessKind.Grime, label = "Grimy window", verb = "Wipe", tool = CleaningTool.Rag, cleanSeconds = 2.8f, weight = 1f },
        new Kind { kind = MessKind.Mud, label = "Muddy footprints", verb = "Sweep", tool = CleaningTool.Broom, cleanSeconds = 1.6f, weight = 0.6f },
    };

    [Header("Every spot")]
    [Tooltip("the tiny chime when a spot is done")]
    public AudioClip doneSound;
    [Range(0f, 1f)] public float doneVolume = 0.45f;
    [Tooltip("a soft puff of dust at the end")]
    public AudioClip puffSound;
    [Tooltip("max distance from the camera to clean, so nobody sweeps the floor from across the room")]
    public float reach = 2.4f;

    [Header("Customers bring dirt in")]
    [Tooltip("chance that one customer coming through the door dirties a spot near it")]
    [Range(0f, 1f)] public float trafficChance = 0.35f;
    public float trafficAmount = 0.35f;

    public Kind Get(MessKind kind)
    {
        if (kinds != null)
            foreach (Kind k in kinds)
                if (k != null && k.kind == kind) return k;
        return null;
    }
}
