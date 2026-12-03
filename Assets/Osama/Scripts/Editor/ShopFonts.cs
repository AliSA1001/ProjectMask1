using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

// the shop's type: IM Fell, a 17th century letterpress face (SIL Open Font License, see Art/Fonts/IMFell/OFL.txt).
// small caps for titles, buttons and prices, the roman for reading, the italic for what customers say.
// one family everywhere so the ledger, the mini-games and the price cards all look like the same old shop
internal static class ShopFonts
{
    private const string Dir = ShopContentBuilder.Root + "/Art/Fonts/IMFell";

    public const string HeaderPath = Dir + "/IMFellEnglishSC SDF.asset";
    public const string BodyPath = Dir + "/IMFellEnglish SDF.asset";
    public const string ItalicPath = Dir + "/IMFellEnglishItalic SDF.asset";

    // the old title font drew about twice its size, so every size in the builders was picked for that.
    // these scale those numbers to what IM Fell needs to look the same size on screen
    public const float HeaderScale = 1.5f;
    public const float BodyScale = 1.15f;

    // printable ascii plus the typographic marks the game writes: curly quotes, middle dot, dashes, ellipsis, times
    private const string Characters =
        " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
        "‘’“”·–—…×";

    public static TMP_FontAsset Header => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HeaderPath);
    public static TMP_FontAsset Body => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BodyPath);
    public static TMP_FontAsset Italic => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ItalicPath);

    public static void EnsureAll()
    {
        Make(Dir + "/IMFellEnglishSC.ttf", HeaderPath, "IMFellEnglishSC SDF");
        Make(Dir + "/IMFellEnglish.ttf", BodyPath, "IMFellEnglish SDF");
        Make(Dir + "/IMFellEnglishItalic.ttf", ItalicPath, "IMFellEnglishItalic SDF");
    }

    private static void Make(string ttf, string assetPath, string name)
    {
        if (!File.Exists(ttf)) return;
        if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath) != null) return;

        Font font = AssetDatabase.LoadAssetAtPath<Font>(ttf);
        if (font == null)
        {
            AssetDatabase.ImportAsset(ttf);
            font = AssetDatabase.LoadAssetAtPath<Font>(ttf);
        }
        if (font == null) return;

        TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font, 72, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
        if (asset == null) return;
        asset.name = name;
        asset.TryAddCharacters(Characters, out string missing);
        if (!string.IsNullOrEmpty(missing)) Debug.LogWarning(name + " is missing: " + missing);
        // baked once, fixed in a build
        asset.atlasPopulationMode = AtlasPopulationMode.Static;

        AssetDatabase.CreateAsset(asset, assetPath);
        asset.material.name = name + " Material";
        AssetDatabase.AddObjectToAsset(asset.material, asset);
        foreach (Texture2D atlas in asset.atlasTextures)
        {
            if (atlas == null) continue;
            atlas.name = name + " Atlas";
            AssetDatabase.AddObjectToAsset(atlas, asset);
        }
        AssetDatabase.SaveAssets();
    }
}
