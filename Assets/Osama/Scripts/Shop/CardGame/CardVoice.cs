using System;
using UnityEngine;

// the opponent's mouth: plays his lines from where his mask is, one at a time, and tells the screen what to write
[AddComponentMenu("Shop/Cards/Card Voice")]
public class CardVoice : MonoBehaviour
{
    [Tooltip("His breath behind the mask while somebody sits at the table, loops. Optional")]
    [SerializeField] private AudioClip breath;
    [Tooltip("Volume of the breath, 0..1")]
    [Range(0f, 1f)] [SerializeField] private float breathVolume = 0.25f;
    [Tooltip("Volume of his lines, 0..1")]
    [Range(0f, 1f)] [SerializeField] private float volume = 1f;
    [Tooltip("How much the voice comes from where he sits. 0 = the same in both ears, 1 = fully from him")]
    [Range(0f, 1f)] [SerializeField] private float fromHim = 0.75f;
    [Tooltip("How far away he can still be heard, in metres")]
    [SerializeField, Min(1f)] private float range = 9f;
    [Tooltip("How long a subtitle stays after the line, in seconds")]
    [SerializeField, Min(0f)] private float subtitleStays = 0.6f;

    // the text he is saying, null = he is done
    public event Action<string> OnLine;

    public bool IsTalking => Time.time < until;
    public float Loudness { get; private set; } // 0..1, his head moves with it

    private AudioSource mouth, lungs;
    private float until, subtitleUntil;
    private bool subtitleOn, breathing;
    private readonly float[] samples = new float[128];

    private void Awake()
    {
        mouth = Source(false);
        lungs = Source(true);
        lungs.clip = breath;
        lungs.volume = 0f;
    }

    private AudioSource Source(bool loop)
    {
        AudioSource s = gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = loop;
        s.spatialBlend = fromHim;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.minDistance = 1.5f;
        s.maxDistance = range;
        s.dopplerLevel = 0f;
        return s;
    }

    // chance: how likely he bothers to say something at all. Important lines cut off what he was saying,
    // the others wait for a better moment and are dropped while he talks
    public bool Say(CardVoiceSO voice, CardMoment moment, float chance = 1f, bool important = false)
    {
        if (voice == null || (IsTalking && !important) || UnityEngine.Random.value > chance) return false;
        CardVoiceSO.Line line = voice.Pick(moment);
        if (line == null) return false;

        mouth.Stop();
        float seconds = 1.1f + line.text.Length * 0.055f;
        if (line.clip != null)
        {
            seconds = line.clip.length;
            mouth.clip = line.clip;
            mouth.volume = volume;
            mouth.Play();
        }
        until = Time.time + seconds;
        subtitleUntil = until + subtitleStays;
        subtitleOn = true;
        OnLine?.Invoke(line.text);
        return true;
    }

    public void Quiet()
    {
        mouth.Stop();
        until = subtitleUntil = 0f;
        EndLine();
    }

    public void Breathe(bool on) => breathing = on;

    private void Update()
    {
        if (subtitleOn && Time.time > subtitleUntil) EndLine();

        float want = breathing && !IsTalking ? breathVolume : 0f;
        lungs.volume = Mathf.MoveTowards(lungs.volume, want, Time.deltaTime * 0.5f);
        if (lungs.clip != null && lungs.volume > 0f && !lungs.isPlaying) lungs.Play();
        else if (lungs.volume <= 0f && lungs.isPlaying) lungs.Stop();

        float loud = 0f;
        if (mouth.isPlaying)
        {
            mouth.GetOutputData(samples, 0);
            foreach (float s in samples) loud += s * s;
            loud = Mathf.Clamp01(Mathf.Sqrt(loud / samples.Length) * 6f);
        }
        Loudness = Mathf.Lerp(Loudness, loud, 1f - Mathf.Exp(-12f * Time.deltaTime));
    }

    private void EndLine()
    {
        if (!subtitleOn) return;
        subtitleOn = false;
        OnLine?.Invoke(null);
    }
}
