using UnityEngine;

// one 2D audio source for a mini-game: one-shots plus a single loop whose volume follows the action
// (scrubbing, a lock pick straining). Clips can be left empty, then it just stays quiet
public class StationAudio
{
    private readonly AudioSource shots;
    private readonly AudioSource loop;
    private readonly AudioSource second;

    public StationAudio(GameObject owner)
    {
        shots = owner.AddComponent<AudioSource>();
        shots.playOnAwake = false;
        shots.spatialBlend = 0f;

        loop = owner.AddComponent<AudioSource>();
        loop.playOnAwake = false;
        loop.loop = true;
        loop.spatialBlend = 0f;
        loop.volume = 0f;

        second = owner.AddComponent<AudioSource>();
        second.playOnAwake = false;
        second.loop = true;
        second.spatialBlend = 0f;
        second.volume = 0f;
    }

    public void Play(AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        if (clip == null) return;
        shots.pitch = pitch;
        shots.PlayOneShot(clip, volume);
    }

    public void SetLoop(AudioClip clip, float volume) => Drive(loop, clip, volume);

    // the loop's pitch, eased: a brisk scrub sounds a little higher than a slow one
    public void SetLoopPitch(float pitch) => loop.pitch = Mathf.MoveTowards(loop.pitch, pitch, Time.unscaledDeltaTime * 1.5f);

    // a second sound that can run beside the first (the turntable under the scrubbing, the lens on the felt)
    public void SetSecondLoop(AudioClip clip, float volume) => Drive(second, clip, volume);

    private static void Drive(AudioSource source, AudioClip clip, float volume)
    {
        if (clip == null)
        {
            source.Stop();
            return;
        }

        if (source.clip != clip) source.clip = clip;
        if (!source.isPlaying) source.Play();
        source.volume = Mathf.MoveTowards(source.volume, Mathf.Clamp01(volume), Time.unscaledDeltaTime * 4f);
    }

    public void StopLoop()
    {
        loop.Stop();
        loop.volume = 0f;
        second.Stop();
        second.volume = 0f;
    }
}
