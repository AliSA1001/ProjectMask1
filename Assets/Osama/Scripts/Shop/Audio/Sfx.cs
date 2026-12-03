using System.Collections.Generic;
using UnityEngine;

// fire and forget sounds from anywhere: Sfx.Play(clip) for flat 2D sounds, Sfx.PlayAt(clip, position) for
// sounds that come from a spot in the room. A small pool of AudioSources on one hidden object, nothing gets
// made per sound
public static class Sfx
{
    private const int PoolSize = 24;

    private static readonly List<AudioSource> pool = new List<AudioSource>();
    private static GameObject host;
    private static int next;

    public static AudioSource Play(AudioClip clip, float volume = 1f, float pitch = 1f, float delay = 0f)
    {
        AudioSource source = Fire(clip, volume, pitch, delay);
        if (source == null) return null;
        source.spatialBlend = 0f;
        if (delay > 0f) source.PlayDelayed(delay);
        else source.Play();
        return source;
    }

    public static AudioSource PlayAt(AudioClip clip, Vector3 position, float volume = 1f, float pitch = 1f, float maxDistance = 14f, float delay = 0f)
    {
        AudioSource source = Fire(clip, volume, pitch, delay);
        if (source == null) return null;
        source.transform.position = position;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1f;
        source.maxDistance = Mathf.Max(2f, maxDistance);
        if (delay > 0f) source.PlayDelayed(delay);
        else source.Play();
        return source;
    }

    // a random clip from a list, skipping empty entries
    public static AudioClip Pick(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return null;
        int start = Random.Range(0, clips.Length);
        for (int i = 0; i < clips.Length; i++)
        {
            AudioClip c = clips[(start + i) % clips.Length];
            if (c != null) return c;
        }
        return null;
    }

    private static AudioSource Fire(AudioClip clip, float volume, float pitch, float delay)
    {
        if (clip == null || volume <= 0f) return null;

        AudioSource source = Next();
        source.Stop();
        source.clip = clip;
        source.volume = Mathf.Clamp01(volume);
        source.pitch = pitch;
        source.loop = false;
        return source;
    }

    // a free source if there is one, otherwise the one that has played longest gets cut
    private static AudioSource Next()
    {
        if (host == null)
        {
            pool.Clear();
            host = new GameObject("Sfx");
            host.hideFlags = HideFlags.HideInHierarchy;
        }

        while (pool.Count < PoolSize)
        {
            GameObject go = new GameObject("Sfx " + pool.Count);
            go.transform.SetParent(host.transform, false);
            AudioSource s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.dopplerLevel = 0f;
            pool.Add(s);
        }

        for (int i = 0; i < pool.Count; i++)
        {
            AudioSource s = pool[(next + i) % pool.Count];
            if (!s.isPlaying)
            {
                next = (next + i + 1) % pool.Count;
                return s;
            }
        }

        AudioSource oldest = pool[next];
        next = (next + 1) % pool.Count;
        return oldest;
    }
}
