using UnityEngine;

public class EventSpot : MonoBehaviour, IInteractable, IInteractionPrompt
{
    [SerializeField] private string id;
    [SerializeField] private string prompt = "Look";

    public string Id => string.IsNullOrEmpty(id) ? name : id;

    public string GetPrompt()
    {
        if (DayEventManager.Instance == null) return null;
        if (!DayEventManager.Instance.IsWaitingFor(Id, EventStart.PressThing)) return null;
        return ">" + prompt;
    }

    public void Interact()
    {
        if (DayEventManager.Instance == null) return;
        DayEventManager.Instance.SpotUsed(Id, EventStart.PressThing);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        if (DayEventManager.Instance == null) return;
        DayEventManager.Instance.SpotUsed(Id, EventStart.EnterPlace);
    }
}