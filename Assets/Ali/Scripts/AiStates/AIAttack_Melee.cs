using UnityEngine;

public class AIAttack_Melee : AiState
{
    private int attackCount = 0;
    public AiStateId GetId()
    {
        return AiStateId.Attack_Melee;
    }
    public void Enter(AiAgent agent)
    {
        agent.navMeshAgent.speed = 0;
        agent.animator.SetTrigger("Attack_Melee");
        attackCount++;
    }

    public void Update(AiAgent agent)
    {
        
    }
    public void Exit(AiAgent agent)
    {

    }

   

    
}
