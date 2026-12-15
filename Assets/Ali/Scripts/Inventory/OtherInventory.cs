using NUnit.Framework;
using System.Collections.Generic;
using UnityEngine;

public class OtherInventory : MonoBehaviour
{


    public List<Item> Items = new List<Item>();
    private bool isFirstTime = true;

    private DropItemManager dropItemManager;

    private void Awake()
    {

    }
    private void Start()
    {
        dropItemManager = GetComponent<DropItemManager>();
    }


    public List<Item> GetItems()
    {
        return Items;
    }

    public void UpdateOtherInventory(List<Item> newitems)
    {
        Items.Clear();
        Items.AddRange(newitems);
    }

    public void HandleAddRandomItems()
    {
        if(isFirstTime )
        {
            foreach(ItemSO itemSO in dropItemManager.OnLootDrop())
            {
              Item DropedItem =  CreateItemFromItemSO(itemSO);
              Items.Add(DropedItem);
            }
            isFirstTime = false;
        }
        else
        {
            return;
        }
    }

    private Item CreateItemFromItemSO(ItemSO itemSO)
    {
        Item item = new Item();
        item.item = itemSO;
        item.amount = 1;
        item.ammoAmount = 0;
        item.durability = 0;
        return item;
    }
}
