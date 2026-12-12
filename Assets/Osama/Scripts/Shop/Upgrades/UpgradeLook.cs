using System;
using System.Collections.Generic;
using UnityEngine;

// shows one ShopUpgrade in the room: swaps materials (the floor boards, the wallpaper) and switches objects on
// and off (candles at level 0, oil lamps from level 1, a chandelier at level 3). Put it anywhere in the shop,
// several looks can point at the same upgrade. Being in the scene is also what puts the upgrade in the ledger
[AddComponentMenu("Shop/Upgrades/Upgrade Look")]
public class UpgradeLook : MonoBehaviour
{
    [Serializable]
    public class MaterialSwap
    {
        [Tooltip("The object whose material changes with the upgrade level (floor, wall...)")]
        public Renderer renderer;
        [Tooltip("which material slot of that renderer (0 = the first material)")]
        [Min(0)] public int slot;
        [Tooltip("one per level. An empty entry keeps the material of the level before")]
        public Material[] perLevel;
    }

    [Serializable]
    public class ObjectSet
    {
        [Tooltip("Object that gets switched on and off with the upgrade level (candles, lamps, a chandelier...)")]
        public GameObject target;
        [Tooltip("shown from this level on (0 = before anything is bought)")]
        [Min(0)] public int minLevel;
        [Tooltip("and up to this level (99 = forever)")]
        public int maxLevel = 99;
    }

    [Header("Setup")]
    [Tooltip("Which shop upgrade this shows. Being in the scene is what puts it in the ledger")]
    [SerializeField] private ShopUpgradeSO upgrade;
    [Tooltip("Materials swapped per level, like new floor boards or wallpaper")]
    [SerializeField] private List<MaterialSwap> materials = new List<MaterialSwap>();
    [Tooltip("Objects switched on and off per level")]
    [SerializeField] private List<ObjectSet> objects = new List<ObjectSet>();

    public ShopUpgradeSO Upgrade => upgrade;

    private void OnEnable()
    {
        ShopUpgrades.Register(this);
        ShopUpgrades.OnChanged += Changed;
        Apply(ShopUpgrades.LevelOf(upgrade));
    }

    private void OnDisable()
    {
        ShopUpgrades.Unregister(this);
        ShopUpgrades.OnChanged -= Changed;
    }

    private void Changed(ShopUpgradeSO which, int level)
    {
        if (which == upgrade) Apply(level);
    }

    public void Apply(int level)
    {
        foreach (MaterialSwap swap in materials)
        {
            if (swap == null || swap.renderer == null || swap.perLevel == null || swap.perLevel.Length == 0) continue;

            Material pick = null;
            for (int i = Mathf.Min(level, swap.perLevel.Length - 1); i >= 0 && pick == null; i--)
                pick = swap.perLevel[i];
            if (pick == null) continue;

            Material[] mats = swap.renderer.sharedMaterials;
            if (swap.slot < 0 || swap.slot >= mats.Length || mats[swap.slot] == pick) continue;
            mats[swap.slot] = pick;
            swap.renderer.sharedMaterials = mats;
        }

        foreach (ObjectSet set in objects)
        {
            if (set == null || set.target == null) continue;
            bool on = level >= set.minLevel && level <= set.maxLevel;
            if (set.target.activeSelf != on) set.target.SetActive(on);
        }
    }

    // a level just got bought: a bit of noise and dust where the work happened, and the old dirt goes
    public void Installed()
    {
        if (!TryGetBounds(out Bounds area)) area = new Bounds(transform.position, Vector3.one);

        if (upgrade != null && upgrade.buildSound != null)
            Sfx.PlayAt(upgrade.buildSound, area.center, 0.8f, 1f, 18f);

        for (int i = 0; i < 6; i++)
        {
            Vector3 p = new Vector3(
                UnityEngine.Random.Range(area.min.x, area.max.x),
                UnityEngine.Random.Range(area.min.y, area.max.y),
                UnityEngine.Random.Range(area.min.z, area.max.z));
            WorldFx.Dust(p, new Color(0.62f, 0.56f, 0.48f, 0.45f), 5, 0.3f, 0.4f);
        }

        if (upgrade != null) MessKeeper.Clear(Grow(area, 0.3f), upgrade.clearsMess);
    }

    private static Bounds Grow(Bounds b, float by)
    {
        b.Expand(by);
        return b;
    }

    private bool TryGetBounds(out Bounds area)
    {
        area = default;
        bool any = false;

        foreach (MaterialSwap swap in materials)
            if (swap != null && swap.renderer != null) Add(ref area, ref any, swap.renderer.bounds);

        foreach (ObjectSet set in objects)
            if (set != null && set.target != null && set.target.activeInHierarchy)
                foreach (Renderer r in set.target.GetComponentsInChildren<Renderer>())
                    Add(ref area, ref any, r.bounds);

        return any;
    }

    private static void Add(ref Bounds area, ref bool any, Bounds b)
    {
        if (!any) area = b;
        else area.Encapsulate(b);
        any = true;
    }

    // ---------------------------------------------------------------- for the editor builders

    public void Setup(ShopUpgradeSO which)
    {
        upgrade = which;
        materials.Clear();
        objects.Clear();
    }

    public void AddMaterial(Renderer renderer, int slot, params Material[] perLevel)
    {
        materials.Add(new MaterialSwap { renderer = renderer, slot = slot, perLevel = perLevel });
    }

    public void AddObjects(GameObject target, int minLevel, int maxLevel = 99)
    {
        objects.Add(new ObjectSet { target = target, minLevel = minLevel, maxLevel = maxLevel });
    }
}
