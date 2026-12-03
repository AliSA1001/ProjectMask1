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

    protected override void OnEnable()
    {
       if(reloadEventPistol != null)
        {
            reloadEventPistol.OnBulletInsert += OnBulletInsert;
        }
       HandleCapacity();
       HandleChamberState();


    }
    protected override void OnDisable()
    {
        if (reloadEventPistol != null)
        {
            reloadEventPistol.OnBulletInsert -= OnBulletInsert;

        }
    }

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
