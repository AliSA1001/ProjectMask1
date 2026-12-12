using UnityEngine;

// A spot where a crow can stand: a roof edge, a lamp top, a wire, a sign, the ground.
// The crow stands on this transform's position and faces along its forward (blue arrow).
[AddComponentMenu("Shop/Street/Crow Perch")]
public class CrowPerch : MonoBehaviour
{
    [Tooltip("On the ground crows walk a little and peck. On an edge or a wire they only shuffle and look around")]
    [SerializeField] private bool ground;
    [Tooltip("How far the crow may turn away from the perch's forward while it sits, in degrees")]
    [SerializeField, Range(0f, 180f)] private float turnFreedom = 70f;

    public bool Ground => ground;
    public float TurnFreedom => turnFreedom;
    public Crow Taken { get; set; }

    private void OnDrawGizmos()
    {
        Gizmos.color = Taken != null ? new Color(0.9f, 0.2f, 0.2f) : new Color(0.15f, 0.15f, 0.2f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.12f, 0.12f);
        Gizmos.DrawLine(transform.position, transform.position + transform.forward * 0.3f);
    }
}
