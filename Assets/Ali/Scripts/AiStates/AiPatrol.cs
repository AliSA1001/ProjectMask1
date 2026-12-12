using System;
using UnityEngine;
using UnityEngine.AI;

public class AiPatrol : AiState
{

  private Animator animator;
  private NavMeshAgent navMeshAgent;
  private float patrolRadius;
  private Vector3 startPoint;


    public AiStateId GetId()
    {
        return AiStateId.Patrol;
    }
    public void Enter(AiAgent agent)
    {
        animator = agent.animator;
        navMeshAgent = agent.navMeshAgent;
        patrolRadius = agent.agentConfig.patrolRadius;
        startPoint = agent.transform.position;
    }

    public void Exit(AiAgent agent)
    {
      
    }

   

    public void Update(AiAgent agent)
    {
        if (hasReacheDestination( agent))
        {
            Vector3 randomDirection = UnityEngine.Random.insideUnitSphere * patrolRadius;
            randomDirection += startPoint; 
            NavMeshHit hit;
            NavMesh.SamplePosition(randomDirection, out hit, patrolRadius, 1);

            Vector3 finalPostion = hit.position;

            navMeshAgent.SetDestination(finalPostion);
            

        }

        agent.animator.SetFloat("Speed", agent.navMeshAgent.velocity.magnitude);

    }

    private bool hasReacheDestination(AiAgent agent)
    {
        return !navMeshAgent.pathPending
               && navMeshAgent.remainingDistance <= navMeshAgent.stoppingDistance
               && (!navMeshAgent.hasPath || navMeshAgent.velocity.sqrMagnitude == 0); 
    }
}
