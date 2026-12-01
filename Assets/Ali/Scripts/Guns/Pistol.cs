using UnityEngine;
using UnityEngine.InputSystem;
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
