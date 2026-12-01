using TMPro;
using UnityEngine;

// what the player sees while he is playing against the dealer: the dealer talking,
// the controls and how much he won or lost. All fields are optional, leave one empty and it is skipped
public class CupGameUI : MonoBehaviour
{
    [Tooltip("Found automatically if empty")]
    [SerializeField] private CupGameTable table;
    [Tooltip("Turned on while a round is running, falls back to this object")]
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text dealerText;
    [SerializeField] private TMP_Text hintText;
    [SerializeField] private TMP_Text resultText;
    [SerializeField] private string pickHint = "[A] [D] move     [E] pick";

    private void Start()
    {
        if (table == null) table = FindFirstObjectByType<CupGameTable>();
        if (table != null)
        {
            table.OnStateChanged += HandleState;
            table.OnDealerLine += HandleDealerLine;
            table.OnRoundEnded += HandleRoundEnded;
        }

        HandleState(CupGameState.Idle);
    }

    private void OnDestroy()
    {
        if (table == null) return;

        table.OnStateChanged -= HandleState;
        table.OnDealerLine -= HandleDealerLine;
        table.OnRoundEnded -= HandleRoundEnded;
    }

    private void Update()
    {
        // the clock only matters while he is picking
        if (hintText == null || table == null) return;
        if (table.State != CupGameState.Picking) return;

        hintText.text = table.TimeLeft > 0f
            ? $"{pickHint}     {table.TimeLeft:0.0}s"
            : pickHint;
    }

    private void HandleState(CupGameState state)
    {
        bool playing = state != CupGameState.Idle;

        // only a panel of its own gets switched off, never this object, it still has to listen
        if (panel != null) panel.SetActive(playing);
        if (dealerText != null) dealerText.gameObject.SetActive(playing);
        if (resultText != null) resultText.gameObject.SetActive(playing);
        if (hintText != null) hintText.gameObject.SetActive(state == CupGameState.Picking);
        if (state == CupGameState.Showing && resultText != null) resultText.text = "";
    }

    private void HandleDealerLine(string line)
    {
        if (dealerText != null) dealerText.text = line;
    }

    private void HandleRoundEnded(bool won, int payout)
    {
        if (resultText == null) return;

        resultText.text = won
            ? $"+{ShopManager.FormatMoney(payout)}"
            : $"-{ShopManager.FormatMoney(table != null && table.Settings != null ? table.Settings.bet : 0)}";
        resultText.color = won ? new Color(0.45f, 0.9f, 0.45f) : new Color(0.95f, 0.45f, 0.4f);
    }
}
