using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Yarn.Unity;


public class PauseMenu : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    public enum Choice { Resume, OpenPanel, LoadScene, QuitGame, Custom }

    [Serializable]
    public class Option
    {
        public TMP_Text label;
        public Choice does = Choice.Resume;
        [Tooltip("Open Panel: the panel that shows instead of the list, like Settings")]
        public GameObject panel;
        [Tooltip("Load Scene: the scene name. It has to be in the Build Settings")]
        public string sceneName;
        [Tooltip("Custom: anything else, like saving")]
        public UnityEvent onChoose = new UnityEvent();
    }

    private enum Sound { Open, Close, Move, Choose }

    [Header("Parts")]
    [Tooltip("The whole walkie talkie. It hides while the menu is closed. Don't put this script on it")]
    [SerializeField] private GameObject walkie;
    [Tooltip("The list of options. It hides while a panel (like Settings) is open")]
    [SerializeField] private GameObject list;
    [SerializeField] private RadioScreen screen;
    [Tooltip("The red diamond that slides next to the chosen option")]
    [SerializeField] private RectTransform marker;
    [SerializeField, Min(1f)] private float markerSpeed = 16f;
    [SerializeField] private Option[] options = new Option[0];
    [Tooltip("Going down from the last option goes back to the first")]
    [SerializeField] private bool wrapAround;

    [Header("Colors")]
    [SerializeField] private Color normalColor = new Color(0.9f, 0.84f, 0.72f);
    [SerializeField] private Color chosenColor = new Color(0.85f, 0.6f, 0.32f);

    [Header("Sounds")]
    [Tooltip("The UI group from the Mixer")]
    [SerializeField] private AudioMixerGroup output;
    [Tooltip("Leave any of these empty to use a radio static made by code")]
    [SerializeField] private AudioClip openSound;
    [SerializeField] private AudioClip closeSound;
    [SerializeField] private AudioClip moveSound;
    [SerializeField] private AudioClip chooseSound;
    [SerializeField, Range(0f, 1f)] private float volume = 0.7f;

    [Header("While it is open")]
    [SerializeField] private bool stopTime = true;
    [SerializeField] private bool pauseGameSounds = true;
    [Tooltip("Other things to switch off, like a test player. The player's input, movement and the journal switch off by themselves")]
    [SerializeField] private Behaviour[] alsoSwitchOff = new Behaviour[0];
    [Tooltip("The menu won't open while any of these is showing, like the inventory")]
    [SerializeField] private GameObject[] notWhileShowing = new GameObject[0];

    private static AudioClip madeOpen, madeClose, madeMove, madeChoose;

    private readonly List<Behaviour> switchedOff = new List<Behaviour>();
    private AudioSource source;
    private Canvas canvas;
    private DialogueRunner runner;
    private float nextSearch;
    private int chosen;
    private GameObject openPanel;
    private bool busy;
    private bool blockedLastFrame;
    private float oldTimeScale = 1f;
    private bool oldListenerPause;
    private CursorLockMode oldLock;
    private bool oldCursorVisible;
    private Vector2 lastMouse;

    public int Chosen => chosen;

    private void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;
        source.outputAudioMixerGroup = output;

        Canvas parentCanvas = GetComponentInParent<Canvas>();
        if (parentCanvas != null) canvas = parentCanvas.rootCanvas;

        if (walkie == gameObject) Debug.LogWarning("PauseMenu: put this script on an object outside the walkie talkie, or Esc can't open it again");
        if (walkie != null) walkie.SetActive(false);
        foreach (Option option in options)
        {
            if (option != null && option.panel != null) option.panel.SetActive(false);
        }
    }

    private void OnDisable()
    {
        busy = false;
        if (IsOpen)
        {
            CloseOpenPanel();
            if (walkie != null && walkie != gameObject) walkie.SetActive(false);
            Restore();
        }
    }

    private void Update()
    {
        bool blocked = Blocked();
        Keyboard keys = Keyboard.current;

        if (!IsOpen)
        {
          
            if (keys != null && keys.escapeKey.wasPressedThisFrame && !blocked && !blockedLastFrame) Open();
        }
        else if (!busy)
        {
            if (keys != null)
            {
                if (keys.escapeKey.wasPressedThisFrame) Back();
                else if (openPanel == null)
                {
                    if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame) Move(-1);
                    else if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame) Move(1);
                    else if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame) Choose(chosen);
                }
            }
            if (IsOpen && openPanel == null && !busy) UseMouse();
        }

        if (IsOpen) MoveMarker(false);
        blockedLastFrame = blocked;
    }

    public void Open()
    {
        if (IsOpen || walkie == null) return;
        IsOpen = true;

        oldLock = Cursor.lockState;
        oldCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        foreach (PlayerInput input in FindObjectsByType<PlayerInput>(FindObjectsSortMode.None)) SwitchOff(input);
        if (Movement.instance != null) SwitchOff(Movement.instance);
        foreach (QuestJournal journal in FindObjectsByType<QuestJournal>(FindObjectsSortMode.None)) SwitchOff(journal);
        foreach (Behaviour thing in alsoSwitchOff)
        {
            if (thing != null) SwitchOff(thing);
        }

        if (stopTime)
        {
            oldTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }
        if (pauseGameSounds)
        {
            oldListenerPause = AudioListener.pause;
            AudioListener.pause = true;
        }

        walkie.SetActive(true);
        if (list != null) list.SetActive(true);
        openPanel = null;
        chosen = FirstUsable();
        Paint();
        MoveMarker(true);
        lastMouse = MousePosition();

        Play(openSound, Sound.Open);
        if (screen != null)
        {
            busy = true;
            screen.TurnOn(() => busy = false);
        }
    }

    public void Close()
    {
        if (!IsOpen || busy) return;

        Play(closeSound, Sound.Close);
        if (screen != null && screen.isActiveAndEnabled)
        {
            busy = true;
            screen.TurnOff(Finish);
        }
        else
        {
            Finish();
        }
    }

    public void Back()
    {
        if (!IsOpen || busy) return;

        if (openPanel != null)
        {
            CloseOpenPanel();
            Play(moveSound, Sound.Move);
            if (screen != null) screen.Burst(0.5f);
            Paint();
            MoveMarker(true);
        }
        else
        {
            Close();
        }
    }

    private void Finish()
    {
        busy = false;
        CloseOpenPanel();
        if (walkie != null) walkie.SetActive(false);
        Restore();
    }

    private void Restore()
    {
        if (!IsOpen) return;
        IsOpen = false;

        if (stopTime) Time.timeScale = oldTimeScale;
        if (pauseGameSounds) AudioListener.pause = oldListenerPause;

        foreach (Behaviour thing in switchedOff)
        {
            if (thing != null) thing.enabled = true;
        }
        switchedOff.Clear();

        Cursor.lockState = oldLock;
        Cursor.visible = oldCursorVisible;
    }

    private void Move(int direction)
    {
        int count = options.Length;
        int next = chosen;
        for (int i = 0; i < count; i++)
        {
            next += direction;
            if (wrapAround) next = (next % count + count) % count;
            else if (next < 0 || next >= count) return;
            if (Usable(next)) break;
        }
        if (next == chosen || !Usable(next)) return;

        chosen = next;
        Paint();
        Play(moveSound, Sound.Move);
        if (screen != null) screen.Burst(0.35f);
    }

    private void Choose(int index)
    {
        if (!Usable(index)) return;
        Option option = options[index];
        Play(chooseSound, Sound.Choose);

        switch (option.does)
        {
            case Choice.Resume:
                Close();
                break;

            case Choice.OpenPanel:
                if (option.panel == null)
                {
                    Debug.LogWarning("PauseMenu: '" + option.label.text + "' has no panel to open");
                    break;
                }
                openPanel = option.panel;
                if (list != null) list.SetActive(false);
                if (marker != null) marker.gameObject.SetActive(false);
                openPanel.SetActive(true);
                if (screen != null) screen.Burst(0.6f);
                break;

            case Choice.LoadScene:
                if (string.IsNullOrEmpty(option.sceneName) || !Application.CanStreamedLevelBeLoaded(option.sceneName))
                {
                    Debug.LogWarning("PauseMenu: can't load the scene '" + option.sceneName + "'. Is it in the Build Settings?");
                    break;
                }
                Restore();
                SceneManager.LoadScene(option.sceneName);
                break;

            case Choice.QuitGame:
                Restore();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
                break;

            case Choice.Custom:
                option.onChoose.Invoke();
                break;
        }
    }

    private void CloseOpenPanel()
    {
        if (openPanel == null) return;
        openPanel.SetActive(false);
        openPanel = null;
        if (list != null) list.SetActive(true);
        if (marker != null) marker.gameObject.SetActive(true);
    }

    private void UseMouse()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        Vector2 now = mouse.position.ReadValue();
        bool moved = (now - lastMouse).sqrMagnitude > 1f;
        lastMouse = now;

        int under = OptionUnder(now);
        if (under < 0) return;

        if (moved && under != chosen)
        {
            chosen = under;
            Paint();
            Play(moveSound, Sound.Move);
            if (screen != null) screen.Burst(0.35f);
        }
        if (mouse.leftButton.wasPressedThisFrame)
        {
            if (under != chosen)
            {
                chosen = under;
                Paint();
            }
            Choose(under);
        }
    }

    private int OptionUnder(Vector2 point)
    {
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        for (int i = 0; i < options.Length; i++)
        {
            if (Usable(i) && RectTransformUtility.RectangleContainsScreenPoint(options[i].label.rectTransform, point, camera)) return i;
        }
        return -1;
    }

    private void Paint()
    {
        for (int i = 0; i < options.Length; i++)
        {
            if (options[i] != null && options[i].label != null) options[i].label.color = i == chosen ? chosenColor : normalColor;
        }
    }

    private void MoveMarker(bool snap)
    {
        if (marker == null || openPanel != null || !Usable(chosen)) return;

        RectTransform label = options[chosen].label.rectTransform;
        Vector3 world = label.TransformPoint(label.rect.center);
        Transform parent = marker.parent;
        float wanted = (parent != null ? parent.InverseTransformPoint(world).y : world.y) - (0.5f - marker.pivot.y) * marker.rect.height;

        Vector3 position = marker.localPosition;
        position.y = snap ? wanted : Mathf.Lerp(position.y, wanted, 1f - Mathf.Exp(-markerSpeed * Time.unscaledDeltaTime));
        marker.localPosition = position;
    }

    private bool Usable(int index)
    {
        return index >= 0 && index < options.Length && options[index] != null && options[index].label != null && options[index].label.gameObject.activeInHierarchy;
    }

    private int FirstUsable()
    {
        for (int i = 0; i < options.Length; i++)
        {
            if (Usable(i)) return i;
        }
        return 0;
    }

    private bool Blocked()
    {
        if (QuestJournal.IsOpen) return true;
        if (EventCutscene.IsAnyPlaying) return true;
        if (DayTransition.Instance != null && DayTransition.Instance.IsPlaying) return true;

        if (runner == null && Time.unscaledTime >= nextSearch)
        {
            runner = FindFirstObjectByType<DialogueRunner>();
            nextSearch = Time.unscaledTime + 1f;
        }
        if (runner != null && runner.IsDialogueRunning) return true;

        foreach (GameObject thing in notWhileShowing)
        {
            if (thing != null && thing.activeInHierarchy) return true;
        }
        return false;
    }

    private void SwitchOff(Behaviour thing)
    {
        if (!thing.enabled || thing == this) return;
        thing.enabled = false;
        switchedOff.Add(thing);
    }

    private static Vector2 MousePosition()
    {
        return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
    }

    private void Play(AudioClip clip, Sound kind)
    {
        if (clip == null) clip = Made(kind);
        if (clip != null) source.PlayOneShot(clip, volume);
    }

    private static AudioClip Made(Sound kind)
    {
        switch (kind)
        {
            case Sound.Open:
                if (madeOpen == null) madeOpen = MakeStatic("Radio On", 0.6f, 0.35f, 0.65f, 3);
                return madeOpen;
            case Sound.Close:
                if (madeClose == null) madeClose = MakeStatic("Radio Off", 0.32f, 0.75f, 0.65f, 5);
                return madeClose;
            case Sound.Move:
                if (madeMove == null) madeMove = MakeStatic("Radio Tick", 0.07f, 0.2f, 0.45f, 7);
                return madeMove;
            default:
                if (madeChoose == null) madeChoose = MakeStatic("Radio Pick", 0.14f, 0.3f, 0.65f, 9);
                return madeChoose;
        }
    }

   
    private static AudioClip MakeStatic(string clipName, float seconds, float fadeFrom, float loudness, int seed)
    {
        const int rate = 44100;
        int count = Mathf.CeilToInt(seconds * rate);
        float[] data = new float[count];
        System.Random random = new System.Random(seed);
        float low = 0f, slow = 0f, crackle = 0f, wobble = 1f, wobbleTarget = 1f;

        for (int i = 0; i < count; i++)
        {
            float white = (float)(random.NextDouble() * 2.0 - 1.0);
            low += (white - low) * 0.45f;
            slow += (low - slow) * 0.04f;
            float hiss = low - slow;

            if (random.NextDouble() < 0.0015) crackle = (float)(random.NextDouble() * 2.0 - 1.0);
            crackle *= 0.985f;

            if (i % 441 == 0) wobbleTarget = 0.55f + 0.45f * (float)random.NextDouble();
            wobble += (wobbleTarget - wobble) * 0.002f;

            float t = (float)i / count;
            float shape = Mathf.Clamp01(i / (rate * 0.004f)) * (t < fadeFrom ? 1f : 1f - (t - fadeFrom) / (1f - fadeFrom));
            data[i] = Mathf.Clamp((hiss * 1.6f * wobble + crackle * 0.5f) * shape * loudness, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(clipName, count, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}