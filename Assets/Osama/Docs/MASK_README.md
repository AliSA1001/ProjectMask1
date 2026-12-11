# MASK

**A first-person horror shop-keeper set in a masked village around 1900.**
By day you run a junk and curiosity shop. By night you fight to survive and loot what you will sell tomorrow.

This file is for anyone who wants to help: it says what the game is, how it should feel, what is already built and the rules everything has to follow. If you send ideas, reference clips, code, sounds or art, please read **Direction** and **Rules** first.

---

## Quick facts

| | |
|---|---|
| Genre | First person, horror, story, looter, shop management |
| Setting | A remote village in the middle of nowhere, around the year 1900. Everyone in it hides behind a mask |
| Mood | Quiet dread, warm lamplight against cold rainy nights, old and handmade, never cheap or modern |
| Engine | Unity 6 (6000.3), URP 17.3 (Forward+), new Input System, AI Navigation, Timeline |
| Platform | PC, keyboard + mouse and gamepad |
| Team | Small student team: gameplay/combat, dialogue/story, shop systems, and two 3D artists (Blender) |

---

## The story

You are stranded in a village where nobody shows their face. You have finally found a way out, but it will not come easily: every night you must fight for your life and play by the village's rules if you want to leave in one piece.

### Special characters

Each has a past, a quest and a reason to keep visiting your shop. They wear masks like everyone else.

| Character | Traits | Lore | Quest | Why they matter |
|---|---|---|---|---|
| **The Nurse** | Shady, mysterious, sarcastic | Her family all fell sick and died. She works at the hospital to pay off the bill | Bring her a **five-headed snake** for a special medicine | Sells you medicine; special items after her quest |
| **The Kid** | Weird, straightforward, stubborn | His father left; he looks after his sick mother alone | Find an **amethyst** to pay for a rare medicine | Snoops around the village and brings you information |
| **The Old Man** | Quiet, patient, secretive | Lives next door with his wife, who cannot speak. There is a big secret behind that | Find the **mirror of an ancient king** | Sells goods and unlocks weapons and rare equipment |

Mask references from our design document: a pale cracked papier-mâché face with hollow eyes, a black leather plague-doctor beak, and a child's paper-and-tape mask with a drawn-on grin. In other words, masks are **handmade, worn and personal**, never shiny or super-hero. Character inspirations: Tae Takemi and Sayako Uehara (Persona) for the Nurse, Daniel Diaz (Life is Strange 2) for the Kid, Lee Everett (The Walking Dead) for the Old Man.

The quest items (snake venom, amethyst, the King's Mirror) already exist in the game as shop goods.

---

## The core loop

**Day**: open the shop, stock the shelves, clean and appraise goods, serve customers, haggle, keep the books, upgrade the shop. Time passes with every action and you can skip the day.

**Night**: leave the shop to fight and loot. What you bring back becomes tomorrow's stock. Weapons can be upgraded along the way.

**Town** (planned): explore the village, buy medicine and useful junk, meet the special characters.

| Part | State (Dec 2026) |
|---|---|
| Shop day (everything under "The shop" below) | Built and playable |
| Day / night clock, sleeping, day summary | Built |
| Cutscenes with subtitles (Timeline) | Built |
| Main menu | Built |
| First-person movement, pistol, enemies, health/stamina, loot boxes, inventory | In progress on the combat branch |
| Dialogue (Yarn Spinner) | In progress |
| Town, dungeon, the special characters' quests | Planned |

---

## The shop (the part that is furthest along)

A small village shop: one hall with a counter by the door and a storeroom at the back, oil lamps, a porch out front. A day runs from 6:00 to 20:00 (30 real seconds per game hour), then night closes the shop.

### Items: rarity and condition

An item's price = base price × rarity × condition (× cleaning bonus).

| Rarity | Price × | Can be a forgery | Examples now in the game |
|---|---|---|---|
| Common | 1 | No | Old Jar (10), Rusty Can (5) |
| Uncommon | 1.25 | No | Bandages (20), Pistol Ammo (12) |
| Rare | 1.6 | Yes | Snake Venom (30) |
| Epic | 2.6 | Yes | Amethyst (40) |
| Legendary | 4.5 | Yes | King's Mirror (100) |

| Condition | Price × |
|---|---|
| Pristine | 1.35 |
| Clean | 1 |
| Dirty | 0.7 |
| Filthy | 0.45 |

The next 28 items are being modelled now, all era-correct junk, relics, medicine, ammo and weapons: cracked teacup, odd boot, iron key ring, wooden toy horse, bundle of letters, wire spectacles, tin candleholder, old newspaper, stopped pocket watch, hurricane lantern, smelling salts, leech jar, shotgun shells, straight razor, brass hand bell, brass hourglass, music box, surgeon's kit, sword cane, silver locket, brass spyglass, desk globe, duelling pistols, diving helmet, ship in a bottle, gilded masquerade mask, gold coin chest, ruby necklace.

### What you do in a day

- **Open and close by hand**: flip the OPEN / CLOSED board on the door. Mornings start closed; night closes it.
- **Shelves**: three boards, nine slots, four shelf levels you can buy (plain wooden up to a collector's cabinet with its own picture light). Small 3D price cards; details only when you look at them.
- **Customers**: masked villagers walk in, browse, pick, wait at the counter, pay. Few of them (about 8 a day for a new shop, 13 when famous, at most 2 inside). Normal customers buy random things; special characters come with their stories.
- **Checkout**: the till, and two small gambles a customer may offer: **haggling** (read the mask, make an offer before patience runs out) and **double or nothing** coin flips.
- **Cleaning bench**: dirty goods are dirty in 3D. Spray to soften crust, brush it into mud, wipe it off with a rag. Wet mud runs down and drips, dry mud sets again. Cleaner items sell for more, in 10% steps, up to ×2.
- **Appraisal desk**: look through a brass lens for hallmarks to tell real from fake. Only rare and better items can be forgeries. Sell an unchecked fake and the buyer comes back next morning for a refund, and your goodwill drops.
- **Lockboxes**: brought back from the night, picked by sound, then lift the lid for loot.
- **Cup game**: a masked dealer hides a ball under three cups and shuffles. Bet on where it is.
- **Ledger**: a real book in the storeroom. Buy stock, read the day's sales, buy shelves and shop upgrades.
- **Upgrades and reputation**: floor, walls, windows, lighting, sign, facade, rug, paintings, flowers, clock and gramophone. Reputation is 0 to 5 stars from cleanliness, comfort and goodwill, and it brings more customers who pay better.
- **A living room**: mess appears and you clean it by holding E; a grandfather clock ticks, the gramophone plays a waltz, a bell rings on the door, rain on the roof and thunder at night.

---

## Direction: how MASK should look, sound and feel

### The feeling
1. **Lamplight in a dark village.** Warm amber oil light, cold blue night, deep shadows. The light always comes from something you can see: a lamp, a window, lightning.
2. **Handmade and old.** Wood, brass, iron, porcelain, velvet, paper, glass. Everything is worn, chipped, used. Nothing is plastic, neon or modern.
3. **Masks hide something.** Faces are never shown. A mask should look like someone made it, and should make you a bit uneasy.
4. **Quiet horror.** Dread comes from silence, waiting and small details (a customer who stares too long, a sound in the storeroom), not from gore or jump-scare spam.
5. **Cosy and wrong at the same time.** The shop is your safe place with a waltz playing, but the village outside is not right.
6. **Nothing cheap.** No placeholder look, no stock-asset feel, no flat lighting. Every motion has a cause you can see (the wind flips a sign, a step makes a sound).

### Visual style
- **Era**: around 1900. Oil lamps and candles, no electric lights, no cars, no modern logos or fonts.
- **Look "Lampblack"**: our own URP shader gives an oil-painting finish: soft brush strokes, painted shadows, warm lights pulled toward red and cold light toward blue. The masks stay crisp while everything around them is painted.
- **Palette**: amber and honey lamplight; night blue-black; deep reds (velvet), bottle greens (doors, felt), brass and old gold; off-white porcelain and paper.
- **Weather**: rain and storms are part of the identity. Lightning lights everything for a moment and thunder follows by distance.
- **Materials**: physically based (albedo, normal, metal/smoothness). Real wear, real dirt, real wetness.
- **Performance matters**: keep models light, avoid many shadow-casting point lights, prefer one strong light with soft fill.

### Sound
- Everything you touch has its own sound: coins, the till, the door bell, glass, cloth, footsteps that match your stride.
- Background layers: rain, roof drips, wind, distant thunder, room tone, the clock and the gramophone inside.
- Sound effects are made for the game (many are generated with ElevenLabs and then cut and mixed by hand), not generic library sounds.
- The mix is quiet and close. Horror lives in what you almost hear.

### UI and text
- Font: **IM Fell** (small caps for titles, prices and the HUD; roman for text; italic for what customers say).
- UI lives in the world wherever possible: the ledger is a book, prices are cards on the shelf, the shop sign is a board on the door. The HUD is small: a day and clock medallion and your money.
- Code tooltips are in English.

### The main menu (finished, a good example of the bar)
The shop seen from outside on a stormy night. Rain, a swinging lantern, a gilded name board reading MASK, a CLOSED sign on the door. The words PLAY / SETTINGS / QUIT are painted on the wall boards, and picking one pulls a strip of cloth (red velvet, green baize, black crepe) out of a gap in the boards behind it. On PLAY, lightning strikes and a gust of wind flips the sign to OPEN. The door unlatches, creaks open and the bell rings. You walk in through a red curtain, and in the middle of the dark shop a porcelain mask in a glass case waits under its own small light, its brass loupe eye glowing red. Then black.

---

## Rules

1. **No religious symbols.** No crosses (also none on crowns, graves or jewellery), no churches or steeples, no halos, no symbols of any faith. Window frames and structural braces are fine.
2. **No faces.** People in the game wear masks. Do not suggest showing faces.
3. **Era first.** If it did not exist around 1900 in a poor village, it does not go in.
4. **No gore for its own sake.** Unsettling, not disgusting.
5. **Keep it simple.** Small features that fit the loop beat big systems. No extra tools or editors nobody asked for.

### If you send code
- Unity 6, C#, global namespace, URP. Input through the Input System.
- Our style: `[Header("...")]` groups, `[SerializeField] private` fields, a short English `[Tooltip]` on every Inspector field, short lowercase comments that say *why*. No XML doc comments.
- Numbers belong in ScriptableObjects or Inspector fields, not hard-coded.
- Physics or springs you write yourself must not depend on frame rate.
- Short and readable beats clever.

---

## What helps us most

Anything that makes the game feel more like the description above. Especially:

- **Atmosphere**: ways to make the shop at night more tense without breaking the cosy feeling; lighting, fog and rain tricks for an oil-painting look in URP.
- **Customers**: small behaviours that make masked customers feel alive and slightly wrong (how they look at you, wait, react to a fake or a bad haggle).
- **Night loop**: first-person survival and looting that fits a 1900 village (lantern light, limited ammo, sound-driven enemies).
- **Shop-sim feel**: satisfying handling of items, cleaning, haggling and money (good examples from other shop or simulation games).
- **Story delivery**: how the three special characters can show their secrets through items, notes and visits rather than long dialogue.
- **Sound design**: references for era-correct and horror ambience.
- **Polish**: menus, transitions, cutscenes and feedback that never look cheap.

When you send a clip or a reference, a sentence on *which part of MASK it would improve and why* helps us a lot.
