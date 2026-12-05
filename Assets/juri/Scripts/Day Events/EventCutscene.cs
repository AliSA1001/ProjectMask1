using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using Yarn.Unity;

[RequireComponent(typeof(PlayableDirector))]
[RequireComponent(typeof(EventTarget))]
public class EventCutscene : MonoBehaviour, INotificationReceiver
{
    public static bool IsAnyPlaying { get; private set; }

    [SerializeField] private Camera cutsceneCamera;
    [SerializeField] private GameObject[] hideWhilePlaying;

    public bool IsPlaying { get; private set; }

    private PlayableDirector director;
    private DialogueRunner runner;
    private Camera playerCamera;
    private List<Behaviour> switchedOff = new List<Behaviour>();

    private void Reset()
    {
        GetComponent<PlayableDirector>().playOnAwake = false;
    }

    private void Awake()
    {
        director = GetComponent<PlayableDirector>();
        director.playOnAwake = false;

        if (cutsceneCamera == null) cutsceneCamera = GetComponentInChildren<Camera>(true);
        if (cutsceneCamera != null)
        {
            AudioListener listener = cutsceneCamera.GetComponent<AudioListener>();
            if (listener != null) listener.enabled = false;
            cutsceneCamera.gameObject.SetActive(false);
        }
    }

    private void OnDisable()
    {
        if (IsPlaying) Finish();
    }

    private void OnStopped(PlayableDirector stoppedDirector)
    {
        Finish();
    }

    public void Play()
    {
        if (IsPlaying || IsAnyPlaying) return;
        if (!gameObject.activeSelf) gameObject.SetActive(true);

        if (director.playableAsset == null)
        {
            Debug.LogWarning("Cutscene '" + name + "' has no Timeline", this);
            return;
        }

        IsPlaying = true;
        IsAnyPlaying = true;

        LockPlayer();
        SwitchCamera(true);
        HideObjects(true);

        director.extrapolationMode = DirectorWrapMode.None;
        director.stopped += OnStopped;
        director.time = 0;
        director.Play();
    }

    private void Finish()
    {
        if (!IsPlaying) return;

        director.stopped -= OnStopped;
        if (runner != null) runner.onDialogueComplete.RemoveListener(OnDialogueComplete);

        IsPlaying = false;
        IsAnyPlaying = false;

        if (gameObject.activeInHierarchy)
        {
            SwitchCamera(false);
            HideObjects(false);
        }
        else if (playerCamera != null)
        {
            playerCamera.enabled = true;
        }

        playerCamera = null;
        UnlockPlayer();
    }

    public void OnNotify(Playable origin, INotification notification, object context)
    {
        DialogueMarker marker = notification as DialogueMarker;
        if (marker == null || !IsPlaying) return;

        if (runner == null) runner = FindFirstObjectByType<DialogueRunner>();
        if (runner == null || runner.IsDialogueRunning) return;

        SetSpeed(0);
        runner.onDialogueComplete.AddListener(OnDialogueComplete);
        runner.StartDialogue(marker.node);
    }

    private void OnDialogueComplete()
    {
        runner.onDialogueComplete.RemoveListener(OnDialogueComplete);
        SetSpeed(1);
    }

    private void SetSpeed(double speed)
    {
        if (!director.playableGraph.IsValid()) return;
        director.playableGraph.GetRootPlayable(0).SetSpeed(speed);
    }

    private void SwitchCamera(bool cutsceneOn)
    {
        if (cutsceneCamera == null) return;

        if (cutsceneOn)
        {
            playerCamera = Camera.main;
            cutsceneCamera.gameObject.SetActive(true);
            if (playerCamera != null && playerCamera != cutsceneCamera) playerCamera.enabled = false;
        }
        else
        {
            cutsceneCamera.gameObject.SetActive(false);
            if (playerCamera != null) playerCamera.enabled = true;
        }
    }

    private void HideObjects(bool hide)
    {
        if (hideWhilePlaying == null) return;

        foreach (GameObject thing in hideWhilePlaying)
        {
            if (thing != null) thing.SetActive(!hide);
        }
    }

    private void LockPlayer()
    {
        foreach (PlayerInput input in FindObjectsByType<PlayerInput>(FindObjectsSortMode.None)) SwitchOff(input);
        foreach (PlayerInteraction interaction in FindObjectsByType<PlayerInteraction>(FindObjectsSortMode.None)) SwitchOff(interaction);
        if (Movement.instance != null) SwitchOff(Movement.instance);
    }

    private void UnlockPlayer()
    {
        foreach (Behaviour thing in switchedOff)
        {
            if (thing != null) thing.enabled = true;
        }
        switchedOff.Clear();
    }

    private void SwitchOff(Behaviour thing)
    {
        if (!thing.enabled) return;
        thing.enabled = false;
        switchedOff.Add(thing);
    }
}