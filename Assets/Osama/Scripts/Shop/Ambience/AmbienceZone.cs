using UnityEngine;

// put this on an empty object with a trigger collider stretched over the area (grass patch, steam pipe,
// the bush corner...). the player walks in and ScreenAmbience fades the profile in, he walks out it fades back.
// zones can overlap, the one with the bigger Priority wins.
[RequireComponent(typeof(Collider))]
[AddComponentMenu("Shop/Ambience/Ambience Zone")]
public class AmbienceZone : MonoBehaviour
{
    [Tooltip("The look this area gets. Assets/Osama/Data/Ambience. The zone does nothing if empty")]
    [SerializeField] private AmbienceProfileSO profile;
    [Tooltip("When two zones overlap the bigger number wins")]
    [SerializeField] private int priority;
    [Tooltip("Only the colour of the box you see in the editor")]
    [SerializeField] private Color gizmoColor = new Color(0.45f, 0.8f, 0.4f, 1f);

    public AmbienceProfileSO Profile => profile;
    public int Priority => priority;

    private bool inside;

    private void Reset()
    {
        Collider zone = GetComponent<Collider>();
        if (zone == null) zone = gameObject.AddComponent<BoxCollider>();
        zone.isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (inside || profile == null || !IsPlayer(other)) return;

        inside = true;
        if (ScreenAmbience.instance != null) ScreenAmbience.instance.Enter(this);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!inside || !IsPlayer(other)) return;

        inside = false;
        if (ScreenAmbience.instance != null) ScreenAmbience.instance.Exit(this);
    }

    // turning the zone off or loading another scene shouldn't leave the overlay stuck on screen
    private void OnDisable()
    {
        if (!inside) return;

        inside = false;
        if (ScreenAmbience.instance != null) ScreenAmbience.instance.Exit(this);
    }

    private static bool IsPlayer(Collider other)
    {
        if (other == null) return false;
        // the collider is usually on a child of the player
        if (other.GetComponentInParent<Movement>() != null) return true;
        return other.transform.root.CompareTag("Player");
    }

    private void OnDrawGizmos()
    {
        Collider zone = GetComponent<Collider>();
        if (zone == null) return;

        Gizmos.matrix = transform.localToWorldMatrix;
        Color fill = gizmoColor;
        fill.a = 0.18f;

        if (zone is BoxCollider box)
        {
            Gizmos.color = fill;
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.color = gizmoColor;
            Gizmos.DrawWireCube(box.center, box.size);
        }
        else if (zone is SphereCollider ball)
        {
            Gizmos.color = fill;
            Gizmos.DrawSphere(ball.center, ball.radius);
            Gizmos.color = gizmoColor;
            Gizmos.DrawWireSphere(ball.center, ball.radius);
        }
    }
}
