using UnityEngine;

public class InteractableObject : MonoBehaviour, IInteractable
{
    
    private CombineInventory combineInventory;
    private OtherInventory otherInventory;
    private DropItemManager dropItemManager;
    

    private void Start()
    {
        combineInventory = CombineInventory.Instance;
        otherInventory = GetComponent<OtherInventory>();
        dropItemManager = GetComponent<DropItemManager>();
    }
    public void Interact()
    {
        Debug.Log("interact with box");
        combineInventory.OpenOtherInventory(otherInventory.GetItems() , otherInventory);
        dropItemManager.OnLootDrop();
    }
}
