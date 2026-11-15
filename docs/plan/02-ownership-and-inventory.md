# 02 — Ownership: unit instances & stock

**Size:** M–L · **Phase:** P1

## Goal
You own specific units (each with its own loadout and damage) and counted stock of weapons and modules. Equipping consumes stock. Research is gone (D4), so everything is "known", and availability comes only from the market, salvage and contracts.

## Game facts
- The vehicle builder lists come from `ItemsData.UnlockedItems`: `VehicleItemListBuilder` (~l.73), `EquipmentItemListBuilder` (equipment ~l.54, modules ~l.98). `ItemDataManager.CheckUnlockedItems()` rebuilds that list from `UnlockDataManager.UnlockedGuids`.
- `PlayerLoadoutData` (ScriptableObject) holds the **single active** loadout: vehicle, 16 weapon / 64 equipment / 4 support slots, module groups with anchor slots and uniqueness rules, weapon groups (salvo), weight. `PlayerLoadoutManager` persists **one selection per vehicle GUID**.
- Item types: `VehicleItemData` (MaxHealth/Armor/Shield + regen, weapon/module/equipment mounts, `ItemPrefab`), `EquipmentItemData` (size, ammo, reload, weight), `ModuleItemData` (slot cost, uniqueness, modifiers). There's no price field.
- JSON-modded vehicles: `ItemData.IsModded/IsLocalMod`.

## Design
- **UnitInstance { Id, ChassisGuid, Name, Loadout, SectionState[], Status, PilotId? }.** Instances are first-class, so two units of the same chassis can have different loadouts and damage. That's needed for lancemates, salvage-built units and permadeath anyway.
- **Stock { ItemGuid → count }.** Mounted items belong to the instance, not to stock.
- **Builder integration:** when entering the builder for an instance, write that instance's loadout into `PlayerLoadoutData` and filter the lists to stock + currently mounted. On leaving, read it back and apply the stock deltas. `PlayerLoadoutManager` persistence becomes irrelevant in merc mode: patch its (de)serialize methods to no-ops, or let it write harmlessly inside the slot.
- **Stripped chassis** ([04](04-repair-loss-salvage-assembly.md)) are instances with an empty loadout and damaged sections.

## Hooks
- Postfix/prefix the builder list methods to filter by stock.
- `PlayerLoadoutManager.HandleVehicleSelection / HandleEquipmentSelection / HandleModulesUpdated` (private, publicized) for stock deltas, or diff before and after the builder session (simpler, less patching; preferred).
- Deploy gate: an instance must be `Ready` and pass loadout validation.
- Builder cards: add a "×N" stock label (`EquipmentSlotCardHandler`, list item handlers; TMP).

## Verification
Core: stock invariants and loadout validation (slot costs, uniqueness, mount types; port the rules from `PlayerLoadoutData.TrySetModule`). In-game: limited stock shows in the builder (screenshot); stock is unchanged after a deploy round-trip.
