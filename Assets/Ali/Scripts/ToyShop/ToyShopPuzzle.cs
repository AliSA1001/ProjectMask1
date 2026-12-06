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
    private float lowHight;
    private float highHight;
    private bool MarkerMovementSwitch = true;



    private void Awake()
    {
        lowHight = marker.localPosition.y;
        highHight = marker.localPosition.y + 10;
       
    }

    private void Update()
    {
       // if (marker.localPosition.y = )
       // {
          //   Mathf.Lerp(marker.localPosition.y, highHight, 10 * Time.deltaTime);
       // }


        if (StartPuzzle)
        {
            blueDoll.gameObject.SetActive(true);
            yellowsoll.gameObject.SetActive(true);
            redDoll.gameObject.SetActive(true);

            marker.gameObject.SetActive(true);

        }
    }
}
