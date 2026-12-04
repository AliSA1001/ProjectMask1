using UnityEngine;

// how lockpicking feels, for every box. The box itself (LockboxSO) says how hard it is
[CreateAssetMenu(fileName = "LockpickSettings", menuName = "Shop/Minigames/Lockpick Settings")]
public class LockpickSettingsSO : ScriptableObject
{
    [Tooltip("picks the player starts the game with")]
    [Min(0)] public int startingPicks = 6;

    [Header("Feel")]
    [Tooltip("how far the pick swings either way, in degrees")]
    [Range(30f, 90f)] public float pickRange = 80f;
    [Tooltip("degrees of pick per pixel of mouse movement")]
    [Min(0.01f)] public float mouseSensitivity = 0.22f;
    [Tooltip("how fast the lock turns while you hold tension")]
    [Min(0.1f)] public float turnSpeed = 1.6f;
    [Tooltip("how fast it springs back when you let go")]
    [Min(0.1f)] public float springBack = 3f;
    [Tooltip("degrees away from the sweet spot where the lock still turns a little")]
    [Min(1f)] public float give = 55f;

    [Header("Listening")]
    [Tooltip("the pins click while you move the pick: quicker and higher the closer you are. Degrees from the sweet spot where that starts")]
    [Min(5f)] public float hearingRange = 50f;
    [Tooltip("seconds between two clicks: x right on the sweet spot, y far away from it")]
    public Vector2 tickInterval = new Vector2(0.05f, 0.35f);
    [Tooltip("pitch of the clicks: x far away from the sweet spot, y right on it")]
    public Vector2 tickPitch = new Vector2(0.8f, 1.6f);

    [Header("Models")]
    [Tooltip("the pick the player moves in the lock. Empty = no pick shown")]
    public GameObject pickModel;
    [Tooltip("the tension wrench that turns the lock. Empty = no wrench shown")]
    public GameObject wrenchModel;

    [Header("Sound")]
    [Tooltip("a pin answering the pick as it moves")]
    public AudioClip tick;
    [Tooltip("a pin clicking into place")]
    public AudioClip pinSet;
    [Tooltip("loop while the pick is forced, louder the closer it is to snapping")]
    public AudioClip strainLoop;
    [Tooltip("a pick breaking")]
    public AudioClip snap;
    [Tooltip("the last pin is set and the lock gives")]
    public AudioClip unlock;
    [Tooltip("the lid of the box swinging open")]
    public AudioClip lidOpen;
}
