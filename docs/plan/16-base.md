# 16 — Base

**Size:** M–L · **Phase:** P2

## Goal
The outfit lives on a walker or land crawler large enough to carry its units, stock and workshops (D24, D27). Its sections hold upgrades that cost Scrip, take days to install and raise the monthly upkeep (D101). The Hub's Base page shows it as a drawing whose sections are clicked. Upkeep is the only limit on having everything.

Moving on the map is [17](17-strategic-map.md). Not in the first version: crew, defending the base, storage limits, a power limit.

## Game facts
- **Support items** (`EquipmentItemData` of the types Artillery, Turret and Drone, size Portable) point at a prefab with a `PlayerSupportHandler` and a `Support.PlayerStrikeHandler`. Every mission scene has four `P_SupportSpawner` objects (`SupportMount1` to `4`, `_supportMountId` 0 to 3) outside the vehicle. On `P_VehicleSpawner.OnPlayerLoadoutSpawned` each instantiates `PlayerLoadoutData.SelectedSupportItems[id].ItemPrefab` if there is one, so the chassis doesn't matter. *(asset files: 31 mission scenes)*
- **Calling one:** `PlayerInputController.OnAbility(id)` → `PlayerSupportHandler.CheckSupport` → `PlayerStrikeHandler.CallStrike`, which aims at the object tagged `Pointer`, raises the static `PlayerSupportHandler.OnSupportUsed(id, activeDuration, rearmTime)` and instantiates `_strikeAmount` of `_strikePrefabs` within `_radius` over `_delay` + `_randomExtraDelay`. It can be called again after `_rearmDuration`. There is no range limit and no limit per mission.
- **Keys:** Ability 1 to 4 are `1` to `4`, on a gamepad the d-pad. The squad order keys are `Z`, `X`, `C` and `V` ([10](10-squad-ai-and-pilots.md)), so they don't clash.
- **HUD:** `HudSupportListHandler.Start` shows a `HudSupportRowHandler` for each filled support slot, at the bottom left. A row goes from "Active" to "Rearming" to "Ready" by the times of `OnSupportUsed`.
- **Artillery items** *(asset files; damage is the mean a unit takes from one call, at the aim point / half way out / at the edge, with a clear line of sight)*:

  | Item | Prefab | Shells | Circle | Lasts | Shell | Damage |
  |---|---|---|---|---|---|---|
  | Rocket Barrage | `PrecisionMortar` | 4 | 8 | 2 s | 100, blast 7 | 365 / 324 / 178 |
  | Mortar Strike | `MortarStrike` | 8 | 16 | 3 s | 100, blast 7 | 447 / 276 / 55 |
  | Mortar Barrage | `MortarBarrage` | 32 | 32 | 16 s | 100, blast 7 | 868 / 218 / 53 |
  | Howitzer | `Howitzer` | 4 | 16 | 3 s | 200, blast 13 | 657 / 527 / 177 |
  | Motivator | `HowitzerBarrage` | 32 | 48 | 16 s | 200, blast 13 | 1799 / 460 / 116 |
  | Kinetic Strike | `Artillery_KineticStrike` | 1 | 1 | 2 s | 1200, blast 2 | 1200 on what it hits |
  | EMP Strike | `Artillery_EMPStrike` | 1 | 1 | 2 s | 500 EMP, blast 14 | 500 |
  | Plasma Barrage | `Artillery_PlasmaBarrage` | 16 | 24 | 8 s | 200 plasma, blast 5 | 1009 / 249 / 62 |

  The Rocket Barrage shares the Precision Mortar's prefab: what falls are four mortar shells.
- **Friendly fire:** the shells' `ExplosionHandler._damageLayerMask` is layers 0, 6, 9 and 15. Layer 6 is the player's side, so a strike hits the main unit, squadmates and escorted units as it hits enemies.

## Content: `base.json`
```jsonc
{
  "schemaVersion": 1,
  "sections": [
    { "id": "catapults", "label": "Catapults", "start": "two", "repairPrice": 4000, "repairDays": 3, "levels": [
      { "id": "two", "label": "Two Catapults", "effects": [ { "kind": "squad", "units": 2 } ] },
      { "id": "three", "label": "Three Catapults", "price": 30000, "installDays": 6, "upkeep": 3000, "effects": [ { "kind": "squad", "units": 3 } ] },
      { "id": "four", "label": "Four Catapults", "price": 75000, "installDays": 10, "upkeep": 7000, "effects": [ { "kind": "squad", "units": 4 } ] } ] },
    { "id": "artillery", "label": "Artillery", "modules": [
      { "id": "mortars", "label": "Mortars", "price": 40000, "installDays": 5, "upkeep": 3000,
        "effects": [ { "kind": "fireMission", "item": "bd70fb08-bc3e-4985-8ec6-573544d5b78e", "shells": 32, "seconds": 16 } ] } ] } // Mortar Barrage
  ]
}
```
- **Sections** are those of the drawing: `catapults`, `engineering`, `artillery`, `sensors`, `comms`. Another id is an error. The unit hold is part of the picture and holds no upgrade.
- A section has either `levels`, installed one after the other, or `modules`, of which one is fitted. An entry has an `id` (kept in saves), a `label`, `price`, `installDays`, `upkeep` (all 0 when left out), `effects`, and `picture`, the drawing's state it shows (its `id` when left out), so an entry without art of its own can use another's.
- `start` is what a new outfit has, and one saved without a base; left out, the section is empty.
- `repairPrice` and `repairDays` (0 when left out) are what a section's repair takes in an outfit that starts with it damaged.
- Only the fitted entry's effects and upkeep count: a level states its whole effect, not what it adds to the one below.
- **Effect kinds** are a fixed catalog; content combines them but can't add one:

  | Kind | Fields | Read by | Of several |
  |---|---|---|---|
  | `squad` | `units` (1 to 4) | `Company.SquadLimit` | the highest |
  | `berths` | `units` | `Company.Refit`, `Company.Repair` | the highest |
  | `fireMission` | `item` (a support item); `shells`, `circle`, `seconds`, `damage`, `blast` to change its strike, `rocket` (a weapon) for shells that look like its projectile | the contract's mission (`FireMissions`) | one support slot each, at most 4 |
  | `intel` | `level` (1 to 3) | the contract window | the highest |
  | `marketOffers` | `units`, `weapons`, `modules`, `pieces`, `pilots` (candidates for hire) | the market's restock | added up |
  | `marketRestock` | `percent` | the market's restock | added up |

- The file is read as `economy.json` is: comments allowed, unknown fields are errors, problems reported by section and entry. `start` must give a squad and a berth. Each effect has a one-line text for the player made in Core ("Squad of 3", "2 berths", "+4 market offers", "Restock 20% sooner"); no prose is authored.
- Squad limit and berths come from the base alone; `economy.json` has neither.
- **A kind in code** is a record deriving from `BaseEffect`, in a file of its own: its parameters are the fields, `Describe` its line for the player and `Problems` its checks. Listed in `BaseEffect.Kinds` it can be used in content, and its rule reads it with `OutfitBase.Effects<T>()`. A kind that isn't listed is an error, so content can't use one the game mode doesn't act on. A section takes an entry in `base.json` and nothing else.

## Core model
`MercHavoc.Core/Bases/`: `BaseFile` and `BaseCatalog` (the content), `OutfitBase` (the outfit's base), `BaseInstallation` (work on a section).

- **`Company.Base`** holds the fitted entry per section, the damaged sections and the installations in work; it answers what the effects add up to. `Company.SquadLimit` reads it, so the squad selection (`SquadSlots.CountFor`, `Check`) stays as it is. `Refit` and `Repair` compare `Timeline.Jobs.Count` with `Base.Berths`.
- **Installing** (`Company.Install(section, entry)`) charges the price as a ledger entry of a new kind `Base` and puts the section in work until its day. Refused for a level that isn't the next, an entry already fitted, a section in work or damaged, or too little Scrip. Sections are worked on independently, one entry each at a time. What was fitted keeps working and costing its upkeep until the new entry replaces it on its day. An entry without `installDays` is fitted at once.
- **Modules** aren't kept: one that is replaced or taken out is gone, and having it again costs its price. Otherwise taking one out just before the upkeep falls due and fitting it again after would save its upkeep every month.
- **Taking down** (`Company.TakeDown(section)`): a section goes down a level, or its module comes out, at once and without a refund, so the player can lower the upkeep. What is taken has to be bought again. The section's `start` module, if it has one, takes the place of the one taken out. Refused at or below `start`, for an empty or damaged section and while the section is in work (`TakeDownRefusal`). `OutfitBase.TakeDownOf(section)` tells beforehand what would be taken and left, the change in upkeep and the squad limit after it. Berths and catapults in use don't stop it: jobs in work run on, and the lower squad limit holds from the next deployment.
- **Damaged sections:** a scenario can start its outfits with damaged sections (`damaged` in `scenarios.json`: section ids, or a pick of them drawn last with the founding seed, [01](01-merc-mode-company-saves.md)). Nothing damages the base later.
  - A damaged section keeps its start and what that gives, so two catapults and one berth are there from the first day. Until it is repaired it takes no installation and isn't taken down (`InstallRefusal.SectionDamaged`, `TakeDownRefusal.SectionDamaged`), and `Fit` throws.
  - **Repairing** (`Company.RepairSection(section)`) is an installation without an entry (`BaseInstallation.EntryId` null): it charges `repairPrice` as a ledger entry of the kind `Base` ("Repair: Sensors"), puts the section in work for `repairDays` without a berth, and adds no upkeep. On its day the `InstallationDone`, its `Entry` null, takes the damage away. Refused for a section that isn't damaged, one in work, or too little Scrip (`SectionRepairRefusal`).
- **Not a `ScheduledJob`:** a scheduled job is work on a unit (`UnitId`), and every reader of `Timeline.Jobs` takes it for one, the berth count included. Installations are a list of their own in `OutfitBase`, so they never take a berth.
- **Time:** `Company.Advance` resolves the earliest of the next job, the next installation and the upkeep; on one day jobs, then installations, then upkeep. The `TimelineEvent` `InstallationDone` is in `Upcoming` and `CalendarAdvance.Resolved`, so the Timeline lists it and Wait stops at it. Its other readers: `MercText.Event` and `EventName`, `TimelinePage.ColorOf`, `OutfitStatus.Of`, and the day logs of `ActiveOutfit` and `OutfitContracts`.
- **Upkeep** is what `UpkeepRates` charges plus the fitted entries' (`"base 6,500 + upgrades 4,500 + 3 units 7,500 + 1 pilot 1,200"`, without the upgrades while they cost nothing). `NextUpkeep` and `BankruptingUpkeep` count an installation that completes on or before the due day at its new upkeep; otherwise the forecast, which is exact today, would miss the first charge after an installation.
- **Save:** `Company.json` gains `Base` (fitted, damaged and in work, by id). The schema version stays: a document without `Base` is read with each section's `start`. Ids the content no longer has are kept and do nothing; a section whose fitted id is unknown counts as at its `start`, and an installation of an unknown id never completes, isn't on the Timeline and doesn't keep its section from other work, which takes its place in the save.
- **Broken content:** with a `base.json` that can't be read an outfit has one unit in a squad and one berth, installs nothing, and its saved `Base` is written back unchanged. An installation whose day passed meanwhile is fitted when the outfit is next read with its content.
- **In the plugin:** `BaseUpgrades.Install`, `Repair` and `TakeDown` go through `ActiveOutfit`, which saves, and throw a refusal as a line for the player.
- **Debug:** `merc base` lists the sections with their entries, prices, days and upkeep; `merc base install <section> <entry>` installs, `repair <section>` repairs and `down <section>` takes down as the player does, `complete [<section>]` ends the installations and repairs in work at once, and `fit <section> <entry>` fits any entry at once and for free. `dump-state` shows the base in `outfit-company`.

## Squad size on the board
`ContractGenerator` takes the outfit's squad limit when a board is posted, for two rules:
- **Duels** are fought against a squad as large as the player's own (D50): one larger than the limit isn't posted.
- **The `small-squad` and `no-squad` twists** pay for a smaller squad: each is drawn only where its `maxSquadmates` is below the limit minus 1 too. At a limit of 2, `small-squad` would pay 15% more for nothing on 4 to 7% of contracts from ceiling 3 up.

At a limit of 4 neither rule leaves anything out of the shipped content.

A board already posted stays when the limit changes, and the squad selection offers slots by the limit of the day: after a section is taken down, a duel posted before can have more opponents than the squad has slots. The question before a catapult is taken down gives the largest such duel (`ContractBook.LargestDuelOver`), and the contract window the squadmates the outfit can bring, in the refusal colour.

## Artillery
- **`FireMissions.For`** (Core) gives a contract the strikes of the fitted entries, each under its entry's label. A duel gets none, as nothing else enters one (D50).
- **The support slot:** while a contract's mission is launched (`ContractRun.Launch`, before `LoadMissionScene`), `FireSupport` puts each strike's item into `SelectedSupportItems` of the runtime `PlayerLoadoutData`, the first in slot 0. The game spawns it, shows its HUD row and calls it on Ability 1. `PlayerLoadoutManager` saves its own `_loadoutSelections` and never reads the runtime slots back, so a strike is never saved. The slots are emptied as the run ends, whatever the ending, and start empty after a crash. Units keep having no support items (D46): the slot belongs to the mission, not to a unit's loadout. No patch is needed.
- **The effect's line** gives the shells and the damage of each ("1 strike per contract: 32 shells, 100 damage each"), so `base.json` names the damage also where it is the item's own.
- **The item** is a copy (`StrikeItems`, `ItemCopies`) under the entry's label, so the HUD row names what the player fitted. Its strike, shells and explosions are templates of its own (`WeaponTemplates`) with the effect's numbers.
- **One per contract:** on `PlayerSupportHandler.OnSupportUsed` the handler component is disabled, which takes it off `OnAbility`; the strike's own coroutines run on. The ability keys are held while the main unit is in its drop pod (`PlayerInputControllerDropPatch`). Its HUD row (`SpentSupportRow`) counts the strike down and hides once the last shell has landed, with the `Invoke`s to "Rearming" and "Ready" cancelled.
- **Friendly fire stays** as the game has it. The strike's own circle shows where it lands. The main unit's, squadmates' and escorted units' damage goes through their sections.
- The support lines the strikes play are silenced (`DialogueHandlerPatch`).
- **MLRS:** the Rocket Barrage's strike with 48 rockets over a circle of 32 in 5 s, each of damage 65 and blast 6. A shell of the game is a `StrikeHandler` that moves its `_shellObject` from 180 units off to the impact in a second. `RocketShell` gives that object the sprite and the trail (what the projectile detaches as it despawns) of the projectile the `rocket` weapon fires, the MRL20's, and points it along its flight. The impact is a mortar shell's explosion.
- **The HUD row's place** (`UI/SupportRows`) is the bottom right, where a contract's mission scene gets the game's row list moved as it loads: on top of the key hints in the column of the weapon rows (`HudWeaponGroupsManager`), whose layout stacks up to four rows and moves them up for a unit with more weapons. The rows are mirrored: the key at the left, the bar flush with the weapon rows at the right. The row's number, which the key repeats, is hidden. `HudPanels` reads them as part of the weapon rows' panel.
- **Measured** *(6 calls each on units held in place; a heavy unit is a Conqueror with 2482 of hull, armor and shield at the aim point, its damage taken without armor, shield or an end to its health; the group is six Technicals of 345 in two rows, 10 apart. The game scatters the shells evenly by distance from the aim point, so the middle takes most)*:

  | Module | Heavy unit: mean (least to most) | Group: mean per unit | Destroyed of six |
  |---|---|---|---|
  | MLRS | 700 (520 to 820) | 200 | 1.2 |
  | Mortars | 970 (800 to 1,340) | 220 | 2.2 |
  | Howitzer | 1,280 (890 to 1,610) | 330 | 5 |

  One of the group's six places took far less in every call from the mortars (57) and the howitzer (235), so cover probably stood in the way; without it their means are 250 and 340. The MLRS was measured on open ground.
- **Debug:** `merc-mission strike [<dx> <dy>]` calls the first strike left on a spot off the player's unit. `dump-state` shows the slots and the strikes of the scene in `fire-support`.

## Sensors
The board shows a contract's difficulty and nothing of its force ([14](14-opposing-forces.md)). `ForceIntel` (Core) reads the force stored with the contract, and the contract window's Target section gets a row per line:

| Level | Row | From |
|---|---|---|
| 1 | Units: "Up to 6", "7 to 12", "13 or more" | units of `ContractForce.Start` |
| 2 | Units: "Up to 4", "5 to 6", "7 to 9", "10 to 13", "14 or more"; Heaviest: "Light", "Medium", "Heavy", "Elite" | the same; the highest `CatalogueUnit.UnitTier` in the start |
| 3 | as 2; Reinforcements: "None", "Up to 4", 9, 15, 30 and so on in steps of 30, or "Endless"; Their Heaviest: the heaviest among them | units of `ContractForce.Reinforcements` times their firings, and the start's respawns |

- **Never exact:** the ranges are fixed, not drawn round the number, so they give away no more than they say. The enemy's units are never named.
- **Always true:** the force is resolved when the contract is posted, and hostility and a twist's reinforcement are stored in its `Reinforcements`, so a later change of standing or content doesn't move it. Reinforcements read "up to" because a trigger may never fire.
- **Groups:** a unit group of several can be rated above its units: three Constables are tier 2, a Constable is tier 1. The catalogue's `unitTier` gives the tier of a group's heaviest unit then, so Heaviest is true of single units.
- A plain "reinforcements: yes" would say nothing: 93 to 97% of contracts that aren't duels have some.
- **"Unknown"** stands for Units where the map's own spawning is in play (`Force` null or `Ambient`, 1 to 8% of contracts by difficulty), and no other row is shown then. It also stands for a count with a unit group that isn't in the catalogue of the force's faction, which has the units and tiers per group; the heaviest row under it is left out. In the shipped content that is the reinforcements of `industrial-convoy`, about 3% of contracts from difficulty 2.
- **A duel** shows only Heaviest, as its size is known and nothing joins it.
- It is worked out when the contract is shown (`OutfitContracts.Intel`), so a new level reads the board already posted.
- **How the ranges spread** *(73,500 contracts at every ceiling and standing band, squad limit 4; without duels and the map's own spawning)*:

  | Difficulty | Level 1: up to 6 / 7 to 12 / 13 or more | Level 2: up to 4 / 5 to 6 / 7 to 9 / 10 to 13 / 14 or more | Reinforcements: up to 4 / 9 / 15 / 30 / more |
  |---|---|---|---|
  | 1 | 100 / 0 / 0% | 56 / 44 / 0 / 0 / 0% | 44 / 38 / 11 / 1 / 0% |
  | 2 | 82 / 18 / 0 | 38 / 44 / 18 / 0 / 0 | 31 / 37 / 15 / 5 / 0 |
  | 4 | 62 / 34 / 4 | 27 / 35 / 25 / 10 / 3 | 27 / 33 / 13 / 12 / 3 |
  | 6 | 52 / 40 / 8 | 22 / 30 / 28 / 15 / 6 | 18 / 32 / 17 / 13 / 6 |
  | 8 | 49 / 41 / 10 | 22 / 27 / 27 / 16 / 8 | 21 / 37 / 12 / 9 / 8 |

  The rest of the reinforcements are none (3 to 7%), endless (1 to 3%) or unknown.

## Comms
- `marketOffers` adds to `stock.slots` of `market.json` (5 units, 7 weapons, 4 modules, 2 pieces) and `marketRestock` shortens the outfit's `market.restockDays` (D96), rounded, at least 1 day (`Company.RestockInterval`). The offers go to the draw of a restock (`Market.Restock`), the interval to the outfit's `MarketStock`. The comms' candidates for hire (1 and 2) are a `marketOffers` of their own, so the Base page has a line for them. Faction stock, prices, grades and quantities don't change.
- New slots show from the next restock on, so installing never rerolls the stock.
- **Restocks on the way:** the stock is drawn once the days have passed, so a wait or a contract can hold restocks from before and after an installation. `Company.Advance` therefore settles them on the installation's day: restocks up to the day before come at the old interval with the old offers, one on the day itself still comes, with the new offers, as the last thing that day, and the new interval holds from the next day on. The last restock that came is kept in `MarketStock.Due`, saved with the outfit, until it is drawn. One long wait so ends with the same stock as waiting day by day. A dish taken down is settled the same way on its day: a restock of that day still has the dish's offers, and the longer interval holds from the next day on.
- **Never later:** restocks are counted from day 1, so the first one at a shorter interval can be later than the next one at the old (from 7 to 6 days on day 7: day 13 instead of 8). The sooner one then still comes, and the new interval follows it.
- The Timeline and the Hub's side list show the next restock at the old interval until the installation's day.

## Base page
`BasePage : IHubPage` (`UI/Native/Hub/`, after Market), found by `HubPages` like the others. Its status line is the section whose installation or repair is done next ("Catapults in 3 days", `HubStatus.Base`), else none; the entry's name would not fit the side list.

- **Left**, three quarters: the drawing over the list of sections. **Right**: the selected section's name and its entries; below them the upkeep of all upgrades. Parts: `HubRows.Pane`, `NativeWidgets.Header`, `PropertyRow` and `Button`, `PageContext.Run` for installing (it changes the company) and `Change` for selecting a section. The first section is selected on entering the page.
- **List** (`BaseSectionList`): a row per section of the catalog with its name, a mark per level (one for a section of modules) lit up to what is fitted, also while it is damaged, and at the right the entry in work with the time to it ("Three catapults in 6 days", "Repaired in 2 days"), else "Damaged" in the refusal colour, the one fitted, or "Empty".
- **Entries:** each has a row per effect, its price, days and upkeep, and Install. Where a module is fitted, the others' button names what is lost: "Replace Howitzer". The entry fitted and the one in work show their effects and upkeep, and "Fitted" or the days left ("6 days left") in place of the button; under "Fitted" is the button to take it out (below); a level below the fitted one shows its effects only. A button is off when `Company.InstallRefusalOf` gives a refusal, and a price the funds don't cover is in the refusal colour. An entry's look comes from the catalog alone, so a new section or entry needs no code here.
- **A damaged section** has a block "Damaged" where its next entry would be, under the one fitted: the repair's price and days with the button Repair, or "Repair: 2 days left" while it is in work. Its entries show what they would give and cost, without buttons, so Repair is the only one. That way the tallest section, engineering, fits without a scroll bar.
- **Taking down** (`BaseTakeDown`): the fitted entry's block ends in a secondary button, "Take Down" for a level and "Remove" for a module; there is none at the section's start, and it is off while the section is in work. Pressing it asks first, in place: "Take down Three Catapults?" or "Remove Howitzer?" where "Fitted" was, the upkeep saved, "Refund: None" and "Posted Duel: 3 against 2" where a duel on the board is larger than the squad would be, with a white button that takes it out, and the secondary one as Cancel. The upkeep is always there, so the white button never is where the first press was. Selecting another section drops the question.
- **Section pickers:** `BasePage` gives `BaseSectionList.Build` and `BaseDrawingPicker.Build` the selected section and what to run with a pressed one's id, and gets a `SelectionMarks` from each that moves its mark. A section selected in either is marked in both.
- **Drawing:** a four-legged walker from the side, the mod's own work, in `Content/base/`. Every picture is white lines on a transparent canvas of 512 by 270 pixels, so all of them go on the same rectangle.
  - **Pictures:** `<section>-<entry>.png`, the entry being the `picture` of the section's fitted entry: catapults `two` to `four`, engineering `one` to `four`, artillery `mlrs`, `mortars` and `howitzer` (each with the mount), sensors `one` to `three`, comms `one` and `two`. `empty` is a section with nothing fitted (artillery, sensors, comms) and `damaged` a wrecked one (all five), in which what still works looks usable: two battered catapults stand beside the wreckage of the other two, and the first berth is whole beside three broken doors. Neither is an entry's `id`. A section in work shows what is fitted until its day, and one that `base.json` leaves out shows `empty`, if it has that, and takes no clicks. `legs`, `hull` and `hold` have one picture each; `patches` is optional, plates over the hull and legs of a worn base.
  - **Picking a picture** (`BaseDrawing.Pictures` in Core): `damaged` for a damaged section, else the fitted entry's. One that is missing or can't be read, or whose mask can't, gives way to the entry's `picture`, its `id`, then `empty`, then nothing, with one warning in the log. The base shows as worn, with the `patches`, while any of its sections is damaged; the last repair takes them off.
  - **Masks:** `<picture>-mask.png` is the area a picture covers: the click area, the fill of the selected section, and what it hides of the layers behind it.
  - **`layers.json`** has the canvas size and the layers from back to front.
  - **Hiding:** the page's ground is the translucent black of the game's panel, so no fill colour matches it. Going from the front layer to the back one, a picture and its mask lose the pixels that the masks in front of them cover, before the textures are made (`BaseDrawing.Compose`), and is cut to what is left. The click areas then don't overlap either.
  - **Textures** (`BaseArt`): a picture is read when it is first shown and kept; the sprites are kept too, until the base shows other pictures. Reading the pictures takes about 50 ms, once a session; after that the drawing adds 3 to 5 ms to a build of the page, and 8 to 12 when a picture changed.
  - **Colours:** `Image.color` of the lines: white for what can be clicked, grey (0.55, 0.55, 0.6) for the rest (legs, hull, hold, patches and a section `base.json` leaves out), the amber `SelectedColor` for the selected section (`SelectionMarks`), whose mask is filled with the same amber at 10%. An unselected mask is clear and still takes clicks. The mask is the button's target graphic and lights up under the pointer with the same amber at 30% (`ButtonStyle.Shape`), more than a list's entry, as the section's lines cover much of it; the lines are white already and couldn't get lighter. The list's row doesn't light with it.
  - **Clicks:** each section is a `Button` on its mask's `Image` with `alphaHitTestMinimumThreshold` 0.5, which needs a readable texture (`ImageConversion.LoadImage`) and a full-rectangle sprite. The lines aren't raycast targets. A button is as large as what is seen of its section, so the event system's automatic navigation goes along the deck, down to the engineering bay and on to the list.
  - **Scale:** point filtering, and a whole number of screen pixels per pixel, or lines differ in width: `pixels = max(1, floor(min(paneWidth * scaleFactor / 512, height * scaleFactor / 270)))`, `height` being what the list leaves of the page's and `scaleFactor` the root canvas's; the rectangle is `512 * pixels / scaleFactor` by `270 * pixels / scaleFactor` units, centred in the pane and starting on a whole screen pixel (`BaseDrawingBox`). It is worked out again when the resolution changes. The menu's canvas is 1920 by 1080 units, so the scale factor is 1.33 at 2560x1440.
  - **Room:** three quarters of the page (`HubRows.Pane` weights 3 and 1 with a spacing of 24) are 1180 units. That gives 2 screen pixels at 1920x1080 (1024 by 540 units), 3 at 2560x1440 (1152 by 607) and 4 at 3840x2160 (1024 by 540). At two thirds of the page 2560x1440 falls back to 2. The page is 911 units high; at 2560x1440 the drawing leaves 300 for what goes below it.
  - **Drawn by** `tools/base-drawing/draw.py`, which writes the pictures, masks and `layers.json` anew; with `--preview <folder>` it writes a sheet of every state.
- `HoverState` finds the control under the pointer by its graphics that take the pointer (`Graphic.Raycast`), as the rectangles of sections overlap.
- The list names the sections; the drawing has no texts. For the debug channel `ui list BaseSection` gives the drawn sections' indices for `ui click` and `ui hover`.
- The page works without the drawing, with the list of sections alone.

## Balance
### What the generator assumes
No squad size: a force is bought from `budget` (70 + 20 per difficulty above 1), whatever the squad. The forces are tried with squads worth 74 to 238 threat, or 222,000 to 714,000 Scrip of units at 3,000 a point; squads of about 40 lost two staged contracts at difficulty 3 ([05](05-contracts.md)).

*(Shipped content without hand-written forces, 2000 boards per ceiling; duels and contracts on the map's own spawning left out of units and threat.)*

| Difficulty | Pay | Days | Start units (10th to 90th percentile) | Start threat | Reinforcements, all firings |
|---|---|---|---|---|---|
| 1 | 5,100 | 1.1 | 4.3 (3 to 6) | 43 | 4.0 units, threat 34 |
| 2 | 8,400 | 1.9 | 5.0 (3 to 7) | 54 | 5.6, 53 |
| 3 | 10,500 | 2.3 | 6.1 (3 to 9) | 68 | 5.8, 65 |
| 4 | 12,800 | 2.6 | 6.5 (3 to 11) | 83 | 8.1, 126 |
| 5 | 14,800 | 2.8 | 6.9 (3 to 12) | 95 | 8.6, 149 |
| 6 | 16,700 | 2.8 | 7.2 (3 to 12) | 106 | 9.6, 174 |

The average contract pays 6,700 in 1.4 days at ceiling 2, 8,600 at 3, 9,800 at 4, 11,800 at 5 and 13,600 in 2.5 days at 6. The days are the work alone, without the trip ([17](17-strategic-map.md)).

### Starting with a squad of 2
Both scenarios start with two units, so the limit costs nothing at founding. It binds with the third unit, which 8,500 Scrip buys on day 1. Ceiling 3 comes after two completed contracts at the ceiling and 4 after four, so the third catapult has to be within reach there: a start at difficulty 3 has half as much threat again as one at difficulty 1.

### Starting with one berth
Two units back from a contract wait one after the other. Waiting costs nothing but upkeep, about 430 Scrip a day for a starting outfit.

| Both units back with | One berth | Four berths |
|---|---|---|
| 15% of the hull lost | 4 days | 2 |
| 30%, and a damaged section | 8 | 4 |
| 45%, and a destroyed section | 16 | 8 |
| The founding condition of Scraping By | 7 | 5 |

In the second row an outfit at ceiling 2 that never fails does 2.9 contracts a month with one berth against 4.7 with four, at 2.4 days a contract. The repair days stay as they are, so the second berth is the upgrade that is felt first.

### The first two months
*(3,000 seeds per row, on the shipped content and Core's own rules for boards, reputation, repairs, salvage and upkeep; five offers without trips, contracts a day longer than their work; means. [17](17-strategic-map.md), Simulated, has the same outfit with trips.)*

| Scenario | Start | Contracts in month 1 | Days waited | Funds on day 31, before and after the upkeep | Bankrupt in month 1 / by the end of month 2 | Can pay the second berth in month 1 / 2 |
|---|---|---|---|---|---|---|
| Scraping By | squad of 2, 1 berth | 2.7 | 22 | 27,900 / 14,900 | 9 / 15% | 6 / 31% |
| | 4 and 4 | 3.5 | 19 | 32,400 / 19,400 | 9 / 13% | 28 / 57% |
| Sight Unseen | squad of 2, 1 berth | 2.7 | 22 | 25,000 / 12,900 | 9 / 15% | 3 / 28% |
| | 4 and 4 | 3.6 | 19 | 29,800 / 17,700 | 9 / 14% | 22 / 54% |

- **Without pilots:** these runs have an outfit's own upkeep of 8,000 and nobody to pay. With the founding pilot and 6,500 they come out the same ([10](10-squad-ai-and-pilots.md), The first two months).
- **Assumptions:** the outfit deploys its two starting units and buys nothing. It takes the board's contract with the best expected pay at any difficulty offered, and completes 85% of those at a strength of difficulty 2.5, which rises by 0.1 a contract (95% one below, 68% one above, [07](07-reputation.md)). After a completed contract each unit has one of the first three rows of the table above: 15% of the hull (50% of the time), 30% and a section at half (35%) or 45% and a destroyed section (15%); after a failed one always the third. It repairs everything before it deploys again, the costlier unit first, as `economy.json` prices it, but keeps the next upkeep back in the last 8 days of a month. It completes half the bonus objectives, destroys the start's units and two more, by the loot tables of light HIVE units, and sells its picks. "Can pay" is 18,000 with the next upkeep left over and both units repaired; the outfit doesn't buy it.
- **One berth makes the start slower, not deadlier.** It costs 0.8 contracts in the first month, and fewer contracts also mean fewer repairs. With two berths from the start 14 to 16% are bankrupt by the end of month 2.
- **About one outfit in seven is bankrupt within two months**, with either start: failed contracts pay nothing and cost 11,400 in repairs for both units. If every contract is completed it is under 1%. Repairs take 60% of what contracts and salvage bring in.
- **With other damage:** at the first row after every completed contract 6% are bankrupt by the end of month 2 and 68 to 74% can pay the second berth; at the second row 20 to 22% and 6%.
- **What moves it:** `hullCost` (9,000). At 12,000 23 to 24% are bankrupt by the end of month 2 and 15 to 18% can pay the second berth.

### Repairing the damaged sections
| Section | Price | Days | Reason |
|---|---|---|---|
| Catapults | 4,000 | 3 | the third catapult costs 30,000, the dearest first upgrade |
| Engineering | 2,000 | 2 | it stands before the second berth, the upgrade felt first, and raises its 18,000 by a ninth |
| Artillery | 3,000 | 3 | the MLRS after it costs 25,000 |
| Sensors | 1,500 | 2 | the cheapest section to start with, at 12,000 |
| Comms | 2,000 | 2 | the small dish costs 18,000, as the second berth does |

Each is about an eighth of the section's first upgrade and less than one contract at difficulty 1 pays (5,100). Scraping By's three come to 6,500, Sight Unseen's two to 5,000 on average (3,500 to 7,000). The upkeep of day 31 takes nearly all of the starting funds, so a repair is paid from what contracts bring in.

*(The simulation of the first two months, squad of 2 and one berth.)*

| Scenario | Repairs bought | Scrip for them in month 1 / 1 and 2 | Funds on day 31, before and after the upkeep | Bankrupt in month 1 / by the end of month 2 | Can pay the second berth in month 1 / 2 |
|---|---|---|---|---|---|
| Scraping By | none | 0 / 0 | 27,900 / 14,900 | 9 / 15% | 6 / 31% |
| | with Scrip to spare | 3,600 / 4,700 | 24,700 / 11,700 | 10 / 17% | 1 / 20% |
| | all on day 1 | 6,500 / 6,500 | 23,700 / 10,800 | 11 / 20% | 1 / 21% |
| Sight Unseen | none | 0 / 0 | 25,000 / 12,900 | 9 / 15% | 2 / 26% |
| | with Scrip to spare | 2,200 / 3,400 | 23,100 / 11,000 | 9 / 17% | 1 / 19% |
| | all on day 1 | 5,000 / 5,000 | 22,200 / 10,100 | 12 / 20% | 1 / 21% |

- **"With Scrip to spare"** buys the cheapest repair left once both units are fit and the next upkeep and 1,500 remain after it. The second berth's price counts the repair of a damaged engineering section.
- **Leaving them costs no Scrip:** an outfit that repairs none only goes without their upgrades. Repairing everything on day 1 is the worst choice and costs 5 outfits in 100.
- **At a fifth of the first upgrade** (11,000 for Scraping By's three) repairing on day 1 bankrupts 29% of its outfits by the end of month 2.

### Prices
| Section | Entry | Price | Days | Upkeep | Reason |
|---|---|---|---|---|---|
| Catapults | 2 | – | – | – | start |
| | 3 | 30,000 | 6 | 3,000 | 3.5 contracts at ceiling 3, about a tier-1 unit to put on it |
| | 4 | 75,000 | 10 | 7,000 | 6 contracts at ceiling 5; about a tier-2 unit |
| Engineering | 1 berth | – | – | – | start |
| | 2 | 18,000 | 4 | 1,500 | the first upgrade: 2.7 contracts at ceiling 2, worth about two contracts a month |
| | 3 | 40,000 | 6 | 3,500 | worth it with three units in the field |
| | 4 | 75,000 | 8 | 6,000 | as the fourth catapult, which it goes with |
| Artillery | MLRS | 25,000 | 4 | 2,000 | quick, wide and light: for groups of light units |
| | Mortars (Mortar Barrage) | 40,000 | 5 | 3,000 | a wide, slow barrage |
| | Howitzer (Motivator) | 75,000 | 7 | 6,000 | twice the damage over twice the area |
| Sensors | 1 | 12,000 | 3 | 1,000 | says little at difficulties 1 and 2 |
| | 2 | 30,000 | 5 | 2,500 | |
| | 3 | 55,000 | 7 | 4,500 | reinforcements outweigh the start from difficulty 4 |
| Comms | 1: one more unit, weapon, module and piece, restock −20% (7 → 6 days) | 18,000 | 3 | 1,500 | a listing more of each kind |
| | 2: 2 units, 3 weapons, 2 modules, 2 pieces, −40% (7 → 4) | 40,000 | 5 | 3,500 | |

- **Everything** costs 468,000 with one artillery module and 27,000 a month. With six units (15,000), three pilots of 6 points (7,200) and the outfit's own 6,500 that is 55,700 a month. Four contracts a month pay 39,000 at ceiling 4 and 54,000 at 6, before repairs and salvage: out of reach at 4, and just short at 6.
- All values are placeholders to be tuned in playtesting.

## Steps
Each is a change of its own.

| # | Step | Needs | Size |
|---|---|---|---|
| 1 | **Base content and model:** `base.json` with catapults and engineering, `BaseFile`, `BaseCatalog`, `OutfitBase`, the save field, squad limit and berths read from it, `economy.json` 2 | – | M |
| 2 | **Installing:** `Company.Install`, `InstallationDone` on the Timeline, upkeep and its forecast, ledger kind, a `merc base` command | 1 | M |
| 3 | **Board follows the squad limit:** duels and the two squad twists | 1 | S |
| 4 | **Base page** with the sections as text tabs | 2 | M |
| 5 | **The drawing on the page:** layers, click areas, tints, `HoverState` | 4 | M |
| 6 | **Comms:** the two market effects, the section, the skipped restock | 1 | S |
| 7 | **Sensors:** `ForceIntel`, the rows of the contract window, the section | 1 | M |
| 8 | **Artillery:** the support slot, one call, duels, the HUD row and the strip, the section with its three modules | 1 | M |
| 9 | **Start with a squad of 2 and one berth:** the `start` values | 3, 4 | S |
| 10 | **Taking a section down** | 2, 4 | S |
| 11 | **Damaged sections at the start:** `damaged` in `scenarios.json`, the repair, the page's Damaged block and pictures | 4, 5 | M |

Smallest useful version: 1, 2, 3, 4, 9 and 10. After 1, the steps 2, 3, 6, 7 and 8 run side by side: they share only `base.json` and the list of effect kinds. 6, 7 and 8 are tried in game with `merc base`, so they are finished after 2. 4 follows 2, and 5, 9 and 10 follow 4.

## Verification
Core: the shipped file parses; effects of several sections; a save without a base and one with an unknown id; installing (order, refusals, a section in work, no berth taken); a job, an installation and an upkeep on one day; the upkeep forecast across an installation; a damaged section's refusals and repair, and its save; the generator at limits 2 to 4; intel ranges at their edges, for hostility, a twist's reinforcement, an endless and an ambient force; a restock due before the interval changes. In game: `merc base` to install and complete, the page and its click areas at 1920x1080, a strike in a contract (called once, not after, none in a duel, squadmates hit), the HUD row beside the squad strip, and the contract window at each sensor level.
