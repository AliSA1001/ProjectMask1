using System.Collections.Generic;
using TMPro;
using UnityEngine;

public sealed class ShopFeed : MonoBehaviour
{
    [SerializeField] private ShopCheckout checkout;
    [SerializeField] private ShopCustomerSpawner spawner;
    [SerializeField] private ShopShift shift;
    [SerializeField] private ShopSupplier supplier;
    [SerializeField] private TMP_Text label;
    [SerializeField, Min(0.5f)] private float holdSeconds = 2.6f;
    [SerializeField, Min(0.2f)] private float backlogSeconds = 0.9f;
    [SerializeField, Min(1f)] private float hintSeconds = 7f;
    [SerializeField, Min(1f)] private float rise = 28f;
    [SerializeField] private Color saleColor = new Color(0.98f, 0.86f, 0.5f);
    [SerializeField] private Color warningColor = new Color(0.95f, 0.5f, 0.42f);
    [SerializeField] private Color noticeColor = new Color(0.86f, 0.9f, 0.96f);

    private readonly Queue<(string text, Color color, float hold)> pending = new Queue<(string, Color, float)>();
    private Vector2 restPosition;
    private float hold;
    private float shownFor = float.PositiveInfinity;

    private void Awake() => restPosition = label.rectTransform.anchoredPosition;

    private void OnEnable()
    {
        checkout.Sold += AnnounceSale;
        spawner.CustomerLeft += AnnounceDeparture;
        shift.Opened += AnnounceOpening;
        shift.ClosingTimeReached += AnnounceClosingTime;
        supplier.Delivered += AnnounceDelivery;
    }

    private void OnDisable()
    {
        checkout.Sold -= AnnounceSale;
        spawner.CustomerLeft -= AnnounceDeparture;
        shift.Opened -= AnnounceOpening;
        shift.ClosingTimeReached -= AnnounceClosingTime;
        supplier.Delivered -= AnnounceDelivery;
    }

    private void Start()
    {
        if (shift.Number == 0) Post("Stock the shelves from the storeroom, then open the front door", noticeColor, hintSeconds);
    }

    private void Update()
    {
        shownFor += Time.deltaTime;
        if (pending.Count > 0 && shownFor >= Mathf.Min(hold, backlogSeconds))
        {
            (label.text, label.color, hold) = pending.Dequeue();
            shownFor = 0f;
        }

        float fadeIn = Mathf.Clamp01(shownFor / 0.15f);
        float fadeOut = Mathf.Clamp01((hold - shownFor) / 0.5f);
        label.alpha = Mathf.Min(fadeIn, fadeOut);
        label.rectTransform.anchoredPosition = restPosition + Vector2.up * (rise * Mathf.Clamp01(shownFor / hold));
    }

    private void Post(string text, Color color, float seconds = 0f) => pending.Enqueue((text, color, seconds > 0f ? seconds : holdSeconds));
    private void AnnounceOpening(ShopShift openedShift) => Post($"Shift {openedShift.Number} has begun", noticeColor);
    private void AnnounceClosingTime(ShopShift source) => Post("Closing time. Close the door when you are ready", noticeColor, hintSeconds);

    private void AnnounceSale(ShopSale sale)
    {
        string text = $"+{ShopText.Money(sale.Total)}   {sale.Unit.Name}";
        if (sale.Tip > 0) text += $"   tip {ShopText.Money(sale.Tip)}";
        if (sale.Bonus > 0) text += $"   demand {ShopText.Money(sale.Bonus)}";
        Post(text, saleColor);
    }

    private void AnnounceDeparture(ShopCustomer customer, ShopDeparture reason)
    {
        if (reason == ShopDeparture.LostPatience) Post("A customer gave up waiting and left", warningColor);
        else if (reason == ShopDeparture.FoundNothing) Post("A customer found nothing to buy", warningColor);
    }

    private void AnnounceDelivery(int staples, IReadOnlyList<ShopProduct> curios)
    {
        if (staples > 0) Post($"Morning delivery: {staples} staples in the stock box", noticeColor);
        foreach (ShopProduct curio in curios)
            Post($"A trader left {ShopText.WithArticle(curio.DisplayName)} on the storeroom rack", saleColor, hintSeconds);
    }
}
