using UnityEngine;

// plays the handling sounds of an item. Reads the ItemSounds asset on the ShopSettings, so every place that picks
// up or puts down stock (loose items, shelf slots, loot boxes) sounds the same
public static class ItemAudio
{
    private static ItemSoundsSO Sounds =>
        ShopManager.instance != null && ShopManager.instance.Settings != null ? ShopManager.instance.Settings.itemSounds : null;

    // sting = the rarity fanfare in the player's ears. Off when someone else (a customer) lifts the item
    public static void Pickup(ShopItem item, Vector3 at, bool sting = true)
    {
        if (!item.IsValid) return;

        ItemSoundsSO sounds = Sounds;
        if (sounds != null)
        {
            ItemSoundsSO.Kind kind = sounds.Get(item.product.soundKind);
            if (kind != null) Sfx.PlayAt(Sfx.Pick(kind.pickup), at, sounds.pickupVolume, Random.Range(0.94f, 1.06f), 10f);
        }

        // the good stuff announces itself
        if (!sting) return;
        RaritySO rarity = ShopManager.instance != null ? ShopManager.instance.Settings.RarityOf(item.product) : item.Rarity;
        if (rarity == null) return;
        if (rarity.pickupSting != null) Sfx.Play(rarity.pickupSting, rarity.stingVolume);
        if (rarity.sparkle)
        {
            Color c = rarity.color;
            c.a = 0.9f;
            WorldFx.Sparkle(at, c, 30, 0.25f, 0.06f);
        }
    }

    public static void Place(ShopItem item, Vector3 at)
    {
        if (!item.IsValid) return;

        ItemSoundsSO sounds = Sounds;
        if (sounds == null) return;
        ItemSoundsSO.Kind kind = sounds.Get(item.product.soundKind);
        if (kind != null) Sfx.PlayAt(Sfx.Pick(kind.place), at, sounds.placeVolume, Random.Range(0.94f, 1.06f), 10f);
    }
}
