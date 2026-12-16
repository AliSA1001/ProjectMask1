using System.Collections.Generic;
using UnityEngine;

[AddComponentMenu("Shop/Player/Player Carry")]
[DisallowMultipleComponent]
public class PlayerCarry : MonoBehaviour
{
    public static PlayerCarry instance { get; private set; }

    private ShopInteractor interactor;

    public int Count => Items.Count;
    public bool IsFull => interactor.Carrier.IsFull;
    public bool IsEmpty => Items.Count == 0;
    public IReadOnlyList<ShopUnit> Items => interactor.Carrier.Units;
    public bool HasSelected => !Selected.IsEmpty;
    public ShopUnit Selected => interactor.Carrier.Next;

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
            interactor = GetComponent<ShopInteractor>();
        }
        else
        {
            Destroy(this);
        }
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    public bool TryAdd(ShopUnit item)
    {
        if (item.IsEmpty || IsFull) return false;

        interactor.Carrier.Hold(item);
        return true;
    }

    public ShopUnit TakeSelected() => interactor.Carrier.TakeNext();
}
