using UnityEngine;
using UnityEngine.InputSystem;
public class Pistol : MasterGun
{
   

    [Header("Pistol Things")]
    [SerializeField] protected bool[] ChamberBulletsStates;
    [SerializeField] protected ReloadEventPistol reloadEventPistol;
  

    private void Awake()
    {
        base.Awake();
        for (int i = 0; i < ChamberBulletsStates.Length; ++i)
        {
            ChamberBulletsStates[i] = true;
        }
    }

    protected override void OnEnable()
    {
       if(reloadEventPistol != null)
        {
            reloadEventPistol.OnBulletInsert += OnBulletInsert;
        }

    }
    protected override void OnDisable()
    {
        if (reloadEventPistol != null)
        {
            reloadEventPistol.OnBulletInsert -= OnBulletInsert;

        }
    }

    private void OnBulletInsert(int bulletNumber)
    {
        gunAmmo += Inventory.HandleSendAmmo(ammoTypeNumber, gunAmmo, maxAmmo, isOneByOneBulletInsertGun);

        int nextbullet = bulletNumber + 1;
        bool isLastBullet = nextbullet >= ChamberBulletsStates.Length;
        if (isLastBullet || ChamberBulletsStates[nextbullet])
        {
            gunAnimator.Play("Reload_End_Pistol");
            isReloading = false;
           for (int i = 0;ChamberBulletsStates.Length > i; ++i)
           {
               ChamberBulletsStates[i] = true;
           }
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
               
                HandleChambers();
            }
        }
        base.HandleShooting();
       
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


    public override void OnReload(InputAction.CallbackContext context)
    {
        if (Inventory.DoWeHaveTheRightAmmoType(ammoTypeNumber))
        {
            if (context.started && gunAmmo < maxAmmo && !isReloading && !container.activeInHierarchy && !combineInventoryContainer.activeInHierarchy)
            {
                isReloading = true;
                gunAnimator.SetTrigger("Reloding");
                gunAnimator.SetBool("IsReloding", isReloading);
               


            }
        }
    }

   

}
