using UnityEngine;

public class SoundEventsScript : MonoBehaviour
{
    [SerializeField] private AudioClip[] footSteps;
    [SerializeField] private AudioClip[] RuningSound;
    private AudioSource audioSource;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
    }

    public void PlayFootStepSound()
    {
        audioSource.volume = 0.5f;
        audioSource.pitch = 1.21f;
        audioSource.PlayOneShot(footSteps[Random.Range(0 , footSteps.Length)]);
    }

    public void PlayRunSound()
    {
        audioSource.volume = 0.5f;
        audioSource.pitch = 1.8f;
        audioSource.PlayOneShot(footSteps[Random.Range(0, footSteps.Length)]);
    }
}
