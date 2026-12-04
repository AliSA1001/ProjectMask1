using System;
using UnityEngine;

public class ReloadEventPistol : MonoBehaviour
{

    public event Action OnReload;

    public event Action<int> OnBulletInsert;
   

    

    private void OnEndReload()
    {
        OnReload?.Invoke();
    }

    private void  OnBullet_One_Insert_Caller(int bulletNumber)
    {
        OnBulletInsert?.Invoke(bulletNumber);
    }
}
