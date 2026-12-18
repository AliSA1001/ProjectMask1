using UnityEngine;

public sealed class ShopHaggleLink : MonoBehaviour
{
    [SerializeField] private ShopCheckout checkout;
    [SerializeField] private HaggleGame game;

    private void OnEnable() => checkout.Haggle = Begin;
    private void OnDisable() => checkout.Haggle = null;

    private bool Begin(ShopCustomer customer)
    {
        customer.Haggles = false;
        return game != null && game.Begin(new[] { customer.Basket }, customer.Type, price => checkout.TryServe(customer, price), () => customer.Leave(ShopDeparture.Declined));
    }
}
