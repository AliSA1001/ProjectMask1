using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// the shop ledger, a book that fills the whole screen. Two pages of tabs:
//   SHELVES  - every shelf in the shop and every empty spot still for sale
//   THE SHOP - things to order for the shop itself (floor, walls, lamps, the sign, a clock...), which is
//              what raises its reputation along with keeping it clean
// right page: the one you picked, how it looks now next to how the next level looks, the
// level's name, its perks and its price.
//
// it builds its lists from whatever is in the scene (ShelfSpots, plain Shelves, UpgradeLooks), so a room
// only needs this prefab and a LedgerBook, nothing to wire per shop.
// mouse works, and so do the keys: W/S or up/down to move, A/D or left/right to turn to the other tab,
// E or Enter to buy, Esc or Q to close
// lives on the Ledger prefab (it is its own canvas), just drop that in the scene
[AddComponentMenu("Shop/Ledger/Ledger UI")]
public class LedgerUI : MonoBehaviour
{
    [Header("Parts (set up by the Tools > Shop builders)")]
    [Header("Book")]
    [Tooltip("the whole open book, hidden while the ledger is shut")]
    [SerializeField] private GameObject book;
    [Tooltip("Child text that shows the player's money")]
    [SerializeField] private TMP_Text moneyText;
    [Tooltip("Button that closes the book")]
    [SerializeField] private Button closeButton;

    [Header("Tabs (optional, without them the book only shows shelves)")]
    [Tooltip("Tab button that shows the shelves page")]
    [SerializeField] private Button shelvesTab;
    [Tooltip("Tab button that shows the shop improvements page")]
    [SerializeField] private Button shopTab;
    [Tooltip("Text on the shelves tab, inked in Bad Color while open")]
    [SerializeField] private TMP_Text shelvesTabLabel;
    [Tooltip("Text on the shop tab, inked in Bad Color while open")]
    [SerializeField] private TMP_Text shopTabLabel;
    [Tooltip("the line under the open tab")]
    [SerializeField] private GameObject shelvesTabMark;
    [Tooltip("the line under the shop tab, shown while it is open")]
    [SerializeField] private GameObject shopTabMark;
    [Tooltip("column heading over the names, says SHELF or IMPROVEMENT")]
    [SerializeField] private TMP_Text columnName;

    [Header("Reputation (optional)")]
    [Tooltip("five Filled images, one per star")]
    [SerializeField] private Image[] reputationStars;
    [Tooltip("Child text that shows the shop's reputation title and how clean it is")]
    [SerializeField] private TMP_Text reputationText;

    [Header("Left page")]
    [Tooltip("optional: when the list is longer than the page it scrolls, and follows the selected line")]
    [SerializeField] private ScrollRect entryScroll;
    [Tooltip("Parent the entry rows are copied into")]
    [SerializeField] private RectTransform entryList;
    [Tooltip("a hidden row, copied once for every entry")]
    [SerializeField] private LedgerEntryView entryTemplate;
    [Tooltip("Text shown when the list has nothing in it")]
    [SerializeField] private TMP_Text emptyText;

    [Header("Right page")]
    [Tooltip("Child text that shows the name of the selected entry")]
    [SerializeField] private TMP_Text detailTitle;
    [Tooltip("Picture of how the selected entry looks now")]
    [SerializeField] private Image nowPreview;
    [Tooltip("Name of the current level")]
    [SerializeField] private TMP_Text nowName;
    [Tooltip("the arrow, the next picture and its name. Hidden once a shelf is maxed out")]
    [SerializeField] private GameObject nextGroup;
    [Tooltip("Picture of how it looks after the next level")]
    [SerializeField] private Image nextPreview;
    [Tooltip("Name of the next level")]
    [SerializeField] private TMP_Text nextName;
    [Tooltip("Child text that lists the perks, one dash per line")]
    [SerializeField] private TMP_Text featuresText;
    [Tooltip("Child text that shows the price")]
    [SerializeField] private TMP_Text priceText;
    [Tooltip("Button that buys / upgrades / orders the selected entry. Greyed out when you cannot afford it")]
    [SerializeField] private Button buyButton;
    [Tooltip("Text on the buy button (Buy, Upgrade, Order, Maxed...)")]
    [SerializeField] private TMP_Text buyLabel;
    [Tooltip("Status line, says things like Not enough money or Shelf bought")]
    [SerializeField] private TMP_Text statusText;
    [Tooltip("shown in the NOW photo of a spot that has no shelf yet (the chalk outline)")]
    [SerializeField] private Sprite emptySpotPicture;

    [Header("Sound (all optional)")]
    [Tooltip("Played when the book opens")]
    [SerializeField] private AudioClip openSound;
    [Tooltip("Page turn, played when you change tab or move to another line")]
    [SerializeField] private AudioClip pageSound;
    [Tooltip("Played when something gets bought")]
    [SerializeField] private AudioClip buySound;
    [Tooltip("Played when the book closes")]
    [SerializeField] private AudioClip closeSound;
    [Tooltip("hammering when an improvement for the shop gets ordered")]
    [SerializeField] private AudioClip orderSound;

    [Header("Colours")]
    [Tooltip("Ink for good news in the status line (bought, ordered)")]
    [SerializeField] private Color okColor = new Color(0.22f, 0.42f, 0.2f);
    [Tooltip("Ink for Not enough money, also used for the label of the open tab")]
    [SerializeField] private Color badColor = new Color(0.62f, 0.14f, 0.1f);

    public bool IsOpen { get; private set; }

    private enum Tab
    {
        Shelves,
        Shop
    }

    private class Entry
    {
        public ShelfSpot spot;   // still for sale
        public Shelf shelf;      // already up, can be upgraded
        public ShopUpgradeSO upgrade; // something for the shop itself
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
            // a spot that was just bought comes back as its shelf
            if (spot != null) return spot == other.spot || (spot.Shelf != null && spot.Shelf == other.shelf);
            if (upgrade != null) return upgrade == other.upgrade;
            return shelf != null && shelf == other.shelf;
        }
    }

    private readonly List<Entry> entries = new List<Entry>();
    private readonly List<LedgerEntryView> rows = new List<LedgerEntryView>();
    private readonly PlayerLock playerLock = new PlayerLock();
    private int selected;
    private int openedFrame = -1;
    private Tab tab = Tab.Shelves;
    private CameraGlide glide;
    private Camera playerCamera;
    private CanvasGroup fade;

    private Entry Current => selected >= 0 && selected < entries.Count ? entries[selected] : null;

    private StationAudio sound;

    private void Awake()
    {
        sound = new StationAudio(gameObject);
        if (book != null) book.SetActive(false);
        if (entryTemplate != null) entryTemplate.gameObject.SetActive(false);
        if (buyButton != null) buyButton.onClick.AddListener(DoSelected);
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (shelvesTab != null) shelvesTab.onClick.AddListener(() => ShowTab(Tab.Shelves));
        if (shopTab != null) shopTab.onClick.AddListener(() => ShowTab(Tab.Shop));
        EnsureEventSystem();
    }

    // never leave the player frozen, even if this gets switched off with the book open
    private void OnDisable()
    {
        if (IsOpen) Close();
    }

    // view: where the eyes glide to before the pages come up (the book gives a spot above itself). Null opens at once
    public void Open(Transform view = null)
    {
        if (IsOpen) return;

        IsOpen = true;
        openedFrame = Time.frameCount;
        selected = 0;

        playerLock.Lock(true, true);
        sound.Play(openSound);

        ShopLedger.OnChanged += Rebuild;
        ShopUpgrades.OnChanged += HandleUpgrade;
        if (ShopReputation.instance != null) ShopReputation.instance.OnChanged += ShowReputation;
        if (ShopManager.instance != null) ShopManager.instance.OnMoneyChanged += HandleMoney;

        playerCamera = StationView.FindPlayerCamera();
        if (view != null && playerCamera != null)
        {
            glide = CameraGlide.Fly(playerCamera, view, playerCamera.fieldOfView, ShowPages, true);
            playerCamera.enabled = false;
        }
        else
        {
            ShowPages();
        }
    }

    // the pages come up once the eyes are over the book, with a short fade
    private void ShowPages()
    {
        if (!IsOpen) return;

        if (book != null)
        {
            book.SetActive(true);
            fade = book.GetComponent<CanvasGroup>();
            if (fade == null) fade = book.AddComponent<CanvasGroup>();
            fade.alpha = 0f;
        }

        ShowStatus("", okColor);
        ShowTabs();
        ShowReputation();
        Rebuild();
    }

    public void Close()
    {
        if (!IsOpen) return;

        IsOpen = false;
        ShopLedger.OnChanged -= Rebuild;
        ShopUpgrades.OnChanged -= HandleUpgrade;
        if (ShopReputation.instance != null) ShopReputation.instance.OnChanged -= ShowReputation;
        if (ShopManager.instance != null) ShopManager.instance.OnMoneyChanged -= HandleMoney;

        if (book != null) book.SetActive(false);
        sound.Play(closeSound, 0.8f);

        // glide back up to the player's eyes first, the player gets the controls when it lands
        if (glide != null && playerCamera != null) glide.FlyTo(playerCamera.transform, playerCamera.fieldOfView, GiveBack);
        else GiveBack();
    }

    private void GiveBack()
    {
        if (glide != null) Destroy(glide.gameObject);
        glide = null;
        if (playerCamera != null) playerCamera.enabled = true;
        playerCamera = null;
        playerLock.Release();
    }

    private void Update()
    {
        if (!IsOpen) return;

        // still gliding over to the book, nothing to press yet
        if (book != null && !book.activeSelf) return;
        if (fade != null && fade.alpha < 1f) fade.alpha = Mathf.MoveTowards(fade.alpha, 1f, Time.unscaledDeltaTime / 0.2f);

        // the E that opened the book still counts as pressed this frame, do not let it buy anything
        if (Time.frameCount == openedFrame) return;

        Keyboard keys = Keyboard.current;
        if (keys == null) return;

        if (keys.escapeKey.wasPressedThisFrame || keys.qKey.wasPressedThisFrame)
        {
            Close();
            return;
        }

        bool hasTabs = shelvesTab != null && shopTab != null;
        if (hasTabs && (keys.aKey.wasPressedThisFrame || keys.leftArrowKey.wasPressedThisFrame)) ShowTab(Tab.Shelves);
        if (hasTabs && (keys.dKey.wasPressedThisFrame || keys.rightArrowKey.wasPressedThisFrame)) ShowTab(Tab.Shop);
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

        if (tab == Tab.Shop)
        {
            foreach (ShopUpgradeSO upgrade in ShopUpgrades.Known)
                if (upgrade != null) entries.Add(ImprovementEntry(upgrade));
            return;
        }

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

    // something to order for the shop itself: how it is now, what the next level looks like, and how much
    // better the shop's name gets
    private Entry ImprovementEntry(ShopUpgradeSO upgrade)
    {
        int level = ShopUpgrades.LevelOf(upgrade);
        ShopUpgradeSO.Level now = upgrade.GetLevel(level);

        Entry entry = new Entry
        {
            upgrade = upgrade,
            title = upgrade.DisplayName,
            // nothing bought yet (a clock you don't have): show what you would get
            rowIcon = upgrade.PreviewOf(level) != null ? upgrade.PreviewOf(level) : upgrade.PreviewOf(level + 1),
            nowSprite = upgrade.PreviewOf(level),
            nowName = now != null ? now.name : ""
        };

        if (ShopUpgrades.CanUpgrade(upgrade))
        {
            ShopUpgradeSO.Level next = upgrade.GetLevel(level + 1);
            int gain = upgrade.PrestigeAt(level + 1) - upgrade.PrestigeAt(level);

            entry.nextSprite = upgrade.PreviewOf(level + 1);
            entry.nextName = next.name;
            entry.hasNext = true;
            entry.features = next.features + (gain > 0 ? "\n+" + gain + " standing in the village" : "");
            entry.action = "Order";
            entry.price = ShopUpgrades.NextCost(upgrade);
            entry.canDo = true;
            entry.rowPrice = ShopManager.FormatMoney(entry.price);
        }
        else
        {
            entry.hasNext = false;
            entry.features = (now != null && !string.IsNullOrEmpty(now.features) ? now.features + "\n" : "") + "Nothing finer to be had";
            entry.action = "Done";
            entry.canDo = false;
            entry.rowPrice = "DONE";
        }

        return entry;
    }

    // ---------------------------------------------------------------- tabs and reputation

    private void ShowTab(Tab which)
    {
        if (tab == which || shelvesTab == null || shopTab == null) return;
        tab = which;
        selected = 0;
        if (entryList != null) entryList.anchoredPosition = new Vector2(entryList.anchoredPosition.x, 0f);
        sound.Play(pageSound, 0.8f, UnityEngine.Random.Range(0.95f, 1.05f));
        ShowStatus("", okColor);
        ShowTabs();
        Rebuild();
    }

    private void ShowTabs()
    {
        bool shelves = tab == Tab.Shelves;
        if (shelvesTabLabel != null) shelvesTabLabel.color = shelves ? badColor : dimInk;
        if (shopTabLabel != null) shopTabLabel.color = shelves ? dimInk : badColor;
        if (shelvesTabMark != null) shelvesTabMark.SetActive(shelves);
        if (shopTabMark != null) shopTabMark.SetActive(!shelves);
        if (columnName != null) columnName.text = shelves ? "SHELF" : "IMPROVEMENT";
        if (emptyText != null) emptyText.text = shelves ? "Nothing here. Put some ShelfSpots in the room." : "Nothing to order for this shop.";
    }

    private static readonly Color dimInk = new Color(0.45f, 0.37f, 0.28f);

    private void ShowReputation()
    {
        ShopReputation rep = ShopReputation.instance;
        float stars = rep != null ? rep.Stars : 0f;
        float half = Mathf.Floor(stars * 2f + 0.0001f) * 0.5f;

        if (reputationStars != null)
            for (int i = 0; i < reputationStars.Length; i++)
                if (reputationStars[i] != null) reputationStars[i].fillAmount = Mathf.Clamp01(half - i);

        if (reputationText == null) return;
        if (rep == null)
        {
            reputationText.text = "";
            return;
        }
        reputationText.text = rep.Title + "   <size=75%>clean " + Mathf.RoundToInt(MessSpot.Cleanliness * 100f) + "%</size>";
    }

    private void HandleUpgrade(ShopUpgradeSO upgrade, int level)
    {
        Rebuild();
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
        ScrollToSelected();
    }

    // keeps the selected line inside the visible part of the page
    private void ScrollToSelected()
    {
        if (entryScroll == null || entryList == null || selected < 0 || selected >= rows.Count) return;

        Canvas.ForceUpdateCanvases();
        RectTransform view = entryScroll.viewport != null ? entryScroll.viewport : (RectTransform)entryScroll.transform;
        RectTransform row = (RectTransform)rows[selected].transform;

        // distances measured down from the top of the list
        float top = -row.anchoredPosition.y - row.rect.height * (1f - row.pivot.y);
        float bottom = top + row.rect.height;
        float offset = entryList.anchoredPosition.y;
        float height = view.rect.height;

        if (top < offset) offset = top;
        else if (bottom > offset + height) offset = bottom - height;

        float max = Mathf.Max(0f, entryList.rect.height - height);
        entryList.anchoredPosition = new Vector2(entryList.anchoredPosition.x, Mathf.Clamp(offset, 0f, max));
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

        bool done;
        if (e.upgrade != null) done = ShopUpgrades.TryUpgrade(e.upgrade);
        else done = e.spot != null ? ShopLedger.TryBuy(e.spot) : ShopLedger.TryExpand(e.shelf);

        if (!done)
        {
            ShowStatus("Not enough money", badColor);
            return;
        }

        // the buy already rebuilt the page through OnChanged
        sound.Play(buySound);
        if (e.upgrade != null)
        {
            sound.Play(orderSound, 0.8f);
            ShowStatus("Ordered: " + e.nextName, okColor);
            return;
        }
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
