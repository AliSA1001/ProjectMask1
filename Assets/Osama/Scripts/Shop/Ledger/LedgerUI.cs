using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// the shop ledger, a book that fills the whole screen.
// left page: every shelf in the shop and every empty spot still for sale.
// right page: the one you picked, how it looks now next to how the next upgrade looks, the
// upgrade's name, its perks and its price.
//
// it builds its list from whatever is in the scene (ShelfSpots, and plain Shelves dropped in without
// a spot), so a room only needs this prefab and a LedgerBook, nothing to wire per shop.
// mouse works, and so do the keys: W/S or the arrows to move, E or Enter to buy, Esc or Q to close
public class LedgerUI : MonoBehaviour
{
    [Header("Book")]
    [Tooltip("the whole open book, hidden while the ledger is shut")]
    [SerializeField] private GameObject book;
    [SerializeField] private TMP_Text moneyText;
    [SerializeField] private Button closeButton;

    [Header("Left page")]
    [SerializeField] private RectTransform entryList;
    [Tooltip("a hidden row, copied once for every entry")]
    [SerializeField] private LedgerEntryView entryTemplate;
    [SerializeField] private TMP_Text emptyText;

    [Header("Right page")]
    [SerializeField] private TMP_Text detailTitle;
    [SerializeField] private Image nowPreview;
    [SerializeField] private TMP_Text nowName;
    [Tooltip("the arrow, the next picture and its name. Hidden once a shelf is maxed out")]
    [SerializeField] private GameObject nextGroup;
    [SerializeField] private Image nextPreview;
    [SerializeField] private TMP_Text nextName;
    [SerializeField] private TMP_Text featuresText;
    [SerializeField] private TMP_Text priceText;
    [SerializeField] private Button buyButton;
    [SerializeField] private TMP_Text buyLabel;
    [SerializeField] private TMP_Text statusText;
    [Tooltip("shown in the NOW photo of a spot that has no shelf yet (the chalk outline)")]
    [SerializeField] private Sprite emptySpotPicture;

    [Header("Sound (all optional)")]
    [SerializeField] private AudioClip openSound;
    [SerializeField] private AudioClip pageSound;
    [SerializeField] private AudioClip buySound;
    [SerializeField] private AudioClip closeSound;

    [Header("Colours")]
    [SerializeField] private Color okColor = new Color(0.22f, 0.42f, 0.2f);
    [SerializeField] private Color badColor = new Color(0.62f, 0.14f, 0.1f);

    public bool IsOpen { get; private set; }

    private class Entry
    {
        public ShelfSpot spot;   // still for sale
        public Shelf shelf;      // already up, can be upgraded
        public string title;
        public string rowPrice;
        public Sprite rowIcon;

        public Sprite nowSprite;
        public string nowName;
        public Sprite nextSprite;
        public string nextName;
        public bool hasNext;
        public string features;

        public string action;
        public int price;
        public bool canDo;

        public bool SameThingAs(Entry other)
        {
            if (other == null) return false;
            if (spot != null) return spot == other.spot;
            return shelf != null && shelf == other.shelf;
        }
    }

    private readonly List<Entry> entries = new List<Entry>();
    private readonly List<LedgerEntryView> rows = new List<LedgerEntryView>();
    private readonly PlayerLock playerLock = new PlayerLock();
    private int selected;
    private int openedFrame = -1;

    private Entry Current => selected >= 0 && selected < entries.Count ? entries[selected] : null;

    private StationAudio sound;

    private void Awake()
    {
        sound = new StationAudio(gameObject);
        if (book != null) book.SetActive(false);
        if (entryTemplate != null) entryTemplate.gameObject.SetActive(false);
        if (buyButton != null) buyButton.onClick.AddListener(DoSelected);
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        EnsureEventSystem();
    }

    // never leave the player frozen, even if this gets switched off with the book open
    private void OnDisable()
    {
        if (IsOpen) Close();
    }

    public void Open()
    {
        if (IsOpen) return;

        IsOpen = true;
        openedFrame = Time.frameCount;
        selected = 0;

        playerLock.Lock(true, true);
        if (book != null) book.SetActive(true);
        sound.Play(openSound);

        ShopLedger.OnChanged += Rebuild;
        if (ShopManager.instance != null) ShopManager.instance.OnMoneyChanged += HandleMoney;

        ShowStatus("", okColor);
        Rebuild();
    }

    public void Close()
    {
        if (!IsOpen) return;

        IsOpen = false;
        ShopLedger.OnChanged -= Rebuild;
        if (ShopManager.instance != null) ShopManager.instance.OnMoneyChanged -= HandleMoney;

        if (book != null) book.SetActive(false);
        sound.Play(closeSound, 0.8f);
        playerLock.Release();
    }

    private void Update()
    {
        if (!IsOpen) return;

        // the E that opened the book still counts as pressed this frame, do not let it buy anything
        if (Time.frameCount == openedFrame) return;

        Keyboard keys = Keyboard.current;
        if (keys == null) return;

        if (keys.escapeKey.wasPressedThisFrame || keys.qKey.wasPressedThisFrame)
        {
            Close();
            return;
        }

        if (keys.wKey.wasPressedThisFrame || keys.upArrowKey.wasPressedThisFrame) Select(selected - 1);
        if (keys.sKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame) Select(selected + 1);
        if (keys.eKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame) DoSelected();
    }

    // ---------------------------------------------------------------- the list

    private void Rebuild()
    {
        Entry keep = Current;
        BuildEntries();

        // stay on the same shelf after buying it, even though it just moved up the list
        selected = Mathf.Clamp(selected, 0, Mathf.Max(0, entries.Count - 1));
        for (int i = 0; i < entries.Count; i++)
        {
            if (!entries[i].SameThingAs(keep)) continue;
            selected = i;
            break;
        }

        SyncRows();
        ShowDetail();
        HandleMoney(ShopLedger.Money);
    }

    private void BuildEntries()
    {
        entries.Clear();

        // the shelves you have first, then the empty spots still for sale, each group by name
        List<ShelfSpot> spots = new List<ShelfSpot>(ShelfSpot.All);
        spots.Sort((a, b) =>
        {
            int owned = (a.IsOwned ? 0 : 1).CompareTo(b.IsOwned ? 0 : 1);
            return owned != 0 ? owned : string.Compare(a.Label, b.Label, StringComparison.OrdinalIgnoreCase);
        });

        HashSet<Shelf> fromSpots = new HashSet<Shelf>();
        foreach (ShelfSpot spot in spots)
        {
            if (spot.IsOwned)
            {
                fromSpots.Add(spot.Shelf);
                entries.Add(UpgradeEntry(spot.Shelf));
            }
            else
            {
                entries.Add(BuyEntry(spot));
            }
        }

        // shelves someone dropped straight into the scene, they can still be upgraded
        foreach (Shelf shelf in Shelf.All)
            if (!fromSpots.Contains(shelf)) entries.Add(UpgradeEntry(shelf));
    }

    private Entry BuyEntry(ShelfSpot spot)
    {
        ShelfTypeSO type = spot.Type;
        ShelfTypeSO.Level first = type != null ? type.GetLevel(0) : null;

        return new Entry
        {
            spot = spot,
            title = spot.Label,
            rowPrice = type != null ? ShopManager.FormatMoney(spot.Price) : "-",
            rowIcon = type != null ? type.GetPreview(0) : null,

            nowSprite = emptySpotPicture,
            nowName = "Empty spot",
            nextSprite = type != null ? type.GetPreview(0) : null,
            nextName = first != null ? first.name : "Shelf",
            hasNext = true,
            features = first != null ? first.features : "",

            action = "Buy",
            price = spot.Price,
            canDo = type != null
        };
    }

    private Entry UpgradeEntry(Shelf shelf)
    {
        ShelfTypeSO type = shelf.Type;
        ShelfTypeSO.Level now = shelf.CurrentLevel;
        ShelfTypeSO.Level next = shelf.NextLevel;
        string title = string.IsNullOrEmpty(shelf.Label) ? shelf.name : shelf.Label;

        Entry entry = new Entry
        {
            shelf = shelf,
            title = title,
            rowIcon = type != null ? type.GetPreview(shelf.ExpansionLevel) : null,

            nowSprite = type != null ? type.GetPreview(shelf.ExpansionLevel) : null,
            nowName = now != null ? now.name : "Shelf"
        };

        if (next != null)
        {
            entry.nextSprite = type.GetPreview(shelf.ExpansionLevel + 1);
            entry.nextName = next.name;
            entry.hasNext = true;
            entry.features = next.features;
            entry.action = "Upgrade";
            entry.price = shelf.NextExpansionCost;
            entry.canDo = true;
            entry.rowPrice = ShopManager.FormatMoney(entry.price);
        }
        else
        {
            entry.hasNext = false;
            entry.features = (now != null ? now.features + "\n" : "") + "Fully upgraded";
            entry.action = "Maxed";
            entry.canDo = false;
            entry.rowPrice = "MAX";
        }

        return entry;
    }

    private void SyncRows()
    {
        if (entryList == null || entryTemplate == null) return;

        while (rows.Count < entries.Count)
        {
            LedgerEntryView row = Instantiate(entryTemplate, entryList);
            row.gameObject.SetActive(true);
            rows.Add(row);
        }

        for (int i = 0; i < rows.Count; i++)
        {
            bool used = i < entries.Count;
            rows[i].gameObject.SetActive(used);
            if (!used) continue;

            Entry e = entries[i];
            int index = i; // copied for the click below, the loop variable keeps moving
            bool lit = e.canDo && ShopLedger.CanAfford(e.price);
            rows[i].Set(e.title, e.rowPrice, e.rowIcon, lit, i == selected, () => Select(index));
        }

        if (emptyText != null) emptyText.gameObject.SetActive(entries.Count == 0);
    }

    private void Select(int index)
    {
        if (entries.Count == 0) return;

        int before = selected;
        selected = (index + entries.Count) % entries.Count; // wraps around at both ends
        if (selected != before) sound.Play(pageSound, 0.7f, UnityEngine.Random.Range(0.95f, 1.05f));
        ShowStatus("", okColor);
        SyncRows();
        ShowDetail();
    }

    // ---------------------------------------------------------------- the right page

    private void ShowDetail()
    {
        Entry e = Current;

        SetText(detailTitle, e != null ? e.title : "");

        SetImage(nowPreview, e != null ? e.nowSprite : null);
        SetText(nowName, e != null ? e.nowName : "");

        bool showNext = e != null && e.hasNext;
        if (nextGroup != null) nextGroup.SetActive(showNext);
        SetImage(nextPreview, showNext ? e.nextSprite : null);
        SetText(nextName, showNext ? e.nextName : "");

        SetText(featuresText, e != null ? Bullets(e.features) : "");
        SetText(priceText, e != null && e.canDo ? ShopManager.FormatMoney(e.price) : "");
        SetText(buyLabel, e != null ? e.action : "");

        bool affordable = e != null && e.canDo && ShopLedger.CanAfford(e.price);
        if (buyButton != null) buyButton.interactable = affordable;

        if (e != null && e.canDo && !affordable) ShowStatus("Not enough money", badColor);
    }

    // one perk per line in the asset, a little dash in front of each on the page
    private static string Bullets(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";

        string[] lines = text.Split('\n');
        List<string> kept = new List<string>();
        foreach (string line in lines)
        {
            string trimmed = line.Trim();
            if (trimmed.Length > 0) kept.Add("-  " + trimmed);
        }
        return string.Join("\n", kept);
    }

    private void DoSelected()
    {
        Entry e = Current;
        if (e == null || !e.canDo) return;

        bool done = e.spot != null ? ShopLedger.TryBuy(e.spot) : ShopLedger.TryExpand(e.shelf);
        if (!done)
        {
            ShowStatus("Not enough money", badColor);
            return;
        }

        // TryBuy / TryExpand already rebuilt the page through OnChanged
        sound.Play(buySound);
        ShowStatus(e.spot != null ? "Shelf bought" : "Shelf upgraded", okColor);
    }

    private void HandleMoney(int money)
    {
        SetText(moneyText, ShopManager.FormatMoney(ShopLedger.Money));
    }

    private void ShowStatus(string text, Color color)
    {
        if (statusText == null) return;
        statusText.text = text;
        statusText.color = color;
    }

    private static void SetText(TMP_Text label, string text)
    {
        if (label != null) label.text = text;
    }

    private static void SetImage(Image image, Sprite sprite)
    {
        if (image == null) return;
        image.sprite = sprite;
        image.enabled = sprite != null;
    }

    // a room without an EventSystem would show the book but ignore every click
    private static void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include) != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }
}
