using Unity.VisualScripting;
using UnityEngine;

public class CritcalHitBox : MonoBehaviour
{
    [SerializeField] private bool isItHead = false;


    
    public bool GetIsHead()
    {
        return isItHead;
    }
}
