using UnityEngine;

public class Table : MonoBehaviour , IInteractable
{
    private CheckIfPlayerHaveItem checkIfPlayerHaveItem;
    private Movement movement;
    private ToyShopPuzzle toyShopPuzzle;


    [SerializeField] private Camera tableCamera;
    [SerializeField] private Camera playerCamera;
    [SerializeField] private GameObject canves;

    private void Start()
    {
        checkIfPlayerHaveItem = GetComponent<CheckIfPlayerHaveItem>();
        movement = Movement.instance;


        toyShopPuzzle = GetComponent<ToyShopPuzzle>();  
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
            
            toyShopPuzzle.StartPuzzle = true;
        }
        else
        {
            Debug.Log("not working");
        }
    }

   
}
