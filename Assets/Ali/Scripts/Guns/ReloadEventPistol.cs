using System;
using UnityEngine;

public class ReloadEventPistol : ReloadEvent
{
    [SerializeField] private Pistol2 pistol2;
    protected override void OnEndReload()
    {

        pistol2.HandleRefillTheMag();
        base.OnEndReload();
    }

}
