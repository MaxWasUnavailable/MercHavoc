# 01 — Merc mode, company, saves, time

**Size:** M · **Phase:** P0 (isolation and boot) → P1 (company)

## Goal
A separate game mode in which vanilla progression doesn't exist: multiple company save slots, its own currency, a calendar and running costs. The vanilla save is never touched (D4–D6).

## Game facts
- `DocumentSerializer` (Newtonsoft JSON) is the only vanilla persistence. Its `GetPath()` hard-codes `persistentDataPath/Saves/Save1` and runs `ImportDemoSave()` (which moves `Demo/` into `Save1` once).
- Vanilla documents: `Unlocks.json` (GUID list; items, missions, research), `Resources.json` (4 resources), `LoadoutSelections.json` (one loadout per vehicle *type* + 4 support slots), `Favorites.json`. Written on `SceneLoadManager.OnMissionSceneLoaded` / `OnExitMission`.
- Managers are `DontDestroyOnLoad` MonoBehaviours with ScriptableObject state: `UnlockDataManager`, `ItemDataManager`, `MissionDataManager`, `ResearchDataManager`, `PlayerInventoryDataManager`, `PlayerLoadoutManager`, `MissionRewardManager`, `RewardDataManager`, `SceneLoadManager`.
- Scenes: `OpeningScreen`, `PlayerManagerLoaderScreen(_NewGame)`, `MainGameMenu` (Strategic Map / Tech Tree / Engineering tabs and the resource bar), `MissionSelectionScreen`, `VehicleBuilder`, `LoadingScene`, `HudScene`, `MissionEndScene`, `TutorialLoader`, plus 25 map scenes.
- `LoadoutSelections.json` (`PlayerLoadoutManager._localFilePath`) is a `PlayerLoadoutManager.SerializableLoadoutSelectioneData`: `SelectedSupportGUIDS[4]` and per vehicle a `SerializedSelectionData` with `VehicleGUID`, `SelectedWeaponGUIDS[16]` by weapon mount (`"NA"` for empty), `WeaponGroups` (empty means the default grouping) and `ModuleGroups` (one per module mount, placements `ModuleGUID` + `AnchorSlot`). `DeserializeInventory` resolves GUIDs through `ItemsData.UnlockedItems` (`GetItem`) and casts by slot type, so an id of the wrong kind throws. `Start` then always selects `_defaultVehicleItem` (`HandleVehicleSelection`), which applies that vehicle's saved selection.
- Item assets (`ItemData`, `UnlockGuid`) are loaded from the title screen on (`Resources.FindObjectsOfTypeAll<ItemData>()`), before any data manager exists; research notes are not.
- Persistent roots: `OpeningScreen` creates `_OpeningManagers` (`SceneLoadManager`, Steam, settings); `PlayerManagerLoaderScreen` creates `_Managers` (all data managers, modded vehicle loaders). Both are `DontDestroyOnLoad` without duplicate checks. The game never returns to `OpeningScreen` (`MainGameMenu` has no back-to-title), so reloading it duplicates `_OpeningManagers`.

## Design
- **Merc-mode switch.** A separate main-menu entry with a slot picker (D20). When active:
  - `DocumentSerializer.GetPath()` → `Saves/MercHavoc/<slot>/` (prefix patch, skip `ImportDemoSave`). Vanilla managers keep working but read and write inside the slot, so the vanilla save stays untouched.
  - Vanilla progression is neutralised: all items count as "known" (no research), mission unlock gating is bypassed, and resource rewards are suppressed (`RewardData.OnReward` resource rows, `PlayerInventoryDataManager.HandleMissionReward`).
  - Hide the vanilla Tech Tree and Engineering tabs and the 4-resource top bar; repurpose them (see [11](11-ui.md)).
- **Company slots.** `Saves/MercHavoc/<slot>/Company.json` (the company) + `slot.json` (name, starting scenario, created and last played) for the slot picker, which reads each slot's `Company.json` for its status line. Atomic writes (temp + replace), with `SchemaVersion` and migrations. `Company.json` version 4 holds the scenario id, calendar day, the units with ids and loadouts, the selected unit, the stock, the ledger (an entry may reference what it settles, such as a contract, [05](05-contracts.md)) and how the outfit ended ([02](02-ownership-and-inventory.md)); version 3 (no ledger references) is read as is, version 2 (roster without ids, gear) is migrated on read with the units numbered in roster order, version 1 (funds, no ledger) as founded on day 1 with those funds. A slot is founded in a hidden `.founding-<id>` folder (a `.` can't appear in a slot id) and moved into place once all its documents are written, so a slot is complete or absent. A slot whose `Company.json` is missing, damaged or from a newer version is listed with that status and can't be continued.
- **Starting scenarios** (D26) are content (`scenarios.json` next to the plugin, parsed and validated in Core). Founding checks the scenario's item references against the loaded items, records its id in `slot.json`, and writes `Company.json` (scenario id, starting funds as the first ledger entry, units with loadouts and condition, gear as stock). The first unit is selected, and swapped into the active loadout when the game's loadout manager starts ([02](02-ownership-and-inventory.md)). If the self-check disables the feature, no scenario is offered and founding is refused. Continuing a slot refuses a `Company.json` whose `SchemaVersion` this build doesn't read. The first scenario, "Scraping By", fields a Badger (a light walker with two weapon mounts, the cheapest mech to research) and a Scout Car (the game's light reconnaissance vehicle, with a radar range bonus) on MG7s and Improvised Armor.
- **Currency** with its own name (Q1). There are no other resources; materials, if any are wanted later, would be new and mod-owned.
- **Calendar.** Days advance through travel (region distance on the strategic map), missions, waiting and repairs. The game has no in-game date or year (neither the code nor the item and lore texts give one), so the calendar is a neutral day count from founding (day 1) with 30-day months. Monthly upkeep scales with the roster: `economy.json` next to the plugin (parsed in Core) sets a base amount plus an amount per unit, overridable per chassis, so heavier chassis can cost more; pilot wages join once pilots exist. Upkeep is charged on the first day of each month after the first, as a ledger entry.
- **Ledger.** Every change to the funds is a dated entry (kind, signed amount, description, and optionally the id of what it settles); the funds are the balance. Kinds so far: `Founding` (starting funds), `Upkeep`, `Refit`, `Contract` (one per settled contract, 0 Scrip when it failed, referencing the contract; [05](05-contracts.md)), and `Purchase` and `Sale` (the market, [09](09-market.md)); repairs add theirs.
- **End of an outfit** (D30). An outfit whose balance is negative once a month's upkeep is charged is bankrupt on that day and the calendar stops. Losing units never ends an outfit. The player can retire an outfit from the slot picker. A bankrupt or retired outfit stays listed with its end and can't be continued.

## Domain model (Core)
```
Company { Id, Name, Funds, Date, Roster<UnitInstance>, Pilots<Pilot>, Stock<ItemId,int>,
          SalvagePieces<ChassisId,int>, ActiveContract?, Board<Contract>, Reputation, Ledger, RepairQueue }
Calendar + ITickable (RepairQueue, Market, ContractBoard, Upkeep)
```

## Hooks
- Prefix `DocumentSerializer.GetPath` (publicized private).
- `SceneLoadManager.OnExitMission` → apply the contract outcome, then save.
- The active outfit's company is saved where the game saves its documents: `SceneLoadManager.OnMissionSceneLoaded` and `OnExitMission` (feature "Company autosave"; without it, only the next two points save), returning to the title, and immediately when the outfit goes bankrupt.
- Entry: a cloned title-screen button opens the slot picker; a slot starts through the title's own Continue loader (`OpeningScreenButtonPanel.loader`), and merc mode is entered when its first scene (`LoadingScene`) has loaded, before the managers exist, so they load from the slot root; if entering fails, the load is cancelled and the game returns to the title. A new outfit is founded through the same loader, not `PlayerManagerLoaderScreen_NewGame`.
- Back to the title: deactivate and destroy `_Managers`, leave merc mode, load `OpeningScreen`, then destroy the reloaded duplicate `_OpeningManagers` before it starts.

## Verification
Core: serialization round-trips, migrations, a 90-day calendar run into bankruptcy. In-game: start a slot and confirm `Saves/Save1` timestamps don't change; `merc company` shows the active outfit's date, balance and recent ledger, and `merc company wait <days>` lets days pass.
