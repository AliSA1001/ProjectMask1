using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

// the main menu: keeps one option picked (mouse, arrow keys or pad), flickers the oil lamp that lights both the
// wall and the cloth, fades the screen in and out, and does what PLAY, SETTINGS and QUIT ask for.
// the Buttons call Play, OpenSettings and Quit
[AddComponentMenu("Menu/Main Menu")]
public class MainMenu : MonoBehaviour
{
    [Header("Options, top to bottom")]
    [SerializeField] private MenuOption[] options;
    [Tooltip("Picked by itself a moment after the menu opens. Empty = wait for the player")]
    [SerializeField] private MenuOption first;
    [Tooltip("Seconds before the first option gets picked by itself")]
    [SerializeField, Min(0f)] private float firstDelay = 1.3f;

    [Header("What the buttons do")]
    [Tooltip("Scene PLAY opens. It has to be in the build's scene list")]
    [SerializeField] private string playScene = "";
    [Tooltip("Runs when SETTINGS is pressed, hook your settings panel here")]
    [SerializeField] private UnityEvent onSettings;

    [Header("Screen")]
    [Tooltip("Black cover, faded out when the menu opens and back in before leaving")]
    [SerializeField] private CanvasGroup blackout;
    [Tooltip("Seconds the fade from black takes")]
    [SerializeField, Min(0.01f)] private float fadeIn = 1.4f;
    [Tooltip("Seconds the fade to black takes before PLAY or QUIT")]
    [SerializeField, Min(0.01f)] private float fadeOut = 0.8f;

    [Header("Lamp")]
    [Tooltip("How much the oil lamp lighting the wall and the cloth flickers")]
    [SerializeField, Range(0f, 0.3f)] private float flicker = 0.06f;

    private static readonly int FlickerId = Shader.PropertyToID("_MenuLampFlicker");
    private MenuOption current;
    private bool leaving;
    private float opened;

    private void Start()
    {
        foreach (MenuOption option in options)
            if (option != null) option.SetState(0);
        if (blackout != null) StartCoroutine(Fade(1f, 0f, fadeIn));
    }

    private void OnDisable()
    {
        Shader.SetGlobalFloat(FlickerId, 0f);
    }

    private void Update()
    {
        // the first frames after loading can be long, never count more than a twentieth of a second
        opened += Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        // the flame: a slow breathing plus a quicker shiver
        float t = Time.unscaledTime;
        float flame = (Mathf.PerlinNoise(t * 1.7f, 0.3f) - 0.5f) * 1.4f + (Mathf.PerlinNoise(t * 8.3f, 4.1f) - 0.5f) * 0.6f;
        Shader.SetGlobalFloat(FlickerId, flame * flicker);

        EventSystem events = EventSystem.current;
        if (events == null || leaving) return;

        if (current == null && first != null && opened >= firstDelay)
            events.SetSelectedGameObject(first.gameObject);

        // a click on empty space clears the selection, keep the last one so the keys still work
        if (events.currentSelectedGameObject == null && current != null)
            events.SetSelectedGameObject(current.gameObject);
    }

    // called by an option when the mouse, the keys or the pad land on it
    public void Pick(MenuOption option)
    {
        if (leaving || option == current) return;
        current = option;
        foreach (MenuOption o in options)
            if (o != null) o.SetState(o == option ? 1 : -1);
    }

    public void Play()
    {
        if (leaving) return;
        if (current != null) current.Press();
        if (string.IsNullOrEmpty(playScene) || !Application.CanStreamedLevelBeLoaded(playScene))
        {
            Debug.LogWarning("Main menu: set Play Scene on the MainMenu object and add that scene to the build's scene list");
            return;
        }
        StartCoroutine(Leave(() => SceneManager.LoadScene(playScene)));
    }

    public void OpenSettings()
    {
        if (leaving) return;
        if (current != null) current.Press();
        onSettings.Invoke();
    }

    public void Quit()
    {
        if (leaving) return;
        if (current != null) current.Press();
        StartCoroutine(Leave(() =>
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }));
    }

    private IEnumerator Leave(System.Action then)
    {
        leaving = true;
        // let the tug read before the screen goes dark
        float wait = 0.25f;
        while (wait > 0f)
        {
            wait -= Time.unscaledDeltaTime;
            yield return null;
        }
        if (blackout != null)
        {
            blackout.blocksRaycasts = true;
            yield return Fade(0f, 1f, fadeOut);
        }
        then();
    }

    private IEnumerator Fade(float from, float to, float seconds)
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / seconds;
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            blackout.alpha = Mathf.Lerp(from, to, e);
            yield return null;
        }
        blackout.alpha = to;
    }
}
