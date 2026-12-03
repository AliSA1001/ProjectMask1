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
    [Tooltip("the pins click while you move the pick: quicker and higher the closer you are")]
    [Min(5f)] public float hearingRange = 50f;
    public Vector2 tickInterval = new Vector2(0.05f, 0.35f);
    public Vector2 tickPitch = new Vector2(0.8f, 1.6f);

    [Header("Models")]
    public GameObject pickModel;
    public GameObject wrenchModel;

    [Header("Sound")]
    public AudioClip tick;
    public AudioClip pinSet;
    public AudioClip strainLoop;
    public AudioClip snap;
    public AudioClip unlock;
    public AudioClip lidOpen;
}
