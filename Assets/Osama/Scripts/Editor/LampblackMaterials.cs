using UnityEditor;
using UnityEngine;

// Lampblack copies of the project's URP Lit materials. The originals are only read, every copy lands in
// Materials/Lampblack under the same name with the same values, just on the Lampblack shader
internal static class LampblackMaterials
{
    public const string Folder = "Assets/Osama/Materials/Lampblack";
    public const string ShaderName = "Osama/Lampblack/Lit";
    private const string LitName = "Universal Render Pipeline/Lit";

    public static bool CanCopy(Material m) => m != null && m.shader != null && m.shader.name == LitName;

    // the copy of one material: made the first time, brought up to date with the original after that
    public static Material Copy(Material original)
    {
        if (!CanCopy(original)) return original;

        string path = Folder + "/" + original.name + ".mat";
        Shader shader = Shader.Find(ShaderName);
        Material copy = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (copy == null)
        {
            copy = new Material(shader);
            AssetDatabase.CreateAsset(copy, path);
        }
        copy.shader = shader;
        // same property names as Lit, so this brings over everything: textures, numbers, keywords, queue
        copy.CopyPropertiesFromMaterial(original);
        copy.SetOverrideTag("RenderType", original.GetTag("RenderType", false));

        // a mask is a face, the patterns have to leave it readable
        bool mask = original.name.Contains("Mask");
        copy.SetFloat("_LampblackMask", mask ? 1f : 0f);
        if (mask) copy.EnableKeyword("_LAMPBLACK_MASK");
        else copy.DisableKeyword("_LAMPBLACK_MASK");

        EditorUtility.SetDirty(copy);
        return copy;
    }

    // every URP Lit material under this object swapped for its copy
    public static void Dress(GameObject root)
    {
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (!CanCopy(mats[i])) continue;
                mats[i] = Copy(mats[i]);
                changed = true;
            }
            if (changed) r.sharedMaterials = mats;
        }
    }
}
