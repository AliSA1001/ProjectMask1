using UnityEngine;

public class Enemy_Attack_Stagger_Events : MonoBehaviour
{
    [SerializeField] private Collider Attack_collider;
    [SerializeField] private Collider Attack_collider2;

    private AiAgent agent;


   
    private void Start()
    {
        agent = GetComponent<AiAgent>();
    }

    private void Update()
    {
      
    }
    public void OnAttack()
    {
        Attack_collider.enabled = true;
    }
    public void OnEndAttack()
    {
        Attack_collider.enabled = false;
    }
    public void OnAttack2()
    {
        Attack_collider2.enabled = true;
    }
    public void OnEndAttack2()
    {
        Attack_collider2.enabled = false;
    }
    public void ExitAttackState()
    {
        agent.stateMachine.ChangeState(AiStateId.ChasePlayer);
        agent.animator.SetLayerWeight(1, 1);// retirn the weight as before
    }

    public void ExitStagger()
    {
        agent.stateMachine.ChangeState(AiStateId.ChasePlayer);

    }
}
