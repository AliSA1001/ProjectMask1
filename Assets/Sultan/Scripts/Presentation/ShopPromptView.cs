using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

public sealed class ShopPromptView : MonoBehaviour
{
    [SerializeField] private ShopInteractor interactor;
    [SerializeField] private GameObject promptPanel;
    [SerializeField] private TMP_Text promptText;
    [SerializeField] private GameObject loadPanel;
    [SerializeField] private TMP_Text loadText;
    [SerializeField] private Color keyColor = new Color(0.96f, 0.8f, 0.46f);
    [SerializeField] private Color detailColor = new Color(0.86f, 0.82f, 0.74f);

    private readonly List<string> sections = new List<string>();

    private void LateUpdate()
    {
        Show(interactor.Prompt, promptPanel, promptText);
        Show(interactor.Load, loadPanel, loadText);
    }

    private void Show(ShopPrompt prompt, GameObject panel, TMP_Text text)
    {
        sections.Clear();
        if (!string.IsNullOrEmpty(prompt.Title)) sections.Add($"<b>{prompt.Title}</b>");
        if (prompt.Lines.Count > 0) sections.Add($"<size=86%>{ShopText.Colored(string.Join("\n", prompt.Lines), detailColor)}</size>");
        if (prompt.Offers.Count > 0) sections.Add(string.Join("     ", prompt.Offers.Select(offer => Format(offer.Verb, offer.Label))));
        text.text = string.Join("\n", sections);
        panel.SetActive(sections.Count > 0);
    }

    private string Format(ShopVerb verb, string label) => ShopText.Colored($"[{interactor.KeyFor(verb)}]", keyColor) + " " + label;
}
