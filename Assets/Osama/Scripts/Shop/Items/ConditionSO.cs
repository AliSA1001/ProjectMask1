using UnityEngine;

// the state an item was found in. Whatever comes back from the night is grimy and sells for less.
// The cleaning bench does not change it: it adds its own bonus on top (ShopUnit.Cleaned, ShopProduct.CleaningBonus).
// The condition sets how much grime there is and how long the bench gives you
[CreateAssetMenu(fileName = "Condition", menuName = "Shop/Items/Condition")]
public class ConditionSO : ScriptableObject
{
    [Tooltip("name shown next to the item in prompts, at the haggle table and on the cleaning bench. Empty = the asset's file name")]
    public string displayName = "Clean";
    [Tooltip("0 for the filthiest one. Each condition needs its own number, it sorts them from filthy to pristine")]
    [Min(0)] public int grade;
    [Tooltip("how much this grade multiplies the price. Under 1 hurts, over 1 helps")]
    [Min(0f)] public float priceMultiplier = 1f;
    [Tooltip("colour for this condition in menus. Not used by the game yet")]
    public Color color = Color.white;
    [Tooltip("little picture for this condition in menus. Not used by the game yet")]
    public Sprite icon;

    [Tooltip("the next grade up. Empty = nothing to clean, and the item counts as spotless in the price")]
    public ConditionSO cleansInto;

    [Header("How it looks on the model")]
    [Tooltip("the model gets pulled towards this colour, grime on a dirty item")]
    public Color modelTint = new Color(0.32f, 0.24f, 0.16f);
    [Tooltip("how far the model gets pulled towards that colour, 0 = not at all, 1 = fully. Scrubbing at the bench takes it back off")]
    [Range(0f, 1f)] public float tintStrength;

    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
    public bool CanBeCleaned => cleansInto != null;

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColor = Shader.PropertyToID("_Color");

    // dirties up a spawned model. Uses a property block so no material copies pile up.
    // grime 1 = as found, 0.3 = most of it scrubbed off at the bench
    public void ApplyTo(GameObject model, float grime = 1f)
    {
        if (model == null) return;
        float strength = tintStrength * Mathf.Clamp01(grime);

        MaterialPropertyBlock block = new MaterialPropertyBlock();
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
        {
            // every material on its own: a vial is glass + cork + label, each keeps its own colour
            Material[] mats = r.sharedMaterials;
            for (int m = 0; m < mats.Length; m++)
            {
                Material shared = mats[m];
                if (shared == null) continue;

                int id = shared.HasProperty(BaseColor) ? BaseColor : shared.HasProperty(LegacyColor) ? LegacyColor : -1;
                if (id < 0) continue;

                Color original = shared.GetColor(id);
                Color tinted = Color.Lerp(original, modelTint, strength);
                tinted.a = original.a; // glass stays see-through

                r.GetPropertyBlock(block, m);
                block.SetColor(id, tinted);
                r.SetPropertyBlock(block, m);
            }
        }
    }
}
