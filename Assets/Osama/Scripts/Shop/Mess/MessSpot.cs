using System;
using System.Collections.Generic;
using UnityEngine;

// one patch of dirt in the shop: dust on the boards, a cobweb in a corner, rubbish, a stain, a grimy window.
// look at it and HOLD the interact key to clean it. Every spot counts towards how clean the shop is
// (MessSpot.Cleanliness), which feeds the reputation. Dust and cobwebs creep back a bit every day.
//
// how it shows the dirt: the Fade renderers get their alpha from the dirt (decals, webs, window grime),
// and the Pieces shrink away one after the other (litter). A spot can use both
[AddComponentMenu("Shop/Mess/Mess Spot")]
public class MessSpot : MonoBehaviour, IInteractable, IInteractionPrompt, IHoldInteractable
{
    private static readonly List<MessSpot> all = new List<MessSpot>();
    public static IReadOnlyList<MessSpot> All => all;

    // fires whenever any spot gets dirtier or cleaner
    public static event Action OnAnyChanged;

    [Header("Setup")]
    [Tooltip("Mess settings asset: names, cleaning time, tool and sounds for every kind of mess. Must be set, without it the spot cannot be cleaned")]
    [SerializeField] private MessSettingsSO settings;
    [Tooltip("What kind of mess this is (dust, cobweb, litter...). Picks the prompt, cleaning time, tool and sounds from the settings")]
    [SerializeField] private MessKind kind = MessKind.Dust;
    [Tooltip("What it sits on. Buying a new floor / walls / windows in the ledger wipes the mess on that surface")]
    [SerializeField] private MessSurface surface = MessSurface.Floor;
    [Tooltip("empty = the name from the settings")]
    [SerializeField] private string label;
    [Tooltip("how dirty it is when the game starts. 0 = clean (a spot that only customers make dirty)")]
    [Range(0f, 1f)] [SerializeField] private float startDirt = 1f;
    [Tooltip("multiplies the weight from the settings, a big patch counts more")]
    [Min(0f)] [SerializeField] private float size = 1f;
    [Tooltip("comes back a little every new day (dust, cobwebs)")]
    [SerializeField] private bool regrows = true;
    [Tooltip("customers walking in can dirty this one (by the door)")]
    [SerializeField] private bool traffic;

    [Header("Look")]
    [Tooltip("their alpha follows the dirt")]
    [SerializeField] private Renderer[] fade;
    [Tooltip("these shrink away one by one while it is cleaned")]
    [SerializeField] private Transform[] pieces;

    public MessKind Kind => kind;
    public MessSurface Surface => surface;
    public bool Regrows => regrows;
    public bool Traffic => traffic;
    public float Dirt { get; private set; }
    public bool IsClean => Dirt <= 0.001f;
    public float Weight => (settings != null && settings.Get(kind) != null ? settings.Get(kind).weight : 1f) * size;
    public MessSettingsSO Settings => settings;

    private MessSettingsSO.Kind Info => settings != null ? settings.Get(kind) : null;

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private MaterialPropertyBlock block;
    private Color[] fadeColors;
    private Vector3[] pieceScales;
    private Collider[] colliders;
    private float bitTimer;
    private float puffTimer;

    // 1 = spotless. Weighted by how much every spot counts, spots that are already clean count as clean
    public static float Cleanliness
    {
        get
        {
            float total = 0f, dirty = 0f;
            foreach (MessSpot spot in all)
            {
                float w = spot.Weight;
                total += w;
                dirty += w * spot.Dirt;
            }
            return total <= 0f ? 1f : Mathf.Clamp01(1f - dirty / total);
        }
    }

    // dirt still lying around in the shop, 0..1 (for the dust in the air and the mice)
    public static float Dirtiness => 1f - Cleanliness;

    private void Awake()
    {
        colliders = GetComponentsInChildren<Collider>(true);
        block = new MaterialPropertyBlock();

        if (fade != null)
        {
            fadeColors = new Color[fade.Length];
            for (int i = 0; i < fade.Length; i++)
            {
                Material m = fade[i] != null ? fade[i].sharedMaterial : null;
                fadeColors[i] = m != null && m.HasProperty(BaseColor) ? m.GetColor(BaseColor) : Color.white;
            }
        }

        if (pieces != null)
        {
            pieceScales = new Vector3[pieces.Length];
            for (int i = 0; i < pieces.Length; i++)
                pieceScales[i] = pieces[i] != null ? pieces[i].localScale : Vector3.one;
        }

        Dirt = startDirt;
        Apply();
    }

    private void OnEnable()
    {
        if (!all.Contains(this)) all.Add(this);
        OnAnyChanged?.Invoke();
    }

    private void OnDisable()
    {
        all.Remove(this);
        OnAnyChanged?.Invoke();
    }

    // ---------------------------------------------------------------- dirt

    public void AddDirt(float amount)
    {
        if (amount <= 0f) return;
        SetDirt(Dirt + amount);
    }

    public void SetDirt(float value)
    {
        float before = Dirt;
        Dirt = Mathf.Clamp01(value);
        if (Mathf.Approximately(before, Dirt)) return;
        Apply();
        OnAnyChanged?.Invoke();
    }

    private void Apply()
    {
        bool visible = Dirt > 0.001f;
        // the web goes thin quickly and only vanishes at the very end, feels better than a linear fade
        float alpha = Mathf.Pow(Mathf.Clamp01(Dirt), 0.6f);

        if (fade != null)
        {
            for (int i = 0; i < fade.Length; i++)
            {
                Renderer r = fade[i];
                if (r == null) continue;
                r.enabled = visible;
                if (!visible) continue;

                r.GetPropertyBlock(block);
                Color c = fadeColors[i];
                c.a *= alpha;
                block.SetColor(BaseColor, c);
                r.SetPropertyBlock(block);
            }
        }

        if (pieces != null)
        {
            // with 4 pieces at half dirt, two are gone and the rest are full size
            float left = Dirt * pieces.Length;
            for (int i = 0; i < pieces.Length; i++)
            {
                if (pieces[i] == null) continue;
                float s = Mathf.Clamp01(left - i);
                pieces[i].gameObject.SetActive(s > 0.02f);
                pieces[i].localScale = pieceScales[i] * Mathf.SmoothStep(0.35f, 1f, s);
            }
        }

        if (colliders != null)
            foreach (Collider c in colliders)
                if (c != null) c.enabled = visible;
    }

    // ---------------------------------------------------------------- cleaning

    public bool WantsHold => !IsClean;
    public float HoldProgress => IsClean ? -1f : 1f - Dirt;

    private bool InReach
    {
        get
        {
            PlayerInteraction p = PlayerInteraction.instance;
            if (p == null || p.Camera == null || settings == null) return true;
            return Vector3.Distance(p.Camera.transform.position, p.HitPoint) <= settings.reach;
        }
    }

    public void Hold(float deltaTime)
    {
        MessSettingsSO.Kind info = Info;
        if (IsClean || info == null) return;
        if (!InReach) return;

        PlayerInteraction player = PlayerInteraction.instance;
        Vector3 at = player != null ? player.HitPoint : transform.position;

        CleaningHands.Work(this, info.tool, info.loop, info.loopVolume, at);

        // little bits of sound and dust while it goes
        bitTimer -= deltaTime;
        if (bitTimer <= 0f)
        {
            bitTimer = info.bitEvery * UnityEngine.Random.Range(0.8f, 1.2f);
            Sfx.PlayAt(Sfx.Pick(info.bits), at, 0.7f, UnityEngine.Random.Range(0.92f, 1.08f), 8f);
        }

        puffTimer -= deltaTime;
        if (puffTimer <= 0f)
        {
            puffTimer = 0.28f;
            WorldFx.Dust(at, info.puff, 3, 0.12f, 0.22f);
        }

        float before = Dirt;
        SetDirt(Dirt - deltaTime / Mathf.Max(0.2f, info.cleanSeconds));
        if (before > 0f && IsClean) Done(at);
    }

    public void HoldEnd()
    {
        CleaningHands.Stop(this);
    }

    private void Done(Vector3 at)
    {
        CleaningHands.Stop(this);

        MessSettingsSO.Kind info = Info;
        WorldFx.Dust(at, info != null ? info.puff : Color.grey, 10, 0.3f, 0.35f);
        if (settings != null)
        {
            Sfx.PlayAt(settings.puffSound, at, 0.6f, UnityEngine.Random.Range(0.95f, 1.05f), 8f);
            Sfx.Play(settings.doneSound, settings.doneVolume, UnityEngine.Random.Range(0.97f, 1.04f));
        }
    }

    // a tap does nothing, the key has to stay down. Kept so it still counts as an IInteractable
    public void Interact() { }

    public string GetPrompt()
    {
        if (IsClean) return null;

        MessSettingsSO.Kind info = Info;
        string name = !string.IsNullOrEmpty(label) ? label : info != null ? info.label : "Dirt";
        string verb = info != null ? info.verb : "Clean";

        if (!InReach) return name + "\nGet closer to " + verb.ToLowerInvariant();
        return name + "\n>Hold to " + verb.ToLowerInvariant();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.6f, 0.45f, 0.2f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, 0.25f * size);
    }
}
