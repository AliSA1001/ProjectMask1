using System.Collections;
using UnityEngine;
using UnityEngine.Audio;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class TransitionSounds : MonoBehaviour
{
    [Tooltip("Leave empty to use the Ambience group from the Audio Manager")]
    [SerializeField] private AudioMixerGroup output;

    [Header("Bell")]
    [SerializeField] private AudioClip bell;
    [SerializeField] private bool bellAtNight = true;
    [SerializeField] private bool bellInMorning = true;
    [Tooltip("Seconds after the transition starts")]
    [SerializeField, Min(0f)] private float bellDelay = 1.5f;
    [SerializeField, Range(0f, 1f)] private float bellVolume = 0.8f;

    [Header("Wind at night, birds in the morning")]
    [SerializeField] private AudioClip nightSound;
    [SerializeField] private AudioClip morningSound;
    [SerializeField, Range(0f, 1f)] private float volume = 0.7f;
    [SerializeField, Min(0.01f)] private float fadeIn = 1.5f;
    [SerializeField, Min(0.01f)] private float fadeOut = 2f;
    [Tooltip("Stops after this many seconds, even if the transition is still showing")]
    [SerializeField, Min(1f)] private float longest = 15f;

    private AudioSource bellSource, loopSource;
    private Coroutine playing;
    private bool wasNight;

    public bool IsPlaying => playing != null;

    private void Awake()
    {
        bellSource = MakeSource("Transition Bell", false);
        loopSource = MakeSource("Transition Ambience", true);
    }

    private void Start()
    {
        if (output == null && AudioManager.Instance != null) output = AudioManager.Instance.AmbienceGroup;
        bellSource.outputAudioMixerGroup = output;
        loopSource.outputAudioMixerGroup = output;

     
        if (bell != null) bell.LoadAudioData();
        if (nightSound != null) nightSound.LoadAudioData();
        if (morningSound != null) morningSound.LoadAudioData();

        DayCycleManager cycle = DayCycleManager.Instance;
        if (cycle == null) return;
        wasNight = cycle.IsNight;
        cycle.OnNightStarted += OnNight;
        cycle.OnMorningStarted += OnMorning;
    }

    private void OnDestroy()
    {
        if (DayCycleManager.Instance == null) return;
        DayCycleManager.Instance.OnNightStarted -= OnNight;
        DayCycleManager.Instance.OnMorningStarted -= OnMorning;
    }

    private void OnDisable()
    {
        if (playing != null) StopCoroutine(playing);
        playing = null;
        if (loopSource != null) loopSource.Stop();
    }

    private void OnNight(int day)
    {
        wasNight = true;
        Play(true);
    }

    private void OnMorning(int day)
    {
       
        if (!wasNight) return;
        wasNight = false;
        Play(false);
    }

    public void Play(bool toNight)
    {
        if (!isActiveAndEnabled) return;
        if (playing != null) StopCoroutine(playing);
        playing = StartCoroutine(Playing(toNight));
    }

    private IEnumerator Playing(bool toNight)
    {
        float start = Time.unscaledTime;
        bool ringIt = bell != null && (toNight ? bellAtNight : bellInMorning);
        AudioClip clip = toNight ? nightSound : morningSound;

        if (clip != null && loopSource.clip != clip)
        {
            loopSource.Stop();
            loopSource.clip = clip;
            loopSource.volume = 0f;
        }
        if (clip != null && !loopSource.isPlaying) loopSource.Play();
        if (clip == null) loopSource.Stop();

    
        yield return null;

        while (true)
        {
            float time = Time.unscaledTime - start;
            if (ringIt && time >= bellDelay)
            {
                ringIt = false;
                bellSource.PlayOneShot(bell, bellVolume);
            }

            bool showing = DayTransition.Instance != null && DayTransition.Instance.IsPlaying;
            if ((!showing && !ringIt) || time >= longest) break;

            if (clip != null) loopSource.volume = Mathf.MoveTowards(loopSource.volume, volume, Time.unscaledDeltaTime * volume / fadeIn);
            yield return null;
        }

        if (clip != null)
        {
            float from = Mathf.Max(loopSource.volume, 0.01f);
            while (loopSource.volume > 0f)
            {
                loopSource.volume = Mathf.MoveTowards(loopSource.volume, 0f, Time.unscaledDeltaTime * from / fadeOut);
                yield return null;
            }
            loopSource.Stop();
        }
        playing = null;
    }

    private AudioSource MakeSource(string sourceName, bool loop)
    {
        GameObject holder = new GameObject(sourceName);
        holder.transform.SetParent(transform, false);
        AudioSource source = holder.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f;
        return source;
    }

    [ContextMenu("Test: night sounds")]
    private void TestNight()
    {
        if (Application.isPlaying) Play(true);
    }

    [ContextMenu("Test: morning sounds")]
    private void TestMorning()
    {
        if (Application.isPlaying) Play(false);
    }

#if UNITY_EDITOR
    // fills the three sounds from the Audio folder when the script is added
    private void Reset()
    {
        bell = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/juri/Audio/Ambeint/bell morning.mp3");
        nightSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/juri/Audio/Ambeint/wind.mp3");
        morningSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/juri/Audio/Ambeint/birds.mp3");
    }
#endif
}