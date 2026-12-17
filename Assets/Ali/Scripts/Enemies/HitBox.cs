using UnityEngine;

public class HitBox : MonoBehaviour, IDamgeable
{
    // this class calls the function in the health component at the main enemy
    private EnemyHP enemyHP;
    [SerializeField] private bool isItCritcalHitBox = false;
    private CritcalHitBox critcalHitBox;
    

    private void Start()
    {
        enemyHP = GetComponentInParent<EnemyHP>();
        critcalHitBox = GetComponent<CritcalHitBox>();

        if(critcalHitBox != null)
        {
            isItCritcalHitBox=true;
        }
    }
    public void TakeDamage(float damage, Vector3 diraction , float staggerAmount)
    {
        if (isItCritcalHitBox)
        {
            enemyHP.TakeDamage(5 * damage, diraction , this.transform , staggerAmount);
        }
        else
        {
            enemyHP.TakeDamage(damage, diraction , this.transform , staggerAmount);
        }
    }

    
    public ParticleSystem GetHitParticleSystem()
    {
        return enemyHP.hitParticle;
    }
}
