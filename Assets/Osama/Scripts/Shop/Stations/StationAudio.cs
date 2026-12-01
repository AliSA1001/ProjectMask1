using UnityEngine;

// one 2D audio source for a mini-game: one-shots plus a single loop whose volume follows the action
// (scrubbing, a lock pick straining). Clips can be left empty, then it just stays quiet
public class StationAudio
{
    private readonly AudioSource shots;
    private readonly AudioSource loop;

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
    }

    public void Play(AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        if (clip == null) return;
        shots.pitch = pitch;
        shots.PlayOneShot(clip, volume);
    }

    public void SetLoop(AudioClip clip, float volume)
    {
        if (clip == null)
        {
            loop.Stop();
            return;
        }

        if (loop.clip != clip) loop.clip = clip;
        if (!loop.isPlaying) loop.Play();
        loop.volume = Mathf.MoveTowards(loop.volume, Mathf.Clamp01(volume), Time.unscaledDeltaTime * 4f);
    }

    public void StopLoop()
    {
        loop.Stop();
        loop.volume = 0f;
    }
}
