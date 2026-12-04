using System;
using UnityEngine;
using Random = UnityEngine.Random;

public sealed class ShopSoundboard : MonoBehaviour
{
    [SerializeField] private ShopHours hours;
    [SerializeField] private ShopCheckout checkout;
    [SerializeField] private ShopCustomerSpawner spawner;
    [SerializeField] private ShopInteractor interactor;
    [SerializeField] private ShopDoor door;
    [SerializeField] private ShopSupplyChute chute;
    [SerializeField] private AudioSource voice;
    [SerializeField] private AudioClip shopOpened;
    [SerializeField] private AudioClip shopClosed;
    [SerializeField] private AudioClip doorBell;
    [SerializeField] private AudioClip register;
    [SerializeField] private AudioClip coins;
    [SerializeField] private AudioClip pleased;
    [SerializeField] private AudioClip grumble;
    [SerializeField] private AudioClip delivery;
    [SerializeField] private AudioClip[] handling = Array.Empty<AudioClip>();
    [SerializeField, Range(0f, 1f)] private float handlingVolume = 0.45f;

    private void OnEnable()
    {
        hours.Opened += PlayOpened;
        hours.Closed += PlayClosed;
        checkout.Sold += PlaySale;
        spawner.CustomerLeft += PlayDeparture;
        interactor.Acted += PlayHandling;
        door.StartedOpening += PlayBell;
        chute.Dropped += PlayDrop;
    }

    private void OnDisable()
    {
        hours.Opened -= PlayOpened;
        hours.Closed -= PlayClosed;
        checkout.Sold -= PlaySale;
        spawner.CustomerLeft -= PlayDeparture;
        interactor.Acted -= PlayHandling;
        door.StartedOpening -= PlayBell;
        chute.Dropped -= PlayDrop;
    }

    private void PlayOpened(ShopHours source) => Play(shopOpened);
    private void PlayClosed(ShopHours source) => Play(shopClosed);
    private void PlayBell(ShopDoor source) => PlayAt(doorBell, source.transform.position, 0.8f);
    private void PlayDrop(int amount) => Play(delivery, 0.7f);

    private void PlaySale(ShopSale sale)
    {
        PlayAt(register, checkout.CounterPosition);
        if (sale.Tip <= 0) return;

        PlayAt(coins, checkout.CounterPosition, 0.8f);
        PlayAt(pleased, sale.Customer.transform.position, 0.9f);
    }

    private void PlayDeparture(ShopCustomer customer, ShopDeparture reason)
    {
        if (reason == ShopDeparture.LostPatience || reason == ShopDeparture.FoundNothing)
            PlayAt(grumble, customer.transform.position);
    }

    private void PlayHandling(ShopInteractor source, ShopVerb verb)
    {
        if (handling.Length > 0) Play(handling[Random.Range(0, handling.Length)], handlingVolume);
    }

    private void Play(AudioClip clip, float volume = 1f)
    {
        if (clip != null) voice.PlayOneShot(clip, volume);
    }

    private static void PlayAt(AudioClip clip, Vector3 position, float volume = 1f)
    {
        if (clip != null) AudioSource.PlayClipAtPoint(clip, position, volume);
    }
}
