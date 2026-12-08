using System.Linq;
using UnityEngine;

[DefaultExecutionOrder(-100)]
public sealed class ShopSaveSystem : MonoBehaviour
{
    public const string SaveKey = "Sultan.Shop.Save.v2";

    [SerializeField] private ShopProductCatalog catalog;
    [SerializeField] private ShopHours hours;
    [SerializeField] private ShopReturnsTray lostAndFound;

    private IShopPersistent[] participants;
    private bool discarded;

    private void Awake() => participants = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
        .OfType<IShopPersistent>().ToArray();

    private void OnEnable() => hours.Closed += Save;
    private void OnDisable() => hours.Closed -= Save;

    private void Start()
    {
        if (!PlayerPrefs.HasKey(SaveKey)) return;

        var snapshot = new ShopSnapshot(catalog);
        JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(SaveKey), snapshot);
        if (!snapshot.IsCurrent)
        {
            Debug.LogWarning("Starting a fresh shop because the save is from an older version.", this);
            return;
        }

        foreach (IShopPersistent participant in participants)
            participant.Restore(snapshot);
        foreach (ShopUnit unit in snapshot.Leftovers)
            lostAndFound.Add(unit);
        Debug.Log($"Loaded the shop save: day {snapshot.Day + 1}, {ShopText.Clock(snapshot.Hour)}, {ShopText.Money(snapshot.Money)}. Tools > Shop > Reset Save starts over.", this);
    }

    private void OnApplicationQuit()
    {
        if (discarded) return;

        foreach (Behaviour station in FindObjectsByType<CleaningStation>(FindObjectsSortMode.None).Cast<Behaviour>()
            .Concat(FindObjectsByType<AppraisalStation>(FindObjectsSortMode.None)))
            station.enabled = false;
        hours.Close();
        Save();
    }

    private void Save(ShopHours source = null)
    {
        if (discarded) return;

        var snapshot = new ShopSnapshot(catalog);
        foreach (IShopPersistent participant in participants)
            participant.Capture(snapshot);

        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(snapshot));
        PlayerPrefs.Save();
    }

    [ContextMenu("Reset Save")]
    public void ResetSave()
    {
        discarded = Application.isPlaying;
        Delete();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    public static void Delete()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();
    }
}
