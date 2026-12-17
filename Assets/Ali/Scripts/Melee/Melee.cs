using NUnit.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

public class Melee : MonoBehaviour
{


    [SerializeField] private float windUpTime = 0.34f;
    [SerializeField] private float attackCooldown = 1f;
    [SerializeField] private Transform attackPoint;
    [SerializeField] private float attackRange = 0.8f;
    [SerializeField] private LayerMask hitLayer;
    [SerializeField] private float damage = 10;

    [Header("2nd attack")]
    [SerializeField] private float windUpTime2 = 0.34f;
    [SerializeField] private float attackCooldown2 = 1f;
    private bool can2ndAttack = false;
    private bool isDoing2ndAttack = false;

    [Header("combo")]
    [SerializeField] private float comboThreshold = 0.15f;
    private Coroutine activeAttackCorroutin;


    private Animator animator;
    private bool canAttack = true;
    public static Action OnDurabilityLose;

    [SerializeField] private GameObject combineInventoryContainer;





    private void Awake()
    {
        animator = GetComponent<Animator>();
    }
    private void OnEnable()
    {
        canAttack = true;
        animator.Play("Knife Standing");

        CombineInventory.OnIsInCombainInventory += OnIsInCombainInventory;

    }

    private void OnDisable()
    {
        CombineInventory.OnIsInCombainInventory -= OnIsInCombainInventory;

    }

    private void Update()
    {
       
    }

  

    public void EnableAttack2() // anim event
    {
        can2ndAttack = true;
    }
    public void DisableAttack2()
    {
        can2ndAttack = false ;
    }
    private void DurabilityLose()
    {
        OnDurabilityLose?.Invoke();
    }
    IEnumerator Attack()
    {
        canAttack = false;
        animator.Play("Knife_Attack");

        yield return new WaitForSeconds(windUpTime);

        Collider[] hits = Physics.OverlapSphere(attackPoint.position, attackRange, hitLayer);

        List<GameObject> ListOfTargetHits = new List<GameObject>();

        foreach (Collider hit in hits)
        {
            GameObject hitTarget = hit.transform.root.gameObject;
            if (!ListOfTargetHits.Contains(hitTarget))
            {
                if (hit.TryGetComponent(out IDamgeable damgeable))
                {
                    damgeable.TakeDamage(damage, Camera.main.transform.forward , 0);
                    ListOfTargetHits.Add(hitTarget);
                    DurabilityLose();
                }

            }
        }

        yield return new WaitForSeconds(attackCooldown - windUpTime);
       

        animator.Play("Knife Standing");
        ListOfTargetHits.Clear();
        canAttack = true;

    }

    IEnumerator Attack2()
    {
        
        can2ndAttack = false;
        canAttack = false;
        animator.Play("Knife_Attack2");

        yield return new WaitForSeconds(windUpTime2);

        Collider[] hits = Physics.OverlapSphere(attackPoint.position, attackRange, hitLayer);

        List<GameObject> ListOfTargetHits = new List<GameObject>();
        foreach (Collider hit in hits)
        {
           
            GameObject hitTarget = hit.transform.root.gameObject;
            if (!ListOfTargetHits.Contains(hitTarget))
            {
                if (hit.TryGetComponent(out IDamgeable damgeable))
                {
                    damgeable.TakeDamage(damage, Camera.main.transform.forward, 0);
                    ListOfTargetHits.Add(hitTarget);
                    DurabilityLose();
                }

            }
        }
        yield return new WaitForSeconds(attackCooldown2 - windUpTime2);
       
        animator.Play("Knife Standing");
        ListOfTargetHits.Clear();
        canAttack = true;
    }

    private void OnIsInCombainInventory(bool isCombineInventoryOpen)
    {
        combineInventoryContainer.SetActive(isCombineInventoryOpen);
    }

    public void OnAttack(InputAction.CallbackContext context)
    {
        if (context.performed && canAttack && !combineInventoryContainer.activeInHierarchy)
        {
            activeAttackCorroutin = StartCoroutine(Attack());
        }
        else if (context.performed && can2ndAttack)
        {
            if (activeAttackCorroutin != null)
            {
                StopCoroutine(activeAttackCorroutin);
            }
            StartCoroutine(Attack2());
        }
    }
    private void OnDrawGizmosSelected()
    {
        if (attackPoint != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(attackPoint.position, attackRange);
        }
    }

}
