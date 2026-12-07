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

    private Transform currentTarget = null;
    private Transform hoverOverTarget;
    private bool isTargetConformed;
   

    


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
        if (!isTargetConformed)
        {
            HandleMarkerMovement();
        }
        else
        {
            marker.localPosition = lowHight;
        }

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
        if(context.performed && currentTarget == null && StartPuzzle)
        {
            currentTarget = hoverOverTarget;
            isTargetConformed = true;
        }
        else if(context.performed && currentTarget != null && StartPuzzle)
        {
            currentTarget = null;
            isTargetConformed = false;
        }
    }
    public void OnPlayerMoveRight(InputAction.CallbackContext context)
    {
        if (context.performed && currentTarget == null && StartPuzzle)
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
          

        }
        if(context.performed && currentTarget != null && StartPuzzle)
        {
            if(currentTarget == dollsPlatform[0])
            {
                hoverOverTarget = dollsPlatform[1];

                Transform saveCurrentToy = currentTarget.GetComponentInChildren<ToyFinder>().GetComponent<Transform>();
                Transform SaveOtherToy = dollsPlatform[1].GetComponentInChildren<ToyFinder>().GetComponent<Transform>();

                Vector3 saveCurrentToyLocalPos = saveCurrentToy.localPosition;
                Vector3 saveOtherToyPos = SaveOtherToy.localPosition;

                saveCurrentToy.SetParent(dollsPlatform[1]);
                SaveOtherToy.SetParent (currentTarget);

                saveCurrentToy.localPosition = saveOtherToyPos;
                SaveOtherToy.localPosition = saveCurrentToyLocalPos;

                hoverOverTarget = dollsPlatform[1];
                currentTarget = dollsPlatform[1];

            }
           else if (currentTarget == dollsPlatform[1])
            {
                hoverOverTarget = dollsPlatform[2];

                Transform saveCurrentToy = currentTarget.GetComponentInChildren<ToyFinder>().GetComponent<Transform>();
                Transform SaveOtherToy = dollsPlatform[2].GetComponentInChildren<ToyFinder>().GetComponent<Transform>();

                Vector3 saveCurrentToyLocalPos = saveCurrentToy.localPosition;
                Vector3 saveOtherToyPos = SaveOtherToy.localPosition;

                saveCurrentToy.SetParent(dollsPlatform[2]);
                SaveOtherToy.SetParent(currentTarget);

                saveCurrentToy.localPosition = saveOtherToyPos;
                SaveOtherToy.localPosition = saveCurrentToyLocalPos;

                hoverOverTarget = dollsPlatform[2];
                currentTarget = dollsPlatform[2];

            }
            else if (currentTarget == dollsPlatform[2])
            {
                hoverOverTarget = dollsPlatform[0];

                Transform saveCurrentToy = currentTarget.GetComponentInChildren<ToyFinder>().GetComponent<Transform>();
                Transform SaveOtherToy = dollsPlatform[0].GetComponentInChildren<ToyFinder>().GetComponent<Transform>();

                Vector3 saveCurrentToyLocalPos = saveCurrentToy.localPosition;
                Vector3 saveOtherToyPos = SaveOtherToy.localPosition;

                saveCurrentToy.SetParent(dollsPlatform[0]);
                SaveOtherToy.SetParent(currentTarget);

                saveCurrentToy.localPosition = saveOtherToyPos;
                SaveOtherToy.localPosition = saveCurrentToyLocalPos;

                hoverOverTarget = dollsPlatform[0];
                currentTarget = dollsPlatform[0];

            }
        }
        HandleParentOfMarker();

    }
    public void OnPlayerMoveLeft(InputAction.CallbackContext context )
    {
        if (context.performed && currentTarget == null && StartPuzzle)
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



        }
        if (context.performed && currentTarget != null && StartPuzzle)
        {
            if (currentTarget == dollsPlatform[0])
            {
                hoverOverTarget = dollsPlatform[2];

                Transform saveCurrentToy = currentTarget.GetComponentInChildren<ToyFinder>().GetComponent<Transform>();
                Transform SaveOtherToy = dollsPlatform[2].GetComponentInChildren<ToyFinder>().GetComponent<Transform>();

                Vector3 saveCurrentToyLocalPos = saveCurrentToy.localPosition;
                Vector3 saveOtherToyPos = SaveOtherToy.localPosition;

                saveCurrentToy.SetParent(dollsPlatform[2]);
                SaveOtherToy.SetParent(currentTarget);

                saveCurrentToy.localPosition = saveOtherToyPos;
                SaveOtherToy.localPosition = saveCurrentToyLocalPos;

                hoverOverTarget = dollsPlatform[2];
                currentTarget = dollsPlatform[2];

            }
            else if (currentTarget == dollsPlatform[1])
            {
                hoverOverTarget = dollsPlatform[0];

                Transform saveCurrentToy = currentTarget.GetComponentInChildren<ToyFinder>().GetComponent<Transform>();
                Transform SaveOtherToy = dollsPlatform[0].GetComponentInChildren<ToyFinder>().GetComponent<Transform>();

                Vector3 saveCurrentToyLocalPos = saveCurrentToy.localPosition;
                Vector3 saveOtherToyPos = SaveOtherToy.localPosition;

                saveCurrentToy.SetParent(dollsPlatform[0]);
                SaveOtherToy.SetParent(currentTarget);

                saveCurrentToy.localPosition = saveOtherToyPos;
                SaveOtherToy.localPosition = saveCurrentToyLocalPos;

                hoverOverTarget = dollsPlatform[0];
                currentTarget = dollsPlatform[0];

            }
            else if (currentTarget == dollsPlatform[2])
            {
                hoverOverTarget = dollsPlatform[1];

                Transform saveCurrentToy = currentTarget.GetComponentInChildren<ToyFinder>().GetComponent<Transform>();
                Transform SaveOtherToy = dollsPlatform[1].GetComponentInChildren<ToyFinder>().GetComponent<Transform>();

                Vector3 saveCurrentToyLocalPos = saveCurrentToy.localPosition;
                Vector3 saveOtherToyPos = SaveOtherToy.localPosition;

                saveCurrentToy.SetParent(dollsPlatform[1]);
                SaveOtherToy.SetParent(currentTarget);

                saveCurrentToy.localPosition = saveOtherToyPos;
                SaveOtherToy.localPosition = saveCurrentToyLocalPos;

                hoverOverTarget = dollsPlatform[1];
                currentTarget = dollsPlatform[1];

            }

        }
        HandleParentOfMarker();

    }

    public void OnChangePose(InputAction.CallbackContext context)
    {
        if(context.performed && currentTarget != null && StartPuzzle) 
        {
            Animator currentToyAnimator = currentTarget.GetComponentInChildren<ToyFinder>().GetComponent<Animator>();
            int CureentPoseNumber = currentToyAnimator.GetInteger("PoseNumber");
            if(CureentPoseNumber != 5)
            {
                currentToyAnimator.SetInteger("PoseNumber", CureentPoseNumber+1);
            }
            else
            {
                currentToyAnimator.SetInteger("PoseNumber", 0);

            }
        }
    }

}
