using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

// the main menu: keeps one option picked (mouse, arrow keys or pad), flickers the porch lamp that lights the
// shop's wall and the cloths, fades the screen in and out, and does what PLAY, SETTINGS and QUIT ask for.
// PLAY first has the shop behind the menu open its door (ShopFront), then changes scene.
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

    [Header("Shop front")]
    [Tooltip("The shop behind the menu. PLAY opens its door before the scene changes. Empty = PLAY fades out straight away")]
    [SerializeField] private ShopFront shopFront;
    [Tooltip("The title, the words and the cloths, faded away while the door opens")]
    [SerializeField] private CanvasGroup words;

    [Header("Screen")]
    [Tooltip("Black cover, faded out when the menu opens and back in before leaving")]
    [SerializeField] private CanvasGroup blackout;
    [Tooltip("Seconds the fade from black takes")]
    [SerializeField, Min(0.01f)] private float fadeIn = 1.4f;
    [Tooltip("Seconds the fade to black takes before PLAY or QUIT")]
    [SerializeField, Min(0.01f)] private float fadeOut = 0.8f;

    [Header("Lamp")]
    [Tooltip("How much the porch lamp lighting the wall and the cloths flickers")]
    [SerializeField, Range(0f, 0.3f)] private float flicker = 0.06f;

    private static readonly int FlickerId = Shader.PropertyToID("_MenuLampFlicker");
    private static readonly int TimeId = Shader.PropertyToID("_MenuTime");
    private MenuOption current;
    private bool leaving;
    private float opened;

    private void Start()
    {
        foreach (MenuOption option in options)
            if (option != null) option.SetState(0);
        if (blackout != null) StartCoroutine(Fade(blackout, 1f, 0f, fadeIn));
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
        // the rain falls on this clock, so it keeps falling if the game's time is stopped
        Shader.SetGlobalFloat(TimeId, t);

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
        bool canLoad = !string.IsNullOrEmpty(playScene) && Application.CanStreamedLevelBeLoaded(playScene);
        if (!canLoad) Debug.LogWarning("Main menu: set Play Scene on the MainMenu object and add that scene to the build's scene list");
        // with no scene to go to the door still opens and the screen still goes dark, so the shop front can be watched and tuned
        if (!canLoad && shopFront == null) return;
        StartCoroutine(Enter(canLoad));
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

    // PLAY: the words go, the shop opens, then the screen goes dark and the scene changes
    private IEnumerator Enter(bool canLoad)
    {
        leaving = true;
        // let the tug read first
        yield return new WaitForSecondsRealtime(0.25f);
        if (shopFront != null)
        {
            if (words != null) StartCoroutine(Fade(words, 1f, 0f, 0.7f));
            // the dark comes while the camera is still walking in through the curtain, so it never stops anywhere
            StartCoroutine(shopFront.Open());
            yield return new WaitForSecondsRealtime(Mathf.Max(shopFront.OpenTime - fadeOut, 0f));
        }
        if (blackout != null)
        {
            blackout.blocksRaycasts = true;
            yield return Fade(blackout, 0f, 1f, fadeOut);
        }
        if (canLoad) SceneManager.LoadScene(playScene);
    }

    private IEnumerator Leave(System.Action then)
    {
        leaving = true;
        // let the tug read before the screen goes dark
        yield return new WaitForSecondsRealtime(0.25f);
        if (blackout != null)
        {
            blackout.blocksRaycasts = true;
            yield return Fade(blackout, 0f, 1f, fadeOut);
        }
        then();
    }

    private IEnumerator Fade(CanvasGroup group, float from, float to, float seconds)
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / seconds;
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            group.alpha = Mathf.Lerp(from, to, e);
            yield return null;
        }
        group.alpha = to;
    }
}
