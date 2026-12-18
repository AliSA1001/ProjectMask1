using UnityEngine;

public sealed class ShopStationPause : MonoBehaviour
{
    [SerializeField] private LedgerUI ledger;
    [SerializeField] private CupGameTable cups;
    [SerializeField] private Canvas hud;

    private static ShopStationPause current;

    public static bool Active => StationView.AnyOpen || current != null && (current.ledger.IsOpen || current.cups.IsPlaying) || HaggleGame.instance != null && HaggleGame.instance.IsPlaying;

    private void OnEnable() => current = this;
    private void OnDisable() => current = null;
    private void LateUpdate() => hud.enabled = !Active;
}
