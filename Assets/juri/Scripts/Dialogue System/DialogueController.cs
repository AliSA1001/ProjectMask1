using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Yarn.Unity;

[RequireComponent(typeof(DialogueRunner))]
public class DialogueController : DialoguePresenterBase
{
    public static bool EndDayWhenFinished;

    [Header("Skipping")]
    [Tooltip("A left click anywhere does the same as Space")]
    [SerializeField] private bool clickToSkip = true;
    [Tooltip("Leave empty to find it by itself")]
    [SerializeField] private LineAdvancer advancer;

    [Header("Choosing")]
    [Tooltip("Space picks the highlighted option")]
    [SerializeField] private bool spaceToChoose = true;
    [Tooltip("How long the player has to stop pressing before an option can be picked. Every press while it waits starts it again")]
    [SerializeField, Min(0f)] private float waitBeforeChoosing = 0.5f;
    [Tooltip("Leave empty to find it by itself")]
    [SerializeField] private OptionsPresenter options;

    [Header("Voices")]
    [Tooltip("Plays a line's voice clip if it has one. Lines with no clip just stay quiet")]
    [SerializeField] private bool playVoices = true;
    [Tooltip("The mixer group the voices go through, like SFX")]
    [SerializeField] private AudioMixerGroup voiceGroup;
    [SerializeField, Range(0f, 1f)] private float voiceVolume = 1f;
    [Tooltip("How long the voice takes to fade when the player skips to the next line")]
    [SerializeField, Min(0f)] private float voiceFadeOut = 0.1f;

    private const float IgnoreAtStart = 0.15f;

    private DialogueRunner runner;
    private bool isTalking;
    private List<Behaviour> switchedOff = new List<Behaviour>();

    private readonly List<OptionItem> items = new List<OptionItem>();
    private readonly List<RaycastResult> hits = new List<RaycastResult>();
    private GameObject blocker;
    private float startedAt;
    private float waitUntil;
    private bool optionsWereShowing;
    private AudioSource voice;

    public bool IsWaiting => optionsWereShowing && Time.unscaledTime < waitUntil;

    private void Awake()
    {
        runner = GetComponent<DialogueRunner>();
        if (advancer == null) advancer = FindFirstObjectByType<LineAdvancer>(FindObjectsInactive.Include);
        if (options == null) options = FindFirstObjectByType<OptionsPresenter>(FindObjectsInactive.Include);

        GameObject voiceObject = new GameObject("Voice");
        voiceObject.transform.SetParent(transform, false);
        voice = voiceObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0f;

        // The runner only sends lines to what is in its Dialogue Presenters list, so join it
        List<DialoguePresenterBase> presenters = new List<DialoguePresenterBase>(runner.DialoguePresenters);
        if (!presenters.Contains(this))
        {
            presenters.Add(this);
            runner.DialoguePresenters = presenters;
        }
    }

    private void OnEnable()
    {
        runner.onDialogueStart.AddListener(OnDialogueStart);
        runner.onDialogueComplete.AddListener(OnDialogueEnd);
    }

    private void OnDisable()
    {
        runner.onDialogueStart.RemoveListener(OnDialogueStart);
        runner.onDialogueComplete.RemoveListener(OnDialogueEnd);
        if (isTalking) OnDialogueEnd();
        Block(false);
    }

    private void OnDialogueStart()
    {
        isTalking = true;
        EndDayWhenFinished = false;
        startedAt = Time.unscaledTime;
        optionsWereShowing = false;

        foreach (PlayerInput input in FindObjectsByType<PlayerInput>(FindObjectsSortMode.None))
        {
            SwitchOff(input);
        }
        if (Movement.instance != null) SwitchOff(Movement.instance);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (DayCycleManager.Instance != null) DayCycleManager.Instance.Pause();
    }

    private void OnDialogueEnd()
    {
        if (!isTalking) return;
        isTalking = false;
        optionsWereShowing = false;
        Block(false);

        foreach (Behaviour thing in switchedOff)
        {
            if (thing != null) thing.enabled = true;
        }
        switchedOff.Clear();

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (DayCycleManager.Instance != null)
        {
            DayCycleManager.Instance.Resume();
            if (EndDayWhenFinished) DayCycleManager.Instance.EndMorning();
        }
        EndDayWhenFinished = false;
    }

    // Voices: the line's clip comes from the Yarn Project's Assets Folder, matched by the line's #line: tag
    public override async YarnTask RunLineAsync(LocalizedLine line, LineCancellationToken token)
    {
        AudioClip clip = line.Asset as AudioClip;
        if (clip == null && line.Asset is IAssetProvider provider) provider.TryGetAsset(out clip);
        if (!playVoices || clip == null || voice == null) return;

        voice.Stop();
        voice.clip = clip;
        voice.volume = voiceVolume;
        voice.outputAudioMixerGroup = voiceGroup;
        voice.Play();

        float waited = 0f;
        while (voice != null && !voice.isPlaying && waited < 0.25f && !token.IsNextContentRequested)
        {
            waited += Time.unscaledDeltaTime;
            await YarnTask.Yield();
        }
        while (voice != null && voice.isPlaying && !token.IsNextContentRequested)
        {
            await YarnTask.Yield();
        }

        if (voice != null && voice.isPlaying && voiceFadeOut > 0f)
        {
            float startVolume = voice.volume;
            for (float time = 0f; time < voiceFadeOut && voice != null; time += Time.unscaledDeltaTime)
            {
                voice.volume = Mathf.Lerp(startVolume, 0f, time / voiceFadeOut);
                await YarnTask.Yield();
            }
        }
        StopVoice();
    }

    public override YarnTask OnDialogueStartedAsync()
    {
        return YarnTask.CompletedTask;
    }

    public override YarnTask OnDialogueCompleteAsync()
    {
        StopVoice();
        return YarnTask.CompletedTask;
    }

    private void StopVoice()
    {
        if (voice == null) return;
        voice.Stop();
        voice.volume = voiceVolume;
    }

    private void SwitchOff(Behaviour thing)
    {
        if (!thing.enabled) return;
        thing.enabled = false;
        switchedOff.Add(thing);
    }

    // Click to skip, and Space to choose, but only after the player stops pressing for a moment
    private void Update()
    {
        if (!isTalking || !runner.IsDialogueRunning)
        {
            Block(false);
            optionsWereShowing = false;
            return;
        }

        float now = Time.unscaledTime;
        Keyboard keys = Keyboard.current;
        Mouse mouse = Mouse.current;
        bool space = keys != null && keys.spaceKey.wasPressedThisFrame;
        bool click = mouse != null && mouse.leftButton.wasPressedThisFrame;

        bool showing = OptionsShowing();
        if (showing && !optionsWereShowing) waitUntil = now + waitBeforeChoosing;
        optionsWereShowing = showing;

        if (showing)
        {
            if (space || click)
            {
                if (now < waitUntil) waitUntil = now + waitBeforeChoosing;
                else if (space && spaceToChoose) Choose();
            }
            Block(now < waitUntil);
            return;
        }

        Block(false);
        if (click && clickToSkip && advancer != null && now - startedAt > IgnoreAtStart && !OverButton(mouse))
        {
            advancer.OnInputHurryUpLines();
        }
    }

    private bool OptionsShowing()
    {
        if (options == null) return false;
        options.GetComponentsInChildren(false, items);
        foreach (OptionItem item in items)
        {
            if (item.isActiveAndEnabled) return true;
        }
        return false;
    }

    private void Choose()
    {
        OptionItem chosen = null;
        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (selected != null) chosen = selected.GetComponent<OptionItem>();
        if (chosen == null || !chosen.isActiveAndEnabled)
        {
            chosen = null;
            foreach (OptionItem item in items)
            {
                if (item.isActiveAndEnabled && item.IsInteractable())
                {
                    chosen = item;
                    break;
                }
            }
        }
        if (chosen != null) chosen.InvokeOptionSelected();
    }

    private bool OverButton(Mouse mouse)
    {
        if (EventSystem.current == null) return false;
        PointerEventData pointer = new PointerEventData(EventSystem.current) { position = mouse.position.ReadValue() };
        hits.Clear();
        EventSystem.current.RaycastAll(pointer, hits);
        foreach (RaycastResult hit in hits)
        {
            Selectable button = hit.gameObject.GetComponentInParent<Selectable>();
            if (button != null && button.IsInteractable()) return true;
        }
        return false;
    }

    // An invisible cover over the options, so clicking fast can't pick one either
    private void Block(bool on)
    {
        if (!on)
        {
            if (blocker != null && blocker.activeSelf) blocker.SetActive(false);
            return;
        }
        if (blocker == null)
        {
            Canvas canvas = options != null ? options.GetComponentInParent<Canvas>(true) : null;
            if (canvas == null) return;
            blocker = new GameObject("Option Blocker", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            blocker.layer = canvas.gameObject.layer;
            RectTransform rect = (RectTransform)blocker.transform;
            rect.SetParent(canvas.rootCanvas.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            blocker.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
        }
        if (!blocker.activeSelf)
        {
            blocker.transform.SetAsLastSibling();
            blocker.SetActive(true);
        }
    }
}