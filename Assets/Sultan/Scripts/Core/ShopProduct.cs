using UnityEngine;

[CreateAssetMenu(menuName = "Sultan/Shop Product")]
public sealed class ShopProduct : ScriptableObject
{
    [SerializeField] private string productName;
    [SerializeField] private string spokenName;
    [SerializeField, Min(1)] private int price = 1;
    [SerializeField] private GameObject displayPrefab;
    [SerializeField] private Sprite icon;
    [SerializeField] private ItemSoundKind soundKind;

    public string DisplayName => string.IsNullOrEmpty(productName) ? name : productName;
    public string SpokenName => string.IsNullOrEmpty(spokenName) ? DisplayName.ToLowerInvariant() : spokenName;
    public int Price => price;
    public Sprite Icon => icon;
    public ItemSoundKind SoundKind => soundKind;

    public GameObject CreateDisplay(Transform parent) => Instantiate(displayPrefab, parent, false);
}
