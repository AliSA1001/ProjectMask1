using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// brings the Blender models in. Every model folder holds the FBX files, a textures folder and a materials.json
// that says what each material slot should look like. This builds URP materials from that file and points
// the FBX's own slots at them by name, so re-exporting from Blender never needs hand fixing in Unity
internal static class ModelLibrary
{
    public const string Root = "Assets/Osama/Models";
    public const string MaterialDir = "Assets/Osama/Materials/Models";

    [Serializable]
    private class MatList
    {
        public MatDef[] materials;
    }

    [Serializable]
    private class MatDef
    {
        public string name;
        public string albedo;
        public string normal;
        // metallic in red, smoothness in alpha: where the surface shines and where it is dull. _Smoothness then
        // only scales it
        public string gloss;
        public float[] color;
        public float metallic;
        public float smoothness = 0.3f;
        public float[] emission;
        public bool transparent;
        public bool alphaClip;
    }

    // folder like Root + "/Products". readable: meshes we edit at runtime (the cleaning grime) need it.
    // shared: materials that already exist and win over the json (the shelf woods)
    public static void ImportFolder(string folder, bool readable, IDictionary<string, Material> shared = null)
    {
        if (!AssetDatabase.IsValidFolder(folder)) return;

        ImportTextures(folder + "/textures");
        Dictionary<string, Material> mats = BuildMaterials(folder, shared);

        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
            ModelImporter mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null) continue;

            bool changed = false;
            if (mi.isReadable != readable) { mi.isReadable = readable; changed = true; }
            if (mi.generateSecondaryUV) { mi.generateSecondaryUV = false; changed = true; } // the second UV is the grime layout, keep it
            if (mi.importAnimation) { mi.importAnimation = false; changed = true; }
            if (mi.importCameras) { mi.importCameras = false; changed = true; }
            if (mi.importLights) { mi.importLights = false; changed = true; }
            if (mi.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription)
            {
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                changed = true;
            }

            Dictionary<AssetImporter.SourceAssetIdentifier, UnityEngine.Object> current = mi.GetExternalObjectMap();
            foreach (KeyValuePair<string, Material> kv in mats)
            {
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key);
                if (current.TryGetValue(id, out UnityEngine.Object existing) && existing == kv.Value) continue;
                mi.AddRemap(id, kv.Value);
                changed = true;
            }

            if (changed) mi.SaveAndReimport();
        }
    }

    public static GameObject Model(string path)
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    public static Transform Find(Transform root, string name)
    {
        if (root == null) return null;
        if (root.name == name) return root;
        foreach (Transform child in root)
        {
            Transform hit = Find(child, name);
            if (hit != null) return hit;
        }
        return null;
    }

    // ---------------------------------------------------------------- materials

    private static Dictionary<string, Material> BuildMaterials(string folder, IDictionary<string, Material> shared)
    {
        var result = new Dictionary<string, Material>();
        string jsonPath = folder + "/materials.json";
        if (!File.Exists(jsonPath)) return result;

        MatList list = JsonUtility.FromJson<MatList>(File.ReadAllText(jsonPath));
        if (list == null || list.materials == null) return result;
        EnsureFolder(MaterialDir);

        foreach (MatDef def in list.materials)
        {
            if (def == null || string.IsNullOrEmpty(def.name)) continue;
            if (shared != null && shared.TryGetValue(def.name, out Material s) && s != null)
            {
                result[def.name] = s;
                continue;
            }

            Texture2D albedo = string.IsNullOrEmpty(def.albedo) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/textures/" + def.albedo);
            Texture2D normal = string.IsNullOrEmpty(def.normal) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/textures/" + def.normal);
            Color color = def.color != null && def.color.Length >= 3
                ? new Color(def.color[0], def.color[1], def.color[2], def.color.Length > 3 ? def.color[3] : 1f)
                : Color.white;
            Color? emission = def.emission != null && def.emission.Length >= 3 ? new Color(def.emission[0], def.emission[1], def.emission[2]) : (Color?)null;

            Material made = MakeLit(MaterialDir + "/" + def.name + ".mat", albedo, color, def.smoothness, def.metallic, normal, emission, def.transparent, def.alphaClip);
            Texture2D gloss = string.IsNullOrEmpty(def.gloss) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/textures/" + def.gloss);
            SetGloss(made, gloss);
            // see-through dirt and decals: only glass keeps its reflections where it is clear
            if (def.transparent && !def.name.Contains("Glass") && !def.name.Contains("Liquid")) PlainAlpha(made);
            // liquid inside a glass vial has to be drawn before the glass, or it vanishes behind it
            if (def.transparent && def.name.Contains("Liquid")) made.renderQueue = (int)RenderQueue.Transparent - 10;
            result[def.name] = made;
        }
        return result;
    }

    // a URP Lit material at a path, created or updated in place so references to it survive rebuilds
    public static Material MakeLit(string path, Texture2D albedo, Color color, float smoothness, float metallic,
        Texture2D normal = null, Color? emission = null, bool transparent = false, bool alphaClip = false)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;

        mat.SetTexture("_BaseMap", albedo);
        mat.mainTexture = albedo;
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);

        mat.SetTexture("_BumpMap", normal);
        if (normal != null) mat.EnableKeyword("_NORMALMAP");
        else mat.DisableKeyword("_NORMALMAP");

        if (emission.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission.Value);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            mat.DisableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
        }

        SetSurface(mat, transparent, alphaClip);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // a gloss map (metallic in red, smoothness in alpha) in place of the flat numbers. Null = back to the numbers
    public static void SetGloss(Material mat, Texture2D gloss)
    {
        mat.SetTexture("_MetallicGlossMap", gloss);
        if (gloss != null)
        {
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            // the map has the real numbers: full scale
            mat.SetFloat("_Smoothness", 1f);
        }
        else mat.DisableKeyword("_METALLICSPECGLOSSMAP");
        EditorUtility.SetDirty(mat);
    }

    // URP keeps the specular of a transparent surface at full strength by default (good for glass). On a decal that
    // means the clear parts still reflect, and the whole quad shows as a grey sheet. This turns that off
    public static void PlainAlpha(Material mat)
    {
        mat.SetFloat("_BlendModePreserveSpecular", 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.SetFloat("_SpecularHighlights", 0f);
        mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        mat.SetFloat("_EnvironmentReflections", 0f);
        mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        EditorUtility.SetDirty(mat);
    }

    public static void SetSurface(Material mat, bool transparent, bool alphaClip)
    {
        mat.SetFloat("_AlphaClip", alphaClip ? 1f : 0f);
        mat.SetFloat("_Cutoff", 0.5f);
        if (alphaClip) mat.EnableKeyword("_ALPHATEST_ON");
        else mat.DisableKeyword("_ALPHATEST_ON");

        if (transparent)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetShaderPassEnabled("DepthOnly", false);
        }
        else
        {
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.One);
            mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.Zero);
            mat.SetFloat("_ZWrite", 1f);
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", alphaClip ? "TransparentCutout" : "Opaque");
            mat.renderQueue = alphaClip ? (int)RenderQueue.AlphaTest : -1;
            mat.SetShaderPassEnabled("DepthOnly", true);
        }
    }

    private static void ImportTextures(string folder)
    {
        if (!AssetDatabase.IsValidFolder(folder)) return;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) continue;

            string file = Path.GetFileNameWithoutExtension(path);
            bool isNormal = file.EndsWith("_normal", StringComparison.OrdinalIgnoreCase);
            // a gloss map holds numbers, not colours
            bool linear = file.EndsWith("_gloss", StringComparison.OrdinalIgnoreCase);
            TextureImporterType type = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType == type && ti.maxTextureSize == 2048 && ti.mipmapEnabled && (!linear || !ti.sRGBTexture)) continue;

            ti.textureType = type;
            ti.maxTextureSize = 2048;
            ti.mipmapEnabled = true;
            if (linear) ti.sRGBTexture = false;
            ti.SaveAndReimport();
        }
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
