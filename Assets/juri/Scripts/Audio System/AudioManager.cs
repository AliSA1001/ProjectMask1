using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    public enum Channel { UI, SFX }

    [Serializable]
    public class Sound
    {
        public string name;
        public Channel channel = Channel.UI;
        public AudioClip[] clips = new AudioClip[0];
        [Range(0f, 1f)] public float volume = 1f;
        [Range(0f, 0.3f)] public float pitchChange = 0.05f;
    }

    [Header("Mixer")]
    [SerializeField] private AudioMixer mixer;
    [SerializeField] private AudioMixerGroup musicGroup;
    [SerializeField] private AudioMixerGroup ambienceGroup;
    [SerializeField] private AudioMixerGroup sfxGroup;
    [SerializeField] private AudioMixerGroup uiGroup;

    [Header("Music (leave empty until the songs are ready)")]
    [SerializeField] private AudioClip dayMusic;
    [SerializeField] private AudioClip nightMusic;
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.6f;
    [SerializeField, Min(0.1f)] private float musicFade = 4f;

    [Header("Morning bell")]
    [SerializeField] private AudioClip morningBell;
    [SerializeField, Range(0f, 1f)] private float bellVolume = 0.8f;
    [SerializeField, Min(0f)] private float bellDelay = 1.5f;

    [Header("Sounds other scripts play by name")]
    [SerializeField] private Sound[] sounds = new Sound[0];

    public static readonly string[] VolumeNames = { "Master", "Music", "Ambience", "SFX", "UI" };

    public AudioMixerGroup AmbienceGroup => ambienceGroup;

    private const int Voices = 6;

    private AudioSource musicNow, musicOld, bell;
    private readonly List<AudioSource> uiVoices = new List<AudioSource>();
    private readonly List<AudioSource> sfxVoices = new List<AudioSource>();
    private int nextUi, nextSfx;
    private AudioClip musicOverride;
    private bool hasMusicOverride;
    private bool wasNight;
    private float bellAt = -1f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;

        musicNow = MakeSource("Music A", musicGroup, true);
        musicOld = MakeSource("Music B", musicGroup, true);
        bell = MakeSource("Bell", ambienceGroup, false);

        for (int i = 0; i < Voices; i++)
        {
            uiVoices.Add(MakeSource("UI " + (i + 1), uiGroup, false));
            sfxVoices.Add(MakeSource("SFX " + (i + 1), sfxGroup, false));
        }
    }

    private void Start()
    {
       
        foreach (string channel in VolumeNames)
        {
            if (PlayerPrefs.HasKey("Volume" + channel)) ApplyVolume(channel, GetVolume(channel));
        }

        wasNight = IsNight();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        float step = Time.unscaledDeltaTime;
        bool isNight = IsNight();

        if (wasNight && !isNight && morningBell != null) bellAt = Time.unscaledTime + bellDelay;
        wasNight = isNight;
        if (bellAt >= 0f && Time.unscaledTime >= bellAt)
        {
            bellAt = -1f;
            bell.PlayOneShot(morningBell, bellVolume);
        }

        UpdateMusic(isNight, step);
    }

   
    public static void Play(string soundName)
    {
        if (Instance != null) Instance.PlaySound(soundName);
    }

    public void PlaySound(string soundName)
    {
        Sound sound = Find(soundName);
        if (sound == null)
        {
            Debug.LogWarning("AudioManager: no sound called '" + soundName + "'");
            return;
        }
        if (sound.clips == null || sound.clips.Length == 0) return;

        AudioClip clip = sound.clips[UnityEngine.Random.Range(0, sound.clips.Length)];
        if (clip == null) return;

        AudioSource voice;
        if (sound.channel == Channel.UI)
        {
            voice = uiVoices[nextUi];
            nextUi = (nextUi + 1) % uiVoices.Count;
        }
        else
        {
            voice = sfxVoices[nextSfx];
            nextSfx = (nextSfx + 1) % sfxVoices.Count;
        }
        voice.clip = clip;
        voice.volume = sound.volume;
        voice.pitch = 1f + UnityEngine.Random.Range(-sound.pitchChange, sound.pitchChange);
        voice.Play();
    }

    private Sound Find(string soundName)
    {
        foreach (Sound sound in sounds)
        {
            if (sound != null && string.Equals(sound.name, soundName, StringComparison.OrdinalIgnoreCase)) return sound;
        }
        return null;
    }

    public void SetMusic(AudioClip clip)
    {
        musicOverride = clip;
        hasMusicOverride = clip != null;
    }

    private void UpdateMusic(bool isNight, float step)
    {
        AudioClip wanted = hasMusicOverride ? musicOverride : (isNight ? nightMusic : dayMusic);
        if (musicNow.clip != wanted)
        {
            AudioSource old = musicNow;
            musicNow = musicOld;
            musicOld = old;
            musicNow.Stop();
            musicNow.clip = wanted;
            musicNow.volume = 0f;
            if (wanted != null) musicNow.Play();
        }

        float speed = step / musicFade;
        musicNow.volume = Mathf.MoveTowards(musicNow.volume, wanted != null ? musicVolume : 0f, speed);
        musicOld.volume = Mathf.MoveTowards(musicOld.volume, 0f, speed);
        if (musicOld.isPlaying && musicOld.volume <= 0f) musicOld.Stop();
    }

 

    public void SetVolume(string channel, float value)
    {
        value = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat("Volume" + channel, value);
        ApplyVolume(channel, value);
    }

    public float GetVolume(string channel)
    {
        return PlayerPrefs.GetFloat("Volume" + channel, 1f);
    }

    private void ApplyVolume(string channel, float value)
    {
        if (mixer != null) mixer.SetFloat(channel + "Volume", value > 0.0001f ? Mathf.Log10(value) * 20f : -80f);
    }

    private static bool IsNight()
    {
        return DayCycleManager.Instance != null && DayCycleManager.Instance.IsNight;
    }

    private AudioSource MakeSource(string sourceName, AudioMixerGroup group, bool loop)
    {
        GameObject holder = new GameObject("Audio " + sourceName);
        holder.transform.SetParent(transform, false);
        AudioSource source = holder.AddComponent<AudioSource>();
        source.outputAudioMixerGroup = group;
        source.loop = loop;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        return source;
    }

#if UNITY_EDITOR
    private const string AudioFolder = "Assets/juri/Audio";

    private void Reset()
    {
        FillSounds();
    }

    [ContextMenu("Fill sounds from the Audio folder")]
    private void FillSounds()
    {
        Undo.RecordObject(this, "Fill sounds");

        foreach (string guid in AssetDatabase.FindAssets("t:AudioMixer", new[] { AudioFolder }))
        {
            mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AssetDatabase.GUIDToAssetPath(guid));
            if (mixer != null) break;
        }
        if (mixer != null)
        {
            musicGroup = Group("Music");
            ambienceGroup = Group("Ambience");
            sfxGroup = Group("SFX");
            uiGroup = Group("UI");
        }
        else Debug.LogWarning("AudioManager: no Audio Mixer inside " + AudioFolder);

        morningBell = Clip("bell morning");

        sounds = new[]
        {
            new Sound { name = "Click", clips = new[] { Clip("click") }, volume = 0.8f },
            new Sound { name = "BookOpen", clips = new[] { Clip("book open") } },
            new Sound { name = "BookClose", clips = new[] { Clip("book closed") } },
            new Sound { name = "PageTurn", clips = new[] { Clip("page turned") }, pitchChange = 0.1f },
        };

        EditorUtility.SetDirty(this);
    }

    private AudioMixerGroup Group(string groupName)
    {
        AudioMixerGroup[] found = mixer.FindMatchingGroups("Master/" + groupName);
        if (found.Length > 0) return found[0];
        Debug.LogWarning("AudioManager: the mixer has no group called '" + groupName + "'");
        return null;
    }

    public static AudioClip Clip(string file)
    {
        foreach (string guid in AssetDatabase.FindAssets(file + " t:AudioClip", new[] { AudioFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!string.Equals(System.IO.Path.GetFileNameWithoutExtension(path), file, StringComparison.OrdinalIgnoreCase)) continue;
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip != null) return clip;
        }
        Debug.LogWarning("AudioManager: no sound file called '" + file + "' inside " + AudioFolder);
        return null;
    }
#endif
}