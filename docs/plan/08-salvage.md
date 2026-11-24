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
- **Kills:** each enemy destroyed while a contract's mission runs is recorded as a `Kill` (`ContractRun.RecordKill`) with the name the debrief shows and what it is salvaged from. A HIVE unit is a `CoreKill`: `CoreComponentPatch` (postfix on `CoreComponent.CoreDeath`, feature "Salvage") records each core off the player-side layer by its `_coreName`. A HIVE unit without a core, of the game's older kind (`Unit` and `HealthHandler` on its root), is a `CoreKill` too when `corelessUnits` in `debrief.json` names its object: `CorelessKills` listens to its `HealthHandler.OnDeath` from the mission's start and adds the kill feed line. The DEMO Unit is the one named. An enemy-side player vehicle is a `VehicleKill` (`EnemyVehicles`, [10](10-squad-ai-and-pilots.md)): its name is its variant's, or else its chassis's, and its `VehicleWreck` holds its chassis, the loadout it fought with (`UnitLoadouts.Read` of its runtime loadout) and, with weapon sections attached, their condition. The kills go into the mission's `MissionOutcome` with the deployed main unit, the squad report and the contract's salvage share; the debrief keeps their names.
- **Loot tables** (`lootTables` in `debrief.json`): HIVE core name → weighted entries, each an `item`, a `chassisPiece` or nothing. Built from `dump-enemies` and `dump-items`: each HIVE unit type drops weapons or modules of its class and pieces of a comparable player chassis (D17); values are placeholders. HIVE units without a table drop nothing; an enemy vehicle never rolls a loot table, so a variant named like a core doesn't take its table.
- **Pool and picks:** only a completed contract yields salvage. Each destroyed enemy adds its salvage to the pool (`Kill.RollSalvage`): a HIVE unit rolls its table once, an enemy vehicle leaves its wreck (below); the outfit picks `round(pool × salvage share)` pieces and the rest goes to the employer. The completed contract also rolls `salvage.contractReward` once and grants its drop outright.
- **Chassis pieces** feed [04](04-repair-loss-salvage-assembly.md) assembly: claimed pieces go to stock, and the Unit Bay assembles a full set. Loot table and contract reward pieces are pieces of the base chassis; a wreck's pieces are of its variant when it was one.
- **Enemy vehicles' wrecks:** a destroyed enemy-side player vehicle leaves `salvage.wreckPieces` pieces of its chassis (of its variant when it was spawned as one: `VehicleWreck.Variant`, from `EnemyVehicle.Variant`), then each item fitted on it (weapons and modules) that survives the totaled-unit chance `losses.itemSurvival`; the weapons on destroyed sections are left out (`VehicleWreck.Items`). A wreck that can't be read (no loadout) is recorded as a kill without one, logs an error and leaves nothing.

## Verification
Core tests for weighted rolls, picks by share, wreck salvage (a variant's pieces) and the debrief file. In game: `merc-mission kill <n>` in a contract mission logs each kill by core name; the after-action report on returning to base lists the pool.
