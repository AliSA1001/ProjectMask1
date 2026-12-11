using UnityEngine;

[RequireComponent(typeof(ShopCustomer))]
public sealed class ShopCustomerAudio : MonoBehaviour
{
    [SerializeField] private CustomerSoundsSO sounds;
    [SerializeField] private ItemSoundsSO itemSounds;

    private ShopCustomer customer;
    private Vector3 lastPosition;
    private float walked;
    private float nextWaitNoise;
    private bool spokeOnLeaving;

    public float Stride
    {
        get
        {
            float baseStride = sounds != null ? sounds.stride : 0.68f;
            float speed = customer != null && customer.Type != null ? customer.Type.moveSpeed : 2.5f;
            return baseStride * Mathf.Lerp(0.85f, 1.25f, Mathf.InverseLerp(1.5f, 4f, speed));
        }
    }

    private float Pitch => customer.Type != null ? customer.Type.voicePitch : 1f;
    private bool LightSteps => customer.Type != null && customer.Type.lightFootsteps;

    private void Awake() => customer = GetComponent<ShopCustomer>();

    private void OnEnable()
    {
        customer.Picking += Browse;
        customer.Lifted += Lift;
        customer.Left += Leave;
    }

    private void OnDisable()
    {
        customer.Picking -= Browse;
        customer.Lifted -= Lift;
        customer.Left -= Leave;
    }

    private void Start()
    {
        lastPosition = transform.position;
        if (sounds != null) nextWaitNoise = Time.time + Random.Range(sounds.waitEvery.x, sounds.waitEvery.y);
    }

    private void Update()
    {
        if (sounds == null) return;

        Vector3 moved = transform.position - lastPosition;
        moved.y = 0f;
        lastPosition = transform.position;
        float distance = moved.magnitude;
        if (distance > 0.5f) distance = 0f;
        walked += distance;
        float stride = Stride;
        if (walked >= stride)
        {
            walked -= stride;
            Step();
        }

        if (customer.IsQueueing && Time.time >= nextWaitNoise)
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

    private void Browse(ShopCustomer who)
    {
        if (sounds != null && Random.value < sounds.browseChance) Say(sounds.browsing, 0.8f);
    }

    private void Lift(ShopCustomer who)
    {
        ItemSoundsSO.Kind kind = itemSounds != null ? itemSounds.Get(who.Basket.Product.SoundKind) : null;
        if (kind != null) Sfx.PlayAt(Sfx.Pick(kind.pickup), who.Carried.position, itemSounds.pickupVolume, Random.Range(0.94f, 1.06f), 10f);
    }

    private void Leave(ShopCustomer who, ShopDeparture reason)
    {
        if (sounds == null || spokeOnLeaving) return;

        spokeOnLeaving = true;
        if (reason == ShopDeparture.Served)
        {
            if (Random.value < sounds.pleasedChance) Say(sounds.pleased);
        }
        else if (reason == ShopDeparture.LostPatience || reason == ShopDeparture.FoundNothing) Say(sounds.unhappy);
    }
}
