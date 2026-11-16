# 09 — Markets

**Size:** S logic, M UI · **Phase:** P1 (one market) → P2 (regional markets)

## Game facts
- Items have no price. Usable signals: vanilla `ResearchNoteData.ResourceCost` (a list of `PlayerResource { ResourceData, Amount }`, the research cost of a note) and `ResearchNoteData.Unlocks` (the items the note unlocks), `VehicleDto` cost fields for JSON vehicles, and stats (size, weight, slot cost, HP/armor/shield, mounts).
- The four resources are `ResourceData` assets named Salvage, Plasteel, Red Mercury and Computronium. Most items are unlocked by one note; a few by two (e.g. a workshop variant). A handful of items (debug and enemy-only weapons, the empty placeholders) have no note.
- The research notes are not loaded on the title screen; they are once the main game menu has loaded (`ResearchDataManager`, `DontDestroyOnLoad`). The game's item list is `ItemsData.Items`; other `ItemData` assets are enemy-only or placeholders.
- Research and resources are disabled in merc mode (D4), but their *data* is still a useful input for prices.

## Design
- **Prices** (Core `Economy/Market`, rules from `market.json`): an item's price is its research value, the resource cost of the most expensive note that unlocks it with each resource worth `resourceValues` Scrip per unit, times its kind's factor (`kindFactors`: vehicle, equipment, module), rounded to a multiple of `roundTo`. `prices` fixes an item's price by its identifier; 0 takes it off the market. An item with neither a research cost nor a fixed price isn't traded. Only items in the game's item list are offered. Prices are derived when the market first opens, so no market state is saved.
- **Buying** gear puts it in stock; buying a chassis adds a bare, undamaged unit named after the chassis (`Company.AddUnit`), to be fitted from stock in the vehicle builder. A purchase the funds don't cover is refused. The market's stock is unlimited.
- **Variants** (D37, [02](02-ownership-and-inventory.md)) are sold next to bare chassis: a variant whose `availability` lists `market` is sold as an undamaged unit with its loadout fitted, the items belonging to the unit, named after the variant and recording its id (`Market.BuyVariant`). Its price is its chassis's price plus that of each item it carries, unless its file fixes a `price` (0 keeps it off the market). A fixed price below what the market pays for the chassis and items (`sellFraction` of each) is refused, since buying and selling the unit would make Scrip; a variant without a fixed price whose chassis or an item isn't traded isn't sold. The market logs both when it opens (`Market.VariantProblems`). A unit of a variant sells like any other unit.
- **Selling** gear takes it from stock for `sellFraction` of its price. Selling a unit pays `sellFraction` of its chassis's price times the unit's condition; its fitted items go back to stock, to be sold separately (at the same price as with the unit) or fitted elsewhere, so a sale never disposes of gear the player didn't pick. The selected unit and a unit in work (`Company.Timeline.JobOf`) can't be sold. Unit ids are never reused (`Company.NextUnitId`), so a bought unit never takes a sold one's id.
- Trades are instant and record `Purchase` and `Sale` ledger entries.
- **Later:** regional markets (strategic-map regions) with different stock profiles that refresh on the calendar; limited stock; reputation discounts and restricted stock ([07](07-reputation.md)); salvage pieces as trade goods.

## Implementation
- Core: `Economy/Market` (prices and trades; refusals throw `InvalidOperationException` with a player-facing message and change nothing), `Economy/MarketFile` (parses `market.json`).
- Plugin: `GameMode/OutfitMarket` (self-check feature "Market"; loads the rules, builds the market from `ItemsData.Items`, the loaded `ResearchNoteData` once they are loaded and the market's variants, runs trades for the active outfit), `UI/Native/Hub/MarketPage` (the Hub tab's Market, [11](11-ui.md): items for sale by kind, each chassis followed by its variants with their price and loadout, the outfit's units and stock with their sale prices).
- Debug: `merc market [list [chassis|variants|equipment|modules] | buy <item-guid> [count] | buy variant <id> | sell <item-guid> [count] | sell unit <id>]`.
- Later UI: reuse the vanilla item card and stat panel (seen in the Engineering tab: name, description, type/size, properties, damage table) for item details.

## Verification
Core: derived, rounded and overridden prices, the most expensive note, untraded items; variant prices (chassis plus items, fixed, not sold) and buying a variant; buying and selling gear and units move Scrip, stock and units together; refusals (funds, stock, selected unit, chassis bought as gear, ended outfit) change nothing; `market.json` parsing and the shipped file. In-game: `merc market list` from the main game menu; buy and sell gear and a unit with `merc market`; the Market tab shows the units, stock and items for sale, and its buttons trade; its Chassis page lists the variants with their loadout and price, and buying one adds a fitted unit.
