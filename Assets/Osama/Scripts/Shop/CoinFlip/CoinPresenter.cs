using System;
using System.Collections;
using UnityEngine;

// tosses the coin, watches it with its own camera and lands it on the table showing the face
// we already decided on. Shop side up means the player won, mask side up means he lost.
//
// the whole spin is built backwards from the final angle, so it always lands on the right face
// and still looks like it span a bunch of times on the way
[AddComponentMenu("Shop/Minigames/Coin Presenter")]
public class CoinPresenter : MonoBehaviour, ICoinPresenter
{
    [Header("Coin")]
    [Tooltip("The coin model. Turned on for the toss and off again after it lands, so start it switched off")]
    [SerializeField] private Transform coin;
    [Tooltip("Where the coin is tossed from. Empty = this object")]
    [SerializeField] private Transform launchPoint;
    [Tooltip("where it ends up on the table. Rotate this to aim the camera shot too")]
    [SerializeField] private Transform landingPoint;
    [Tooltip("local X angle that puts the shop face up, in degrees")]
    [SerializeField] private float shopFaceAngle;
    [Tooltip("local X angle that puts the mask face up, in degrees")]
    [SerializeField] private float maskFaceAngle = 180f;

    [Header("Flight")]
    [Tooltip("Seconds from the toss to the landing, in real time (the slow motion does not stretch it)")]
    [SerializeField, Min(0f)] private float flightTime = 2.2f;
    [Tooltip("How high the coin goes above the line from toss to landing, in metres")]
    [SerializeField, Min(0f)] private float arcHeight = 1.8f;
    [Tooltip("Full turns the coin makes in the air before it lands")]
    [SerializeField, Min(0)] private int spins = 6;
    [Tooltip("flatten the end of this curve and the coin reads as slowing down before it lands")]
    [SerializeField] private AnimationCurve speed = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Camera")]
    [Tooltip("The camera that films the toss. Turned on for the toss and off again after it lands, so start it switched off")]
    [SerializeField] private Camera coinCamera;
    [Tooltip("switched off while the coin camera is live, so we do not render twice")]
    [SerializeField] private Camera mainCameraToHide;
    [Tooltip("where the coin camera sits, relative to the landing point, in metres")]
    [SerializeField] private Vector3 cameraOffset = new Vector3(0f, 0.45f, -0.85f);
    [Tooltip("How quickly the coin camera catches up with its spot. Higher = snappier")]
    [SerializeField, Min(0f)] private float cameraFollow = 9f;
    [Tooltip("Seconds the shot stays on the landed coin before the game goes on")]
    [SerializeField, Min(0f)] private float holdAfterLanding = 1.1f;

    [Header("Slow motion")]
    [Tooltip("Game speed during the slow window, 1 = normal. Slows the rest of the game, the coin's own flight runs in real time")]
    [Range(0.1f, 1f)]
    [SerializeField] private float apexTimeScale = 0.45f;
    [Tooltip("x and y are points along the flight, 0 is the toss and 1 is the landing")]
    [SerializeField] private Vector2 slowWindow = new Vector2(0.35f, 0.78f);

    [Header("Sound")]
    [Tooltip("Plays the toss and landing sounds. No sound if empty")]
    [SerializeField] private AudioSource audioSource;
    [Tooltip("Sound when the coin is tossed")]
    [SerializeField] private AudioClip tossClip;
    [Tooltip("Sound when the coin lands")]
    [SerializeField] private AudioClip landClip;

    private Coroutine running;

    public void Play(bool playerWins, Action onFinished)
    {
        if (running != null) StopCoroutine(running);
        running = StartCoroutine(Toss(playerWins, onFinished));
    }

    private IEnumerator Toss(bool playerWins, Action onFinished)
    {
        Vector3 start = launchPoint != null ? launchPoint.position : transform.position;
        Vector3 end = landingPoint != null ? landingPoint.position : start;
        float landedAngle = playerWins ? shopFaceAngle : maskFaceAngle;

        // decided up front, everything below just animates towards it
        float finalAngle = spins * 360f + landedAngle;
        float yaw = coin != null ? coin.eulerAngles.y : 0f;

        if (coin != null)
        {
            coin.gameObject.SetActive(true);
            coin.position = start;
        }
        if (mainCameraToHide != null) mainCameraToHide.enabled = false;
        if (coinCamera != null)
        {
            ViewCamera.MatchLook(coinCamera, mainCameraToHide);
            coinCamera.enabled = true;
            coinCamera.transform.position = CameraSpot();
        }
        if (audioSource != null && tossClip != null) audioSource.PlayOneShot(tossClip);

        // unscaled, because we are the ones messing with timeScale
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, flightTime);
            float e = speed.Evaluate(Mathf.Clamp01(t));

            if (coin != null)
            {
                coin.position = Vector3.Lerp(start, end, e) + Vector3.up * arcHeight * Mathf.Sin(e * Mathf.PI);
                coin.rotation = Quaternion.Euler(Mathf.Lerp(0f, finalAngle, e), yaw, 0f);
            }

            Time.timeScale = (t >= slowWindow.x && t <= slowWindow.y) ? apexTimeScale : 1f;
            TrackCoin();
            yield return null;
        }

        Time.timeScale = 1f;

        if (coin != null)
        {
            coin.position = end;
            coin.rotation = Quaternion.Euler(landedAngle, yaw, 0f);
        }
        if (audioSource != null && landClip != null) audioSource.PlayOneShot(landClip);

        // hold on the result for a beat so the player gets to feel it
        float hold = 0f;
        while (hold < holdAfterLanding)
        {
            hold += Time.unscaledDeltaTime;
            TrackCoin();
            yield return null;
        }

        if (coinCamera != null) coinCamera.enabled = false;
        if (mainCameraToHide != null) mainCameraToHide.enabled = true;
        if (coin != null) coin.gameObject.SetActive(false);

        running = null;
        onFinished?.Invoke();
    }

    private Vector3 CameraSpot()
    {
        if (landingPoint == null) return transform.position + cameraOffset;
        return landingPoint.position + landingPoint.TransformVector(cameraOffset);
    }

    // sits by the table and keeps looking at the coin, so the coin going up drags the shot up with it
    private void TrackCoin()
    {
        if (coinCamera == null || coin == null) return;

        coinCamera.transform.position = Vector3.Lerp(coinCamera.transform.position, CameraSpot(), Time.unscaledDeltaTime * cameraFollow);
        coinCamera.transform.LookAt(coin.position);
    }

    // if this gets switched off mid toss, do not leave the game in slow motion
    private void OnDisable()
    {
        if (running == null) return;

        StopCoroutine(running);
        running = null;
        Time.timeScale = 1f;
        if (coinCamera != null) coinCamera.enabled = false;
        if (mainCameraToHide != null) mainCameraToHide.enabled = true;
    }
}
