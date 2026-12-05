using UnityEngine;

public class Pistol2 : MasterGun
{
    [SerializeField] public bool[] ChamberBulletsStates;
    [SerializeField] private PistolWheel pistolWheel;


    public void HandleRemoveBullet()
    {
        for (int i = 0; i < ChamberBulletsStates.Length; i++)
        {
            if (ChamberBulletsStates[i])
            {
                pistolWheel.RemoveBulletVisoal(i);
                ChamberBulletsStates[i] = false;
                return;
            }
        }
        pistolWheel.OnShotingGun();
    }

    public void HandleRefillTheMag()
    {
        for (int i = 0; i < ChamberBulletsStates.Length; i++)
        {
            ChamberBulletsStates [i] = true;
        }
    }
    protected override void HandleShooting()
    {
        if (attackTrigger && nextFireTime <= Time.time)
        {


            if (gunAmmo <= 0)
            {
                return;
            }
            else
            {

                HandleRemoveBullet();
            }
        }
        base.HandleShooting();

    }
}
