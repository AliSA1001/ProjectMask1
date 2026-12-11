using System.Linq;
using UnityEngine;

[RequireComponent(typeof(ShopCustomer))]
public sealed class ShopCustomerGait : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float stride = 0.7f;
    [SerializeField] private float legSwing = 24f;
    [SerializeField] private float armSwing = 15f;
    [SerializeField] private float bob = 0.024f;
    [SerializeField] private float holdAngle = -30f;
    [SerializeField, Min(0.1f)] private float walkSpeed = 1.2f;
    [SerializeField, Min(0f)] private float lookDistance = 4f;

    private ShopCustomer customer;
    private ShopCustomerAudio voice;
    private Transform body;
    private Transform head;
    private Transform armLeft;
    private Transform armRight;
    private Transform legLeft;
    private Transform legRight;
    private Transform held;
    private Quaternion headRest;
    private Quaternion armLeftRest;
    private Quaternion armRightRest;
    private Quaternion legLeftRest;
    private Quaternion legRightRest;
    private Quaternion heldRest;
    private Quaternion lookOffset = Quaternion.identity;
    private Vector3 bodyRest;
    private float distance;
    private float pace;
    private float hold;
    private float idle = 1f;
    private float seed;

    private void Start()
    {
        customer = GetComponent<ShopCustomer>();
        voice = GetComponent<ShopCustomerAudio>();
        seed = Random.value * 10f;
        Transform[] parts = GetComponentsInChildren<Transform>(true);
        Transform Part(string partName) => parts.First(part => part.name == partName);
        body = Part("Body");
        head = Part("Head");
        armLeft = Part("ArmL");
        armRight = Part("ArmR");
        legLeft = Part("LegL");
        legRight = Part("LegR");
        head.SetParent(body, true);
        armLeft.SetParent(body, true);
        armRight.SetParent(body, true);
        Part("HandPoint").SetParent(armRight, true);
        Part("HeadTop").SetParent(head, true);
        bodyRest = body.localPosition;
        headRest = head.localRotation;
        armLeftRest = armLeft.localRotation;
        armRightRest = armRight.localRotation;
        legLeftRest = legLeft.localRotation;
        legRightRest = legRight.localRotation;
    }

    private void LateUpdate()
    {
        float speed = customer.Speed;
        distance += speed * Time.deltaTime;
        pace = Mathf.MoveTowards(pace, Mathf.Clamp01(speed / walkSpeed), Time.deltaTime * 4f);
        hold = Mathf.MoveTowards(hold, customer.IsCarrying ? 1f : 0f, Time.deltaTime * 3f);

        float phase = Mathf.PI * distance / (voice != null ? voice.Stride : stride) - Mathf.PI * 0.5f;
        float swing = Mathf.Sin(phase);
        legLeft.localRotation = legLeftRest * Quaternion.Euler(swing * legSwing * pace, 0f, 0f);
        legRight.localRotation = legRightRest * Quaternion.Euler(-swing * legSwing * pace, 0f, 0f);
        armLeft.localRotation = armLeftRest * Quaternion.Euler(-swing * armSwing * pace, 0f, 0f);
        armRight.localRotation = armRightRest * Quaternion.Euler(Mathf.Lerp(swing * armSwing * pace, holdAngle, hold), 0f, 0f);

        float lift = (1f - Mathf.Abs(swing)) * bob * pace;
        float breath = Mathf.Sin(Time.time * 1.7f + seed) * 0.004f * (1f - pace);
        body.localPosition = bodyRest + Vector3.up * (lift + breath);
        head.localRotation = headRest * Look() * Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.5f + seed) * 14f * (1f - pace) * idle, 0f);

        Transform item = customer.Carried;
        if (item != held)
        {
            held = item;
            if (held != null) heldRest = Quaternion.Inverse(transform.rotation) * held.rotation;
        }
        if (held != null) held.rotation = transform.rotation * Quaternion.Euler(swing * 3f * pace, 0f, Mathf.Sin(phase * 0.5f) * 2f * pace) * heldRest;
    }

    private Quaternion Look()
    {
        Quaternion want = Quaternion.identity;
        Camera view = ViewCamera.Current;
        if (view != null)
        {
            Vector3 to = view.transform.position - head.position;
            if (to.sqrMagnitude < lookDistance * lookDistance && to.sqrMagnitude > 0.04f)
            {
                Vector3 local = body.InverseTransformDirection(to.normalized);
                float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                float pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(local.y, -1f, 1f)) * Mathf.Rad2Deg, -18f, 18f);
                if (Mathf.Abs(yaw) < 110f) want = Quaternion.Euler(pitch, Mathf.Clamp(yaw, -55f, 55f), 0f);
            }
        }

        idle = Mathf.MoveTowards(idle, want == Quaternion.identity ? 1f : 0f, Time.deltaTime);
        lookOffset = Quaternion.Slerp(lookOffset, want, 1f - Mathf.Exp(-Time.deltaTime * 2.5f));
        return lookOffset;
    }
}
