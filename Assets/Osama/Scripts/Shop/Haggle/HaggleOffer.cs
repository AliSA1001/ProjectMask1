using UnityEngine;

// goes on the customer prefab next to CoinFlipOffer. Rolls once whether this customer haggles;
// if he does, ringing him up opens the haggling screen instead of a plain sale
[AddComponentMenu("Shop/Minigames/Haggle Offer")]
public class HaggleOffer : MonoBehaviour, ICheckoutInterceptor
{
    private Customer customer;
    private bool wants;
    private bool used;
    private bool rolled;

    public string PromptLine => "Wants to haggle";

    public bool WantsToIntercept
    {
        get
        {
            Roll();
            return wants && !used && HaggleGame.instance != null && customer != null && customer.BasketTotal > 0;
        }
    }

    private void Awake()
    {
        customer = GetComponent<Customer>();
    }

    // rolled late: the spawner hands the customer its type after it is created
    private void Roll()
    {
        if (rolled || customer == null || customer.Type == null) return;
        rolled = true;
        wants = Random.value < customer.Type.haggleChance;
    }

    public void Intercept(Customer c, CheckoutCounter counter)
    {
        used = true;
        HaggleGame.instance.Begin(c, counter);
    }
}
