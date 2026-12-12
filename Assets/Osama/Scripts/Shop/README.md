# Shop system

Day loop part of the game: pick up loot outside, put it on the shelves, customers come in,
grab stuff, line up at the counter and the player rings them up.

Test scene: `Assets/Osama/Scenes/ShopTest.unity` (rebuild it any time with Tools > Shop > Build Test Scene).
TMP needs its essential resources imported once (Window > TextMeshPro > Import TMP Essential Resources)
or the price tags / HUD stay invisible.

## Pieces

| Script | What it does |
|---|---|
| `Data/ProductSO` | one asset per product: name, category, rarity (a `RaritySO`), base price, display prefab |
| `Data/CustomerTypeSO` | one asset per customer kind: speed, how many items, patience, wanted products |
| `Data/ShopSettingsSO` | currency symbol, starting money, default rarity / condition, the price formula |
| `Items/RaritySO` | Common / Rare / Epic / Legendary: colour, price multiplier, frame, badge, shelf tag |
| `Items/ConditionSO` | Filthy / Dirty / Clean / Pristine: price multiplier, icon, model tint, `cleansInto` |
| `Items/ShopItem` | product + condition, the thing that actually moves around (hands, shelves, baskets) |
| `ShopManager` | money, open/closed, finds a stocked slot for a customer. Singleton like `Movement` |
| `Player/PlayerInteraction` | raycast from the camera, calls `IInteractable.Interact()` once per press, feeds the prompt UI |
| `Player/PlayerCarry` | what the player holds (simple list). Swap for the inventory later, nothing else has to change |
| `World/PickupItem` | product on the ground |
| `World/ShopSign` | the OPEN / CLOSED board in the doorway, E opens or shuts the shop. Only calls `ShopManager.TryOpen` / `SetOpen(false)`, so a menu or a key can do the same |
| `World/Shelf` + `World/ShelfSlot` | nine slots on three boards; a slot stacks copies of the same item (same product, condition, cleaning and stamp), as many as the shelf level allows |
| `Ledger/ShelfTypeSO` | a kind of shelf and its upgrade levels: look, stack size, cost, features text |
| `Ledger/ShelfSpot` | a place a shelf can stand. Owned at start or bought from the ledger |
| `Ledger/LedgerBook` + `Ledger/LedgerUI` | the book in the storeroom and the full screen ledger it opens |
| `Cleaning/*` | cleaning bench: one go per item, the share scrubbed off (10% steps) adds that much to the price, spotless = x2. `DirtLayer` keeps grime, mud and water per pixel: tools work by the distance rubbed, sprayed crust softens, the brush churns it to mud, the rag lifts mud, wet mud runs down |
| `Appraisal/*` | appraisal desk: find hallmarks under a lens, call genuine or fake (`ShopItem.fake` / `appraisal`) |
| `Haggle/*` | haggling at the till (`HaggleOffer` on the customer, `HaggleGame` on the screens canvas) |
| `Lockpick/*` | locked strongboxes: pick by sound and feel, loot from a `LootTableSO` |
| `Stations/*` | shared bits: `StationView` (camera swap + player lock, HUD steps aside), `CameraGlide` (the smooth move from the player's eyes to a station or the ledger and back), `ViewCamera` (the camera on screen, copies the player's look), `StationAudio`, `MinigameScreen` |
| `World/CheckoutCounter` | the queue and the actual sale |
| `Customers/Customer` | state machine: enter -> shelf -> take -> checkout -> leave |
| `Customers/ICustomerMover` + `NavMeshCustomerMover` | movement, Customer only talks to the interface |
| `Customers/CustomerSpawner` | spawns customers while the shop is open |
| `UI/InteractionPromptUI`, `UI/ShopHUD` | prompt text, money, hands |

## Wiring in a real scene

Quickest is copying the ready objects out of ShopTest. Step by step in Arabic, plus "which asset do I change for X"
and the hooks for Ali: `Assets/Osama/Docs/START_HERE_AR.md`. From scratch it's this:

- Player: add `PlayerInteraction` + `PlayerCarry` next to `Movement`, and in `PlayerInput` point the
  Interact action at `PlayerInteraction.OnInteract` instead of Ali's (`Movement.OnInteract` in his older player,
  `InteractWithOther.OnInteract` in the newer one). Both on E = everything gets used twice.
- One `ShopManager` with the settings asset, one `CheckoutCounter` with queue points, shelves anywhere
  (they register themselves), a `CustomerSpawner` with spawn/entrance points, baked NavMesh.
- Price = `basePrice * rarity * condition * (1 + cleaned share * cleanBonus) * appraisal stamp`, see `ShopSettingsSO.GetSellPrice`.
- Shelves for another scene: drop `Prefabs/Shop/ShelfSpot` where a shelf can go, `Prefabs/Shop/LedgerBook` on a table,
  and one `Prefabs/Shop/Ledger` anywhere. They wire themselves. Arabic guide: `Assets/Osama/Docs/Ledger_Rarity_AR.md`.
- Shelf looks, previews, rarity and condition assets are rebuilt with Tools > Shop > Build Shop Content.
- Mini-games: drop `Prefabs/Minigames/MinigameScreens` once, then `CleaningBench`, `AppraisalDesk`, `Lockbox` where you want them.
  Tools > Shop > Build Minigames. Arabic guide: `Assets/Osama/Docs/Minigames_AR.md`.
- 3D models come from Blender into `Assets/Osama/Models/*` with a `materials.json` per folder; `ModelLibrary` turns that into URP materials.

## Day / night

`Scripts/Day`: `DayManager` (the clock, `Day` / `Hour` / `Phase`, events `OnDayChanged` / `OnPhaseChanged` / `OnMinuteChanged`),
`DaySettingsSO` (speed, phase hours, sky colours), `DayTimeHUD` (top-left clock, prefab `Prefabs/DayTimeHUD`), `SleepSpot` (the bed).
The shop closes itself at night (`ShopManager.closeAtNight`). Arabic docs with the dialogue hook: `Assets/Osama/Docs`.

## Where to plug things in later

- Day/night: `ShopManager.SetOpen(false)` stops new customers, done automatically through the DayManager.
- Inventory: `PlayerCarry` is the only seam. `ProductSO` can link to `ItemSO` once that's merged.
- Special NPCs / quests / dialogue: `CustomerTypeSO.isSpecial` + `wantedProducts`, `Customer.OnStateChanged`.
- Smarter customers: `ShopManager.FindSlotFor`.
- Different movement: implement `ICustomerMover`.
