using System;
using UnityEngine;
using UnityEngine.InputSystem;

// runs one double or nothing session at the checkout.
//
// the important bit: the result is rolled BEFORE the coin moves, and the animation is told what to show.
// doing it the other way round (real physics, read whatever face ends up on top) means we cannot control
// the odds at all, and the coin loves to land on its edge or roll off the table
[AddComponentMenu("Shop/Minigames/Coin Flip Game")]
public class CoinFlipGame : MonoBehaviour
{
    public enum Step
    {
        Idle,
        Offer,       // he made the offer, waiting for the player
        Flipping,    // coin is in the air
        PushOrTake,  // player won this round, can stop or go again
        Done
    }

    public static CoinFlipGame instance { get; private set; }

    [Header("Setup")]
    [Tooltip("The coin flip settings asset: the odds, how many rounds, cheaters. Empty = no coin is flipped, taking the bet just takes the normal price")]
    [SerializeField] private CoinFlipSettingsSO settings;
    [Tooltip("the thing that tosses the coin. Leave empty and the flip resolves instantly, handy for testing")]
    [SerializeField] private MonoBehaviour presenterBehaviour;
    [Tooltip("switched off while the coin is in the air so the player cannot walk off mid flip. Movement and PlayerInteraction go here")]
    [SerializeField] private Behaviour[] disableDuringFlip;

    [Header("Keys, until we add real input actions")]
    [Tooltip("Takes the bet, or flips again after a win. Keep Accept Key Name on the Coin Flip UI the same")]
    [SerializeField] private Key acceptKey = Key.E;
    [Tooltip("Refuses the bet, or takes the money and stops. Keep Decline Key Name on the Coin Flip UI the same")]
    [SerializeField] private Key declineKey = Key.Q;

    public Step CurrentStep { get; private set; } = Step.Idle;
    public int Pot { get; private set; }
    public int Round { get; private set; }
    public int LossStreak { get; private set; }
    public Customer Customer { get; private set; }
    public bool AgainstCheater => offer != null && offer.IsCheater;
    public bool LastRoundWon { get; private set; }

    public event Action OnStepChanged;
    public event Action<bool> OnFlipResolved;  // true means the player won that round
    public event Action<int> OnSessionEnded;   // how much he actually walked away with

    private ICoinPresenter presenter;
    private CoinFlipOffer offer;
    private bool[] wasEnabled;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;

        presenter = presenterBehaviour as ICoinPresenter;
        if (presenterBehaviour != null && presenter == null)
            Debug.LogWarning("presenter does not implement ICoinPresenter, the coin will resolve with no animation", this);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Update()
    {
        if (CurrentStep != Step.Offer && CurrentStep != Step.PushOrTake) return;
        if (Keyboard.current == null) return;

        if (Keyboard.current[acceptKey].wasPressedThisFrame) Accept();
        else if (Keyboard.current[declineKey].wasPressedThisFrame) Decline();
    }

    // called by CoinFlipOffer when the player tries to ring up a customer who wants to gamble
    public void Begin(Customer customer, CheckoutCounter counter, CoinFlipOffer coinOffer)
    {
        if (CurrentStep != Step.Idle || customer == null) return;

        Customer = customer;
        offer = coinOffer;
        Pot = customer.BasketTotal;
        Round = 0;

        SetStep(Step.Offer);
    }

    // take the bet, or push again after a win
    public void Accept()
    {
        if (CurrentStep != Step.Offer && CurrentStep != Step.PushOrTake) return;
        if (settings == null) { Finish(Pot); return; }

        Round++;
        bool won = UnityEngine.Random.value < settings.GetWinChance(Round, AgainstCheater, LossStreak);

        SetStep(Step.Flipping);
        SetPlayerFrozen(true);

        if (presenter != null) presenter.Play(won, () => Resolve(won));
        else Resolve(won);
    }

    // refuse the bet, or take the money and stop
    public void Decline()
    {
        if (CurrentStep != Step.Offer && CurrentStep != Step.PushOrTake) return;
        Finish(Pot);
    }

    private void Resolve(bool won)
    {
        SetPlayerFrozen(false);
        LastRoundWon = won;

        if (won)
        {
            Pot *= 2;
            LossStreak = 0;
        }
        else
        {
            Pot = 0;
            LossStreak++;
        }

        OnFlipResolved?.Invoke(won);

        // lost it all, or he already pushed as far as the rules allow
        if (!won || Round >= settings.maxRounds) Finish(Pot);
        else SetStep(Step.PushOrTake);
    }

    private void Finish(int payout)
    {
        SetStep(Step.Done);

        // the customer walks out with the goods either way, he just may not have paid for them
        if (ShopManager.instance != null) ShopManager.instance.CompleteSale(Customer, payout);
        if (Customer != null) Customer.CompletePurchase();

        OnSessionEnded?.Invoke(payout);

        Customer = null;
        offer = null;
        Pot = 0;
        Round = 0;
        SetStep(Step.Idle);
    }

    private void SetStep(Step step)
    {
        CurrentStep = step;
        OnStepChanged?.Invoke();
    }

    // only switch back on what we switched off, so we do not wake up something that was already disabled
    private void SetPlayerFrozen(bool frozen)
    {
        if (disableDuringFlip == null || disableDuringFlip.Length == 0) return;

        if (frozen)
        {
            wasEnabled = new bool[disableDuringFlip.Length];
            for (int i = 0; i < disableDuringFlip.Length; i++)
            {
                if (disableDuringFlip[i] == null) continue;
                wasEnabled[i] = disableDuringFlip[i].enabled;
                disableDuringFlip[i].enabled = false;
            }
            return;
        }

        if (wasEnabled == null) return;
        for (int i = 0; i < disableDuringFlip.Length && i < wasEnabled.Length; i++)
        {
            if (disableDuringFlip[i] == null) continue;
            disableDuringFlip[i].enabled = wasEnabled[i];
        }
        wasEnabled = null;
    }
}
