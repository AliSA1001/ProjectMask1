using UnityEditor;
using UnityEngine;

public static class ShopSaveMenu
{
    [MenuItem("Tools/Shop/Reset Save")]
    private static void ResetSave()
    {
        ShopSaveSystem save = Object.FindFirstObjectByType<ShopSaveSystem>();
        if (save != null) save.ResetSave();
        else ShopSaveSystem.Delete();
        Debug.Log("Shop save reset. The next Play starts a new shop.");
    }
}
