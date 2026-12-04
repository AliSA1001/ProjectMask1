using System.Collections.Generic;
using TMPro;
using UnityEngine;

public sealed class ShopFeed : MonoBehaviour
{
    [SerializeField] private ShopCheckout checkout;
    [SerializeField] private ShopHours hours;
    [SerializeField] private ShopSupplyChute chute;
    [SerializeField] private TMP_Text label;
    [SerializeField, Min(0.5f)] private float holdSeconds = 2.6f;
    [SerializeField, Min(0.2f)] private float backlogSeconds = 0.9f;
    [SerializeField, Min(1f)] private float hintSeconds = 7f;
    [SerializeField, Min(1f)] private float rise = 28f;
    [SerializeField] private Color saleColor = new Color(0.98f, 0.86f, 0.5f);
    [SerializeField] private Color noticeColor = new Color(0.86f, 0.9f, 0.96f);

    private readonly Queue<(string text, Color color, float hold)> pending = new Queue<(string, Color, float)>();
    private Vector2 restPosition;
    private float hold;
    private float shownFor = float.PositiveInfinity;

    private void Awake() => restPosition = label.rectTransform.anchoredPosition;

    private void OnEnable()
    {
        checkout.Sold += AnnounceSale;
        hours.Closed += AnnounceClosed;
        chute.Dropped += AnnounceDrop;
    }

    private void OnDisable()
    {
        checkout.Sold -= AnnounceSale;
        hours.Closed -= AnnounceClosed;
        chute.Dropped -= AnnounceDrop;
    }

    private void Start()
    {
        if (hours.Day == 0 && hours.Progress == 0f) Post("Stock the shelves from the storeroom, then open the front door", noticeColor, hintSeconds);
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
    private void AnnounceDrop(int amount) => Post((amount == 1 ? "A staple" : $"{amount} staples") + " slid down the supply chute", noticeColor);

    private void AnnounceClosed(ShopHours source)
    {
        if (source.IsDayOver) Post($"It's {ShopText.Clock(source.Hour)}. The shop is closed for the day", noticeColor, hintSeconds);
    }

    private void AnnounceSale(ShopSale sale) =>
        Post($"+{ShopText.Money(sale.Total)}   {sale.Unit.Name}" + (sale.Tip > 0 ? $"   tip {ShopText.Money(sale.Tip)}" : string.Empty), saleColor);
}
