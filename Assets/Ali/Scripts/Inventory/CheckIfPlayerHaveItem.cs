using UnityEngine;

public class CheckIfPlayerHaveItem : MonoBehaviour
{
    [Header("Drag The required Item here SO IT CAN WORK!")]
    [SerializeField] private ItemSO[] requiredItems;
    [SerializeField] private bool DestroyOnUse;


    private Inventory inventory;

    public void Start()
    {
        inventory = Inventory.Instance;
    }

    public bool HandleCheckingForItemInInventory()
    {
        
         return inventory.SearchTheInventoryForAnItmeSO( requiredItems , DestroyOnUse);
       
    }
}
