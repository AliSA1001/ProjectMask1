using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class DayHUD : MonoBehaviour
{
    [Header("Clock")]
    [SerializeField] private TMP_Text timeText;
    [Tooltip("The clock moves in steps of this many minutes")]
    [SerializeField, Range(1, 60)] private int minuteStep = 5;
    [Tooltip("What the clock says at night. Leave empty to show nothing")]
    [SerializeField] private string nightTimeText = "";

    [Header("Sky")]
    [SerializeField] private Image skyBack;
    [SerializeField] private Image skyFront;
    [Tooltip("The 12 sky pictures, 01 to 12")]
    [SerializeField] private Sprite[] skies = new Sprite[0];
    [Tooltip("The hour of each sky, in the same order as the pictures. 16.5 = 16:30")]
    [SerializeField] private float[] skyHours = { 4.5f, 5.25f, 6f, 8f, 12f, 15f, 16.5f, 17.5f, 18f, 18.5f, 19.5f, 23f };
    [Tooltip("Night has no clock, so the sky stays at this hour all night")]
    [SerializeField, Range(0f, 24f)] private float nightHour = 23f;

    [Header("Sun")]
    [SerializeField] private Image sun;
    [Tooltip("The sun fades out between these two hours")]
    [SerializeField] private Vector2 sunSets = new Vector2(17f, 18f);
    [Tooltip("Off: the sun stays where you put it. On: it goes from Rise Point to Set Point during the day")]
    [SerializeField] private bool sunMoves;
    [SerializeField] private Vector2 risePoint = new Vector2(-220f, -20f);
    [SerializeField] private Vector2 setPoint = new Vector2(220f, -20f);
    [Tooltip("How far it goes up in the middle of the day. A minus number makes it go down")]
    [SerializeField] private float arcHeight = -25f;

    [Header("Moon")]
    [SerializeField] private Image moon;
    [Tooltip("Same moon pictures as the Day Transition, so both show the same moon")]
    [SerializeField] private Sprite[] moonPhases = new Sprite[0];
    [Tooltip("Same number as in the Day Transition")]
    [SerializeField, Min(1)] private int firstNightMoon = 1;
    [SerializeField, Min(0.01f)] private float moonFade = 1.5f;

    [Header("Day")]
    [SerializeField] private TMP_Text dayText;
    [SerializeField] private string dayWord = "DAY";
    [SerializeField] private string nightWord = "NIGHT";
    [SerializeField] private bool romanNumbers = true;

    [Header("Money")]
    [SerializeField] private TMP_Text moneyText;
    [Tooltip("Coins per second when the money counts up or down. 0 = jump straight to the new number")]
    [SerializeField, Min(0f)] private float moneyCountSpeed = 60f;

    private int shownDay = -1;
    private bool shownNight;
    private int moonDay = -1;
    private float moonShown;
    private float countedMoney = -1f;
    private int shownMoney = int.MinValue;

    private void Update()
    {
        DayCycleManager cycle = DayCycleManager.Instance;
        if (cycle != null)
        {
            bool night = cycle.IsNight;
            UpdateClock(night, cycle.CurrentHour);
            UpdateSky(night ? nightHour : cycle.CurrentHour);
            UpdateSun(night, cycle);
            UpdateMoon(night, cycle.Day);
            UpdateDayText(night, cycle.Day);
        }
        UpdateMoney();
    }

    private void UpdateClock(bool night, float hour)
    {
        if (timeText == null) return;

        string text = nightTimeText;
        if (!night)
        {
            int minutes = Mathf.FloorToInt(hour * 60f + 0.01f);
            minutes -= minutes % minuteStep;
            text = (minutes / 60 % 24).ToString("00") + ":" + (minutes % 60).ToString("00");
        }
        if (timeText.text != text) timeText.text = text;
    }

    private void UpdateSky(float hour)
    {
        int count = Mathf.Min(skies.Length, skyHours.Length);
        if (skyBack == null || count == 0) return;

        // the last sky that already started; before the first one it is still last night's sky
        int now = count - 1;
        for (int i = 0; i < count; i++)
        {
            if (hour >= skyHours[i]) now = i;
        }
        int next = (now + 1) % count;

        float length = skyHours[next] - skyHours[now];
        if (length <= 0f) length += 24f;
        float passed = hour - skyHours[now];
        if (passed < 0f) passed += 24f;

        skyBack.sprite = skies[now];
        if (skyFront != null)
        {
            skyFront.sprite = skies[next];
            SetAlpha(skyFront, Mathf.Clamp01(passed / length));
        }
    }

    private void UpdateSun(bool night, DayCycleManager cycle)
    {
        if (sun == null) return;

        SetAlpha(sun, night ? 0f : Mathf.InverseLerp(sunSets.y, sunSets.x, cycle.CurrentHour));

        if (sunMoves && !night)
        {
            float time = Mathf.Clamp01(cycle.MorningTimer / cycle.MorningLength);
            sun.rectTransform.anchoredPosition = Vector2.Lerp(risePoint, setPoint, time) + Vector2.up * Mathf.Sin(time * Mathf.PI) * arcHeight;
        }
    }

    private void UpdateMoon(bool night, int day)
    {
        if (moon == null) return;

        moonShown = Mathf.MoveTowards(moonShown, night ? 1f : 0f, Time.unscaledDeltaTime / moonFade);
        SetAlpha(moon, moonShown);

        if (moonPhases.Length > 0 && moonDay != day)
        {
            moonDay = day;
            int count = moonPhases.Length;
            moon.sprite = moonPhases[((day + firstNightMoon - 2) % count + count) % count];
        }
    }

    private void UpdateDayText(bool night, int day)
    {
        if (dayText == null || (day == shownDay && night == shownNight)) return;
        shownDay = day;
        shownNight = night;
        dayText.text = (night ? nightWord : dayWord) + " " + (romanNumbers ? Roman(day) : day.ToString());
    }

    private void UpdateMoney()
    {
        if (moneyText == null) return;

        int gold = Wallet.Gold;
        if (countedMoney < 0f || moneyCountSpeed <= 0f)
        {
            countedMoney = gold;
        }
        else
        {
            // big jumps count faster so they never take more than about half a second
            float speed = Mathf.Max(moneyCountSpeed, Mathf.Abs(gold - countedMoney) * 2f);
            countedMoney = Mathf.MoveTowards(countedMoney, gold, speed * Time.unscaledDeltaTime);
        }

        int show = Mathf.RoundToInt(countedMoney);
        if (show == shownMoney) return;
        shownMoney = show;
        moneyText.text = show.ToString();
    }

    private static void SetAlpha(Image image, float alpha)
    {
        Color color = image.color;
        if (Mathf.Approximately(color.a, alpha)) return;
        color.a = alpha;
        image.color = color;
    }

    private static string Roman(int number)
    {
        if (number <= 0 || number >= 4000) return number.ToString();

        int[] values = { 1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1 };
        string[] letters = { "M", "CM", "D", "CD", "C", "XC", "L", "XL", "X", "IX", "V", "IV", "I" };
        string result = "";
        for (int i = 0; i < values.Length; i++)
        {
            while (number >= values[i])
            {
                result += letters[i];
                number -= values[i];
            }
        }
        return result;
    }

#if UNITY_EDITOR
    private void Reset()
    {
        FillPictures();
    }

    [ContextMenu("Fill pictures")]
    private void FillPictures()
    {
        Undo.RecordObject(this, "Fill pictures");

        Sprite[] foundSkies = LoadSprites("Assets/juri/UI/HUD/Sky");
        if (foundSkies.Length > 0) skies = foundSkies;
        else Debug.LogWarning("DayHUD: no sky pictures inside Assets/juri/UI/HUD/Sky");

        Sprite[] foundMoons = LoadSprites("Assets/juri/UI/Transition/Moon");
        if (foundMoons.Length > 0) moonPhases = foundMoons;
        else Debug.LogWarning("DayHUD: no moon pictures inside Assets/juri/UI/Transition/Moon");

        EditorUtility.SetDirty(this);
    }

    private static Sprite[] LoadSprites(string folder)
    {
        if (!AssetDatabase.IsValidFolder(folder)) return new Sprite[0];

        List<string> paths = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Sprite", new[] { folder }))
        {
            paths.Add(AssetDatabase.GUIDToAssetPath(guid));
        }
        paths.Sort(System.StringComparer.Ordinal);

        List<Sprite> sprites = new List<Sprite>();
        foreach (string path in paths)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null) sprites.Add(sprite);
        }
        return sprites.ToArray();
    }
#endif
}
