# 08 — Salvage

**Size:** M · **Phase:** P1

## Game facts
- Enemies are machines and vehicles (sprite names: Technical, TukTuk, Marauder, Tyrant, Uhlan, Constable, SnapMite, Carrier, Cruiser, Turret…), so salvage fits the theme.
- Enemy prefabs are **not built from player items**. They have their own `UnitWeaponHandler`s, `UnitComponent`/`CoreComponent` and AI (`UnitBrain`).
- Kill rewards: `MissionRewardHandler` on enemy `HealthHandler.OnDeath` → `RewardData.GiveReward()` with types `KillTiny…KillTitan`. `CoreComponent.OnCoreDestroyed(name)` fires for component-based units.
- Enemy groups: `UnitGroupData { UnitGroupName, GroupType, UnitCost, Prefab, Min/MaxThreatLevel }`.

## Design
- **Loot tables** (data): enemy identity → weighted drops (item GUIDs, chassis salvage pieces, currency). The agent drafts them from `dump-enemies` + `dump-items`; the maintainer tunes them.
- **Player-type enemies** ([10](10-lance-ai-and-pilots.md)) drop from their actual loadout: surviving sections' weapons and modules, plus chassis pieces. This is the most direct salvage.
- **Component-aware:** with section damage on player-type enemies, only items in sections that weren't destroyed are salvageable.
- **Post-mission pick:** the number of picks comes from the contract's salvage share; the remainder goes to the employer (or is paid out).
- **Chassis pieces** feed [04](04-repair-loss-salvage-assembly.md) assembly.

## Hooks
Identify kills via `CoreComponent.OnCoreDestroyed` and a postfix on `HealthHandler.Die` for non-player handlers. Tag spawned instances with their `UnitGroupData` by patching sector spawning, since prefab names alone aren't reliable.
