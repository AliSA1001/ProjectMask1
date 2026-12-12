using System.Collections;
using UnityEngine;

// the brass till on the counter. Every sale rings it and the drawer slides out and back
[AddComponentMenu("Shop/Decor/Cash Register")]
public class CashRegister : MonoBehaviour
{
    [Header("Parts (set up by the Tools > Shop builders)")]
    [Tooltip("Child drawer that slides out on every sale. Optional")]
    [SerializeField] private Transform drawer;
    [Tooltip("how far the drawer comes out, in its parent's space, in metres")]
    [SerializeField] private Vector3 drawerOut = new Vector3(0f, 0f, 0.16f);

    [Header("Sound")]
    [Tooltip("Till rings, one picked at random on every sale")]
    [SerializeField] private AudioClip[] ring;
    [Tooltip("Volume of the ring, 0..1")]
    [Range(0f, 1f)] [SerializeField] private float volume = 0.75f;

    private Vector3 closed;
    private Coroutine running;

    private void Awake()
    {
        if (drawer != null) closed = drawer.localPosition;
    }

    private void Start()
    {
        if (ShopManager.instance != null) ShopManager.instance.OnSaleCompleted += HandleSale;
    }

    private void OnDestroy()
    {
        if (ShopManager.instance != null) ShopManager.instance.OnSaleCompleted -= HandleSale;
    }

    private void HandleSale(Customer customer, int total)
    {
        Sfx.PlayAt(Sfx.Pick(ring), transform.position, volume, Random.Range(0.97f, 1.03f), 16f);
        if (drawer == null) return;
        if (running != null) StopCoroutine(running);
        running = StartCoroutine(Drawer());
    }

    private IEnumerator Drawer()
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.18f)
        {
            drawer.localPosition = Vector3.Lerp(closed, closed + drawerOut, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        yield return new WaitForSeconds(1.4f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
        {
            drawer.localPosition = Vector3.Lerp(closed + drawerOut, closed, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        drawer.localPosition = closed;
        running = null;
    }
}
