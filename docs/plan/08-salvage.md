# 08 — Salvage

**Size:** M · **Phase:** P1

## Game facts
- Enemies are machines and vehicles (sprite names: Technical, TukTuk, Marauder, Tyrant, Uhlan, Constable, SnapMite, Carrier, Cruiser, Turret…), so salvage fits the theme.
- Enemy prefabs are **not built from player items**. They have their own `UnitWeaponHandler`s, `UnitComponent`/`CoreComponent` and AI (`UnitBrain`).
- The enemy units in the mission dumps carry a `CoreComponent`, which dies in `CoreDeath` (after its essential components' structure is gone), raising `OnDeath` and the static `CoreComponent.OnCoreDestroyed(name)`, which passes the *localized* name. The serialized `_coreName` (e.g. `Hound`, `MX-SP-10 Lifter`) is a stable per-unit-type key; a few unit types share one (`Enforcer` covers Peacekeeper and Warden).
- Enemy cores sit on layer 9; the player's drones (`D-LAPS`, `D-Hunter Seek-R`, `D-Shadow-G1`) have cores on layer 6, the player side.
- Kill rewards: `MissionRewardHandler` on enemy `HealthHandler.OnDeath` → `RewardData.GiveReward()` with types `KillTiny…KillTitan`.
- Enemy groups: `UnitGroupData { UnitGroupName, GroupType, UnitCost, Prefab, Min/MaxThreatLevel }`.

## Design
- **Kills:** `CoreComponentPatch` (postfix on `CoreComponent.CoreDeath`, feature "Salvage") counts each core off the player-side layer by its `_coreName` while a contract's mission runs (`ContractRun.RecordKill`); an enemy-side player vehicle counts by its kill name, its variant's name or else its chassis's (`EnemyVehicles`, [10](10-lance-ai-and-pilots.md)). The kills go into the mission's `MissionOutcome` with the deployed main unit, the squad report and the contract's salvage share.
- **Loot tables** (`lootTables` in `debrief.json`): enemy core name → weighted entries, each an `item`, a `chassisPiece` or nothing. Built from `dump-enemies` and `dump-items`: each HIVE unit type drops weapons or modules of its class and pieces of a comparable player chassis (D17); values are placeholders. Enemies without a table drop nothing.
- **Pool and picks:** only a completed contract yields salvage. Each destroyed enemy rolls its table once into the pool; the outfit picks `round(pool × salvage share)` pieces and the rest goes to the employer. The completed contract also rolls `salvage.contractReward` once and grants its drop outright.
- **Chassis pieces** feed [04](04-repair-loss-salvage-assembly.md) assembly.
- **Player-type enemies** ([10](10-lance-ai-and-pilots.md)) should drop from their actual loadout: surviving sections' weapons and modules, plus chassis pieces. Not implemented: their kills are counted by name, and a name without a loot table drops nothing.

## Verification
Core tests for weighted rolls, picks by share and the debrief file. In game: `merc-mission kill <n>` in a contract mission logs each kill by core name; the after-action report on returning to base lists the pool.
