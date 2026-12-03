using UnityEngine;

// the noises of the cup game: a cup going up, the cups sliding around, the pointer moving,
// the pick and the win / lose sting. Every clip is optional, an empty one just stays quiet.
// Sits on the table next to CupGameTable and only listens, it never touches the game itself
public class CupGameAudio : MonoBehaviour
{
    [Tooltip("Found automatically if empty")]
    [SerializeField] private CupGameTable table;
    [Tooltip("Found automatically, one gets added if the object has none")]
    [SerializeField] private AudioSource source;

    [Header("Clips")]
    [SerializeField] private AudioClip lift;
    [SerializeField] private AudioClip swap;
    [SerializeField] private AudioClip move;
    [SerializeField] private AudioClip pick;
    [SerializeField] private AudioClip win;
    [SerializeField] private AudioClip lose;

    [Header("Mix")]
    [SerializeField, Range(0f, 1f)] private float volume = 0.8f;
    [Tooltip("A bit of random pitch so a fast shuffle does not sound like a machine")]
    [SerializeField, Range(0f, 0.5f)] private float pitchJitter = 0.12f;

    private void Awake()
    {
        if (table == null) table = GetComponentInParent<CupGameTable>();
        if (table == null) table = FindFirstObjectByType<CupGameTable>();

        if (source == null) source = GetComponent<AudioSource>();
        if (source == null)
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f; // comes out of the table, not out of nowhere
            source.rolloffMode = AudioRolloffMode.Linear;
            source.maxDistance = 14f;
        }
    }

    private void Start()
    {
        if (table == null) return;

        table.OnCupLifted += PlayLift;
        table.OnSwapped += PlaySwap;
        table.OnSelectionChanged += PlayMove;
        table.OnPicked += PlayPick;
        table.OnRoundEnded += PlayResult;
    }

    private void OnDestroy()
    {
        if (table == null) return;

        table.OnCupLifted -= PlayLift;
        table.OnSwapped -= PlaySwap;
        table.OnSelectionChanged -= PlayMove;
        table.OnPicked -= PlayPick;
        table.OnRoundEnded -= PlayResult;
    }

    private void PlayLift() => Play(lift, pitchJitter * 0.5f);

    private void PlaySwap() => Play(swap, pitchJitter);

    private void PlayMove(int selection) => Play(move, pitchJitter);

    private void PlayPick() => Play(pick, 0f);

    private void PlayResult(bool won, int payout) => Play(won ? win : lose, 0f);

    private void Play(AudioClip clip, float jitter)
    {
        if (clip == null || source == null) return;

        source.pitch = 1f + Random.Range(-jitter, jitter);
        source.PlayOneShot(clip, volume);
    }
}
