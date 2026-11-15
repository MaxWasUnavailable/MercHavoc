# 05 — Contracts

**Size:** M · **Phase:** P1 (generator, objectives, failure conditions) → P2 (negotiation, reputation gating, world events) · **Plugin:** MercHavoc.Missions (extracted later)

## Goal
A rotating contract board replaces the vanilla campaign (D4). Each contract has an employer, a region/map, difficulty, an enemy mix (including player-type units, [10](10-lance-ai-and-pilots.md)), pay, a salvage share and a deadline.

## Game facts
- `MissionData` (ScriptableObject): `MapData.MissionScene`, `MissionDifficulty` 1–10, `SpawnModifier`, `PointLimitModifier`, `EnemyTypeData`, `MissionHIVEType`, sequential `ObjectiveGroups` (optional temporary extraction), `Unlocks`, `ConnectedMissions`, `Reward`, `MapLocation`.
- Flow: `MissionSelectionHandler.OnMissionSelected` → `MissionsData.SelectedMission` → `SceneLoadManager.LoadMissionScene()` → `OnMissionSceneLoaded` / `OnSelectedMissionSceneLoaded`.
- **Constraint:** each map's `MissionHandler` has a serialized `_missionData` and only activates when `SelectedMission == _missionData`. Objectives (`MissionObjective`) are scene objects matched by `MissionObjectiveData` reference.
- Spawning (`AICommand`): a point budget split over `AICommandSector`s by priority, scaled by `SpawnModifier`, `MissionDifficulty` and the player setting `DifficultyPointLimitModifier`. Groups come from `EnemyTypeData.UnitGroupSpawnLists` / `UnitGroupWaveSpawnLists` (`UnitGroupData`: prefab, cost, threat range). **Threat escalates over time** (`ThreatLevelRoutine`, capped at start + 2).
- Regions on the strategic map: Militia HQ, Outskirts, Canyons, Open Dunes, Fortress Pass, Frozen Wastes (folders: Grass_MilitiaHQ, Grass_Outskirts, Grass_Canyons, Desert_Dunes, Desert_MountainPass, Snow_FrozenWasteland, Desert_Megacity).

## Design
- **Contract = template mission + overrides.** Mutate the template `MissionData` before loading (difficulty, modifiers, enemy lists, reward suppressed) and restore it on exit. Reference equality is kept, so `MissionHandler` activates with no patch. Restore defensively on startup.
- **Enemy mix:** build `EnemyTypeData` / `UnitGroupListData` instances at runtime (`ScriptableObject.CreateInstance`) from pools gathered via `Resources.FindObjectsOfTypeAll`, plus mod-defined groups that spawn player-type units.
- **Generator (Core):** weighted by region, employer, reputation tier and roster strength; seeded.
- **Pay:** base × difficulty × employer × reputation, plus objective bonuses from the existing `RewardData.OnReward` types (`Objective`, `SideObjective`, `Extraction`, `Kill*`), converted to the mod currency.
- **Procedural maps** ([06](06-procedural-maps.md)) plug in later as another template source.

## Verification
Core: generator distribution and pay curves (seeded). In-game: `load-contract` → log shows the activated `MissionHandler`, spawn budget and groups → `finish-mission` → ledger entry.
