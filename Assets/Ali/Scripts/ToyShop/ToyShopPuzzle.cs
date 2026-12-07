using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;

public class ToyShopPuzzle : MonoBehaviour
{
    [SerializeField] private Transform blueDoll;
    [SerializeField] private Transform yellowsoll;
    [SerializeField] private Transform redDoll;

    [SerializeField] private Transform[] dollsPlatform;
    [SerializeField] private Transform marker;

    private Transform currentTarget;
    private Transform hoverOverTarget;
   

    


    public bool StartPuzzle = false;
    private Vector3 lowHight;
    private Vector3 highHight;
    private Vector3 targetPos;



    private void Awake()
    {
        HandleMarkerTargets();
        hoverOverTarget = dollsPlatform[0];
    }

    private void Update()
    {
      HandleMarkerMovement();

        if (StartPuzzle)
        {
            blueDoll.gameObject.SetActive(true);
            yellowsoll.gameObject.SetActive(true);
            redDoll.gameObject.SetActive(true);

            marker.gameObject.SetActive(true);

        }
    }

    private void HandleMarkerTargets()
    {
        lowHight = marker.localPosition;
        highHight = new Vector3(marker.localPosition.x, marker.localPosition.y + 4, marker.localPosition.z);
        targetPos = highHight;
    }
    private void HandleMarkerMovement()
    {

        marker.localPosition = Vector3.MoveTowards(marker.localPosition, targetPos, 10 * Time.deltaTime);

        if (Vector3.Distance(marker.localPosition, targetPos) < 0.1)
        {
            targetPos = (targetPos == lowHight) ? highHight : lowHight;
        }
    }

    private void HandleParentOfMarker()
    {
        marker.SetParent(hoverOverTarget);
        marker.localPosition = lowHight;
    }


    public void OnConformTarget(InputAction.CallbackContext context)
    {
        if(context.performed && currentTarget == null)
        {
            currentTarget = hoverOverTarget;
        }
        else if(context.performed && currentTarget != null)
        {
            currentTarget = null;
        }
    }
    public void OnPlayerMoveRight(InputAction.CallbackContext context)
    {
        if (context.performed && currentTarget == null)
        {
            if(hoverOverTarget == dollsPlatform[2])
            {
                hoverOverTarget = dollsPlatform[0];
            }
            else if(hoverOverTarget == dollsPlatform[1])
            {
                hoverOverTarget = dollsPlatform[2];
            }
            else
            {
                hoverOverTarget = dollsPlatform[1];
            }
            HandleParentOfMarker();

        }
        
    }
    public void OnPlayerMoveLeft(InputAction.CallbackContext context)
    {
        if (context.performed && currentTarget == null)
        {
            if (hoverOverTarget == dollsPlatform[2])
            {
                hoverOverTarget = dollsPlatform[1];
            }
            else if (hoverOverTarget == dollsPlatform[1])
            {
                hoverOverTarget = dollsPlatform[0];
            }
            else
            {
                hoverOverTarget = dollsPlatform[2];
            }

            HandleParentOfMarker();
        }
    }
}
