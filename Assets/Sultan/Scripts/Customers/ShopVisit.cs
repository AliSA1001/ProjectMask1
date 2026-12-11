using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Yarn.Unity;
using Random = UnityEngine.Random;

[Serializable]
public sealed class ShopVisit
{
    [SerializeField] private Transform shelvesRoot;
    [SerializeField] private ShopCheckout checkout;
    [SerializeField] private ShopHours hours;
    [SerializeField] private DialogueRunner dialogue;
    [SerializeField] private Transform entrance;
    [SerializeField] private Transform exit;

    private ShopShelf[] shelves;

    public IReadOnlyList<ShopShelf> Shelves => Array.FindAll(shelves ??= shelvesRoot.GetComponentsInChildren<ShopShelf>(true), shelf => shelf.enabled);
    public ShopCheckout Checkout => checkout;
    public Vector3 Entrance => entrance.position;
    public Vector3 Exit => exit.position;
    public string Answer => dialogue.VariableStorage.TryGetValue("$answer", out string answer) ? answer : null;

    public Dictionary<string, float> Memory
    {
        get => dialogue.VariableStorage.GetAllVariables().FloatVariables;
        set
        {
            foreach (var note in value) dialogue.VariableStorage.SetValue(note.Key, note.Value);
        }
    }

    public IEnumerator Talk(string node, ShopCustomer customer, bool carrying)
    {
        VariableStorageBehaviour variables = dialogue.VariableStorage;
        variables.SetValue("$product", customer.Want.SpokenName);
        variables.SetValue("$carrying", carrying);
        variables.SetValue("$searched", customer.Searched);
        variables.SetValue("$onShelf", TryPickGoods(customer.Want, out _, out _));
        variables.SetValue("$patience", customer.Patience);
        variables.SetValue("$mood", customer.Mood);
        variables.SetValue("$hour", hours.Hour);
        variables.SetValue("$answer", string.Empty);
        dialogue.StartDialogue(node).Forget();
        while (dialogue.IsDialogueRunning) yield return null;
    }

    public bool TryPickGoods(ShopProduct want, out ShopShelf shelf, out ShopShelfSlot slot)
    {
        shelf = null;
        slot = null;
        int found = 0;
        foreach (ShopShelf candidateShelf in Shelves)
        foreach (ShopShelfSlot candidate in candidateShelf.Slots)
        {
            if (!candidate.IsAvailable || (want != null && candidate.Unit.Product != want) || Random.Range(0, ++found) != 0) continue;

            shelf = candidateShelf;
            slot = candidate;
        }

        return slot != null;
    }
}
