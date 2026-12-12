using TMPro;
using UnityEngine;

// the OPEN / CLOSED board hanging in the shop doorway. Look at it, press E, it turns round and the shop opens or shuts.
// It only asks ShopManager (TryOpen / SetOpen) and shows what ShopManager says, so a menu or a key can open the shop
// the same way, and the board can be swapped for any model without touching the rules.
// Hang it where it can turn freely (a doorway, a beam), not flat on a wall
[AddComponentMenu("Shop/World/Shop Sign")]
public class ShopSign : MonoBehaviour, IInteractable, IInteractionPrompt
{
    [Tooltip("The part that turns round on its chain. The whole sign turns if empty")]
    [SerializeField] private Transform board;
    [Tooltip("Text on both faces of the board. Both always show the shop's state. Can stay empty if the model has the words painted on")]
    [SerializeField] private TMP_Text[] faces;
    [Tooltip("Word shown while the shop is open")]
    [SerializeField] private string openWord = "OPEN";
    [Tooltip("Word shown while the shop is closed")]
    [SerializeField] private string closedWord = "CLOSED";
    [Tooltip("Colour of the open word")]
    [SerializeField] private Color openColor = new Color(0.18f, 0.32f, 0.16f);
    [Tooltip("Colour of the closed word")]
    [SerializeField] private Color closedColor = new Color(0.5f, 0.12f, 0.08f);
    [Tooltip("Seconds the board takes to turn round")]
    [SerializeField, Min(0.05f)] private float turnTime = 0.4f;

    // ShopManager checks this: with a sign in the scene the player opens the shop by hand every morning
    public static int Count { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Count = 0;

    private Quaternion rest;
    private float turn = 1f; // 0..1 while turning, 1 = still
    private bool showingOpen;
    private bool painted;

    private void Awake()
    {
        if (board == null) board = transform;
        rest = board.localRotation;
    }

    private void OnEnable() => Count++;
    private void OnDisable() => Count--;

    private void Start()
    {
        if (ShopManager.instance == null) return;
        ShopManager.instance.OnOpenChanged += Changed;
        showingOpen = ShopManager.instance.IsOpen;
        Paint(showingOpen);
    }

    private void OnDestroy()
    {
        if (ShopManager.instance != null) ShopManager.instance.OnOpenChanged -= Changed;
    }

    public string GetPrompt()
    {
        ShopManager shop = ShopManager.instance;
        if (shop == null) return null;
        if (shop.IsOpen) return "Shop is open\n>Close the shop";
        if (!shop.CanOpen) return "Shop is closed\nOpens again in the morning";
        return "Shop is closed\n>Open the shop";
    }

    public void Interact()
    {
        ShopManager shop = ShopManager.instance;
        if (shop == null || turn < 1f) return;
        if (shop.IsOpen) shop.SetOpen(false);
        else shop.TryOpen();
    }

    // the shop changed, by this sign, by the night or by anything else: turn the board round
    private void Changed(bool open)
    {
        if (open == showingOpen) return;
        showingOpen = open;
        painted = false;
        turn = 0f;
    }

    private void Update()
    {
        if (turn >= 1f) return;

        turn = Mathf.Min(1f, turn + Time.deltaTime / turnTime);
        float s = turn * turn * (3f - 2f * turn);
        board.localRotation = rest * Quaternion.Euler(0f, 180f * s, 0f);

        // swap the words while the board is edge on, nobody sees it happen
        if (s >= 0.5f && !painted) Paint(showingOpen);
        if (turn >= 1f) board.localRotation = rest; // both faces read the same, so it can settle back
    }

    private void Paint(bool open)
    {
        painted = true;
        if (faces == null) return;
        foreach (TMP_Text face in faces)
        {
            if (face == null) continue;
            face.text = open ? openWord : closedWord;
            face.color = open ? openColor : closedColor;
        }
    }
}
