using System.Collections.Generic;
using UnityEngine;

// sends values to every shader at once (global shader properties) and remembers what was there before,
// so leaving the scene can put it all back
public class LampblackGlobals
{
    private readonly Dictionary<int, Vector4> oldValues = new Dictionary<int, Vector4>();
    private readonly Dictionary<int, Texture> oldTextures = new Dictionary<int, Texture>();

    public void Set(string name, Vector4 value)
    {
        int id = Shader.PropertyToID(name);
        if (!oldValues.ContainsKey(id)) oldValues[id] = Shader.GetGlobalVector(id);
        Shader.SetGlobalVector(id, value);
    }

    public void Set(string name, float x, float y = 0f, float z = 0f, float w = 0f)
    {
        Set(name, new Vector4(x, y, z, w));
    }

    // the colour goes over as plain numbers, what is written in the inspector is what the shader gets
    public void Set(string name, Color color, float a)
    {
        Set(name, new Vector4(color.r, color.g, color.b, a));
    }

    public void Set(string name, Texture texture)
    {
        int id = Shader.PropertyToID(name);
        if (!oldTextures.ContainsKey(id)) oldTextures[id] = Shader.GetGlobalTexture(id);
        Shader.SetGlobalTexture(id, texture);
    }

    public void PutBack()
    {
        foreach (KeyValuePair<int, Vector4> old in oldValues) Shader.SetGlobalVector(old.Key, old.Value);
        foreach (KeyValuePair<int, Texture> old in oldTextures) Shader.SetGlobalTexture(old.Key, old.Value);
        oldValues.Clear();
        oldTextures.Clear();
    }
}
