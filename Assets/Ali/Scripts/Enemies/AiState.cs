using UnityEngine;

public enum AiStateId
{
    ChasePlayer,
    Death,
    Idle,
    FindWeapon,
    Patrol,
    Attack_Melee,
    Stagger

}

public interface AiState 
{
    AiStateId GetId();
    void Enter(AiAgent agent );
    void Exit(AiAgent agent );
    void Update(AiAgent agent);
}
