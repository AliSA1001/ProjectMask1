using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// the player's card book, opened at the table between matches. Every card of the game has its place in it: the ones he
// found lie open, the missing ones still wear their mask. Left click puts a copy in his deck, right click takes it out.
// Closing the book keeps the deck, if it is a right one
[AddComponentMenu("Shop/Cards/Card Book")]
public class CardBook : MonoBehaviour
{
    [Tooltip("One card, copied for every place on a page")]
    [SerializeField] private CardView cardPrefab;
    [Tooltip("The dark page behind the cards. It is held in front of the eyes while the book is open. Optional")]
    [SerializeField] private Transform page;
    [Tooltip("Copied under every card: how often it is in the deck")]
    [SerializeField] private TMP_Text label;
    [Tooltip("Sounds: a card put in or taken out, a page turned")]
    [SerializeField] private CardSoundsSO sounds;
    [Tooltip("A soft light over the open book, off while it is shut. Optional")]
    [SerializeField] private Light lamp;

    [Header("Colours of the words under a card")]
    [SerializeField] private Color inDeck = new Color(0.95f, 0.72f, 0.35f);
    [SerializeField] private Color owned = new Color(0.7f, 0.63f, 0.52f);
    [SerializeField] private Color missing = new Color(0.45f, 0.4f, 0.35f);

    [Header("Layout")]
    [Tooltip("Cards in a row, and rows on a page")]
    [SerializeField] private Vector2Int grid = new Vector2Int(5, 3);
    [Tooltip("Middle of the page as seen from the eyes: right, up, ahead, in metres")]
    [SerializeField] private Vector3 place = new Vector3(-0.135f, -0.01f, 0.5f);
    [Tooltip("From one card to the next, sideways and up, in metres")]
    [SerializeField] private Vector2 spacing = new Vector2(0.13f, 0.172f);
    [Tooltip("Cards on the page, 1 = as printed")]
    [SerializeField, Min(0.1f)] private float size = 0.85f;

    [Header("Keys")]
    [SerializeField] private Key closeKey = Key.B;
    [SerializeField] private Key nextKey = Key.D;
    [SerializeField] private Key backKey = Key.A;

    public bool IsOpen { get; private set; }

    private Camera eyes;
    private CardRulesSO rules;
    private CardTableScreen screen;
    private List<CardSO> all = new List<CardSO>();
    private List<CardSO> deck = new List<CardSO>();
    private readonly List<CardView> views = new List<CardView>();
    private readonly List<TMP_Text> labels = new List<TMP_Text>();
    private int pageIndex;
    private CardView hovered;
    private bool shut;
    private float sayUntil; // a short message covers the line about the deck until then

    private int PerPage => Mathf.Max(1, grid.x * grid.y);
    private int Pages => Mathf.Max(1, (all.Count + PerPage - 1) / PerPage);

    private void Awake()
    {
        if (page != null) page.gameObject.SetActive(false);
        if (label != null) label.gameObject.SetActive(false);
        if (lamp != null) lamp.enabled = false;
    }

    // runs until the player closes the book
    public IEnumerator Open(Camera from, CardRulesSO cardRules, CardOpponentSO opponent, CardTableScreen tableScreen)
    {
        if (IsOpen || cardPrefab == null || from == null || cardRules == null || opponent == null) yield break;
        eyes = from;
        rules = cardRules;
        screen = tableScreen;
        all = CardCollection.Catalogue(rules, opponent);
        deck = CardCollection.Deck(rules, opponent);
        List<CardSO> before = new List<CardSO>(deck);
        IsOpen = true;
        shut = false;
        pageIndex = 0;
        if (page != null) page.gameObject.SetActive(true);
        if (lamp != null) lamp.enabled = true;
        if (screen != null) screen.SetHint("[Click] Put in your deck          [Right click] Take out          [" + backKey + "] [" + nextKey + "] Turn the page          [" + closeKey + "] Close");
        Rustle();
        Lay();

        while (!shut)
        {
            yield return null;
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keys != null && (keys[closeKey].wasPressedThisFrame || keys.escapeKey.wasPressedThisFrame)) break;
            float scroll = mouse != null ? mouse.scroll.ReadValue().y : 0f;
            if ((keys != null && keys[nextKey].wasPressedThisFrame) || scroll < 0f) Turn(1);
            if ((keys != null && keys[backKey].wasPressedThisFrame) || scroll > 0f) Turn(-1);

            if (sayUntil > 0f && Time.time > sayUntil)
            {
                sayUntil = 0f;
                Write();
            }
            Point(mouse);
            if (hovered == null || mouse == null) continue;
            CardSO card = all[pageIndex * PerPage + views.IndexOf(hovered)];
            if (mouse.leftButton.wasPressedThisFrame) PutIn(card);
            else if (mouse.rightButton.wasPressedThisFrame) TakeOut(card);
        }

        // a right deck is kept, a wrong one is forgotten
        string wrong = CardCollection.Wrong(deck, rules);
        if (wrong == null && !Same(deck, before)) CardCollection.SaveDeck(deck);
        Close();
        if (screen == null) yield break;
        if (wrong != null) screen.Note(wrong + " Your old deck stays.", 4f);
        else if (!Same(deck, before)) screen.Note("Your new deck is ready: " + deck.Count + " cards.", 3f);
    }

    // shuts it at once, the deck as it was. Also when the player is pulled out of the chair
    public void Close()
    {
        shut = true;
        if (!IsOpen) return;
        IsOpen = false;
        hovered = null;
        foreach (CardView v in views) if (v != null) v.gameObject.SetActive(false);
        foreach (TMP_Text t in labels) if (t != null) t.gameObject.SetActive(false);
        if (page != null) page.gameObject.SetActive(false);
        if (lamp != null) lamp.enabled = false;
        if (screen != null)
        {
            screen.Info(null);
            screen.Note(null);
        }
        Rustle();
    }

    // ---------------------------------------------------------------- the cards

    private void PutIn(CardSO card)
    {
        int have = CardCollection.Owned(card, rules);
        int used = CardCollection.Count(deck, card);
        if (have == 0) Say("You have not found this card yet.");
        else if (used >= have) Say(have == 1 ? "You own this card once." : "You own this card " + have + " times.");
        else if (deck.Count >= rules.deckMost) Say("Your deck is full: " + rules.deckMost + " cards. Take one out first.");
        else
        {
            deck.Add(card);
            hovered.Flash(new Color(1.2f, 0.85f, 0.4f));
            Snap();
            Write();
            return;
        }
        hovered.Shake();
    }

    private void TakeOut(CardSO card)
    {
        if (!deck.Remove(card))
        {
            hovered.Shake();
            return;
        }
        Snap();
        Write();
    }

    // shows the page: the cards and what is written under them
    private void Lay()
    {
        hovered = null;
        int first = pageIndex * PerPage;
        for (int i = 0; i < PerPage; i++)
        {
            bool used = first + i < all.Count;
            CardView v = View(i);
            v.gameObject.SetActive(used);
            Label(i).gameObject.SetActive(used);
            if (!used) continue;
            CardSO card = all[first + i];
            v.Show(CardCollection.Owned(card, rules) > 0 ? card : null);
            v.Point(false);
            v.Jump(Spot(i, false), eyes.transform.rotation);
            v.transform.localScale = Vector3.one * size;
        }
        Write();
    }

    private void Write()
    {
        int first = pageIndex * PerPage;
        int found = 0;
        foreach (CardSO c in all)
            if (CardCollection.Owned(c, rules) > 0) found++;
        for (int i = 0; i < PerPage && first + i < all.Count; i++)
        {
            CardSO card = all[first + i];
            int have = CardCollection.Owned(card, rules);
            int used = CardCollection.Count(deck, card);
            TMP_Text t = Label(i);
            t.text = have == 0 ? "Not found yet" : "In your deck: " + used + " of " + have;
            t.color = have == 0 ? missing : used > 0 ? inDeck : owned;
            View(i).Grow(have > 0 && used == 0 ? size * 0.92f : size);
        }
        if (screen == null || sayUntil > 0f) return;
        string wrong = CardCollection.Wrong(deck, rules);
        screen.Note("Your deck: " + deck.Count + " cards (" + rules.deckLeast + " to " + rules.deckMost + ")          Found " + found + " of " + all.Count
            + "          Page " + (pageIndex + 1) + " of " + Pages + (wrong != null && deck.Count < rules.deckLeast ? "\n" + wrong : ""));
    }

    private void Turn(int by)
    {
        int to = Mathf.Clamp(pageIndex + by, 0, Pages - 1);
        if (to == pageIndex) return;
        pageIndex = to;
        Rustle();
        Lay();
    }

    // which card the mouse is on: it comes a little closer, the box tells what it is
    private void Point(Mouse mouse)
    {
        CardView over = null;
        if (mouse != null)
        {
            Ray ray = eyes.ScreenPointToRay(mouse.position.ReadValue());
            float nearest = float.MaxValue;
            foreach (CardView v in views)
                if (v.gameObject.activeSelf && v.Hit(ray, out float d) && d < nearest)
                {
                    nearest = d;
                    over = v;
                }
        }
        if (over == hovered) return;
        if (hovered != null) hovered.Point(false);
        hovered = over;
        if (hovered != null) hovered.Point(true);
        if (screen != null) screen.Info(hovered != null ? Explain(all[pageIndex * PerPage + views.IndexOf(hovered)]) : null);
    }

    private string Explain(CardSO card)
    {
        int have = CardCollection.Owned(card, rules);
        if (CardRulesSO.Arabic)
        {
            if (have == 0) return "<size=120%><color=#D9A85A>لم تجدها بعد</color></size>\nاهزم صاحب الطاولة: كل فوز يعطيك بطاقة، والنادرة تأتي أقل.";
            string box = CardTable.Explain(card, card.strength, false);
            if (card.rarity != null) box += "\n" + card.rarity.Coloured(Rarity(card.rarity.DisplayName));
            return box + "\n<color=#B5A07E>تملك منها " + have + "، وفي دكك " + CardCollection.Count(deck, card) + ".</color>";
        }
        if (have == 0) return "<size=120%><color=#D9A85A>Not found yet</color></size>\nWin against the Card Keeper: every win gives you a card. The rare ones come less often.";
        string text = CardTable.Explain(card, card.strength, false);
        if (card.rarity != null) text += "\n" + card.rarity.Coloured(card.rarity.DisplayName);
        return text + "\n<color=#B5A07E>You own it " + (have == 1 ? "once" : have + " times") + ", " + CardCollection.Count(deck, card) + " in your deck.</color>";
    }

    private static string Rarity(string english)
    {
        switch (english)
        {
            case "Common": return "عادية";
            case "Uncommon": return "غير شائعة";
            case "Rare": return "نادرة";
            case "Epic": return "فريدة";
            case "Legendary": return "أسطورية";
            default: return english;
        }
    }

    // place i on the page. 'up' = the one under the mouse comes a bit closer
    private Vector3 Spot(int i, bool up)
    {
        int column = i % grid.x, row = i / grid.x;
        Vector3 local = place + new Vector3((column - (grid.x - 1) * 0.5f) * spacing.x, ((grid.y - 1) * 0.5f - row) * spacing.y, up ? -0.03f : 0f);
        return eyes.transform.TransformPoint(local);
    }

    private void LateUpdate()
    {
        if (!IsOpen || eyes == null) return;
        Transform e = eyes.transform;
        if (page != null) page.SetPositionAndRotation(e.TransformPoint(new Vector3(0f, 0f, place.z + 0.06f)), e.rotation);
        if (lamp != null) lamp.transform.position = e.TransformPoint(new Vector3(place.x, 0.14f, 0.12f));
        for (int i = 0; i < views.Count; i++)
            if (views[i].gameObject.activeSelf) views[i].Rest(Spot(i, views[i] == hovered), e.rotation);
        for (int i = 0; i < labels.Count && i < views.Count; i++)
        {
            if (!labels[i].gameObject.activeSelf) continue;
            Transform v = views[i].transform;
            labels[i].transform.SetPositionAndRotation(v.position - e.up * (CardView.Size.y * v.localScale.y * 0.5f + 0.011f) - e.forward * 0.002f, e.rotation);
        }
    }

    // ---------------------------------------------------------------- bits and pieces

    private CardView View(int i)
    {
        while (views.Count <= i)
        {
            CardView v = Instantiate(cardPrefab, transform);
            foreach (Renderer r in v.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            views.Add(v);
        }
        return views[i];
    }

    private TMP_Text Label(int i)
    {
        while (labels.Count <= i)
        {
            TMP_Text t = Instantiate(label, transform);
            labels.Add(t);
        }
        return labels[i];
    }

    private void Say(string text)
    {
        if (screen != null) screen.Note(text, 2.5f);
        sayUntil = Time.time + 2.5f;
    }

    private void Snap()
    {
        if (sounds != null) Sfx.Play(Sfx.Pick(sounds.place), sounds.volume * 0.7f);
    }

    private void Rustle()
    {
        if (sounds != null) Sfx.Play(Sfx.Pick(sounds.flip), sounds.volume * 0.7f);
    }

    private static bool Same(List<CardSO> a, List<CardSO> b)
    {
        if (a.Count != b.Count) return false;
        var rest = new List<CardSO>(b);
        foreach (CardSO c in a)
            if (!rest.Remove(c)) return false;
        return true;
    }
}
