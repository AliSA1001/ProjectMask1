using UnityEngine;

public class Pistol : MasterGun
{

    [Header("Pistol Things")]
    [SerializeField] protected bool[] ChamberBulletsStates;

    private void Awake()
    {
        base.Awake();
        for (int i = 0; i < ChamberBulletsStates.Length; ++i)
        {
            ChamberBulletsStates[i] = true;
        }
    }
    protected override void HandleShooting()
    {
        base.HandleShooting();
        if (attackTrigger && nextFireTime <= Time.time)
        {


            if (gunAmmo <= 0)
            {
                return;
            }
            else
            {
                HandleChambers();
            }
        }
    }

    protected void HandleChambers()
    {
        for (int i = 0; i < ChamberBulletsStates.Length; ++i)
        {
            if(ChamberBulletsStates[i] == true)
            {
                ChamberBulletsStates[i] = false;
                return;
            }
        }
    }
}
