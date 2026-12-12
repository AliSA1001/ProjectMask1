using System;
using UnityEngine;
using UnityEngine.InputSystem;

// looks for an IInteractable in front of the camera and fires Interact once per button press.
// Things that want the key held down (IHoldInteractable, like a dusty floor) get Hold every frame instead.
// goes on the player, hook OnInteract to the Interact action of the PlayerInput, in place of Ali's
// (Movement.OnInteract in his older player, InteractWithOther.OnInteract in the newer one). Both on E = every object used twice.
// His boxes still open from here, they are IInteractable too
[AddComponentMenu("Shop/Player/Player Interaction")]
[DisallowMultipleComponent]
public class PlayerInteraction : MonoBehaviour
{
    public static PlayerInteraction instance { get; private set; }

    [Tooltip("Camera the look ray is shot from. Found automatically in the children if empty")]
    [SerializeField] private Camera playerCamera;
    [Tooltip("How far the player can reach to use things, in metres")]
    [SerializeField, Min(0f)] private float range = 3f;
    [Tooltip("Layers the look ray can hit. Things on other layers cannot be used and do not block the ray")]
    [SerializeField] private LayerMask interactLayers = ~0;

    // the UI listens to this. null target / null prompt = looking at nothing useful
    public event Action<IInteractable, string> OnTargetChanged;

    public IInteractable Current { get; private set; }
    public Camera Camera => playerCamera;
    // where the ray hit the current target, for things that need to know the exact spot (the broom)
    public Vector3 HitPoint { get; private set; }
    public Vector3 HitNormal { get; private set; }
    public bool IsHolding => holdTarget != null;

    private string currentPrompt;
    private bool keyDown;
    private IHoldInteractable holdTarget;

    private readonly RaycastHit[] hits = new RaycastHit[16];

    private void Awake()
    {
        if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
        if (instance == null) instance = this;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void OnDisable()
    {
        // locked by a menu mid-sweep: let go properly
        keyDown = false;
        StopHolding();
    }

    private void Update()
    {
        FindTarget();
        UpdateHold();
    }

    private void FindTarget()
    {
        IInteractable found = null;
        string prompt = null;

        if (ClosestHit(out RaycastHit hit))
        {
            HitPoint = hit.point;
            HitNormal = hit.normal;

            // the collider we hit can be on a child (the product model sitting in a slot for example)
            found = hit.collider.GetComponentInParent<IInteractable>();
            if (found != null)
            {
                IInteractionPrompt p = hit.collider.GetComponentInParent<IInteractionPrompt>();
                if (p != null) prompt = p.GetPrompt();
            }
        }

        // the prompt can change while looking at the same thing (slot got filled etc) so compare both
        if (found != Current || prompt != currentPrompt)
        {
            Current = found;
            currentPrompt = prompt;
            OnTargetChanged?.Invoke(found, prompt);
        }
    }

    private void UpdateHold()
    {
        IHoldInteractable target = keyDown ? Current as IHoldInteractable : null;
        if (target is Component c && c == null) target = null;
        if (target != null && !target.WantsHold) target = null;

        if (target != holdTarget) StopHolding();
        if (target == null) return;

        holdTarget = target;
        target.Hold(Time.deltaTime);
    }

    private void StopHolding()
    {
        if (holdTarget == null) return;
        IHoldInteractable was = holdTarget;
        holdTarget = null;
        if (!(was is Component c) || c != null) was.HoldEnd();
    }

    // nearest thing in front of the camera that isn't part of the player (the gun and arms sit right in the ray)
    // and isn't an invisible trigger with nothing to use on it
    private bool ClosestHit(out RaycastHit best)
    {
        best = default;
        if (playerCamera == null) return false;

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        int count = Physics.RaycastNonAlloc(ray, hits, range, interactLayers, QueryTriggerInteraction.Collide);

        bool found = false;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].collider.transform.IsChildOf(transform)) continue;
            if (hits[i].distance >= bestDistance) continue;
            // an invisible trigger nobody can use (the door bell's doorway box, a sound zone) does not block the look
            if (hits[i].collider.isTrigger && hits[i].collider.GetComponentInParent<IInteractable>() == null) continue;

            bestDistance = hits[i].distance;
            best = hits[i];
            found = true;
        }
        return found;
    }

    public void Interact()
    {
        if (Current == null) return;
        if (Current is Component c && c == null) return; // got destroyed this frame
        if (Current is IHoldInteractable h && h.WantsHold) return; // that one works while the key stays down
        Current.Interact();
    }

    // hook this to the Interact action on the PlayerInput component
    public void OnInteract(InputAction.CallbackContext context)
    {
        if (context.performed)
        {
            keyDown = true;
            Interact();
        }
        else if (context.canceled)
        {
            keyDown = false;
        }
    }
}
