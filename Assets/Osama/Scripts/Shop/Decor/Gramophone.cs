using UnityEngine;

// an old record player. Look at it and press E to put the record on or lift the needle. The record spins while
// it plays. The music comes from the gramophone itself, so it gets quieter across the room and through the walls
[AddComponentMenu("Shop/Decor/Gramophone")]
public class Gramophone : MonoBehaviour, IInteractable, IInteractionPrompt
{
    [Header("Record")]
    [Tooltip("Child record that spins while the music plays. Optional")]
    [SerializeField] private Transform record;
    [Tooltip("axis the record turns around, in its parent's space")]
    [SerializeField] private Vector3 axis = Vector3.up;
    [Tooltip("How fast the record spins, in turns per minute")]
    [SerializeField] private float rpm = 78f;

    [Header("Sound")]
    [Tooltip("The music, loops while playing. Without it the gramophone cannot be played")]
    [SerializeField] private AudioClip music;
    [Tooltip("Music volume, 0..1. Only read when the game starts")]
    [Range(0f, 1f)] [SerializeField] private float volume = 0.45f;
    [Tooltip("Distance in metres where the music fades out to nothing. Only read when the game starts")]
    [SerializeField, Min(0f)] private float range = 14f;
    [Tooltip("Needle scratch played when the player starts or stops the record")]
    [SerializeField] private AudioClip needle;
    [Tooltip("Start playing as soon as the scene starts")]
    [SerializeField] private bool playOnStart = true;

    private AudioSource source;
    private float spin;
    private float speed;

    public bool IsPlaying => source != null && source.isPlaying;

    private void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.clip = music;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1.2f;
        source.maxDistance = range;
        source.volume = volume;
        source.dopplerLevel = 0f;
    }

    private void OnEnable()
    {
        if (playOnStart && music != null && source != null) source.Play();
    }

    private void Update()
    {
        // winds up and runs down instead of starting dead on time
        speed = Mathf.MoveTowards(speed, IsPlaying ? 1f : 0f, Time.deltaTime * 0.8f);
        if (record == null || speed <= 0f) return;

        spin += rpm / 60f * 360f * speed * Time.deltaTime;
        record.localRotation = Quaternion.AngleAxis(spin, axis) * baseRotation;
    }

    private Quaternion baseRotation = Quaternion.identity;

    private void Start()
    {
        if (record != null) baseRotation = record.localRotation;
    }

    public string GetPrompt()
    {
        if (music == null) return "Gramophone";
        return IsPlaying ? "Gramophone\n>Lift the needle" : "Gramophone\n>Play the record";
    }

    public void Interact()
    {
        if (music == null) return;
        Sfx.PlayAt(needle, transform.position, 0.6f, 1f, 6f);
        if (IsPlaying) source.Pause();
        else source.Play();
    }
}
