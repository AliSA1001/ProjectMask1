using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

// what the player's arms sound like while walking with stock: jars clink, a little water sloshes in them,
// tins rattle, cloth rustles. One soft sound per footstep, in time with the steps.
//
// the steps come from Movement (Ali's script) without touching it: it picks a new random pitch on its footstep
// AudioSource right before every step sound, so a pitch change = a step. If that source can't be found it
// falls back to its own step timer while the player moves
// goes on the player, next to PlayerCarry
[AddComponentMenu("Shop/Player/Carry Audio")]
public class CarryAudio : MonoBehaviour
{
    [Tooltip("seconds between steps when the footstep source of Movement is not there")]
    [SerializeField, Min(0f)] private float fallbackStepTime = 0.5f;

    private AudioSource stepSource;
    private float lastPitch;
    private CharacterController controller;
    private Vector3 lastPosition;
    private float timer;

    private readonly List<ItemSoundKind> kinds = new List<ItemSoundKind>();

    private void Start()
    {
        Movement movement = GetComponentInParent<Movement>();
        if (movement == null) movement = GetComponentInChildren<Movement>();
        if (movement == null) movement = Movement.instance;

        if (movement != null)
        {
            FieldInfo field = typeof(Movement).GetField("footStepAudioSource", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            stepSource = field != null ? field.GetValue(movement) as AudioSource : null;
            controller = movement.GetComponent<CharacterController>();
        }

        if (controller == null) controller = GetComponentInParent<CharacterController>();
        if (stepSource != null) lastPitch = stepSource.pitch;
        lastPosition = transform.position;
    }

    private void Update()
    {
        bool step = false;

        if (stepSource != null)
        {
            if (!Mathf.Approximately(stepSource.pitch, lastPitch))
            {
                lastPitch = stepSource.pitch;
                step = true;
            }
        }
        else
        {
            Vector3 moved = transform.position - lastPosition;
            moved.y = 0f;
            float speed = Time.deltaTime > 0f ? moved.magnitude / Time.deltaTime : 0f;
            bool grounded = controller == null || controller.isGrounded;

            if (speed > 0.6f && grounded)
            {
                timer -= Time.deltaTime;
                if (timer <= 0f)
                {
                    timer = fallbackStepTime;
                    step = true;
                }
            }
            else
            {
                timer = Mathf.Min(timer, fallbackStepTime * 0.3f);
            }
        }

        lastPosition = transform.position;
        if (step) Step();
    }

    private void Step()
    {
        PlayerCarry carry = PlayerCarry.instance;
        if (carry == null || carry.IsEmpty) return;

        ItemSoundsSO sounds = ShopManager.instance != null && ShopManager.instance.Settings != null ? ShopManager.instance.Settings.itemSounds : null;
        if (sounds == null) return;

        bool sloshing = false;
        kinds.Clear();
        foreach (ShopItem item in carry.Items)
        {
            if (!item.IsValid) continue;
            if (item.product.sloshes) sloshing = true;
            kinds.Add(item.product.soundKind);
        }
        if (kinds.Count == 0) return;

        // a fuller armful is a little louder, never loud
        float loud = Mathf.Clamp(0.75f + 0.1f * carry.Count, 0.75f, 1.3f);
        float delay = 0f;

        if (sloshing)
        {
            Sfx.Play(Sfx.Pick(sounds.slosh), sounds.sloshVolume * loud, Random.Range(0.9f, 1.1f));
            delay = Random.Range(0.04f, 0.08f);
        }

        // one of the things in the arms knocks, picked by how many of each there are
        ItemSoundsSO.Kind kind = sounds.Get(kinds[Random.Range(0, kinds.Count)]);
        if (kind != null && (!sloshing || carry.Count > 1))
            Sfx.Play(Sfx.Pick(kind.carry), sounds.carryVolume * loud, Random.Range(0.92f, 1.08f), delay);
    }
}
