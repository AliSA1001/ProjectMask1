using System.Collections.Generic;

public interface IShopCarrier
{
    IReadOnlyList<ShopUnit> Units { get; }
    ShopUnit Next { get; }
    bool IsFull { get; }
    void Hold(ShopUnit unit);
    ShopUnit TakeNext();
    bool Has(ShopProduct product);
    bool TrySelect(ShopProduct product);
    void DescribeLoad(ShopPrompt status);
}
