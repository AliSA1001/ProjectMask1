public interface IShopCarrier
{
    ShopUnit Next { get; }
    bool CanHold(ShopUnit unit);
    string ExplainRefusal(ShopUnit unit);
    void Hold(ShopUnit unit);
    ShopUnit TakeNext();
    void DescribeLoad(ShopPrompt status);
}
