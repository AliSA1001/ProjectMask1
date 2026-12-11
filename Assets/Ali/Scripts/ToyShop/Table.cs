using UnityEngine;

public class Table : MonoBehaviour , IInteractable
{
    private CheckIfPlayerHaveItem checkIfPlayerHaveItem;
    private Movement movement;
    private ToyShopPuzzle toyShopPuzzle;
    private bool isFirstTime;
    public bool CanInteractWith = true;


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
        if(checkIfPlayerHaveItem.HandleCheckingForItemInInventory() && isFirstTime && CanInteractWith)
        {
           
            tableCamera.gameObject.SetActive(true);
            playerCamera.gameObject.SetActive(false);
            canves.SetActive(false);
            movement.ChengeCanMoveState(false);
            
            toyShopPuzzle.StartPuzzle = true;
            isFirstTime = false;
        }
        else if (!isFirstTime && CanInteractWith)
        {
          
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
    public void UnInteract()
    {
        
        tableCamera.gameObject.SetActive(false);
        playerCamera.gameObject.SetActive(true);
        canves.SetActive(true);
        movement.ChengeCanMoveState(true);

        toyShopPuzzle.StartPuzzle = false;
    }

   
}
