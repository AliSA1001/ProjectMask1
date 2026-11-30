using System;
using UnityEngine;
using Random = UnityEngine.Random;

public sealed class ShopTestRestock : MonoBehaviour, IShopInteractable
{
    [SerializeField] private ShopStockBox stockBox;
    [SerializeField] private ShopProduct[] products = Array.Empty<ShopProduct>();
    [SerializeField] private Vector2Int amount = new Vector2Int(40, 50);

    public void Describe(ShopInteractor interactor, ShopPrompt prompt) => prompt.SetTitle("Test restock").AddLine("Testing only").Offer(ShopVerb.Use, $"Fill the back room with {amount.x}-{amount.y} items", Restock);

    private void Restock()
    {
        for (int i = Random.Range(amount.x, amount.y + 1); i > 0; i--)
            stockBox.Add(ShopUnit.Loose(products[Random.Range(0, products.Length)]));
    }
}
