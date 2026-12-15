using System;
using UnityEngine;

public class EnemyHP : MonoBehaviour 
{
    [SerializeField] private float maxHealth;
    [SerializeField] private float currentHealth;
    [SerializeField] private GameObject hpBarUI;
    private AiAgent agent;
    private SkinnedMeshRenderer skinnedMeshRenderer;

    // for dummy 
    private MeshRenderer MeshRenderer;

    public float blinkIntensity;
    public float blinkDuration;
    private float blinkTimer;
    public ParticleSystem hitParticle;
    private AudioSource audioSource;

    [Header("Effects")]
    [SerializeField] private ParticleSystem bloodBurst;
    [SerializeField] private AudioClip HeadBurst;
 

    private void Awake()
    {
        currentHealth = maxHealth;

        MeshRenderer = GetComponent<MeshRenderer>();
       
    }
    private void Start()
    {
        agent = GetComponent<AiAgent>();
        skinnedMeshRenderer = GetComponentInChildren<SkinnedMeshRenderer>();
        var rigedBodies = GetComponentsInChildren<Rigidbody>();
        foreach (var body in rigedBodies)
        {
            body.gameObject.AddComponent<HitBox>();

        }
        audioSource = GetComponent<AudioSource>();
    }
    private void Update()
    {
        blinkTimer -= Time.deltaTime;
        float lerp = Mathf.Clamp01(blinkTimer / blinkDuration);
        float intensity = lerp * blinkIntensity + 1f; 
        if (skinnedMeshRenderer != null)
        {
            skinnedMeshRenderer.material.color = Color.white * intensity;
        }
        else
        {
            MeshRenderer.material.color = Color.white * intensity;
        }
    }

    public void TakeDamage(float damage , Vector3 direction , Transform HitBoxTransform)
    {
       currentHealth -= damage;
        Debug.Log("DAMAGE DEALT IS " +  damage);    
       
        if (currentHealth <= 0)
        {
            HandleDeath(direction);
            if(HitBoxTransform.transform.GetComponent<CritcalHitBox>() != null && HitBoxTransform.transform.GetComponent<CritcalHitBox>().GetIsHead())
            {
                bloodBurst.Play();
                HitBoxTransform.transform.localScale = Vector3.zero;
                audioSource.PlayOneShot(HeadBurst, 1);
                return;
            }
        }
        if (audioSource != null)
        {
            audioSource.pitch = UnityEngine.Random.Range(0.8f, 1.2f);
            audioSource.PlayOneShot(audioSource.clip, 1f);
        }

        blinkTimer = blinkDuration;
    }
    public float GetHealth()
    {
        return (currentHealth / maxHealth) * 100;
        
    }
    private void HandleDeath(Vector3 direction)
    {
      AiDeathState deathState = agent.stateMachine.GetState(AiStateId.Death) as AiDeathState;
      deathState.direction = direction;
      agent.stateMachine.ChangeState(AiStateId.Death);
    }
}
