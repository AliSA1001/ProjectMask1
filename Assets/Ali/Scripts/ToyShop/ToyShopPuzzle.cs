using Unity.VisualScripting;
using UnityEngine;

public class ToyShopPuzzle : MonoBehaviour
{
    [SerializeField] private Transform blueDoll;
    [SerializeField] private Transform yellowsoll;
    [SerializeField] private Transform redDoll;

    [SerializeField] private Transform[] dollsPlatform;
    [SerializeField] private Transform marker;

    


    public bool StartPuzzle = false;

   


    private void Update()
    {
        if (StartPuzzle)
        {
            blueDoll.gameObject.SetActive(true);
            yellowsoll.gameObject.SetActive(true);
            redDoll.gameObject.SetActive(true);

            marker.gameObject.SetActive(true);

        }
    }
}
