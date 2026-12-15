using UnityEngine;

public class AIAttack_Melee : AiState
{
    public AiStateId GetId()
    {
        return AiStateId.Attack_Melee;
    }
    public void Enter(AiAgent agent)
    {
        agent.navMeshAgent.speed = 0;
        agent.animator.SetTrigger("Attack_Melee");
    }

    public void Update(AiAgent agent)
    {

    }
    public void Exit(AiAgent agent)
    {

    }

   

    
}
