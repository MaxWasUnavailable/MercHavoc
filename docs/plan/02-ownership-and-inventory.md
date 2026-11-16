# 02 — Ownership: unit instances & stock

**Size:** M–L · **Phase:** P1

## Goal
You own specific units (each with its own loadout and damage) and counted stock of weapons and modules. Equipping consumes stock. Research is gone (D4), so everything is "known", and availability comes only from the market, salvage and contracts.

## Game facts
- The vehicle builder is the `VehicleBuilder` panel of `MainGameMenu` (`VehicleBuilderPanel`), opened by `MissionSelector.OnMissionSelected` when a mission is picked on the strategic map; its Close button calls `VehicleBuilderPanel.ClosePanel`, its Launch Mission button loads the mission. The `VehicleBuilder` scene is a placeholder.
- The builder lists are built from `ItemsData.UnlockedItems`: `VehicleItemListBuilder.BuildList` (vehicles, on enable), `EquipmentItemListBuilder.LoadEquipmentLists` (weapons and support items for the clicked mount) and `LoadModuleLists` (modules for the clicked module slot, plus a clear row). A list is rebuilt when a mount or slot is clicked, not after an item is picked. `ItemDataManager.CheckUnlockedItems()` rebuilds `UnlockedItems` from `UnlockDataManager.UnlockedGuids`.
- `PlayerLoadoutData` (ScriptableObject) holds the **single active** loadout: vehicle, 16 weapon / 64 equipment / 4 support slots, module groups with anchor slots and uniqueness rules, weapon groups (salvo), weight. Support items (artillery, drones, turrets) are not per vehicle.
- `PlayerLoadoutManager` keeps one selection per vehicle GUID in `_loadoutSelections` (weapons, weapon groups, module placements) plus the support items, persisted as `LoadoutSelections.json`. `HandleVehicleSelection(vehicle)` applies that vehicle's selection to `PlayerLoadoutData`; for a vehicle without a selection it copies the current weapons over. The builder's edits (`HandleEquipmentSelection`, `HandleModulesUpdated`) write into the selected vehicle's selection.
- Picking a vehicle card runs `LoadoutItemSelectionManager.HandleVehicleSelection`, which clears the modules and raises `OnVehicleSelected`, on which `PlayerLoadoutManager.HandleVehicleSelection` applies the saved selection. A weapon slot card has an unequip button that empties the mount.
- Item types: `VehicleItemData` (MaxHealth/Armor/Shield + regen, weapon/module/equipment mounts, `ItemPrefab`), `EquipmentItemData` (size, ammo, reload, weight), `ModuleItemData` (slot cost, uniqueness, modifiers). There's no price field. The "Emply slot" equipment and "Empty Slot" module are placeholders of type Empty / none that no mount accepts.
- JSON-modded vehicles: `ItemData.IsModded/IsLocalMod`.

## Design
- **`UnitInstance { Id, Name, Chassis, Condition, Loadout }`** (Core `Units/`). Instances are first-class, so two units of the same chassis have different loadouts (and later damage). Ids are numbers unique within the outfit; the company keeps a **selected unit**, the one the outfit fields and refits next (the first by default). Section state, status and pilot join with their features.
- **`UnitLoadout { Weapons, Modules, Supports, WeaponGroups }`**: weapons by mount, modules by mount and anchor slot, support items by slot, weapon groups (empty = the game's default grouping). Support items belong to the unit, so they count against stock like weapons.
- **`Stock { ItemGuid → count }`**: items not fitted to any unit.
- **Refit** (`Company.Refit(unit, loadout, RefitRates, UpkeepRates)`): the change is diffed by item counts (fitted = taken from stock, removed = returned); moving an item between mounts changes nothing. A refit the stock can't cover is refused and changes nothing. A refit that fits or removes items costs `costPerItem` Scrip per item (ledger kind `Refit`) and then takes `days` days on the calendar, with upkeep on month rollovers. Rates are in `economy.json` (`refit`).
- **Loadout swap:** a unit is swapped in by writing its loadout into its chassis's selection in `PlayerLoadoutManager._loadoutSelections` (and the support items into `PlayerLoadoutData`), then calling `HandleVehicleSelection`. The selected unit is swapped in when the manager starts (postfix on `Start`, in place of the default vehicle) and when another unit is selected.
- **Read back:** the active loadout is read from `PlayerLoadoutData` and applied as a refit of the selected unit, if it is on the unit's chassis, when the builder closes (`ClosePanel`), when a mission scene loads (before the company autosave), before another unit is selected, and before returning to the title. A refused refit swaps the unit's loadout back in.
- **Builder filtering:** for the duration of each list build, `ItemsData.UnlockedItems` is narrowed and put back: vehicles to the chassis the outfit has a unit of, equipment and modules to items with something left to fit, i.e. `stock + count on the selected unit's saved loadout − count in the active loadout > 0`. That count follows the builder's edits without changing stock until the refit.
- **Chassis switch in the builder:** picking a chassis card refits the selected unit, selects the outfit's unit of that chassis (the selected one if it has that chassis, else the first) and stages its loadout before the game applies it. A chassis the outfit has no unit of is refused (skipping prefix), since the game would carry the current weapons over to it. A second unit of the same chassis is selected outside the builder (`merc units select`, later the hub).
- Founding writes no `LoadoutSelections.json`; the game writes its own inside the slot, and the swap overrides what it holds.
- **Stripped chassis** ([04](04-repair-loss-salvage-assembly.md)) are instances with an empty loadout and damaged sections (`Company.AddUnit` adds a bare unit).

## Hooks
- Postfix `PlayerLoadoutManager.Start` (swap in the selected unit).
- Prefix + finalizer `VehicleItemListBuilder.BuildList`, `EquipmentItemListBuilder.LoadEquipmentLists` / `LoadModuleLists` (narrow `UnlockedItems`).
- Prefix `LoadoutItemSelectionManager.HandleVehicleSelection` (chassis card → unit).
- Postfix `VehicleBuilderPanel.ClosePanel` and `SceneLoadManager.OnMissionSceneLoaded` (refit).
- All in the self-check feature "Unit instances"; an outfit can't be started while it is disabled.
- Later: deploy gate (an instance must be `Ready` and pass loadout validation); builder cards with a "×N" stock label (`EquipmentSlotCardHandler`, list item handlers; TMP); refreshing the open list after an item is picked.

## Verification
Core: refit stock rules (take, return, shortfall refused, moves free), refit days and cost, availability during a refit, `Company.json` v3 round-trip and v2 migration. In-game (`ui` drives the builder): with two units of one chassis, each keeps its loadout across builder sessions, a chassis switch and a title round-trip; the lists offer only stocked items and shrink as items are fitted; unequipping returns an item; closing the builder or launching a mission commits the refit (days, Scrip, stock) before the autosave; stock is unchanged after a deploy round-trip.
