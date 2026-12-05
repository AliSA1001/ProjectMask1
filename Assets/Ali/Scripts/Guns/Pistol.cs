using JetBrains.Annotations;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
public class Pistol : MasterGun
{
   

    [Header("Pistol Things")]
    [SerializeField] public bool[]  ChamberBulletsStates;
    [SerializeField] protected int[] ChamberBulletsMaxCapacity;
    [SerializeField] protected int[] ChamberBulletsCurrentCapacity;
    [SerializeField] protected ReloadEventPistol reloadEventPistol;
    [SerializeField] private PistolWheel pistolWheel;

    private int currentChamberNumber = 0;



    private void Awake()
    {
        base.Awake();
        
    }

   // protected override void OnEnable()
   // {
     //  if(reloadEventPistol != null)
      //  {
         //   reloadEventPistol.OnBulletInsert += OnBulletInsert;
      //  }
      /// HandleCapacity();
      // HandleChamberState();


   // }
  // protected override void OnDisable()
  //  {
       // if (reloadEventPistol != null)
       // {
         //   reloadEventPistol.OnBulletInsert -= OnBulletInsert;

       // }
   // }

    protected void HandleChamberState()
    {
        for (int i = 0; i < ChamberBulletsCurrentCapacity.Length; i++)
        {
            ChamberBulletsCurrentCapacity[i] = 0;
        }

        int currentGunAmmo = gunAmmo;
        while (currentGunAmmo > 0)
        {
            for (int i = 0; i < ChamberBulletsStates.Length; i++)
            {
                if (ChamberBulletsCurrentCapacity[i] < ChamberBulletsMaxCapacity[i])
                {
                    ChamberBulletsCurrentCapacity[i]++;
                    currentGunAmmo--;
                    ChamberBulletsStates[i] = true;
                }
            }
        }

        
    }

    protected void HandleCapacity()
    {

        for (int i = 0; i < ChamberBulletsMaxCapacity.Length; i++)
        {
            ChamberBulletsMaxCapacity[i] = 0;
        }

        int currentmaxammo = maxAmmo;

        while (currentmaxammo > 0)
        {
            for (int i = 0; i < ChamberBulletsStates.Length; i++)
            {
                if (currentmaxammo > 0)
                {

                    ChamberBulletsMaxCapacity[i]++;
                    currentmaxammo--;

                }
            }

        }
       

       
    }

    public void HandleRemoveBullet()
    {
        for (int i = 0; i < ChamberBulletsCurrentCapacity.Length; i++)
        {
            if (ChamberBulletsCurrentCapacity[i] <= 0)
            {
                pistolWheel.RemoveBulletVisoal(i);
            }
        }
    }
    private void OnBulletInsert(int bulletNumber)
    {
        // 1. How many bullets should this insert add?
        int roomLeft = maxAmmo - gunAmmo;
        int toInsert = Mathf.Min(ChamberBulletsMaxCapacity[bulletNumber], roomLeft);

        // 2. Ask inventory for exactly that many
        int addedAmmo = Inventory.HandleSendAmmo(
            ammoTypeNumber,
            gunAmmo,
            gunAmmo + toInsert,   // target total, not per-chamber capacity
            isOneByOneBulletInsertGun);

        gunAmmo += addedAmmo;
        HandleCapacity();
        HandleChamberState();

        // 3. Decide whether to stop
        bool inventoryRanOut = addedAmmo < toInsert;
        bool gunIsFull = gunAmmo >= maxAmmo;
        bool isLastChamber = bulletNumber + 1 >= ChamberBulletsMaxCapacity.Length;

        if (inventoryRanOut || gunIsFull || isLastChamber)
            EndReload();
    }

    private void EndReload()
    {
        isReloading = false;
        gunAnimator.SetBool("IsReloding", false);
        gunAnimator.Play("Reload_End_Pistol");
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
                HandleRemoveBullet();
            }
        }
        base.HandleShooting();
       
    }

    protected void HandleChambers()
    {

        for (int i = 0; i < ChamberBulletsStates.Length; ++i)
        {
            if (ChamberBulletsStates[i] == true  )
            {
                ChamberBulletsCurrentCapacity[i]--;
                if (ChamberBulletsCurrentCapacity[i] > 0)
                {
                    break;
                }
                else
                {
                    ChamberBulletsStates[i] = false;
                    return;
                }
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
