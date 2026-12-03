using TMPro;
using UnityEngine;

// the little panel for the bet: the offer, the result, and the push or take choice.
// every field is optional, leave one empty and it just gets skipped
public class CoinFlipUI : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text bodyText;

    [Header("Key names, just for the text")]
    [SerializeField] private string acceptKeyName = "E";
    [SerializeField] private string declineKeyName = "Q";

    [Header("Colours")]
    [SerializeField] private Color winColor = new Color(0.55f, 1f, 0.55f);
    [SerializeField] private Color loseColor = new Color(1f, 0.45f, 0.4f);
    [SerializeField] private Color neutralColor = new Color(0.93f, 0.82f, 0.6f);

    [Tooltip("how long the win or lose line stays up before the panel goes away")]
    [SerializeField] private float resultHold = 1.6f;

    private CoinFlipGame game;
    private float resultTimer;

    private void Start()
    {
        game = CoinFlipGame.instance;
        if (game == null)
        {
            Debug.LogWarning("CoinFlipUI found no CoinFlipGame in the scene", this);
            Show(false);
            enabled = false;
            return;
        }

        game.OnStepChanged += Refresh;
        game.OnFlipResolved += ShowResult;
        Refresh();
    }

    private void OnDestroy()
    {
        if (game == null) return;

        game.OnStepChanged -= Refresh;
        game.OnFlipResolved -= ShowResult;
    }

    private void Update()
    {
        if (resultTimer <= 0f) return;

        resultTimer -= Time.unscaledDeltaTime;
        if (resultTimer <= 0f) Refresh();
    }

    private void ShowResult(bool won)
    {
        resultTimer = resultHold;
        Show(true);

        if (titleText != null)
        {
            titleText.text = won ? "THE SHOP" : "THE MASK";
            titleText.color = won ? winColor : loseColor;
        }

        if (bodyText == null) return;
        bodyText.text = won
            ? "You won " + ShopManager.FormatMoney(game.Pot)
            : "He takes the goods. You get nothing.";
    }

    private void Refresh()
    {
        // do not stomp on the win or lose line while it is still on screen
        if (resultTimer > 0f) return;

        switch (game.CurrentStep)
        {
            case CoinFlipGame.Step.Offer:
                Show(true);
                SetTitle("DOUBLE OR NOTHING", neutralColor);
                SetBody(Name() + " bets his " + ShopManager.FormatMoney(game.Pot) + "\n"
                        + "[" + acceptKeyName + "] Take the bet    [" + declineKeyName + "] Just pay me");
                break;

            case CoinFlipGame.Step.PushOrTake:
                Show(true);
                SetTitle("PUSH IT?", neutralColor);
                SetBody(ShopManager.FormatMoney(game.Pot) + " on the table, round " + (game.Round + 1) + "\n"
                        + "[" + acceptKeyName + "] Flip again    [" + declineKeyName + "] Take it");
                break;

            default:
                // hidden while the coin is in the air, the toss speaks for itself
                Show(false);
                break;
        }
    }

    private string Name()
    {
        if (game.Customer == null || game.Customer.Type == null) return "He";
        return game.Customer.Type.displayName;
    }

    private void SetTitle(string text, Color color)
    {
        if (titleText == null) return;
        titleText.text = text;
        titleText.color = color;
    }

    private void SetBody(string text)
    {
        if (bodyText != null) bodyText.text = text;
    }

    private void Show(bool visible)
    {
        GameObject target = panel != null ? panel : (bodyText != null ? bodyText.gameObject : null);
        if (target != null) target.SetActive(visible);
    }
}
