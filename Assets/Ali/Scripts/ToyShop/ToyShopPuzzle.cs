using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ToyShopPuzzle : MonoBehaviour
{
    [SerializeField] private Transform blueDoll;
    [SerializeField] private Transform yellowDoll;
    [SerializeField] private Transform redDoll;

    [SerializeField] private Transform[] dollsPlatform;
    [SerializeField] private Transform marker;
    [SerializeField] private AudioClip solvePuzzleSound;

    private Transform currentTarget = null;
    private Transform hoverOverTarget;
    private bool isTargetConformed;
    private Table table;
    private AudioSource audioSource;
   

    


    public bool StartPuzzle = false;
    private Vector3 lowHight;
    private Vector3 highHight;
    private Vector3 targetPos;



    private void Awake()
    {
        HandleMarkerTargets();
        hoverOverTarget = dollsPlatform[0];
        table = GetComponent<Table>();
        audioSource = GetComponent<AudioSource>();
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
            yellowDoll.gameObject.SetActive(true);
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

    public void OnQuitPuzzle(InputAction.CallbackContext context)
    {
        if(context.performed && StartPuzzle)
        {
            currentTarget = null;
            table.UnInteract();
        }
    }

    public void OnCheckOfPuzzleIsSolve(InputAction.CallbackContext context)
    {

        if (context.performed && StartPuzzle)
        {
            // first we check the place 
            if (blueDoll.IsChildOf(dollsPlatform[0]) && redDoll.IsChildOf(dollsPlatform[1]) && yellowDoll.IsChildOf(dollsPlatform[2]))
            {
                if (blueDoll.GetComponent<Animator>().GetInteger("PoseNumber") == 0 && // 4
                    redDoll.GetComponent<Animator>().GetInteger("PoseNumber") == 0 && // 2
                   yellowDoll.GetComponent<Animator>().GetInteger("PoseNumber") == 0) // 5
                {
                    Debug.Log("U Did it");

                    HandleAfterThePuzzleSolve();

                    return;
                }
            }
            else
            {
                Debug.Log("no no no");
            }
        }
    }

    private void HandleAfterThePuzzleSolve()
    {
        currentTarget = null;
        table.UnInteract();
        table.CanInteractWith = false;
        audioSource.PlayOneShot(solvePuzzleSound);

        // here we put the event that will start the after effect 
    }

}
