using UnityEngine;

public class Stagger : MonoBehaviour
{
   
    [SerializeField] private float StaggerPoint;
    [SerializeField] private float currentStaggerVaule;
    [SerializeField] private float HealFromStaggerTimer;
    [SerializeField] private float currentHealFromStagger;
    [SerializeField] private float StaggerRedouseSpeed;

    private AiAgent agent;

   public void HandleStagger(float StaggerAmount)
    {
        currentStaggerVaule += StaggerAmount;
        if(currentStaggerVaule >= StaggerPoint)
        {
            Debug.Log("StaggerNow");
           agent.stateMachine.ChangeState(AiStateId.Stagger);
            currentStaggerVaule = 0;
        }
        currentHealFromStagger = HealFromStaggerTimer;
        
    }
    private void Awake()
    {
        currentHealFromStagger = HealFromStaggerTimer;
    }
    private void Start()
    {
        agent = GetComponent<AiAgent>();
    }

    private void Update()
    {
       
        if (currentStaggerVaule >= 0)
        {
            currentHealFromStagger -= Time.deltaTime;
            if(currentHealFromStagger <= 0)
            {
                currentStaggerVaule = Mathf.MoveTowards(currentStaggerVaule, 0 , StaggerRedouseSpeed* Time.deltaTime);
                
                if(currentStaggerVaule<= 0)
                {
                    Debug.Log("Stagger is Zero");
                }
            }
        }
    }
}
