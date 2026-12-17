using UnityEngine;

public class HitColider : MonoBehaviour
{
    
    private void OnTriggerEnter(Collider other)
    {
        
        if(other.CompareTag("Player") && other.TryGetComponent(out IDamgeable damgeable)) 
        {
            damgeable.TakeDamage(20, Vector3.zero , 0);
        }
    }
}
