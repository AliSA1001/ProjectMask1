using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The street's crows: puts crows on free perches when the game starts, keeps a few circling high up, and scares
// them off when the player walks close or the thunder cracks. Scared crows circle for a while and land somewhere else.
[AddComponentMenu("Shop/Street/Crow Flock")]
public class CrowFlock : MonoBehaviour
{
    [Header("Crows")]
    [Tooltip("The crow prefab (it has the Crow script)")]
    [SerializeField] private Crow crowPrefab;
    [Tooltip("How many crows sit on the perches when the game starts")]
    [SerializeField, Min(0)] private int sitting = 9;
    [Tooltip("How many crows only circle high up, against the sky")]
    [SerializeField, Min(0)] private int circling = 4;
    [Tooltip("Perches the crows may use. Empty = every Crow Perch under this object")]
    [SerializeField] private CrowPerch[] perches;

    [Header("Flying")]
    [Tooltip("Middle of the circle scared crows fly round (local to this object)")]
    [SerializeField] private Vector3 circleCentre = new Vector3(0f, 0f, -60f);
    [Tooltip("Radius of that circle in metres")]
    [SerializeField, Min(1f)] private float circleRadius = 14f;
    [Tooltip("Height of that circle above this object, in metres")]
    [SerializeField] private float circleHeight = 20f;
    [Tooltip("Seconds scared crows stay up before landing again (random between x and y)")]
    [SerializeField] private Vector2 stayUp = new Vector2(7f, 14f);

    [Header("Scaring")]
    [Tooltip("A crow flies off when the player comes closer than this, in metres")]
    [SerializeField, Min(0f)] private float scareDistance = 4.5f;
    [Tooltip("Crows closer than this to a scared crow go with it")]
    [SerializeField, Min(0f)] private float panicSpread = 7f;
    [Tooltip("Thunder sends every crow within this distance of the player into the air")]
    [SerializeField, Min(0f)] private float thunderReach = 45f;

    [Header("Sound")]
    [SerializeField] private AudioClip[] caws;
    [SerializeField] private AudioClip[] flaps;
    [Range(0f, 1f)] [SerializeField] private float volume = 0.8f;

    private readonly List<Crow> crows = new List<Crow>();

    private void Start()
    {
        if (perches == null || perches.Length == 0) perches = GetComponentsInChildren<CrowPerch>();
        if (crowPrefab == null) return;
        var free = new List<CrowPerch>(perches);
        for (int i = 0; i < sitting && free.Count > 0; i++)
        {
            int k = Random.Range(0, free.Count);
            Crow c = Spawn();
            c.SitOn(free[k]);
            free.RemoveAt(k);
        }
        for (int i = 0; i < circling; i++)
        {
            Crow c = Spawn();
            c.CircleForever(transform.TransformPoint(circleCentre), circleRadius * Random.Range(1.2f, 2.2f), circleHeight + Random.Range(6f, 16f));
        }
        Weather.Thundered += OnThunder;
    }

    private void OnDestroy() { Weather.Thundered -= OnThunder; }

    private Crow Spawn()
    {
        Crow c = Instantiate(crowPrefab, transform);
        c.Flock = this;
        float s = Random.Range(0.92f, 1.08f);
        c.transform.localScale = Vector3.one * s;
        crows.Add(c);
        return c;
    }

    private void Update()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 p = cam.transform.position;
        foreach (Crow c in crows)
        {
            if (c.Now != Crow.State.Perched) continue;
            Vector3 d = c.transform.position - p;
            d.y *= 0.5f; // height counts for less: a crow on a roof edge lets you come closer
            if (d.sqrMagnitude < scareDistance * scareDistance) { Panic(c.transform.position); break; }
        }
    }

    private void OnThunder(float distance) { StartCoroutine(ThunderPanic()); }

    private IEnumerator ThunderPanic()
    {
        Camera cam = Camera.main;
        Vector3 p = cam != null ? cam.transform.position : transform.position;
        foreach (Crow c in crows.ToArray())
        {
            if (c.Now != Crow.State.Perched || (c.transform.position - p).sqrMagnitude > thunderReach * thunderReach) continue;
            yield return new WaitForSeconds(Random.Range(0.02f, 0.25f));
            ScareOne(c);
        }
    }

    // the crow at 'where' and its neighbours fly off together
    private void Panic(Vector3 where)
    {
        foreach (Crow c in crows)
            if (c.Now == Crow.State.Perched && (c.transform.position - where).sqrMagnitude < panicSpread * panicSpread) ScareOne(c);
    }

    private void ScareOne(Crow c)
    {
        Vector3 centre = transform.TransformPoint(circleCentre);
        centre = Vector3.Lerp(centre, c.transform.position, 0.5f);
        c.Scare(new Vector3(centre.x, transform.position.y, centre.z), circleRadius * Random.Range(0.7f, 1.3f),
                circleHeight + Random.Range(-4f, 4f), Random.Range(stayUp.x, stayUp.y));
    }

    // a free perch for a crow coming down, not near the player
    public CrowPerch FreePerch(Vector3 from)
    {
        Camera cam = Camera.main;
        Vector3 player = cam != null ? cam.transform.position : new Vector3(1e6f, 0f, 1e6f);
        CrowPerch best = null;
        float bestScore = float.MinValue;
        foreach (CrowPerch p in perches)
        {
            if (p == null || p.Taken != null) continue;
            float fromPlayer = Vector3.Distance(p.transform.position, player);
            if (fromPlayer < scareDistance * 2.5f) continue;
            float score = Random.value * 20f - Vector3.Distance(p.transform.position, from) * 0.3f + Mathf.Min(fromPlayer, 30f) * 0.2f;
            if (score > bestScore) { bestScore = score; best = p; }
        }
        return best;
    }

    public void PlayCaw(AudioSource source, float pitch)
    {
        if (caws == null || caws.Length == 0 || source == null) return;
        source.pitch = pitch;
        source.PlayOneShot(caws[Random.Range(0, caws.Length)], volume);
    }

    public void PlayFlap(Crow c)
    {
        if (flaps == null || flaps.Length == 0) return;
        AudioSource s = c.GetComponent<AudioSource>();
        if (s != null) s.PlayOneShot(flaps[Random.Range(0, flaps.Length)], volume * 0.9f);
    }
}
