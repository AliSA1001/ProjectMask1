using UnityEngine;

public class PlayVoiceLine : MonoBehaviour
{
    [SerializeField] private AudioClip audioClip;
    private AudioSource audioSource;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
    }

    public void HandlePlayVoiceLine()
    {
        audioSource.PlayOneShot(audioClip);
    }
}
