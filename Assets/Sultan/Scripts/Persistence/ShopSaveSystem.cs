using System.Linq;
using UnityEngine;

[DefaultExecutionOrder(-100)]
public sealed class ShopSaveSystem : MonoBehaviour
{
    [SerializeField] private string saveKey = "Sultan.Shop.Save.v2";
    [SerializeField] private ShopProductCatalog catalog;
    [SerializeField] private ShopHours hours;
    [SerializeField] private ShopReturnsTray lostAndFound;

    private IShopPersistent[] participants;

    private void Awake() => participants = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
        .OfType<IShopPersistent>().ToArray();

    private void OnEnable() => hours.Closed += Save;
    private void OnDisable() => hours.Closed -= Save;

    private void Start()
    {
        if (!PlayerPrefs.HasKey(saveKey)) return;

        var snapshot = new ShopSnapshot(catalog);
        JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(saveKey), snapshot);
        if (!snapshot.IsCurrent)
        {
            Debug.LogWarning("Starting a fresh shop because the save is from an older version.", this);
            return;
        }

        foreach (IShopPersistent participant in participants)
            participant.Restore(snapshot);
        foreach (ShopUnit unit in snapshot.Leftovers)
            lostAndFound.Add(unit);
    }

    private void OnApplicationQuit()
    {
        hours.Close();
        Save();
    }

    private void Save(ShopHours source = null)
    {
        var snapshot = new ShopSnapshot(catalog);
        foreach (IShopPersistent participant in participants)
            participant.Capture(snapshot);

        PlayerPrefs.SetString(saveKey, JsonUtility.ToJson(snapshot));
        PlayerPrefs.Save();
    }

    [ContextMenu("Delete Save")]
    private void DeleteSave()
    {
        PlayerPrefs.DeleteKey(saveKey);
        PlayerPrefs.Save();
    }
}
