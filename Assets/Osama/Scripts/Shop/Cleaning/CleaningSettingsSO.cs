using System;
using UnityEngine;

// tuning for the cleaning bench. One asset, every number in here is safe to play with
[CreateAssetMenu(fileName = "CleaningSettings", menuName = "Shop/Minigames/Cleaning Settings")]
public class CleaningSettingsSO : ScriptableObject
{
    [Serializable]
    public class Grade
    {
        [Tooltip("the condition this row is for: how long the bench gives it and how much grime it carries")]
        public ConditionSO condition;
        [Min(5f)] public float seconds = 30f;
        [Tooltip("how much of the surface starts dirty")]
        [Range(0.1f, 1f)] public float coverage = 0.8f;
        [Tooltip("how many passes of the brush the thickest grime needs")]
        [Min(0.2f)] public float thickness = 1.5f;
        public Color dirtColor = new Color(0.27f, 0.2f, 0.13f);
    }

    [Serializable]
    public class Tool
    {
        public string displayName = "Brush";
        public Sprite icon;
        [Tooltip("size of the scrub, as a part of the item's texture (0.05 = 5% of it)")]
        [Range(0.005f, 0.3f)] public float radius = 0.045f;
        [Tooltip("grime removed per second right under the tool")]
        [Min(0f)] public float strength = 3f;
        [Tooltip("1 = same strength to the edge, 0 = soft edge")]
        [Range(0f, 1f)] public float hardness = 0.55f;
    }

    public Grade[] grades;
    [Tooltip("key 1, 2, 3... in order")]
    public Tool[] tools;

    [Tooltip("scrubbing this much of the grime off counts as spotless (100%). The last specks sit in creases")]
    [Range(0.5f, 1f)] public float cleanEnough = 0.85f;
    [Tooltip("texture size of the grime layer. 256 is plenty")]
    [Min(64)] public int dirtResolution = 256;
    [Tooltip("how far the grime layer floats off the model, in metres")]
    [Min(0.0001f)] public float dirtOffset = 0.0012f;
    [Tooltip("degrees per second when turning the item with A/D")]
    public float turnSpeed = 120f;

    [Header("Look")]
    [Tooltip("URP Lit, transparent. Its base map is replaced by the grime of each item")]
    public Material dirtMaterial;
    [Tooltip("bubbles where the tool scrubs. Optional")]
    public Material foamMaterial;

    [Header("Sound")]
    public AudioClip scrubLoop;
    public AudioClip finished;
    public AudioClip failed;
    [Tooltip("a small tink for every 10% that comes off, a little higher each time")]
    public AudioClip stepChime;
    [Tooltip("putting one tool down for the other")]
    public AudioClip toolSwitch;
    [Tooltip("the turntable under the item while it turns")]
    public AudioClip turnLoop;

    public Grade GradeFor(ConditionSO condition)
    {
        if (grades == null || condition == null) return null;
        foreach (Grade g in grades)
            if (g != null && g.condition == condition) return g;
        return null;
    }
}
