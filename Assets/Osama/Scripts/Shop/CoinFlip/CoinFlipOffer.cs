using UnityEngine;

// goes on the customer prefab. Rolls once whether this customer wants to gamble and whether he cheats.
// the cheater tell is the whole point: a player who looks at the mask before saying yes does better
[AddComponentMenu("Shop/Minigames/Coin Flip Offer")]
public class CoinFlipOffer : MonoBehaviour, ICheckoutInterceptor
{
    [Header("Setup")]
    [Tooltip("The coin flip settings asset: how often a customer wants to bet, the smallest basket worth it, and how often he cheats. Never offers if empty")]
    [SerializeField] private CoinFlipSettingsSO settings;

    [Header("Tell")]
    [Tooltip("only switched on for a cheater. A cracked mask, a glow, whatever art we end up with")]
    [SerializeField] private GameObject cheaterTell;
    [Tooltip("optional, tints the mask a bit on a cheater")]
    [SerializeField] private Renderer maskRenderer;
    [Tooltip("Colour the mask gets on a cheater. Needs Mask Renderer")]
    [SerializeField] private Color cheaterMaskTint = new Color(0.78f, 0.72f, 0.55f);

    public bool IsCheater { get; private set; }

    private bool wantsToOffer;
    private bool used;
    private Customer customer;

    public bool WantsToIntercept
    {
        get
        {
            if (used || !wantsToOffer) return false;
            if (settings == null || CoinFlipGame.instance == null) return false;
            // the basket only fills up while he shops, so this has to be checked late, not in Start
            return customer != null && customer.BasketTotal >= settings.minBasketForOffer;
        }
    }

    private void Awake()
    {
        customer = GetComponent<Customer>();
    }

    private void Start()
    {
        if (settings == null) return;

        wantsToOffer = Random.value < settings.offerChance;
        IsCheater = wantsToOffer && Random.value < settings.cheaterChance;

        if (cheaterTell != null) cheaterTell.SetActive(IsCheater);
        if (IsCheater && maskRenderer != null) maskRenderer.material.color = cheaterMaskTint;
    }

    public string PromptLine => "He wants to make a bet";

    public void Intercept(Customer customer, CheckoutCounter counter)
    {
        used = true;
        CoinFlipGame.instance.Begin(customer, counter, this);
    }
}
