using UnityEngine;

[CreateAssetMenu(menuName = "Sultan/Shop Product")]
public sealed class ShopProduct : ScriptableObject
{
    [SerializeField] private string productName;
    [SerializeField] private string spokenName;
    [SerializeField, Min(1)] private int price = 1;
    [SerializeField, Min(0f)] private float cleaningBonus = 0.15f;
    [SerializeField] private RaritySO rarity;
    [SerializeField] private HallmarkSO hallmark;
    [SerializeField, Range(0f, 1f)] private float fakeChance;
    [SerializeField] private bool sloshes;
    [SerializeField] private GameObject displayPrefab;
    [SerializeField] private Sprite icon;
    [SerializeField] private ItemSoundKind soundKind;

    public string DisplayName => string.IsNullOrEmpty(productName) ? name : productName;
    public string SpokenName => string.IsNullOrEmpty(spokenName) ? DisplayName.ToLowerInvariant() : spokenName;
    public int Price => price;
    public float CleaningBonus => cleaningBonus;
    public RaritySO Rarity => rarity;
    public HallmarkSO Hallmark => hallmark;
    public float FakeChance => fakeChance;
    public bool CanBeFake => fakeChance > 0f && rarity != null && rarity.forgeries;
    public bool Sloshes => sloshes;
    public GameObject DisplayPrefab => displayPrefab;
    public Sprite Icon => icon;
    public ItemSoundKind SoundKind => soundKind;

    public GameObject CreateDisplay(Transform parent) => Instantiate(displayPrefab, parent, false);
}
