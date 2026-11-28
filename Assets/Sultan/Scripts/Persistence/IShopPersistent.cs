public interface IShopPersistent
{
    void Capture(ShopSnapshot snapshot);
    void Restore(ShopSnapshot snapshot);
}
