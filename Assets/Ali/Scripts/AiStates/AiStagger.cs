using UnityEngine;

public class AiStagger : AiState
{
    public AiStateId GetId()
    {
        return AiStateId.Stagger;
    }
    public void Enter(AiAgent agent)
    {
        agent.animator.SetTrigger("Stagger");
        agent.navMeshAgent.speed = 0;

    }

    public void Exit(AiAgent agent)
    {
    }

  

    public void Update(AiAgent agent)
    {
    }
}
