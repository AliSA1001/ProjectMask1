using UnityEngine;
using UnityEngine.InputSystem;
using Yarn.Unity;

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PlayerInteraction))]
public class TestPlayer : MonoBehaviour
{
    [SerializeField] private Transform cameraHolder;
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float mouseSensitivity = 0.1f;
    [Tooltip("Other menus that should stop the player while they show. The pause menu, the journal and the inventory are already handled")]
    [SerializeField] private GameObject[] alsoNotWhileShowing = new GameObject[0];

    private CharacterController controller;
    private PlayerInteraction interaction;
    private DialogueRunner runner;
    private float lookUpDown;
    private float fallSpeed;
    private Inventory[] inventories = new Inventory[0];
    private bool menuWasOpen;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        interaction = GetComponent<PlayerInteraction>();
        if (cameraHolder == null) cameraHolder = GetComponentInChildren<Camera>().transform;
    }

    private void Start()
    {
        runner = FindFirstObjectByType<DialogueRunner>();
        inventories = FindObjectsByType<Inventory>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        // No looking or walking while a menu is open, and hide the mouse again once it closes
        bool menuOpen = MenuOpen();
        bool talking = runner != null && runner.IsDialogueRunning;
        if (menuWasOpen && !menuOpen && !talking)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        menuWasOpen = menuOpen;
        if (menuOpen) return;

        if (talking) return;
        if (EventCutscene.IsAnyPlaying) return;
        Look();
        Move();

        if (Keyboard.current.eKey.wasPressedThisFrame) interaction.Interact();
    }

    private bool MenuOpen()
    {
        if (PauseMenu.IsOpen || QuestJournal.IsOpen) return true;
        foreach (Inventory inventory in inventories)
        {
            if (inventory != null && inventory.container != null && inventory.container.activeInHierarchy) return true;
        }
        foreach (GameObject thing in alsoNotWhileShowing)
        {
            if (thing != null && thing.activeInHierarchy) return true;
        }
        return false;
    }

    private void Look()
    {
        Vector2 mouse = Mouse.current.delta.ReadValue() * mouseSensitivity;

        transform.Rotate(0f, mouse.x, 0f);

        lookUpDown = Mathf.Clamp(lookUpDown - mouse.y, -80f, 80f);
        cameraHolder.localEulerAngles = new Vector3(lookUpDown, 0f, 0f);
    }

    private void Move()
    {
        Vector2 input = Vector2.zero;
        if (Keyboard.current.wKey.isPressed) input.y += 1f;
        if (Keyboard.current.sKey.isPressed) input.y -= 1f;
        if (Keyboard.current.dKey.isPressed) input.x += 1f;
        if (Keyboard.current.aKey.isPressed) input.x -= 1f;

        Vector3 move = (transform.forward * input.y + transform.right * input.x).normalized * moveSpeed;

        if (controller.isGrounded) fallSpeed = -1f;
        else fallSpeed += Physics.gravity.y * Time.deltaTime;
        move.y = fallSpeed;

        controller.Move(move * Time.deltaTime);
    }
}