using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// Makes the placeholder sounds for the cup game as real wav files under Assets/Osama/Audio/CupGame,
// so the game has something to play before we have proper audio. Drop better clips on the
// CupGameAudio component any time, nothing here overwrites a file that already exists
public static class CupGameSoundBuilder
{
    private const string AudioRoot = "Assets/Osama/Audio";
    private const string AudioDir = AudioRoot + "/CupGame";
    private const int Rate = 44100;

    public static void Build()
    {
        EnsureFolder(AudioRoot);
        EnsureFolder(AudioDir);

        Write("CupLift", Lift());
        Write("CupSwap", Swap());
        Write("PointerMove", Move());
        Write("CupPick", Pick());
        Write("CupWin", Win());
        Write("CupLose", Lose());
    }

    public static AudioClip Load(string name)
    {
        return AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/" + name + ".wav");
    }

    // ---------------------------------------------------------------- the sounds

    // a cup knocking on the table, low and short
    private static float[] Lift()
    {
        float length = 0.14f;
        float[] data = new float[(int)(Rate * length)];

        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / Rate;
            float decay = Mathf.Exp(-t * 28f);
            float tone = Mathf.Sin(2f * Mathf.PI * 190f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 330f * t) * 0.25f;
            float knock = t < 0.006f ? Random.Range(-1f, 1f) * 0.5f : 0f; // the click of the rim
            data[i] = (tone + knock) * decay * 0.7f;
        }
        return data;
    }

    // the sliding whoosh, noise pushed through a cheap low pass so it is not a hiss
    private static float[] Swap()
    {
        float length = 0.2f;
        float[] data = new float[(int)(Rate * length)];
        float last = 0f;

        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / Rate;
            float noise = Random.Range(-1f, 1f);
            last = Mathf.Lerp(last, noise, 0.08f); // one pole low pass

            float envelope = Mathf.Sin(Mathf.PI * (t / length)); // fades in and back out
            data[i] = last * envelope * 1.6f;
        }
        return data;
    }

    // the pointer hopping to the next cup
    private static float[] Move()
    {
        float length = 0.05f;
        float[] data = new float[(int)(Rate * length)];

        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / Rate;
            data[i] = Mathf.Sin(2f * Mathf.PI * 880f * t) * Mathf.Exp(-t * 60f) * 0.35f;
        }
        return data;
    }

    // two notes going up, the player locked his pick in
    private static float[] Pick()
    {
        float length = 0.14f;
        float[] data = new float[(int)(Rate * length)];

        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / Rate;
            float frequency = t < length * 0.5f ? 620f : 930f;
            float decay = Mathf.Exp(-(t % (length * 0.5f)) * 30f);
            data[i] = Mathf.Sin(2f * Mathf.PI * frequency * t) * decay * 0.4f;
        }
        return data;
    }

    // three little coin dings
    private static float[] Win()
    {
        float length = 0.55f;
        float[] data = new float[(int)(Rate * length)];
        float[] starts = { 0f, 0.09f, 0.18f };
        float[] notes = { 1046f, 1318f, 1568f };

        for (int n = 0; n < starts.Length; n++)
        {
            int offset = (int)(starts[n] * Rate);
            for (int i = offset; i < data.Length; i++)
            {
                float t = (float)(i - offset) / Rate;
                float decay = Mathf.Exp(-t * 11f);
                data[i] += Mathf.Sin(2f * Mathf.PI * notes[n] * t) * decay * 0.3f;
                data[i] += Mathf.Sin(2f * Mathf.PI * notes[n] * 2f * t) * decay * 0.08f; // a bit of shine
            }
        }
        return data;
    }

    // a saw buzz sliding down, the dealer keeps the money
    private static float[] Lose()
    {
        float length = 0.4f;
        float[] data = new float[(int)(Rate * length)];
        float phase = 0f;

        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / Rate;
            float frequency = Mathf.Lerp(230f, 130f, t / length);

            phase += frequency / Rate;
            if (phase > 1f) phase -= 1f;

            float saw = phase * 2f - 1f;
            data[i] = saw * Mathf.Exp(-t * 6f) * 0.28f;
        }
        return data;
    }

    // ---------------------------------------------------------------- writing

    private static void Write(string name, float[] samples)
    {
        string path = AudioDir + "/" + name + ".wav";
        if (File.Exists(path)) return; // somebody may have replaced it with a real sound already

        using (FileStream file = new FileStream(path, FileMode.Create))
        using (BinaryWriter writer = new BinaryWriter(file))
        {
            int dataSize = samples.Length * 2; // 16 bit mono

            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + dataSize);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));

            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1); // pcm
            writer.Write((short)1); // one channel
            writer.Write(Rate);
            writer.Write(Rate * 2); // bytes per second
            writer.Write((short)2); // bytes per sample
            writer.Write((short)16);

            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(dataSize);

            foreach (float sample in samples)
                writer.Write((short)(Mathf.Clamp(sample, -1f, 1f) * 32767f));
        }

        AssetDatabase.ImportAsset(path);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string name = Path.GetFileName(path);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }
}
