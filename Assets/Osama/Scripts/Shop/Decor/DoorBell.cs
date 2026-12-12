using UnityEngine;

// the little brass bell over the shop door. Rings and swings when anybody walks through the doorway (a trigger box
// on this object), and tells the MessKeeper a customer came in, they sometimes bring dirt with them
[RequireComponent(typeof(BoxCollider))]
[AddComponentMenu("Shop/Decor/Door Bell")]
public class DoorBell : MonoBehaviour
{
    [Header("Bell")]
    [Tooltip("the bell itself, swings around its own pivot")]
    [SerializeField] private Transform bell;
    [Tooltip("Bell sounds, one picked at random each time someone walks through")]
    [SerializeField] private AudioClip[] rings;
    [Tooltip("Volume of the bell, 0..1")]
    [Range(0f, 1f)] [SerializeField] private float volume = 0.7f;
    [Tooltip("Seconds before the bell can ring again, so a group walking in rings it once")]
    [SerializeField, Min(0f)] private float cooldown = 1.2f;
    [Tooltip("How far the bell swings when it rings, in degrees")]
    [SerializeField] private float swingAngle = 22f;
    [Header("Opening and closing")]
    [Tooltip("the bolt drawn back and the sign turned to OPEN")]
    [SerializeField] private AudioClip openSound;
    [Tooltip("the bolt shot home for the night")]
    [SerializeField] private AudioClip closeSound;
    [Tooltip("Volume of the open / close sounds, 0..1")]
    [Range(0f, 1f)] [SerializeField] private float doorVolume = 0.8f;

    private float lastRing = -10f;
    private float swing;
    private float swingTime;
    private Quaternion rest;

    private void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
        // customers have no rigidbody of their own, this one makes the trigger see them
        Rigidbody body = GetComponent<Rigidbody>();
        if (body == null) body = gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        if (bell != null) rest = bell.localRotation;
    }

    private void Start()
    {
        if (ShopManager.instance != null) ShopManager.instance.OnOpenChanged += OpenChanged;
    }

    private void OnDestroy()
    {
        if (ShopManager.instance != null) ShopManager.instance.OnOpenChanged -= OpenChanged;
    }

    private void OpenChanged(bool open)
    {
        // not on the very first frame, when the shop just reports how it starts
        if (Time.timeSinceLevelLoad < 1f) return;
        Sfx.PlayAt(open ? openSound : closeSound, transform.position, doorVolume, Random.Range(0.97f, 1.03f), 22f);
    }

    private void OnTriggerEnter(Collider other)
    {
        bool customer = other.GetComponentInParent<Customer>() != null;
        bool player = !customer && (other.GetComponentInParent<Movement>() != null || other.GetComponentInParent<PlayerCarry>() != null);
        if (!customer && !player) return;

        if (customer) MessKeeper.Traffic();
        Ring();
    }

    public void Ring()
    {
        if (Time.time - lastRing < cooldown) return;
        lastRing = Time.time;

        Vector3 at = bell != null ? bell.position : transform.position;
        Sfx.PlayAt(Sfx.Pick(rings), at, volume, Random.Range(0.95f, 1.06f), 18f);
        swing = 1f;
        swingTime = 0f;
    }

    private void Update()
    {
        if (bell == null || swing <= 0f) return;

        swingTime += Time.deltaTime;
        swing = Mathf.Max(0f, 1f - swingTime / 2.2f);
        float angle = Mathf.Sin(swingTime * 14f) * swingAngle * swing * swing;
        bell.localRotation = rest * Quaternion.Euler(angle, 0f, angle * 0.35f);
    }
}
