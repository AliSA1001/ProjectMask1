using UnityEngine;

// an old record player. Look at it and press E to put the record on or lift the needle. The record spins while
// it plays. The music comes from the gramophone itself, so it gets quieter across the room and through the walls
public class Gramophone : MonoBehaviour, IInteractable, IInteractionPrompt
{
    [SerializeField] private Transform record;
    [Tooltip("axis the record turns around, in its parent's space")]
    [SerializeField] private Vector3 axis = Vector3.up;
    [SerializeField] private float rpm = 78f;
    [SerializeField] private AudioClip music;
    [Range(0f, 1f)] [SerializeField] private float volume = 0.45f;
    [SerializeField] private float range = 14f;
    [SerializeField] private AudioClip needle;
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
