using UnityEngine;

public class AIAttack_Melee : AiState
{
    private int attackCount = 0;
    private float timeToResetAttackCount = 1;
    private bool isCountingDown = false;
    private float lastExitTime = -Mathf.Infinity;
    public AiStateId GetId()
    {
        return AiStateId.Attack_Melee;
    }
    public void Enter(AiAgent agent)
    {
        agent.navMeshAgent.speed = 0;
        agent.animator.SetFloat("Speed", 0);


        if (Time.time - lastExitTime > timeToResetAttackCount)
        {
            attackCount = 0;
        }
        if(attackCount == 0)
        {
            agent.animator.SetTrigger("Attack_Melee"); 

        }
        else if(attackCount == 1)
        {
            agent.animator.SetTrigger("Attack_Melee2"); 

        }
        if (attackCount < 1)
        {
            attackCount++;

        }
        else
        {
            attackCount = 0;
        }
    }

    public void Update(AiAgent agent)
    {
        
    }
    public void Exit(AiAgent agent)
    {
        lastExitTime = Time.time;
        agent.animator.SetLayerWeight(0, 1);
    }

   

    
}
