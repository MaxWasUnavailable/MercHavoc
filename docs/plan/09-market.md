# 09 — Markets

**Size:** S logic, M UI · **Phase:** P1 (one market) → P2 (by sector)

## Game facts
- Items have no price. Usable signals: vanilla `ResearchNoteData.ResourceCost` (a list of `PlayerResource { ResourceData, Amount }`, the research cost of a note) and `ResearchNoteData.Unlocks` (the items the note unlocks), `VehicleDto` cost fields for JSON vehicles, and stats (size, weight, slot cost, HP/armor/shield, mounts).
- The four resources are `ResourceData` assets named Salvage, Plasteel, Red Mercury and Computronium. Most items are unlocked by one note; a few by two (e.g. a workshop variant). A handful of items (debug and enemy-only weapons, the empty placeholders) have no note.
- The research notes are not loaded on the title screen; they are once the main game menu has loaded (`ResearchDataManager`, `DontDestroyOnLoad`). The game's item list is `ItemsData.Items`; other `ItemData` assets are enemy-only or placeholders.
- Research and resources are disabled (D4), but their *data* is still a useful input for prices.
- The 18 December build has 13 items new to it, each with a research note. The market trades the 12 that aren't support items under the names the game shows, at their derived prices: the weapons Bombard 39,900, Breaker 30,600, C.L.B. 57,150, L-PRISM 26,550 (`ItemName` "L-Focus"), Lx-Focus 29,700, Needle Swarm 56,850, Rail Lance 38,850 ("Rail Cannon"), Sandblaster 55,900 and Wrecker 45,700, and the modules M-Radar 39,000, Compact Shield and Shield Generator (fixed, below). The Heavy Turret, of type `Turret`, which no weapon mount takes, is a support item (D46). Three older items have research notes in this build too, so the market trades them: Burst Cannon 43,900, Tyrant 60,400 and M-Shield 34,500. *(in game, `merc market list equipment|modules`; derived prices from the `dump-items` output.)*

## Design
- **Prices** (Core `Economy/Market`, rules from `market.json`): an item's price is its research value, the resource cost of the most expensive note that unlocks it with each resource worth `resourceValues` Scrip per unit, times its kind's factor (`kindFactors`: vehicle, equipment, module), rounded to a multiple of `roundTo`. `prices` fixes an item's price by its identifier; 0 takes it off the market. An item with neither a research cost nor a fixed price isn't traded. Only items in the game's item list are offered. Prices are derived when the market first opens, so no market state is saved. The shipped file fixes three: the Scout Car at 16,000, the Compact Shield at 14,000 and the Shield Generator at 24,000 (derived 28,500 and 41,650 for 25 shield each, where the M-Shield's 34,500 buys 100); a variant carrying a module is priced with it, so its threat follows.
- **Item variants** (D56, [15](15-item-variants.md)) are traded as items under their keys: at their fixed price, or at their base item's price times their factor, rounded as derived prices are. One with a factor whose base item isn't traded isn't traded either. The market sells those whose `availability` lists `market`, each listed after its base item, and buys any from stock.
- **What can be offered** follows an item's `MarketItem.Listed` and a variant's `availability`: `Market.Items`, `Market.Variants` and the stock's listings (`Market.Listings`). **What is for sale** to an outfit is decided in one place, `Market.Sells(company, key)`: a basic, or an offer of its stock with a count left ([Stock](#stock-d95)); every purchase asks it, and the page's shelves (`Market.BasicsShelf`, `OffersShelf`, `FactionShelves`) list the same entries with their counts and state. Prices, unit values, threats and what the market buys don't depend on it, so a condition on what is for sale goes there.
- **Buying** gear puts it in stock; buying a chassis adds a bare, undamaged unit named after the chassis (`Company.AddUnit`), to be fitted from stock in the vehicle builder. A purchase the funds don't cover is refused, and so is one the stock doesn't cover ("Not in stock", "Sold out", "2 left").
- **Variants** (D37, [02](02-ownership-and-inventory.md)) are sold next to bare chassis: a variant whose `availability` lists `market` is sold as an undamaged unit with its loadout fitted, the items belonging to the unit, named after the variant and recording its id (`Market.BuyVariant`). Its price is its chassis's price plus that of each item it carries, unless its file fixes a `price` (0 keeps it off the market). A fixed price below what the market pays for the chassis and items (`sellFraction` of each) is refused, since buying and selling the unit would make Scrip; a variant without a fixed price whose chassis or an item isn't traded isn't sold. The market logs both when it opens, with the item variants it can't trade (`Market.Problems`). The budget variants ([02](02-ownership-and-inventory.md)) fix a price below their chassis and items, as a discount for their worn traits; every other shipped variant has the computed price. The market sells 95 of the 106 shipped variants: each chassis's stock build and most of its other variants, which differ from the stock build in traits, loadout and, for a few, locked items, changed mounts or a removed weapon mount ([02](02-ownership-and-inventory.md)); a variant with a removed mount is priced by what it carries, like any other, and its detail shows the weapon mounts left; the rest are for starting scenarios and faction forces only. A unit of a variant sells like any other unit, except that its locked items (D43) are sold with it: the market pays its chassis share by condition plus each locked item's sale price, except a locked item on a destroyed section, which counts for nothing until the section is repaired, and returns only its other fitted items to stock.
- **Selling** gear takes it from stock for `sellFraction` of its price. Selling a unit pays `sellFraction` of its chassis's price times the unit's condition; its fitted items go back to stock, to be sold separately (at the same price as with the unit) or fitted elsewhere, so a sale never disposes of gear the player didn't pick. A unit in work (`Company.Timeline.JobOf`) can't be sold; selling the active unit swaps another into the active loadout. Unit ids are never reused (`Company.NextUnitId`), so a bought unit never takes a sold one's id.
- Trades are instant and record `Purchase` and `Sale` ledger entries.
- **By sector** (D121): the offers, whose faction stock is sold and some prices depend on the sector the outfit stands in ([By sector](#by-sector)).

## Stock (D95)

The market sells a small, changing stock instead of everything it trades. Prices (plan 09, `Market`) don't change; what the market *sells* does. What it *buys* stays open: anything traded, any amount.

### Lists

| List | What | Quantity | Changes |
|---|---|---|---|
| **Basics** | A fixed content list of cheap units and gear, so an outfit can always rebuild | Unlimited | Never |
| **Offers** | 18 entries drawn from the market's pools: 5 units, 7 weapons, 4 modules, 2 chassis pieces | 1 to 4 each | Every restock |
| **Faction stock** | 4 entries per employer with a `market` block (Militia, UEE and Coalition), drawn from that faction's pool | 1 to 4 each | Every restock |

A new outfit sees 12 basics and 18 offers: 30 entries in place of about 320 (33 chassis, 113 market variants, 103 weapons, 29 modules, 53 item variants at this commit).

#### Basics
Units: TT-Boom B-0 "Rattletrap" (8,500), T.U.V. R-0 "Plodder" (9,500), bare Scout Car (16,000), bare Badger (24,000). Weapons: MG7, L-8 (1,500 each), HMG (2,850), Rocket Pod (3,750), RPG (4,500). Modules: Improvised Armor (3,000), Observer I (4,450), LW Structure I (4,900). A Scraping By outfit (15,000) that loses both units can buy a Rattletrap and an MG7 on day 1.

#### Restock
- Every 7 days from founding (day 1, 8, 15, …) by default, like the HIVE strains' recovery; the interval is the outfit's setting `market.restockDays` (D96, 1 to 30 days). A contract takes 1 to 5 days of work (mean 2.5 over the shipped templates), and the trip to it another 2 on average ([17](17-strategic-map.md), Simulated), so the stock changes about every second contract.
- A restock replaces every offer and every faction entry; nothing carries over. Sold-out entries stay listed, greyed, until then.
- It is drawn for the sector the outfit stands in, on or after its day when the main game menu loads, when days pass or when the market is used, whichever comes first, at the ceiling of then, from `SeededRandom` over `Company.FoundingSeed`, the sector and the restock's number, a count of the restocks that have come (`MarketStock.RestockNumber`), so no two restocks of an outfit draw the same stock whatever becomes of the interval. Reloading a save shows the same stock; only days passing change it.
- The interval is `Company.RestockInterval`: the setting, shortened by the base ([16](16-base.md)). When it changes, the stock keeps its entries and its next restock moves to the first at the new interval after today (or after a restock drawn ahead with `merc market restock`), but never back when the interval gets shorter; so changing it never rerolls the stock; the plugin applies a change as it is made. An ended outfit's stock is never drawn.
- It is a timeline event (`MarketRestock` in `Company.Upcoming`), so the Timeline lists it and Wait stops at it. Waiting for a restock costs days, and days cost upkeep.

#### Draw
Each offer slot draws one entry, without repeats, from its kind's pool: every listing `Market.Sells` today (`MarketItem.Listed`, variants' `availability: market`), less faction-exclusive builds (below), less the basics. Bare chassis and variants share the unit pool.

**Weight** = grade weight × rarity × held-piece factor × what the sector leans towards ([By sector](#by-sector)).

- **Grade** (1 to 4) comes from the price, with bands per kind in content. It is never shown. Starting bands (roughly even shares of today's listings):

  | Kind | Grade 1 | 2 | 3 | 4 | Listings by grade |
  |---|---|---|---|---|---|
  | Units (chassis, variants) | ≤ 60,000 | ≤ 150,000 | ≤ 250,000 | above | general variants 27 / 27 / 12 / 15, chassis 9 / 16 / 2 / 6 |
  | Weapons | ≤ 4,000 | ≤ 8,000 | ≤ 20,000 | above | 26 / 31 / 29 / 27, item variants 15 / 7 / 10 / 10 |
  | Modules | ≤ 12,000 | ≤ 25,000 | ≤ 40,000 | above | 7 / 8 / 7 / 7, item variants 5 / 5 / 0 / 1 |
  | Pieces | by their chassis's band | | | | |

- **Grade weights** follow the contract ceiling (notoriety, D58), so one ladder drives both the board and the market:

  | Ceiling | 2 | 3 | 4 | 5 | 6 | 7 | 8 |
  |---|---|---|---|---|---|---|---|
  | Grade 1 / 2 / 3 / 4 | 75 / 25 / 0 / 0 | 55 / 35 / 10 / 0 | 40 / 40 / 20 / 0 | 25 / 40 / 30 / 5 | 15 / 35 / 40 / 10 | 10 / 30 / 40 / 20 | 10 / 25 / 40 / 25 |

- **Rarity**: a stock item, a bare chassis or a chassis's stock variant 1; another variant 0.6; an item variant 0.5. `weights` in the file overrides an entry by id.
- **Held pieces**: a chassis the outfit holds plain pieces of has 3 times the weight in the piece slots.
- **Quantity** by grade: weapons and modules 2–4 / 1–3 / 1–2 / 1; units 1; pieces 1–2.

### By sector

A `Market` is at a `MarketPlace` (`Market.At`): a sector, who holds it, whether it is contested, and what it has more or less of. The rules are `sectors` in `market.json` (`SectorMarketRules`) and `market` of a sector in `world.json` (`SectorMarket`).

- **Offers** are drawn once a sector and restock and kept until the next restock, with what was bought gone. A sector's are drawn when the outfit first uses its market after a restock.
- **The holder's gear** weighs 3 times as much among the offers and costs 10% less (`holderWeight`, `holderDiscount`): the variants its catalogue fields, the items they carry and its block's `offers` (`FactionStock.Gear`). HIVE has none.
- **A sector's own `slots`** replace the numbers of offers of a kind; every sector has 18 in all, and the base's come on top. Its `weights` are factors by the game's item type or by listing key, where a chassis's counts for its variants and pieces and a base item's for its item variants. The closest one counts.
- **A contested sector:** weapons cost and sell for 15% more (`contestedWeapons`), and unit repairs cost 15% more (`contestedRepairs`, as `RepairRates.Factor`). A unit's price doesn't change, whatever it carries.
- **Basics** have their list price everywhere. Grades, unit values and force threats go by list prices too.
- The entries of the holder's stock keep their own discount; the holder's isn't added to it.

**What the sectors sell** *(2,000 restocks a sector and ceiling, shipped content; shares of a kind's offers in %)*:

| Sector | Units / weapons / modules / pieces | Holder's gear among units / weapons / modules at ceiling 2; 5; 8 | More of |
|---|---|---|---|
| *without a sector* | 5 / 7 / 4 / 2 | – | – |
| Militia HQ | 5 / 7 / 4 / 2 | 42 / 31 / 63; 28 / 49 / 39; 20 / 50 / 23 | Ballistic weapons, armor |
| Canyons | 5 / 7 / 4 / 2 | 37 / 32 / 65; 26 / 48 / 41; 18 / 49 / 24 | Ballistic weapons and rockets, wheeled units |
| Outskirts | 5 / 7 / 4 / 2 | 45 / 32 / 66; 32 / 47 / 40; 23 / 46 / 24 | Rockets, tracked units, systems |
| Foundry Belt | 4 / 7 / 3 / 4 | 42 / 31 / 66; 28 / 49 / 41; 19 / 51 / 22 | Pieces, heavy ballistic weapons, armor, structure |
| Open Dunes | 5 / 7 / 4 / 2 | 36 / 33 / 67; 26 / 48 / 40; 18 / 48 / 24 | Wheeled units, rockets |
| Fortress Pass | 5 / 7 / 4 / 2 | 36 / 35 / 64; 34 / 46 / 40; 25 / 43 / 21 | Tracked units, armor, structure |
| Southern District | 5 / 7 / 4 / 2 | 30 / 35 / 80; 35 / 50 / 71; 28 / 52 / 57 | Energy weapons, hover units, systems |
| Frozen Wastes | 5 / 5 / 4 / 4 | – | Pieces, ballistic weapons, tracked units, structure |
| Far Shore | 5 / 7 / 4 / 2 | – | Rockets, hover units, mounted modules |
| Copper Flats | 4 / 7 / 4 / 3 | 33 / 38 / 69; 31 / 50 / 43; 23 / 48 / 25 | Rockets, tracked units, loaders |
| Grand Harbour | 7 / 6 / 4 / 1 | 29 / 35 / 80; 34 / 50 / 74; 27 / 53 / 64 | Units, energy weapons, hover units, shields |
| White Shelf | 5 / 5 / 6 / 2 | – | Modules, energy weapons, shields, mounted modules |

The type a sector has most of makes up 38 to 65% of its weapons, against 41% without a sector. The share of each grade stays within 11 points of a market without a sector, and ten restocks in one sector show 94 to 125 different listings, against 106 to 130.

### Gating

- **Notoriety** decides the grades drawn. A grade the ceiling doesn't reach is never drawn and never shown: nothing is "locked by notoriety".
- **Faction stock** belongs to an employer with a `market` block in its faction file. Its pool is the faction's catalogue variants sold on the market, the item variants they carry, and the gear the block lists: six items its builds carry (Militia: Twin HMG, Dual AC-20, MRL10, MML16, Combat Cannon, Reinf. Structure I; UEE: L-16, BEAM, PL-S-Repeater, Coilgun, Amplifier II, Shield Generator; Coalition: Seek-R, MML8, Swarm-Rs, QL-Launcher, Missile Pod, Loader I). Catalogue variants of tier `exclusiveFromTier` (3) or higher are sold only there: 32 builds at this commit (Militia 11, UEE 13, Coalition 8). Exclusive entries weigh 2; grades don't apply to faction stock. It is sold only in the sectors the faction holds (D121), from the standing below; in a contested sector that is still the holder's. Every faction's entries are drawn with a sector's offers, so they are there at once when it changes hands, while the offers stay until the restock.
  - Standing below Trusted (20): the faction's stock isn't shown.
  - Trusted: its section of the Factions view and its entries show, locked, with what opens them (`Market.FactionShelves`).
  - Favoured (`marketAccess`, 40, `Reputation.HasMarketAccess`): it can be bought, at 10% off.
  - Gating reads standing when shown and bought, not at the draw, so reaching Favoured opens the current stock at once.
- Item variants are never exclusive, so no general unit carries a gated item (the D71 leak can't occur).
- The Dune Raiders hire no one and have no `market` block: their builds stay in the general pool. HIVE factions have none.

### Chassis pieces

- **Sold** in the 2 piece slots: plain pieces of chassis whose bare chassis is traded. A piece costs `pieceSetFactor` (0.7) of the chassis price divided by the chassis's pieces per set (`salvage.piecesPerChassis`, or its own count), so a full set costs 70% of the bare chassis and assembles a stripped wreck (D9, `Company.Assemble`) that still needs repair and fitting.
- **Bought** from stock, plain or variant, at `sellFraction` of the plain piece price. Variant pieces are priced as plain ones.
- **Variant pieces are never sold.** They come from enemy wrecks only, so salvage stays the way to an exclusive build without the faction's favour.
- Pieces live in `Company.ChassisPieces`; buying adds to it, selling takes from it; assembly stays in the Unit Bay.

### Selling and loops

The market buys anything it trades, unlimited, at `sellFraction` (0.5) of its price; units as today (chassis by condition, locked items with it, fitted items back to stock). Loops closed by file checks:

| Loop | Rule |
|---|---|
| Buy at a discount or in one sector, sell back or in another | The faction's and the holder's discount ≤ 1 − `sellFraction` × `contestedWeapons`, and no price goes below the most any market pays (fixed-price budget variants included). |
| Buy a piece set, assemble, sell or repair and sell | `pieceSetFactor` × (1 − `holderDiscount`) ≥ `sellFraction`: a full set costs more than the market pays for the assembled unit at full condition. |
| Buy pieces, sell pieces | Pieces sell at `sellFraction` of their price. |
| Reroll stock by reloading | The draw is seeded by founding seed and restock number. |
| Reroll stock by waiting | Allowed; costs days and upkeep. |
| Sell then rebuy to refill an offer | Sales never add to offers. |

`SectorMarketTests` checks it over every listing, holder and contest, bought as an offer or from the holder's stock, with units at any condition and their items sold where each brings most. An explicit test does so on the shipped market with a `dump-items` output.

No disassembly of units into pieces may be added without pricing it under the unit's sale price.

### Saved

`Company.json` gains `market`: the number and day of the last restock, the interval, the offers the base added on its day, and for each sector drawn since then its entries (list, key, kind, count left). Prices, grades and discounts are computed, not saved. An entry whose key is no longer offered stays in the save but is neither listed nor sold (`Market.Offer`), and the next restock replaces it. No migration (save compatibility is decided before go-live).

### Content

`market.json` (schema 2) keeps pricing and adds the stock:

```jsonc
"stock": {
  "slots": { "units": 5, "weapons": 7, "modules": 4, "pieces": 2 },
  "grades": { "units": [60000, 150000, 250000], "weapons": [4000, 8000, 20000], "modules": [12000, 25000, 40000] },
  "gradeWeights": { "2": [75, 25, 0, 0], "3": [55, 35, 10, 0], "4": [40, 40, 20, 0], "5": [25, 40, 30, 5],
                    "6": [15, 35, 40, 10], "7": [10, 30, 40, 20], "8": [10, 25, 40, 25] },
  "quantities": { "gear": [[2, 4], [1, 3], [1, 2], [1, 1]], "units": [1, 1], "pieces": [1, 2] },
  "rarity": { "variant": 0.6, "itemVariant": 0.5 },
  "heldPieceFactor": 3,
  "weights": { },
  "basics": [ "variant:tt-boom-b0", "variant:tuv-r0", "<scout car guid>", "<badger guid>", "<mg7 guid>", ... ],
  "factionStock": { "slots": 4, "discount": 0.1, "exclusiveWeight": 2 }
},
"pieceSetFactor": 0.7,
"sectors": { "holderWeight": 3, "holderDiscount": 0.1, "contestedWeapons": 1.15, "contestedRepairs": 1.15 }
```

A sector in `world.json` can have `"market": { "slots": { "pieces": 4 }, "weights": { "Ballistic": 1.5, "<breaker guid>": 4 } }`.

A faction file opts in with `"market": { "exclusiveFromTier": 3, "offers": [ ... ] }`; `offers` lists extra ids. Militia, UEE and Coalition have the block, each with six gear offers; employers without a catalogue have none. The shipped-content tests check that no exclusive build is a basic, that the offers name no basic and no build kept for scenarios, and, with a `dump-items` output, that every basic and offer is traded. `reputation.json` gains `marketPreview` (20) next to `marketAccess`.

### Starting scenarios

Founding draws restock 1 at ceiling 2, so a new outfit has grade 1–2 offers and the basics. Scenarios need no new field.

### UI (Market page)

- **Views**: Offers, Basics, Factions (shown while any faction's stock is shown, from Trusted; a section per faction under its name, its entries grouped by kind, or "Sold in Canyons, Outskirts" where another holds the sector), Your Units, Your Stock. Entries come under kind headers (Units, Weapons, Modules, Pieces) with their counts.
- **Filter row**: search, the kind ("All Kinds") and, for the kind chosen, its facets; "Affordable"; the count.
- **Tiles**: price badge (discounted on Favoured faction stock; the sale price in Your Stock); a count chip "×3" from two on (none on basics); sold out greyed with "Sold Out"; locked greyed with "Locked".
- **Details**: rows Price, In Offer, Owned, Funds, the button. Faction stock adds Requires ("Favoured") and Standing ("Trusted, +27") while locked, with a disabled "Locked" button; Price shows what it differs from the list price by, "(-10%)" or "(+15%)". A piece shows those owned of a full set ("2 of 3").
- **Your Stock** lists pieces next to gear, sale price as the badge, with "Sell for …".
- The Timeline lists "Market Restock".

### Room left

- **World events** (D18): a modifier on pool weights by kind, faction or grade, from an event, fits the weight product.
- **Mobile base** (D27): its comms add offers to each restock and shorten the interval ([16](16-base.md)).

### Game and code it rests on

`Market.Sells` (the one place that decides what is for sale), `Market.SellPrice`, `Company.Advance` / `WaitUntilNextEvent` / `Upcoming`, `Company.FoundingSeed`, `SeededRandom`, `Company.ChassisPieces` / `ChassisPieceStock` / `Company.Assemble`, `Reputation.SeesMarketStock` / `HasMarketAccess` and `StandingRules.MarketPreview` / `MarketAccess`, faction catalogue `units` (`variant`, `tier`), `MarketPage` views and `NativeWidgets.Tile` badges. No game member beyond those the market already uses.

## Implementation
- Core: `Economy/Market` (prices, piece prices (`PiecePrice`, `PieceSellPrice`, with the pieces per set the plugin passes from the salvage rules), listings and pools, restocks and trades; refusals throw `InvalidOperationException` with a player-facing message and change nothing), `Economy/MarketFile` (parses `market.json` into `PricingRules` and `StockRules`), `Economy/StockDraw` (the seeded draw of a restock's offers; `Draw` takes any pool, slots and weight, for faction stock too), `Economy/FactionStock` (a faction's pool and exclusive builds, `Market.FactionStocks`, from the factions' `market` blocks; purchases from it pass a `FactionAccess` with the outfit's reputation, checked when bought), `Economy/MarketPlace` (where a market is and the rules by sector; every price paid comes from `Market.BuyPrice` and `SellPrice`), `Economy/MarketStock` (`Company.Market`: the last restock and the entries of each sector drawn since, with their counts left, saved in `Company.json` as `market`).
- Plugin: `GameMode/OutfitMarket` (self-check feature "Market"; loads the rules, draws the active outfit's stock at its contract ceiling where it stands when a restock has come or it is new there (`Stocked`: on loading the main game menu, after days pass and on every use; it gives the market in the outfit's sector as the war has it, while `Current` has list prices only), builds the market from `ItemsData.Items`, the loaded `ResearchNoteData` once they are loaded, the item variants in play and the market's variants, runs trades for the active outfit), `UI/Native/Hub/MarketPage` (the Hub tab's Market, [11](11-ui.md): the offers, basics and faction stocks from the market's shelves, in sections by kind, and the outfit's units and stock, chassis pieces included, with their sale prices).
- Debug: `merc market stock` lists the active outfit's stock where it stands (restock, next restock day, sector and holder, each list's entries with price and count left; `merc world move <sector>` puts it elsewhere), `merc market restock` draws the next restock now (it stays until the restock after it), `dump-state` shows `market-restock`. `merc market [list [chassis|variants|equipment|modules|pieces] | buy <item> [count] | buy variant <id> | buy piece <chassis> [count] | buy faction <faction> <key> [count] | sell <item> [count] | sell unit <id> | sell piece <chassis>[/<variant>] [count]]`; an item is named by its guid or its key, a piece by its chassis's guid and, for a variant piece, the variant id.
- Later UI: reuse the vanilla item card and stat panel (seen in the Engineering tab: name, description, type/size, properties, damage table) for item details.

## Verification
Core: derived, rounded and overridden prices, the shelves (offers with counts and sold out, basics, faction stock hidden, locked and open at its discount), the most expensive note, untraded items; variant prices (chassis plus items, fixed, not sold) and buying a variant; item variant prices (fixed, by factor, following an override, on an untraded base item) and their place in the list; an unlisted one sold but not bought; buying and selling gear and units move Scrip, stock and units together; refusals (funds, stock, a unit in work, chassis bought as gear, ended outfit) change nothing; `market.json` parsing and the shipped file. In-game: `merc market list` and `merc market stock` from the main game menu; buy and sell gear and a unit with `merc market`; the Market page's views show the offers (counts, sold out), basics, faction stocks (locked at Trusted, discounted at Favoured), units and stock (pieces with their full set), and its buttons buy and sell, faction stock and pieces included.
