using UnityEngine;

public class Enemy_Attack_Stagger_Events : MonoBehaviour
{
    [SerializeField] private Collider Attack_collider;

    private AiAgent agent;

    private void Start()
    {
        agent = GetComponent<AiAgent>();
    }
    public void OnAttack()
    {
        Attack_collider.enabled = true;
    }
    public void OnEndAttack()
    {
        Debug.Log("OnEndAttack called");
        Attack_collider.enabled = false;
    }
    public void ExitAttackState()
    {
        agent.stateMachine.ChangeState(AiStateId.ChasePlayer);
    }

    public void ExitStagger()
    {
        agent.stateMachine.ChangeState(AiStateId.ChasePlayer);
    }
}
