using UnityEngine;
using UnityEngine.Audio;

// A sound that lives somewhere in the world, like birds in a tree or a gust of wind.
// It plays only at the hours you pick, and gets quiet and muffled while the player is inside an IndoorZone.
// Name the object "Birds" or "Wind" before adding this and it sets itself up.
public class AmbientSound : MonoBehaviour
{
    public enum Pattern { Loop, NowAndThen }

    [Header("Sound")]
    [SerializeField] private AudioClip[] clips = new AudioClip[0];
    [SerializeField, Range(0f, 1f)] private float volume = 0.6f;
    [Tooltip("Leave empty to use the Ambience group from the AudioManager.")]
    [SerializeField] private AudioMixerGroup output;

    [Header("When it plays")]
    [SerializeField, Range(0f, 24f)] private float fromHour = 6f;
    [SerializeField, Range(0f, 24f)] private float toHour = 12f;
    [SerializeField] private bool playAtNight;
    [Tooltip("Loop: plays the whole time it is allowed. Now And Then: plays once, waits, plays again.")]
    [SerializeField] private Pattern pattern = Pattern.Loop;
    [Tooltip("Seconds of quiet between two plays (Now And Then only).")]
    [SerializeField] private Vector2 waitBetween = new Vector2(15f, 45f);
    [SerializeField, Min(0.05f)] private float fade = 3f;

    [Header("3D")]
    [SerializeField, Min(0.1f)] private float fullVolumeDistance = 8f;
    [SerializeField, Min(0.2f)] private float silentDistance = 35f;
    [Tooltip("Every time it plays, it comes from a new spot around the player (good for wind).")]
    [SerializeField] private bool comeFromRandomSpots;
    [SerializeField] private Vector2 spotDistance = new Vector2(10f, 25f);

    [Header("While the player is inside a building")]
    [SerializeField, Range(0f, 1f)] private float indoorVolume = 0.15f;
    [Tooltip("Lower = more muffled, like hearing it through a wall.")]
    [SerializeField, Range(200f, 22000f)] private float indoorMuffle = 900f;

    private AudioSource source;
    private AudioLowPassFilter muffle;
    private float level;
    private float inside;
    private float nextPlay;

    private void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.dopplerLevel = 0f;
        muffle = gameObject.AddComponent<AudioLowPassFilter>();
        muffle.cutoffFrequency = 22000f;
    }

    private void Start()
    {
        if (output == null && AudioManager.Instance != null) output = AudioManager.Instance.AmbienceGroup;
        source.outputAudioMixerGroup = output;
        nextPlay = Time.unscaledTime + Random.Range(0f, waitBetween.y * 0.5f);
    }

    private void Update()
    {
        float step = Time.unscaledDeltaTime;
        bool allowed = Allowed();

        source.minDistance = fullVolumeDistance;
        source.maxDistance = Mathf.Max(fullVolumeDistance + 0.1f, silentDistance);

        if (pattern == Pattern.Loop)
        {
            source.loop = true;
            if (allowed && !source.isPlaying && Pick(out AudioClip clip))
            {
                source.clip = clip;
                source.time = Random.Range(0f, clip.length * 0.9f);
                source.Play();
            }
        }
        else
        {
            source.loop = false;
            if (allowed && !source.isPlaying && Time.unscaledTime >= nextPlay && Pick(out AudioClip clip))
            {
                if (comeFromRandomSpots) MoveNearPlayer();
                source.clip = clip;
                source.Play();
                level = 1f;
                nextPlay = Time.unscaledTime + clip.length + Random.Range(waitBetween.x, waitBetween.y);
            }
        }

        level = Mathf.MoveTowards(level, allowed ? 1f : 0f, step / fade);
        if (!allowed && level <= 0f && source.isPlaying) source.Stop();

        inside = Mathf.MoveTowards(inside, IndoorZone.ListenerInside ? 1f : 0f, step / 0.6f);
        source.volume = volume * level * Mathf.Lerp(1f, indoorVolume, inside);
        muffle.cutoffFrequency = Mathf.Lerp(22000f, indoorMuffle, inside);
    }

    private bool Allowed()
    {
        DayCycleManager days = DayCycleManager.Instance;
        if (days == null) return true;
        if (days.IsNight) return playAtNight;

        float hour = days.CurrentHour;
        return fromHour <= toHour ? hour >= fromHour && hour < toHour : hour >= fromHour || hour < toHour;
    }

    private bool Pick(out AudioClip clip)
    {
        clip = clips.Length > 0 ? clips[Random.Range(0, clips.Length)] : null;
        return clip != null;
    }

    private void MoveNearPlayer()
    {
        Transform player = IndoorZone.Listener;
        if (player == null) return;
        Vector2 flat = Random.insideUnitCircle.normalized * Random.Range(spotDistance.x, spotDistance.y);
        transform.position = player.position + new Vector3(flat.x, Random.Range(2f, 6f), flat.y);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, fullVolumeDistance);
        Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.25f);
        Gizmos.DrawWireSphere(transform.position, silentDistance);
    }

#if UNITY_EDITOR
    private void Reset()
    {
        string lower = name.ToLowerInvariant();
        if (lower.Contains("wind")) PresetWind();
        else if (lower.Contains("bird")) PresetBirds();
    }

    [ContextMenu("Preset: Birds (morning, in one place)")]
    private void PresetBirds()
    {
        UnityEditor.Undo.RecordObject(this, "Birds preset");
        clips = new[] { AudioManager.Clip("birds") };
        volume = 0.6f;
        fromHour = 6f;
        toHour = 12f;
        playAtNight = false;
        pattern = Pattern.Loop;
        fade = 4f;
        fullVolumeDistance = 8f;
        silentDistance = 35f;
        comeFromRandomSpots = false;
        indoorVolume = 0.1f;
        indoorMuffle = 800f;
        UnityEditor.EditorUtility.SetDirty(this);
    }

    [ContextMenu("Preset: Wind (now and then, from around the player)")]
    private void PresetWind()
    {
        UnityEditor.Undo.RecordObject(this, "Wind preset");
        clips = new[] { AudioManager.Clip("wind") };
        volume = 0.5f;
        fromHour = 0f;
        toHour = 24f;
        playAtNight = true;
        pattern = Pattern.NowAndThen;
        waitBetween = new Vector2(12f, 40f);
        fade = 2f;
        fullVolumeDistance = 15f;
        silentDistance = 60f;
        comeFromRandomSpots = true;
        spotDistance = new Vector2(10f, 25f);
        indoorVolume = 0.25f;
        indoorMuffle = 600f;
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}