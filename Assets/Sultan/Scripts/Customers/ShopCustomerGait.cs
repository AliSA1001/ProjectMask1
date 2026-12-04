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

    private ShopCustomer customer;
    private Transform body;
    private Transform head;
    private Transform armLeft;
    private Transform armRight;
    private Transform legLeft;
    private Transform legRight;
    private Quaternion headRest;
    private Quaternion armLeftRest;
    private Quaternion armRightRest;
    private Quaternion legLeftRest;
    private Quaternion legRightRest;
    private Vector3 bodyRest;
    private float distance;
    private float pace;
    private float hold;
    private float seed;

    private void Start()
    {
        customer = GetComponent<ShopCustomer>();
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

        float swing = Mathf.Sin(Mathf.PI * distance / stride);
        legLeft.localRotation = legLeftRest * Quaternion.Euler(swing * legSwing * pace, 0f, 0f);
        legRight.localRotation = legRightRest * Quaternion.Euler(-swing * legSwing * pace, 0f, 0f);
        armLeft.localRotation = armLeftRest * Quaternion.Euler(-swing * armSwing * pace, 0f, 0f);
        armRight.localRotation = armRightRest * Quaternion.Euler(Mathf.Lerp(swing * armSwing * pace, holdAngle, hold), 0f, 0f);

        float lift = (1f - Mathf.Abs(swing)) * bob * pace;
        float breath = Mathf.Sin(Time.time * 1.7f + seed) * 0.004f * (1f - pace);
        body.localPosition = bodyRest + Vector3.up * (lift + breath);
        head.localRotation = headRest * Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.5f + seed) * 14f * (1f - pace), 0f);
    }
}
