using UnityEngine;

public class Table : MonoBehaviour , IInteractable
{
    private CheckIfPlayerHaveItem checkIfPlayerHaveItem;
    private Movement movement;


    [SerializeField] private Camera tableCamera;
    [SerializeField] private Camera playerCamera;
    [SerializeField] private GameObject canves;

    private void Start()
    {
        checkIfPlayerHaveItem = GetComponent<CheckIfPlayerHaveItem>();
        movement = Movement.instance;
    }
    public void Interact()
    {
        if(checkIfPlayerHaveItem.HandleCheckingForItemInInventory())
        {
            Debug.Log("worked");
            tableCamera.gameObject.SetActive(true);
            playerCamera.gameObject.SetActive(false);
            canves.SetActive(false);
            movement.ChengeCanMoveState(false);

        }
        else
        {
            Debug.Log("not working");
        }
    }

   
}
