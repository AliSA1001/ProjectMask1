using UnityEngine;

public class PistolWheel : MonoBehaviour
{
    [SerializeField] private Transform PisolWheelTransform;
    [SerializeField] private float wheelSpeed;
    [SerializeField] private Transform[] bullets;

    private Quaternion targetRotation;
    private int wheelIndex = 0;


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
    public void OnShotingGun()
    {
        targetRotation *= Quaternion.Euler(0, 90, 0);
        Debug.Log($"Shot fired! New target euler: {targetRotation.eulerAngles}, index: {wheelIndex}");

        if (wheelIndex >= bullets.Length)
        {
            wheelIndex = 0;
        }
     Transform currentBullet = bullets[wheelIndex];
        currentBullet.localScale = Vector3.zero;

        wheelIndex++;


    }

   public void OnReloadWheel()
    {
        targetRotation = new Quaternion(0,0, 0, 0);

        PisolWheelTransform.localRotation = new Quaternion(0,0, 0, 0);
    }
}
