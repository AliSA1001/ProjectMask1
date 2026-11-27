using System;
using System.Collections.Generic;

public sealed class ShopPrompt
{
    private readonly List<string> lines = new List<string>();
    private readonly List<(ShopVerb Verb, string Label, Func<bool> Action)> offers = new List<(ShopVerb, string, Func<bool>)>();

    public string Title { get; private set; }
    public IReadOnlyList<string> Lines => lines;
    public IReadOnlyList<(ShopVerb Verb, string Label, Func<bool> Action)> Offers => offers;

    public void Clear()
    {
        Title = null;
        lines.Clear();
        offers.Clear();
    }

    public ShopPrompt SetTitle(string title)
    {
        Title = title;
        return this;
    }

    public ShopPrompt AddLine(string line)
    {
        if (!string.IsNullOrEmpty(line)) lines.Add(line);
        return this;
    }

    public ShopPrompt Offer(ShopVerb verb, string label, Func<bool> action)
    {
        offers.Add((verb, label, action));
        return this;
    }

    public ShopPrompt Offer(ShopVerb verb, string label, Action action) => Offer(verb, label, () => { action(); return true; });
    public void RemoveOffersUsedBy(ShopPrompt other) => offers.RemoveAll(offer => other.offers.Exists(used => used.Verb == offer.Verb));
    public bool Run(ShopVerb verb) => offers.Find(offer => offer.Verb == verb).Action?.Invoke() == true;
}
