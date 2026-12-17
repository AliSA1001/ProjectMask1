using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// haggling at the till. The customer opens low, you name your price. Under their hidden limit they pay it,
// over it they refuse, offer a bit more and lose patience. Their mask is the only tell of how close
// you are to the limit, and how close they are to walking out. Out of patience = no sale, goods back on the shelf
[AddComponentMenu("Shop/Minigames/Haggle Game")]
public class HaggleGame : MinigameScreen
{
    public static HaggleGame instance { get; private set; }

    public enum Outcome
    {
        Pleased,   // they got a price they liked
        Fair,      // paid up, nothing to talk about
        WalkedOut  // no sale (the customer reports the storming out itself)
    }

    // how each haggle ended, the reputation listens to this
    public static event System.Action<Outcome> Finished;

    [Header("Setup")]
    [Tooltip("The haggle settings asset: the mask for each mood, the lines, opening offers, patience and sounds. No haggling happens if empty")]
    [SerializeField] private HaggleSettingsSO settings;

    [Header("Customer")]
    [Tooltip("Image that shows the customer's mask. Swapped for each mood and shakes when they get annoyed")]
    [SerializeField] private Image portrait;
    [Tooltip("Text for the customer's name")]
    [SerializeField] private TMP_Text nameText;
    [Tooltip("Text for what the customer says")]
    [SerializeField] private TMP_Text speechText;

    [Header("Deal")]
    [Tooltip("Text that lists the items in the basket with their rarity, condition and price")]
    [SerializeField] private TMP_Text itemsText;
    [Tooltip("Text for the shelf price of the whole basket")]
    [SerializeField] private TMP_Text listText;
    [Tooltip("Text for what the customer offers right now")]
    [SerializeField] private TMP_Text offerText;
    [Tooltip("Text for the price the player is asking")]
    [SerializeField] private TMP_Text askText;
    [Tooltip("Text for how far the asking price is over or under the shelf price")]
    [SerializeField] private TMP_Text diffText;

    [Header("Buttons")]
    [Tooltip("Lowers the asking price one step, same as A")]
    [SerializeField] private Button minusButton;
    [Tooltip("Raises the asking price one step, same as D")]
    [SerializeField] private Button plusButton;
    [Tooltip("Puts the asking price to the customer, same as E")]
    [SerializeField] private Button askButton;
    [Tooltip("Takes the customer's offer, same as T")]
    [SerializeField] private Button takeButton;
    [Tooltip("Ends it with no deal, the customer walks out. Same as Esc")]
    [SerializeField] private Button refuseButton;

    private readonly PlayerLock playerLock = new PlayerLock();
    private StationAudio audioOut;

    private System.Action<int> sell;
    private System.Action walkOut;
    private int list;
    private int limit;
    private int offer;
    private int ask;
    private int patience;
    private bool playing;
    private int openedFrame;
    private Coroutine shake;
    private Vector2 portraitHome;

    public bool IsPlaying => playing;

    protected override void Awake()
    {
        base.Awake();
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        audioOut = new StationAudio(gameObject);
        if (portrait != null) portraitHome = portrait.rectTransform.anchoredPosition;

        if (minusButton != null) minusButton.onClick.AddListener(() => Nudge(-1));
        if (plusButton != null) plusButton.onClick.AddListener(() => Nudge(1));
        if (askButton != null) askButton.onClick.AddListener(Ask);
        if (takeButton != null) takeButton.onClick.AddListener(TakeOffer);
        if (refuseButton != null) refuseButton.onClick.AddListener(NoDeal);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    public void Begin(Customer who, CheckoutCounter counter)
    {
        if (who == null) return;
        Begin(who.Basket, who.Type, price =>
        {
            if (who == null) return;
            if (ShopManager.instance != null) ShopManager.instance.CompleteSale(who, price);
            who.CompletePurchase();
        }, () =>
        {
            if (who != null) who.WalkOut();
        });
    }

    public bool Begin(IReadOnlyList<ShopUnit> basket, CustomerTypeSO type, System.Action<int> onSale, System.Action onWalkOut)
    {
        if (playing || settings == null || basket == null || basket.Count == 0) return false;

        sell = onSale;
        walkOut = onWalkOut;
        list = Mathf.Max(1, basket.Sum(item => item.Price));

        Vector2 pay = type != null ? type.maxPay : new Vector2(0.95f, 1.3f);
        // a shop with a good name gets away with more
        pay *= ShopReputation.PayMultiplier;
        limit = Mathf.Max(1, Mathf.RoundToInt(list * Random.Range(pay.x, pay.y)));
        offer = Mathf.Clamp(Mathf.RoundToInt(list * Random.Range(settings.openingOffer.x, settings.openingOffer.y)), 1, Mathf.Max(1, limit - 1));
        patience = Random.Range(settings.patience.x, settings.patience.y + 1) + (type != null ? type.hagglePatienceBonus : 0) + ShopReputation.PatienceBonus;
        ask = list;

        playerLock.Lock(true, true);
        playing = true;
        openedFrame = Time.frameCount;

        Show("HAGGLE", "", "A / D  CHANGE PRICE      E  ASK      T  TAKE THEIR OFFER      ESC  NO DEAL");
        if (nameText != null) nameText.text = (type != null ? type.displayName : "Customer").ToUpperInvariant();
        if (itemsText != null) itemsText.text = BasketLines(basket);
        if (listText != null) listText.text = "On the shelf  " + ShopManager.FormatMoney(list);
        SetButtons(true);
        SetMood(settings.calm, settings.Line(settings.calm, offer));
        Refresh();
        return true;
    }

    // one line per item. Rarity colours are made for dark backgrounds, so on the paper card they get darker ink
    private static string BasketLines(IReadOnlyList<ShopUnit> basket)
    {
        var sb = new System.Text.StringBuilder();
        foreach (ShopUnit item in basket)
        {
            RaritySO rarity = item.Rarity;
            ConditionSO condition = item.Wear;
            int price = item.Price;

            sb.Append(item.Name);
            if (rarity != null)
            {
                Color ink = Color.Lerp(rarity.color, Color.black, 0.45f);
                sb.Append("  <color=#").Append(ColorUtility.ToHtmlStringRGB(ink)).Append(">").Append(rarity.DisplayName).Append("</color>");
            }
            if (condition != null) sb.Append("  ").Append(condition.DisplayName);
            // short and a size down, or a cleaned item's line wraps on the card
            if (item.Cleaned > 0) sb.Append(" <size=85%><color=#5d7d48>").Append(item.Cleaned >= 100 ? "spotless" : "cleaned " + item.Cleaned + "%").Append("</color></size>");
            if (item.IsAppraised) sb.Append("  ").Append(item.Appraisal);
            sb.Append("  ").AppendLine(ShopManager.FormatMoney(price));
        }
        return sb.ToString().TrimEnd();
    }

    private void Update()
    {
        if (!playing || Time.frameCount == openedFrame) return;
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (kb == null) return;

        if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) Nudge(-1);
        if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) Nudge(1);
        if (mouse != null)
        {
            float wheel = mouse.scroll.ReadValue().y;
            if (wheel > 0.1f) Nudge(1);
            if (wheel < -0.1f) Nudge(-1);
        }
        if (kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) Ask();
        else if (kb.tKey.wasPressedThisFrame) TakeOffer();
        else if (kb.escapeKey.wasPressedThisFrame) NoDeal();
    }

    private void Nudge(int dir)
    {
        if (!playing) return;
        int stepMoney = Mathf.Max(1, Mathf.RoundToInt(list * settings.step));
        int before = ask;
        ask = Mathf.Max(1, ask + dir * stepMoney);
        if (ask != before) audioOut.Play(Sfx.Pick(settings.priceTick), 0.6f, dir > 0 ? Random.Range(1.04f, 1.1f) : Random.Range(0.9f, 0.96f));
        Refresh();
    }

    private void Refresh()
    {
        if (offerText != null) offerText.text = "They offer  " + ShopManager.FormatMoney(offer);
        if (askText != null) askText.text = ShopManager.FormatMoney(ask);
        if (diffText != null)
        {
            int d = ask - list;
            diffText.text = d == 0 ? "shelf price" : (d > 0 ? "+" : "-") + ShopManager.FormatMoney(Mathf.Abs(d)) + (d > 0 ? " over the shelf" : " under the shelf");
            diffText.color = d >= 0 ? new Color(0.25f, 0.42f, 0.2f) : new Color(0.6f, 0.2f, 0.12f);
        }
    }

    // ---------- the deal ----------

    private void Ask()
    {
        if (!playing) return;
        audioOut.Play(Sfx.Pick(settings.ask), 0.7f);

        if (ask <= offer || ask <= limit)
        {
            HaggleSettingsSO.Mood mood = ask <= limit * 0.92f ? settings.pleased : settings.calm;
            SetMood(mood, settings.Line(mood, ask));
            Finished?.Invoke(mood == settings.pleased ? Outcome.Pleased : Outcome.Fair);
            StartCoroutine(Deal(ask));
            return;
        }

        float ratio = (float)ask / limit;
        HaggleSettingsSO.Mood reaction = ratio <= settings.uneasyUpTo ? settings.uneasy : ratio <= settings.angryAbove ? settings.annoyed : settings.angry;
        patience -= reaction == settings.angry ? 2 : 1;

        if (patience <= 0)
        {
            SetMood(settings.angry, settings.Line(settings.angry, offer));
            StartCoroutine(WalkOut());
            return;
        }

        // they come up a little, never past what they can pay
        offer = Mathf.Min(limit, offer + Mathf.Max(1, Mathf.RoundToInt((limit - offer) * settings.counterStep)));
        // the last refusal before they leave always looks angry, so the player gets a warning
        if (patience == 1 && reaction != settings.angry) reaction = settings.annoyed;
        SetMood(reaction, settings.Line(reaction, offer));
        Refresh();
    }

    private void TakeOffer()
    {
        if (!playing) return;
        SetMood(settings.pleased, settings.Line(settings.pleased, offer));
        Finished?.Invoke(Outcome.Pleased);
        StartCoroutine(Deal(offer));
    }

    private void NoDeal()
    {
        if (!playing) return;
        SetMood(settings.annoyed, settings.Line(settings.annoyed, offer));
        StartCoroutine(WalkOut());
    }

    private IEnumerator Deal(int price)
    {
        playing = false;
        SetButtons(false);
        audioOut.Play(settings.coins);
        Stamp("SOLD  " + ShopManager.FormatMoney(price), new Color(0.27f, 0.45f, 0.22f));

        sell?.Invoke(price);

        yield return new WaitForSecondsRealtime(1.4f);
        Close();
    }

    private IEnumerator WalkOut()
    {
        playing = false;
        SetButtons(false);
        Finished?.Invoke(Outcome.WalkedOut);
        audioOut.Play(settings.walkOut);
        Stamp("NO SALE", new Color(0.6f, 0.17f, 0.1f));
        walkOut?.Invoke();

        yield return new WaitForSecondsRealtime(1.6f);
        Close();
    }

    private void Close()
    {
        sell = null;
        walkOut = null;
        Hide();
        playerLock.Release();
    }

    private void OnDisable()
    {
        // never leave a customer stuck at the till: sell at the shelf price
        if (playing) sell?.Invoke(list);
        playing = false;
        playerLock.Release();
    }

    // ---------- the face ----------

    private void SetMood(HaggleSettingsSO.Mood mood, string line)
    {
        if (mood == null) return;
        if (portrait != null && mood.portrait != null) portrait.sprite = mood.portrait;
        if (speechText != null) speechText.text = string.IsNullOrEmpty(line) ? "" : "“" + line + "”";
        audioOut.Play(mood.sound, 0.9f);

        if (shake != null) StopCoroutine(shake);
        float strength = mood == settings.angry ? 14f : mood == settings.annoyed ? 7f : mood == settings.uneasy ? 3f : 0f;
        shake = StartCoroutine(Shake(strength, mood == settings.pleased));
    }

    private IEnumerator Shake(float strength, bool nod)
    {
        if (portrait == null) yield break;
        RectTransform rt = portrait.rectTransform;
        Vector2 home = portraitHome;

        for (float t = 0f; t < 0.45f; t += Time.unscaledDeltaTime)
        {
            float fade = 1f - t / 0.45f;
            Vector2 offset = nod
                ? new Vector2(0f, Mathf.Sin(t * 30f) * 6f * fade)
                : new Vector2(Mathf.Sin(t * 70f) * strength * fade, 0f);
            rt.anchoredPosition = home + offset;
            yield return null;
        }
        rt.anchoredPosition = home;
        shake = null;
    }

    private void SetButtons(bool on)
    {
        foreach (Button b in new[] { minusButton, plusButton, askButton, takeButton, refuseButton })
            if (b != null) b.interactable = on;
    }
}
