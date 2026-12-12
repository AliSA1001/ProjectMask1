using UnityEngine;

// a maker's stamp. The appraisal desk shows the genuine one as the reference card,
// forgeries get one of the fake versions stamped on them instead (a point missing, a letter the wrong way)
[CreateAssetMenu(fileName = "Hallmark", menuName = "Shop/Minigames/Hallmark")]
public class HallmarkSO : ScriptableObject
{
    [Tooltip("name on the reference card at the appraisal desk, shown in capitals. Empty = the asset's file name")]
    public string displayName = "Crown & Shield";
    [Tooltip("the real stamp: shown on the reference card and stamped on every genuine piece")]
    public Sprite genuine;
    [Tooltip("near copies a forger would get slightly wrong")]
    public Sprite[] fakes;
    [Tooltip("shown under the reference card")]
    [TextArea] public string note = "Three points on the crown, three dots under it.";

    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
}
