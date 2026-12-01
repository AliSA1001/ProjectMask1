using System;

// everything you can buy for the shop itself: shelves for the empty spots, and expansions for
// the shelves you already have. Money goes through the ShopManager like every other payment.
// static on purpose, there is nothing to put in the scene. The book UI calls these, and so can
// anything else later (a quest that gives a free shelf, say)
public static class ShopLedger
{
    public static event Action OnChanged;

    public static int Money => ShopManager.instance != null ? ShopManager.instance.Money : 0;

    // no ShopManager in the scene (a test scene) means everything is free, same as the cup game
    public static bool CanAfford(int price)
    {
        return ShopManager.instance == null || ShopManager.instance.Money >= price;
    }

    public static bool TryBuy(ShelfSpot spot)
    {
        if (spot == null || spot.IsOwned) return false;
        if (!Pay(spot.Price)) return false;

        spot.Build();
        OnChanged?.Invoke();
        return true;
    }

    public static bool TryExpand(Shelf shelf)
    {
        if (shelf == null || !shelf.CanExpand) return false;
        if (!Pay(shelf.NextExpansionCost)) return false;

        shelf.Expand();
        OnChanged?.Invoke();
        return true;
    }

    private static bool Pay(int price)
    {
        if (ShopManager.instance == null) return true;
        return ShopManager.instance.TrySpend(price);
    }
}
