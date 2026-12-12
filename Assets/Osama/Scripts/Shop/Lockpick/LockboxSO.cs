using UnityEngine;

// one kind of locked box: how hard the lock is and what is inside
[CreateAssetMenu(fileName = "Lockbox", menuName = "Shop/Minigames/Lockbox")]
public class LockboxSO : ScriptableObject
{
    [Tooltip("name in the prompt and on the lockpicking screen. Empty = the asset's file name")]
    public string displayName = "Iron-bound Strongbox";
    [Tooltip("pins to set, one after the other")]
    [Range(1, 6)] public int pins = 3;
    [Tooltip("how wide each pin's sweet spot is, in degrees either side. Smaller = harder")]
    [Range(1f, 30f)] public float sweetSpot = 9f;
    [Tooltip("seconds a pick survives being forced before it snaps")]
    [Min(0.1f)] public float strainSeconds = 1.4f;
    [Tooltip("what comes out of the box once it is open")]
    public LootTableSO loot;

    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
}
