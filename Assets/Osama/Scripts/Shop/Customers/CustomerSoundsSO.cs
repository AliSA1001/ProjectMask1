using UnityEngine;

// what a customer sounds like: boots on the floorboards and the small noises people make in a shop.
// One asset for everyone, each CustomerType picks heavy or light steps and a voice pitch
[CreateAssetMenu(fileName = "CustomerSounds", menuName = "Shop/Customers/Customer Sounds")]
public class CustomerSoundsSO : ScriptableObject
{
    [Header("Footsteps")]
    [Tooltip("boots on the floorboards, a random one per step. Used by every customer type without Light Footsteps")]
    public AudioClip[] heavySteps;
    [Tooltip("soft shoes, for customer types with Light Footsteps ticked. Empty = they use the heavy steps too")]
    public AudioClip[] lightSteps;
    [Tooltip("volume of each footstep, 0..1")]
    [Range(0f, 1f)] public float stepVolume = 0.5f;
    [Tooltip("metres walked per step at a normal pace")]
    [Min(0.2f)] public float stride = 0.68f;

    [Header("Voice")]
    [Tooltip("a hmm or a clearing of the throat while choosing at the shelf")]
    public AudioClip[] browsing;
    [Tooltip("coughs and sighs while standing in line")]
    public AudioClip[] waiting;
    [Tooltip("leaving happy with the goods")]
    public AudioClip[] pleased;
    [Tooltip("stormed out, waited too long, found nothing")]
    public AudioClip[] unhappy;
    [Tooltip("volume of the voice sounds, 0..1")]
    [Range(0f, 1f)] public float voiceVolume = 0.6f;
    [Tooltip("chance a paying customer hums on the way out (every time gets old fast)")]
    [Range(0f, 1f)] public float pleasedChance = 0.55f;
    [Tooltip("chance of a sound while choosing at a shelf")]
    [Range(0f, 1f)] public float browseChance = 0.45f;
    [Tooltip("seconds between noises while waiting in line, rolled between x and y")]
    public Vector2 waitEvery = new Vector2(8f, 16f);

    [Header("Space")]
    [Tooltip("how far away a customer can still be heard, in metres (steps and voice)")]
    [Min(1f)] public float hearDistance = 13f;
}
