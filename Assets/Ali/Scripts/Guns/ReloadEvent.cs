using System;
using UnityEngine;

public class ReloadEvent : MonoBehaviour
{
    public event Action OnReload;
    public event Action OnMagRemove;
    public event Action OnMagAdd;

    protected virtual void OnEndReload()
    {
        OnReload?.Invoke();

    }
    protected void OnMagRemoveStart()
    {
        OnMagRemove?.Invoke();
    }
    protected void OnMagAddStart()
    {
        OnMagAdd?.Invoke();
    }
}
