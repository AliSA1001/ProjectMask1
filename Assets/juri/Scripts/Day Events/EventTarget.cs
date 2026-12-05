using UnityEngine;

public class EventTarget : MonoBehaviour
{
    [SerializeField] private string id;

    public string Id => string.IsNullOrEmpty(id) ? name : id;

    public static EventTarget Find(string id, bool warnIfMissing = true)
    {
        foreach (EventTarget target in FindObjectsByType<EventTarget>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (target.Id == id) return target;
        }

        if (warnIfMissing) Debug.LogWarning("No EventTarget called '" + id + "' in the scene");
        return null;
    }
}