using UnityEngine;

// the ledger book lying on the counter. Look at it, press E, it opens.
// it finds the LedgerUI by itself, so it works the moment you drop it into a scene
public class LedgerBook : MonoBehaviour, IInteractable, IInteractionPrompt
{
    [Tooltip("found by itself if empty")]
    [SerializeField] private LedgerUI ui;
    [SerializeField] private string label = "Shop ledger";

    private LedgerUI UI
    {
        get
        {
            if (ui == null) ui = FindFirstObjectByType<LedgerUI>(FindObjectsInactive.Include);
            return ui;
        }
    }

    public string GetPrompt()
    {
        if (UI == null) return label + "\nNo LedgerUI in this scene, drop the Ledger prefab in";
        if (UI.IsOpen) return null;
        return label + "\n>Open";
    }

    public void Interact()
    {
        if (UI != null && !UI.IsOpen) UI.Open();
    }
}
