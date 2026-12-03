using System;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class ShopDoor : MonoBehaviour, IShopInteractable
{
    [SerializeField] private ShopHours hours;
    [SerializeField] private ShopCustomerSpawner spawner;
    [SerializeField] private Transform[] leaves = Array.Empty<Transform>();
    [SerializeField] private TMP_Text[] signFaces = Array.Empty<TMP_Text>();
    [SerializeField] private string openText = "OPEN";
    [SerializeField] private string closedText = "CLOSED";
    [SerializeField] private float openAngle = -100f;
    [SerializeField, Min(0.05f)] private float swingSeconds = 0.45f;
    [SerializeField] private Vector3 sensorSize = new Vector3(2.4f, 2.2f, 3.6f);

    private readonly Collider[] nearby = new Collider[16];
    private Quaternion[] closedRotations;
    private float openness;
    private bool opening;

    public event Action<ShopDoor> StartedOpening;

    private void Awake() => closedRotations = Array.ConvertAll(leaves, leaf => leaf.localRotation);

    private void Update()
    {
        bool wanted = SomeoneNearby() || (!hours.IsOpen && spawner.Present > 0);
        if (wanted && !opening && openness < 0.05f) StartedOpening?.Invoke(this);
        opening = wanted;
        openness = Mathf.MoveTowards(openness, wanted ? 1f : 0f, Time.deltaTime / swingSeconds);
        float eased = Mathf.SmoothStep(0f, 1f, openness);
        for (int i = 0; i < leaves.Length; i++)
            leaves[i].localRotation = closedRotations[i] * Quaternion.Euler(0f, openAngle * eased, 0f);
        foreach (TMP_Text face in signFaces)
            face.text = hours.IsOpen ? openText : closedText;
    }

    public void Describe(ShopInteractor interactor, ShopPrompt prompt)
    {
        if (hours.IsOpen) prompt.SetTitle("Front door   Open").Offer(ShopVerb.Use, "Close the shop", hours.Close);
        else prompt.SetTitle("Front door   Closed").Offer(ShopVerb.Use, "Open the shop", hours.Open);
    }

    private bool SomeoneNearby()
    {
        Vector3 center = transform.TransformPoint(new Vector3(0f, sensorSize.y * 0.5f, 0f));
        int count = Physics.OverlapBoxNonAlloc(center, sensorSize * 0.5f, nearby, transform.rotation,
            Physics.AllLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (nearby[i] is CharacterController || nearby[i].GetComponentInParent<ShopCustomer>() != null)
                return true;
        return false;
    }
}
