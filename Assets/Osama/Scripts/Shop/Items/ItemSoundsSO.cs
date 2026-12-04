using System;
using UnityEngine;

// what kind of thing an item is, for its sounds
public enum ItemSoundKind
{
    Generic,
    Glass,
    Metal,
    Cloth,
    Stone,
    Mirror,
    Wood,
    Paper
}

// the sounds of handling stock: picking something up, the soft clinking and sloshing while you walk with it,
// putting it down on a shelf. One asset, set on ShopSettings (Assets > Create > Shop > Items > Item Sounds)
[CreateAssetMenu(fileName = "ItemSounds", menuName = "Shop/Items/Item Sounds")]
public class ItemSoundsSO : ScriptableObject
{
    // the sounds for one kind of item (glass, metal, cloth...)
    [Serializable]
    public class Kind
    {
        [Tooltip("which kind this row is for. Products pick their kind in Sound Kind")]
        public ItemSoundKind kind;
        [Tooltip("picking it up, a random one of these")]
        public AudioClip[] pickup;
        [Tooltip("one short bit per footstep while carrying")]
        public AudioClip[] carry;
        [Tooltip("putting it down on a shelf, a random one of these")]
        public AudioClip[] place;
    }

    [Tooltip("one row per kind of item. A kind with no row uses the Generic row")]
    public Kind[] kinds;

    [Tooltip("liquid moving in a jar, one bit per footstep, for products marked Sloshes")]
    public AudioClip[] slosh;

    [Header("Volumes")]
    [Tooltip("volume of the pick up sounds, 0..1")]
    [Range(0f, 1f)] public float pickupVolume = 0.75f;
    [Tooltip("volume of the put down sounds, 0..1")]
    [Range(0f, 1f)] public float placeVolume = 0.6f;
    [Tooltip("carry sounds at one item in the hands. More items get a bit louder")]
    [Range(0f, 1f)] public float carryVolume = 0.28f;
    [Tooltip("volume of the slosh at one item in the hands, 0..1. More items get a bit louder")]
    [Range(0f, 1f)] public float sloshVolume = 0.32f;

    public Kind Get(ItemSoundKind kind)
    {
        if (kinds == null) return null;
        Kind generic = null;
        foreach (Kind k in kinds)
        {
            if (k == null) continue;
            if (k.kind == kind) return k;
            if (k.kind == ItemSoundKind.Generic) generic = k;
        }
        return generic;
    }
}
