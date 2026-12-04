using UnityEngine;

// a customer you can hear: a step for every stride they walk, a hmm at the shelf, the goods lifted off the board,
// a cough in the queue, a pleased hum or a grumble on the way out. Everything plays in 3D from where they are
[RequireComponent(typeof(Customer))]
[AddComponentMenu("Shop/Customers/Customer Audio")]
public class CustomerAudio : MonoBehaviour
{
    [Tooltip("Customer sounds asset: footsteps, voices, volumes and how far they carry. The customer is silent if empty")]
    [SerializeField] private CustomerSoundsSO sounds;

    private Customer customer;
    private Vector3 lastPosition;
    private float walked;
    private float nextWaitNoise;
    private bool spokeOnLeaving;

    // metres per footstep at this customer's pace; CustomerBody swings the legs to the same beat
    public float Stride
    {
        get
        {
            float baseStride = sounds != null ? sounds.stride : 0.68f;
            float speed = customer != null && customer.Type != null ? customer.Type.moveSpeed : 2.5f;
            return baseStride * Mathf.Lerp(0.85f, 1.25f, Mathf.InverseLerp(1.5f, 4f, speed));
        }
    }

    private float Pitch => customer != null && customer.Type != null ? customer.Type.voicePitch : 1f;
    private bool LightSteps => customer != null && customer.Type != null && customer.Type.lightFootsteps;

    private void Awake()
    {
        customer = GetComponent<Customer>();
    }

    private void OnEnable()
    {
        if (customer == null) customer = GetComponent<Customer>();
        customer.OnStateChanged += StateChanged;
        customer.OnTook += Took;
        Customer.AnyLeftUnhappy += LeftUnhappy;
    }

    private void OnDisable()
    {
        if (customer != null)
        {
            customer.OnStateChanged -= StateChanged;
            customer.OnTook -= Took;
        }
        Customer.AnyLeftUnhappy -= LeftUnhappy;
    }

    private void Start()
    {
        lastPosition = transform.position;
        if (sounds != null) nextWaitNoise = Time.time + Random.Range(sounds.waitEvery.x, sounds.waitEvery.y);
    }

    private void Update()
    {
        if (sounds == null) return;

        // one step per stride walked. Faster walkers take longer strides, so the rhythm stays human
        Vector3 p = transform.position;
        Vector3 moved = p - lastPosition;
        moved.y = 0f;
        lastPosition = p;
        float d = moved.magnitude;
        if (d > 0.5f) d = 0f; // a teleport (spawn, warp onto the navmesh), not a walk
        walked += d;
        float stride = Stride;
        if (walked >= stride)
        {
            walked -= stride;
            Step();
        }

        // standing in line takes a while: now and then a cough or a sigh
        if (customer.CurrentState == Customer.State.WaitingForCheckout && Time.time >= nextWaitNoise)
        {
            Say(sounds.waiting, 0.85f);
            nextWaitNoise = Time.time + Random.Range(sounds.waitEvery.x, sounds.waitEvery.y);
        }
    }

    private void Step()
    {
        AudioClip[] set = LightSteps && sounds.lightSteps != null && sounds.lightSteps.Length > 0 ? sounds.lightSteps : sounds.heavySteps;
        AudioClip clip = Sfx.Pick(set);
        if (clip == null) return;
        Sfx.PlayAt(clip, transform.position + Vector3.up * 0.05f, sounds.stepVolume * Random.Range(0.85f, 1f),
            Random.Range(0.93f, 1.07f), sounds.hearDistance);
    }

    private void Say(AudioClip[] clips, float volume = 1f)
    {
        AudioClip clip = Sfx.Pick(clips);
        if (clip == null) return;
        Sfx.PlayAt(clip, transform.position + Vector3.up * 1.6f, sounds.voiceVolume * volume,
            Pitch * Random.Range(0.96f, 1.04f), sounds.hearDistance);
    }

    private void StateChanged(Customer who, Customer.State state)
    {
        if (sounds == null) return;
        if (state == Customer.State.Taking && Random.value < sounds.browseChance) Say(sounds.browsing, 0.8f);
        if (state == Customer.State.Leaving && customer.Paid && !spokeOnLeaving)
        {
            spokeOnLeaving = true;
            if (Random.value < sounds.pleasedChance) Say(sounds.pleased);
        }
    }

    // the goods coming off the board, from the shelf, not in the player's ears
    private void Took(Customer who, ShopItem item, Vector3 at)
    {
        ItemAudio.Pickup(item, at, false);
    }

    private void LeftUnhappy(Customer who, Customer.Unhappy why)
    {
        if (who != customer || sounds == null || spokeOnLeaving) return;
        spokeOnLeaving = true;
        Say(sounds.unhappy);
    }
}
