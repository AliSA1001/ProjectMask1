using NUnit.Framework;
using System.Collections.Generic;
using Unity.Burst.Intrinsics;
using UnityEngine;
[CreateAssetMenu(fileName = "ItemList", menuName = "ListOfItems")]
public class DropItemList : ScriptableObject
{
    public List<ItemSO> items = new List<ItemSO>();

    [Header("No Need To Fill this ")]
    public List<ItemSO> Legendary = new List<ItemSO>();
    public List<ItemSO> Epic = new List<ItemSO>();
    public List<ItemSO> Rare = new List<ItemSO>();
    public List<ItemSO> Uncommon = new List<ItemSO>();
    public List<ItemSO> Common = new List<ItemSO>();

    private void OnValidate()
    {
        SortItems();
    }

    private void SortItems()
    {
        Legendary.Clear();
        Epic.Clear();
        Rare.Clear();
        Uncommon.Clear();
        Common.Clear();



        foreach (ItemSO item in items)
        {
            if (item.type == ItemType.Legendary)
            { Legendary.Add(item); }
            else if (item.type == ItemType.Epic)
            { Epic.Add(item); }
            else if (item.type == ItemType.Rare)
            { Rare.Add(item); }
            else if (item.type == ItemType.Uncommon)
            { Uncommon.Add(item); }
            else if (item.type == ItemType.Common)
            { Common.Add(item); }
        }
    }
    public List<ItemSO> GetLegendaryList() {  return Legendary; }
    public List<ItemSO> GetEpicList() { return Epic; }
    public List<ItemSO> GetRareList() { return Rare; }
    public List <ItemSO> GetUncommonList() { return Uncommon; }
    public List <ItemSO> GetCommonList() { return Common; }
   
     
   
}
