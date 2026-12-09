using UnityEngine;
using UnityEngine.InputSystem;

public sealed class ShopCursorLock : MonoBehaviour
{
    [SerializeField] private ShopInteractor interactor;

    private void OnEnable()
    {
        Lock();
    }

    private void OnApplicationFocus(bool focused)
    {
        if (focused && interactor.CanAct) Lock();
    }

    private void Update()
    {
        if (!interactor.CanAct || Cursor.lockState == CursorLockMode.Locked) return;
        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame) Lock();
    }

    private static void Lock()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}
