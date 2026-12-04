public interface IShopCarrier
{
    ShopUnit Next { get; }
    bool IsFull { get; }
    void Hold(ShopUnit unit);
    ShopUnit TakeNext();
    bool TrySelect(ShopProduct product);
    void DescribeLoad(ShopPrompt status);
}
