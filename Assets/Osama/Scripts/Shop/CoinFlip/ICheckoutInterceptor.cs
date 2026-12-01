// something that wants to butt in at the checkout before the money changes hands.
// CheckoutCounter just asks the customer for one of these, so it never needs to know what the thing is
public interface ICheckoutInterceptor
{
    bool WantsToIntercept { get; }

    // called instead of the normal sale. Whoever takes over has to finish the sale itself
    void Intercept(Customer customer, CheckoutCounter counter);
}
