using UnityEngine;

public class PistolWheel : MonoBehaviour
{
    [SerializeField] private Transform PisolWheelTransform;
    [SerializeField] private float wheelSpeed;
    [SerializeField] private Transform[] bullets;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip mag;
    [SerializeField] private AudioClip bulletInsertSound;

    private Quaternion targetRotation;
    private Quaternion initialRotation;




    private void Start()
    {
        initialRotation = PisolWheelTransform.localRotation;
        targetRotation = initialRotation;
        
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
        targetRotation *= Quaternion.Euler(0, 72, 0);

       
    }
    public void RemoveBulletVisoal( int ChamberNumber)
    {
        Transform currentBullet = bullets[ChamberNumber];
        currentBullet.localScale = Vector3.zero;
    }

   public void OnReloadWheel()
    {
        targetRotation = initialRotation;

        PisolWheelTransform.localRotation = initialRotation;

        audioSource.PlayOneShot(mag);
    }
    public void OnBulletInsert(int ChamberNumber)
    {
        audioSource.PlayOneShot(bulletInsertSound);
        Transform currentBullet = bullets[ChamberNumber];
        currentBullet.localScale = Vector3.one;
    }
}
