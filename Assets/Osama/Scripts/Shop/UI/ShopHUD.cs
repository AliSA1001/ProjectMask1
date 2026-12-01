using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// money, what the player is carrying, open/closed and a little "+$17" when a sale goes through.
// All fields are optional, leave one empty and it gets skipped
public class ShopHUD : MonoBehaviour
{
    [SerializeField] private TMP_Text moneyText;
    [SerializeField] private TMP_Text carryText;
    [SerializeField] private TMP_Text shopStateText;
    [SerializeField] private TMP_Text saleText;
    [SerializeField] private float salePopupTime = 2.5f;

    private Coroutine saleRoutine;

    private void Start()
    {
        if (ShopManager.instance != null)
        {
            ShopManager.instance.OnMoneyChanged += UpdateMoney;
            ShopManager.instance.OnOpenChanged += UpdateShopState;
            ShopManager.instance.OnSaleCompleted += ShowSale;
            UpdateMoney(ShopManager.instance.Money);
            UpdateShopState(ShopManager.instance.IsOpen);
        }

        if (PlayerCarry.instance != null)
            PlayerCarry.instance.OnChanged += UpdateCarry;

        if (saleText != null) saleText.gameObject.SetActive(false);
        UpdateCarry();
    }

    private void OnDestroy()
    {
        if (ShopManager.instance != null)
        {
            ShopManager.instance.OnMoneyChanged -= UpdateMoney;
            ShopManager.instance.OnOpenChanged -= UpdateShopState;
            ShopManager.instance.OnSaleCompleted -= ShowSale;
        }
        if (PlayerCarry.instance != null) PlayerCarry.instance.OnChanged -= UpdateCarry;
    }

    private void UpdateMoney(int money)
    {
        if (moneyText != null) moneyText.text = ShopManager.FormatMoney(money);
    }

    private void UpdateShopState(bool open)
    {
        if (shopStateText != null) shopStateText.text = open ? "OPEN" : "CLOSED";
    }

    private void ShowSale(Customer customer, int total)
    {
        if (saleText == null) return;

        string who = customer != null && customer.Type != null ? customer.Type.displayName : "Customer";
        saleText.text = $"+{ShopManager.FormatMoney(total)}   {who}";
        saleText.gameObject.SetActive(true);

        if (saleRoutine != null) StopCoroutine(saleRoutine);
        saleRoutine = StartCoroutine(HideSaleLater());
    }

    private IEnumerator HideSaleLater()
    {
        yield return new WaitForSeconds(salePopupTime);
        saleText.gameObject.SetActive(false);
        saleRoutine = null;
    }

    private void UpdateCarry()
    {
        if (carryText == null) return;

        PlayerCarry carry = PlayerCarry.instance;
        if (carry == null || carry.IsEmpty)
        {
            carryText.text = "Hands: empty";
            return;
        }

        // group the same items together: "Old Jar x2, Pistol Ammo". A dirty jar and a clean jar
        // are different items, they sell for different money, so they get their own entry
        List<ShopItem> order = new List<ShopItem>();
        List<int> counts = new List<int>();
        foreach (ShopItem item in carry.Items)
        {
            int at = order.FindIndex(o => o.StacksWith(item));
            if (at >= 0) counts[at]++;
            else
            {
                order.Add(item);
                counts.Add(1);
            }
        }

        List<string> parts = new List<string>();
        for (int i = 0; i < order.Count; i++)
            parts.Add(counts[i] > 1 ? Name(order[i]) + " x" + counts[i] : Name(order[i]));

        carryText.text = $"Hands ({carry.Count}/{carry.Capacity}): {string.Join(", ", parts)}\nNext to place: {Name(carry.Selected)}";
    }

    // the name in its rarity colour, so a Legendary in your hands stands out
    private static string Name(ShopItem item)
    {
        RaritySO rarity = ShopManager.instance != null ? ShopManager.instance.Settings.RarityOf(item.product) : item.Rarity;
        return rarity != null ? rarity.Coloured(item.DisplayName) : item.DisplayName;
    }
}
