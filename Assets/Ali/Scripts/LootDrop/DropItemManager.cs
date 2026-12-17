using System.Collections.Generic;
using UnityEngine;
using UnityEngine.ProBuilder.MeshOperations;

public class DropItemManager : MonoBehaviour
{
   [SerializeField] DropItemList dropItemList;

    public List<ItemSO> OnLootDrop()
    {
        int Roll;
        List<ItemSO> ItemFoundList = new List<ItemSO>();

        if (dropItemList != null)
        {
             Roll = Random.Range(1, 101);
            if(Roll <= 2)
            {
                List <ItemSO> DropList = dropItemList.GetLegendaryList();
               int dropNumber = Random.Range(0, DropList.Count );
                Debug.Log ("We Got" + DropList[dropNumber].itemName);
                ItemFoundList.Add(DropList[dropNumber]);
            }
            else
            {
                Roll = Random.Range(1, 101);
                if(Roll <= 8)
                {
                    List<ItemSO> DropList = dropItemList.GetEpicList();
                    int dropNumber = Random.Range(0, DropList.Count );
                    Debug.Log("We Got" + DropList[dropNumber].itemName);
                    ItemFoundList.Add(DropList[dropNumber]);

                }

                else
                {
                    Roll = Random.Range(1, 101);
                    if (Roll <= 15)
                    {
                        List<ItemSO> DropList = dropItemList.GetRareList();
                        int dropNumber = Random.Range(0, DropList.Count );
                        Debug.Log("We Got" + DropList[dropNumber].itemName);
                        ItemFoundList.Add(DropList[dropNumber]);

                    }
                    else
                    {
                        Roll = Random.Range(1, 101);
                        if (Roll <= 35)
                        {
                            List<ItemSO> DropList = dropItemList.GetUncommonList();
                            int dropNumber = Random.Range(0, DropList.Count );
                            Debug.Log("We Got" + DropList[dropNumber].itemName);
                            ItemFoundList.Add(DropList[dropNumber]);

                        }
                        else
                        {
                            List<ItemSO> DropList = dropItemList.GetCommonList();
                            int dropNumber = Random.Range(0, DropList.Count );
                            Debug.Log("We Got" + DropList[dropNumber].itemName);
                            ItemFoundList.Add(DropList[dropNumber]);

                        }
                    }
                }
            }

          
            
        }
        return ItemFoundList;
    }
}
