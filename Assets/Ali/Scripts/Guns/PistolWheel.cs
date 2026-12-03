using UnityEngine;

public class PistolWheel : MonoBehaviour
{
    [SerializeField] private Transform PisolWheelTransform;
    [SerializeField] private float wheelSpeed;
    [SerializeField] private Transform[] bullets;

    private Quaternion targetRotation;
    


    private void Start()
    {
        targetRotation = PisolWheelTransform.localRotation;
        
    }

    private void Update()
    {
        PisolWheelTransform.localRotation = Quaternion.Slerp(
           PisolWheelTransform.localRotation,
           targetRotation,
           wheelSpeed * Time.deltaTime);
    }
    public void OnShotingGun( )
    {
        targetRotation *= Quaternion.Euler(0, 90, 0);

       
    }
    public void RemoveBulletVisoal( int ChamberNumber)
    {
        Transform currentBullet = bullets[ChamberNumber];
        currentBullet.localScale = Vector3.zero;
    }

   public void OnReloadWheel()
    {
        targetRotation = new Quaternion(0,0, 0, 0);

        PisolWheelTransform.localRotation = new Quaternion(0,0, 0, 0);
    }
}
