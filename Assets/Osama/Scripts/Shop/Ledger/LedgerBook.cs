using UnityEngine;

// the ledger book lying on the counter. Look at it, press E, it opens.
// it finds the LedgerUI by itself, so it works the moment you drop it into a scene
[AddComponentMenu("Shop/Ledger/Ledger Book")]
public class LedgerBook : MonoBehaviour, IInteractable, IInteractionPrompt
{
    [Tooltip("The ledger screen this book opens. Found automatically if empty (needs the Ledger prefab in the scene)")]
    [SerializeField] private LedgerUI ui;
    [Tooltip("Name shown in the interaction prompt when the player looks at the book")]
    [SerializeField] private string label = "Shop ledger";
    [Tooltip("How high above the book the view stops when it glides over to open it, in metres")]
    [SerializeField, Min(0.1f)] private float viewHeight = 0.55f;

    private Transform view;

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
        if (UI != null && !UI.IsOpen) UI.Open(ViewPoint());
    }

    // a spot above the book on the player's side, looking down at the pages, like leaning over it
    private Transform ViewPoint()
    {
        if (view == null)
        {
            view = new GameObject("Ledger View").transform;
            view.SetParent(transform, false);
        }

        Camera eye = StationView.FindPlayerCamera();
        Vector3 side = eye != null ? eye.transform.position - transform.position : -transform.forward;
        side.y = 0f;
        if (side.sqrMagnitude < 0.0001f) side = -transform.forward;

        Vector3 spot = transform.position + side.normalized * viewHeight * 0.35f + Vector3.up * viewHeight;
        view.SetPositionAndRotation(spot, Quaternion.LookRotation(transform.position - spot, Vector3.up));
        return view;
    }
}
