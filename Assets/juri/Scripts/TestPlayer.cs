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

    private CharacterController controller;
    private PlayerInteraction interaction;
    private DialogueRunner runner;
    private float lookUpDown;
    private float fallSpeed;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        interaction = GetComponent<PlayerInteraction>();
        if (cameraHolder == null) cameraHolder = GetComponentInChildren<Camera>().transform;
    }

    private void Start()
    {
        runner = FindFirstObjectByType<DialogueRunner>();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        if (runner != null && runner.IsDialogueRunning) return;
        if (EventCutscene.IsAnyPlaying) return;
        Look();
        Move();

        if (Keyboard.current.eKey.wasPressedThisFrame) interaction.Interact();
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