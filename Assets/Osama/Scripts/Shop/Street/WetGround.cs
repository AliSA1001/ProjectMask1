using System.Collections.Generic;
using UnityEngine;

// Makes the street wet when it rains: the stones slowly get darker and shinier, so the lamps and the moon glint on
// them, and they dry again slowly after the rain stops (Weather.Rain).
// It works on a copy of each material made when the game starts, the material files themselves never change
[AddComponentMenu("Shop/Street/Wet Ground")]
public class WetGround : MonoBehaviour
{
    [Tooltip("The materials that get wet. Everything in the scene that uses one of them changes together")]
    [SerializeField] private Material[] materials;

    [Header("Look")]
    [Tooltip("How shiny the stones are when dry. 1 = as shiny as the material itself")]
    [Range(0f, 1f)] [SerializeField] private float dryShine = 0.35f;
    [Tooltip("How shiny they are when soaked")]
    [Range(0f, 1f)] [SerializeField] private float wetShine = 0.76f;
    [Tooltip("How dark they get when soaked. 1 = no change, 0 = black")]
    [Range(0f, 1f)] [SerializeField] private float wetColor = 0.85f;

    [Header("Time")]
    [Tooltip("Seconds of full rain until the street is soaked")]
    [SerializeField, Min(0.1f)] private float soakSeconds = 15f;
    [Tooltip("Seconds until it is dry again after the rain")]
    [SerializeField, Min(0.1f)] private float drySeconds = 90f;

    private static readonly int Shine = Shader.PropertyToID("_Smoothness");
    private static readonly int Tint = Shader.PropertyToID("_BaseColor");

    private Material[] copies;
    private float wet;
    private float shown = -1f;

    private void Start()
    {
        copies = new Material[materials.Length];
        var copyOf = new Dictionary<Material, Material>();
        for (int i = 0; i < materials.Length; i++)
        {
            if (materials[i] == null || copyOf.ContainsKey(materials[i])) continue;
            copies[i] = new Material(materials[i]);
            copyOf[materials[i]] = copies[i];
        }

        // every renderer that uses one of them gets the copy instead
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Material[] used = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < used.Length; i++)
            {
                if (used[i] == null || !copyOf.TryGetValue(used[i], out Material copy)) continue;
                used[i] = copy;
                changed = true;
            }
            if (changed) r.sharedMaterials = used;
        }
        wet = Weather.Rain;
    }

    private void Update()
    {
        float rain = Weather.Rain;
        float seconds = rain > wet ? soakSeconds : drySeconds;
        wet = Mathf.MoveTowards(wet, rain, Time.deltaTime / seconds);
        if (Mathf.Abs(wet - shown) < 0.002f) return;
        shown = wet;

        for (int i = 0; i < copies.Length; i++)
        {
            if (copies[i] == null) continue;
            copies[i].SetFloat(Shine, materials[i].GetFloat(Shine) * Mathf.Lerp(dryShine, wetShine, wet));
            Color c = materials[i].GetColor(Tint);
            float dark = Mathf.Lerp(1f, wetColor, wet);
            copies[i].SetColor(Tint, new Color(c.r * dark, c.g * dark, c.b * dark, c.a));
        }
    }

    private void OnDestroy()
    {
        if (copies == null) return;
        foreach (Material m in copies)
            if (m != null) Destroy(m);
    }
}
