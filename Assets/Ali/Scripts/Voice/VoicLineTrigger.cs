using UnityEngine;

public class VoicLineTrigger : MonoBehaviour
{

    private PlayVoiceLine voiceLine;

    private void Start()
    {
        voiceLine = GetComponent<PlayVoiceLine>();
    }
    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.CompareTag("Player"))
        {
            voiceLine.HandlePlayVoiceLine();
        }
    }
}
