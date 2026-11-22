# 14 — Opposing forces

**Size:** L · **Phase:** P2 · **Plugin:** MercHavoc (game mode)

## Goal
Contract enemies are generated per contract from faction catalogues instead of written per template (D40). Factions are data, one file per faction, employers and targets alike: a faction's relations decide whom it hires the outfit against, and its catalogue lists its units with a tier, roles and a threat cost; faction-neutral squad patterns are filled from it; a force recipe per mission type says which patterns spawn, where, when and with which orders; the contract's difficulty sets the threat budget, the tier ceiling and the tier mix. Hand-written forces ([05](05-contracts.md), `forces.json`) still win where a template names one. Factions beyond HIVE field player-catalogue units as variants ([13](13-pilotable-enemy-chassis.md), [10](10-squad-ai-and-pilots.md)). Modded units are used only where content opts in, or as derived content when `UseModdedUnits` is on.

## Game facts

### Unit groups and spawning
- `UnitGroupData` (`AI.Commanding`): `UnitGroupName`, `GroupType` (`Static`, `Defense`, `Attack`, `Reinforcement`), `UnitCost` (the game's budget cost), `Prefab`, `MinThreatLevel` / `MaxThreatLevel`. `UnitGroupListData.UnitGroups` lists them; `EnemyTypeData.UnitGroupSpawnLists` / `UnitGroupWaveSpawnLists` reference the lists.
- **Loading** *(in game, `dump-enemies` on seven mission scenes: Outskirt Path, Dune Compound, Dune Depot, Dune Gateway, Lost Field, Sandy Road, DemoBoss)*: every mission scene loads the same 63 groups, the 33 HIVE Haven ones (`UnitList_HIVE_Haven_Default`, `UnitList_HIVE_Haven_Reinforcements`) and the 30 HIVE Industrial ones (`UnitList_HIVE_Industrial_Default`). The title screen and `MainGameMenu` load only the Haven groups, through `EnemyTypeData_Haven`. Contract boards are posted in the menu, where the Industrial groups can't be looked up.
- **Vanilla budget:** `AICommand.CalculateSpawnPoints` = `_minSpawnPoints` (2000) + (`_maxSpawnPoints` (8000) − min) / 10 × `MissionDifficulty` × `PointLimitModifier`, × the player setting `DifficultyPointLimitModifier`; the sectors fill it at the start and refill it. *(in game: Outskirt Path at contract difficulty 3 logs "Spawn Points: 4414" with 30 enemy units alive at load; City gates logs 8216; Mill has 35 units at load.)* The threat level starts at the mission difficulty and rises by up to 2; a group is eligible between its `MinThreatLevel` and `MaxThreatLevel`.
- Per unit: structure and armor are the sums over its `UnitComponent` sections; the elimination score is `EliminationScoringHandler._scoreAmount`; speed is the A* `FollowerEntity.maxSpeed` that `UnitBrain` keeps as `_defaultMoveSpeed`; range is the longest `UnitWeaponHandler._fireDistance`. `dump-enemies` writes all of them per group prefab.

### HIVE Industrial (22 group prefabs)

| Unit (group asset) | Units | Structure/armor | Weapons, range | Score | Speed | `UnitCost` | Min threat |
|---|---|---|---|---|---|---|---|
| Lifter (`Industrial_Defense_Lifter`) | 1 | 100/60 | 2 small slag throwers, 45 | 2 | 5 | 70 | 0 |
| Lifter-RK (`Industrial_Defense_Lifter-RK`) | 1 | 100/60 | RPG, grenade launcher, 70 | 2 | 5 | 110 | 3 |
| Swarf (`Industrial_Attack_Swarf`) | 1 | 85/30 | small slag thrower, 35 | 2 | 18 | 100 | 0 |
| Rivet (`Industrial_Defense_Rivet`) | 1 | 230/125 | 2 grenade launchers, 40 | 3 | 5 | 100 | 0 |
| Rivet-CN (`Industrial_Defense_Rivet-CN`) | 1 | 230/125 | 2 small cannons, 75 | 4 | 5 | 165 | 4 |
| Barrier (`Industrial_Defense_Barrier`) | 1 | 170/310 | grenade launcher, 40 | 3 | 5 | 120 | 0 |
| Surveyor (`Industrial_Attack_Surveyor`, `-RK`) | 1 | 400/225 | 8 mixed, 75 | 3 | 14 | 200 / 225 | 3 / 4 |
| Slagger (`Industrial_Attack_Slagger`) | 1 | 1100/1200 | 2 rapid slag throwers, 65 | 5 | 5.5 | 500 | 3 |
| Bastion (`Industrial_Defense_Bastion`) | 1 | 1750/1600 | 4 rapid slag throwers, 2 RPGs, 70 | 5 | 3.5 | 450 | 3 |
| Auger (`Industrial_Defense_Auger`) | 1 | 1300/1700 | 2 large slag throwers, 65 | 8 | 3.7 | 650 | 4 |
| Auger-RK (`Industrial_Defense_Auger-RK`) | 1 | 1300/1700 | as Auger, 2 MRLs, 70 | 6 | 3.7 | 550 | 3 |
| Scavenger (`Industrial_Reinforcement_Scavenger`) | 1 | 4650/3640 | 11, main cannon, artillery 250 | 8 | 3 | 1250 | 7 |
| Scavenger-RK (`Industrial_Defense_Scavenger-RK`) | 1 | 6300/4790 | 13, artillery 250 | 8 | 3 | 1250 | 7 |
| Snapmites (`Industrial_Attack_SnapMite_Small` / `_Medium`) | 5 / 9 | 5/0 | none (ram) | none | 8 | 100 / 225 | 1 / 3 |
| Workhands (`Industrial_Defense_Workhand_Small`) | 3 | 310/105 | small slag thrower, 45 | 1 | 2 | 70 | 0 |
| Anchor group (`Industrial_Defense_Anchor_Small`: Anchor, 4 Workhands) | 5 | 250/75; 310/105 | rapid slag thrower, 65 | 3; 1 | 2 | 200 | 2 |
| Swarfs (`Industrial_Attack_Swarf_Small`) | 3 | 85/30 | as Swarf | 2 | 18 | 300 | 3 |
| Barrier and Lifter-RK (`Industrial_Defense_BarrierRocketDuo`) | 2 | | | | | 250 | 3 |
| Riot group (`Industrial_Reinforcement_RiotGroup`: Barrier, 3 Lifters) | 4 | | | | | 450 | 3 |
| Lifter-RK group (`Industrial_Reinforcement_Lifter-RK`: 2 Lifters, Lifter-RK) | 3 | | | | | 400 | 3 |

### HIVE Haven (20 group prefabs)

| Unit (group asset) | Units | Structure/armor | Weapons, range | Score | Speed | `UnitCost` | Min threat |
|---|---|---|---|---|---|---|---|
| Constable (`Haven_Defense_Constable`, `_Constable_Group_Small`) | 1 / 3 | 180/95 | 2 breachers, 45 | 2 | 5 | 90 / 270 | 0 |
| Fast Response (`Haven_Attack_FastResponse`, `_FastResponse_Group_Small`) | 1 / 3 | 165/115 | 2 missile launchers, 70 | 2 | 10 | 125 / 500 | 5 / 6 |
| Breacher (`Haven_Defense_Breacher`) | 2 | 190/240 | 2 shotgun breachers, 45 | 2 | 9 | 300 | 5 |
| Cruiser (`Haven_Attack_Cruiser`) | 1 | 370/220 | cluster launcher, smoke, breacher, 60 | 2 | 18 | 200 | 0 |
| RIOT (`Haven_Defense_RIOT`) | 1 | 645/650 | 2 rail cannons, 2 cluster launchers, 2 breachers, APS, 80 | 4 | 5 | 200 | 5 |
| Interceptor (`Haven_Attack_Interceptor`) | 1 | 700/550 | 2 grenade shotguns, 40 | 2 | 14 | 500 | 6 |
| Enforcer (`Haven_Defense_Enforcer`) | 1 | 775/800 | 2 plasma cannons, cluster launcher, 75 | 3 | 5 | 500 | 0 |
| Warden (`Haven_Reinforcement_Warden`) | 1 | 700/1800 | 2 plasma cannons, 75 | 3 | 7 | 600 | 6 |
| Peacekeeper (`Haven_Defense_Peacekeeper`) | 1 | 1025/2200 | 2 beams, 2 autocannons, plasma, cluster, 80 | 3 | 5 | 750 | 7 |
| Armed Response (`Haven_Reinforcement_ArmedResponse`) | 1 | 1675/1485 | beam, 2 plasma cannons, artillery, APS, 125 | 8 | 3.5 | 900 | 7 |
| Hounds (`Haven_Attack_Hound_Group_Small` / `_Medium`) | 3 / 5 | 15/10 | 2 breachers, 45 | 1 | 20 | 225 / 450 | 2 / 6 |
| Monitors (`Haven_Defense_Monitor_Group_Small`) | 3 | 35/10 | autocannon, 80 | 1 | 20 | 375 | 5 |
| Enforcement (`Haven_Defense_Enforcement_Group_Small` / `_MissileGroup_Small`) | 4 / 5 | 310/105 | breacher, 45 | 1 | 2.5 | 100 / 135 | 0 / 6 |
| Mixed small (`Haven_Defense_Group_Mixed_Small`: Enforcer, 2 Constables) | 3 | | | | | 430 | 3 |
| Mixed medium (`Haven_Defense_Group_Mixed_Medium`: Enforcer, RIOT, 3 Constables) | 5 | | | | | 690 / 940 | 5 |

- **Asset pitfalls:** `Haven_Defense_Warden` spawns the Enforcer prefab; the Warden is `Haven_Reinforcement_Warden`. The Warden's and Peacekeeper's core name is "Enforcer" ([08](08-salvage.md)). `Industrial_Defense_Scavenger-RK`'s prefab is a bare unit without a `UnitGroup` root, so the force director can't hand it to a sector (`AICommandSector.AssignUnitGroup` needs the `UnitGroup`) and it gets no order. Snapmites have no `EliminationScoringHandler`, so the game's elimination never counts them; force targets count cores and do.
- `UnitCost` misjudges some groups: slow swarms are cheap for their health (Workhands 70 for three units, Enforcement 100 for four) and drones are dear (Hounds 225 for 75 structure and armor in all).
- Pylon-PL/RK turrets and the D-series drones are scene or objective objects, not groups.

### Player-catalogue chassis
The vanilla chassis (`ItemsData.Items`, `VehicleItemData`: pooled `MaxHealth` + `MaxArmor`, weapon mounts) by class, with the names the market shows. A unit's role depends on its variant's loadout ([02](02-ownership-and-inventory.md)).

| Tier | Chassis |
|---|---|
| 1 | Technical (wheeled, 220), TT-Boom (wheeled, 120), C Truck (wheeled, 190, transport), Scout Car (wheeled, 310), CS-Gunner (suit, 60), Badger and Badger-PM (mech, 360), T.U.V. (tracked, 500) |
| 2 | Uhlan, Uhlan-BL, Lancer (mech, 220–275), RT-6 Jackrabbit (wheeled, 350, rockets or carrier), Raider-LT (tracked, 550), HEV-E (mech, 570), HT E28 and HT C32 (hover), Photon IFV (hover, 475, transport), Falcon (mech, 340), Dragonder (mech, 350 + 50) |
| 3 | L1A1 (700), Wojtech (800), REX mech (700), Mr. Riggs (800), Arachne (600), Fury (wheeled, 450 + 50), Goblin (hover, 500 + 50), Valkyr (600), Buster H-1 (900 + 50), Mathilde and Mathilde-H (tracked, 1650) |
| 4 | Marauder (850 + 125), Conqueror HBT (tracked, 1700 + 100), Tortoise-C1b (2500, the escort missions' transport) |

### Modded units
- Only vehicles can be JSON-modded (`Modding.VehicleDto`). `JsonVehicleModLoader.CreateVehicleItem` instantiates a `VehicleItemData` template with `UnlockGuid = "mod:" + id`, asset name `ModVehicle_<id>`, `IsModded` true, and adds it to `ItemsData.Items`; `CreateResearchNode` adds a `ResearchNoteData` with the mod's resource costs.
- Local mods load from `<game>/Mods/Vehicles/<folder>/vehicle.json` with `IsLocalMod` true (`ModHelper.GetModsRootFolder`); Steam Workshop items load through `WorkshopVehicleModLoader` → `LoadVehicleModFromFolder(folder)` with `IsLocalMod` false. `ModsRefreshButton.OnRefreshMods` → `RefreshVehicleMods` removes and reloads the local ones at runtime and raises `OnLocalModdedVehiclesRefreshed`. `ItemDataManager.RemoveGhostItems` drops modded items from the list on `Awake`.
- `ModsPanel.CreateVehicleItem` builds preview copies (`IsModded`, the same `UnlockGuid`) that never enter `ItemsData`, but `Resources.FindObjectsOfTypeAll<ItemData>` finds them.
- Where modded vehicles reach the mod:
  - **Market:** `OutfitMarket.Bases` prices every `ItemsData.Items` item with a research cost, modded ones included *(in game: five installed Workshop chassis listed by `merc market list chassis`, 28,800–292,400 Scrip)*.
  - **Vehicle builder:** `VanillaUnlocks` unlocks every item; `BuilderItems` narrows the lists to the outfit's stock.
  - **Variants and scenarios:** a variant or scenario unit can name a `mod:` chassis: accepted when installed, dropped with an error when not (`Variant.Validate`, `StartingScenario`: "unknown chassis").
  - **Salvage:** only through loot table or contract reward entries that name one (`debrief.json`).
  - **Forces:** never; JSON mods add no `UnitGroupData`.
  - `GameItems` (`FindObjectsOfTypeAll<ItemData>`, first per identifier) can resolve a `mod:` identifier to a Mods panel preview copy.

## Design

### Tiers and roles
- **Tiers:** 1 light or support, 2 medium, 3 heavy, 4 elite or boss.
- **Roles:** `scout`, `line`, `assault`, `fire-support`, `swarm` (cheap groups of several units), `transport`, `technical`, `boss`. An entry may take several.

| Faction | Tier 1 | Tier 2 | Tier 3 | Tier 4 |
|---|---|---|---|---|
| HIVE Industrial | Lifter (line), Lifter-RK (fire-support), Swarf (scout), Rivet (line), Barrier (line), Snapmites small (swarm), Workhands (swarm, transport) | Rivet-CN, Surveyor-RK, Lifter-RK group (fire-support); Surveyor, Swarfs (scout); Barrier and Lifter-RK, Riot group (line); Snapmites medium (swarm); Anchor group (transport) | Slagger, Auger (assault); Bastion (line); Auger-RK (fire-support) | Scavenger, Scavenger-RK (boss) |
| HIVE Haven | Constable (line), Fast Response (scout, fire-support), Hounds small (swarm), Monitors (fire-support), Enforcement groups (line; slow, for garrisons) | Cruiser (technical, scout), Breacher, Interceptor (assault), RIOT, Constable group, Mixed small (line), Fast Response group (fire-support), Hounds medium (swarm) | Enforcer, Warden (line), Peacekeeper (elite line), Mixed medium (line) | Armed Response (boss) |

### Threat cost
- Each catalogue entry carries its threat cost as content. HIVE entries are seeded from round(½ × `UnitCost` / 10 + ½ × (structure + armor) / 30) and corrected by hand where a unit's behaviour matters more than its health (Snapmites keep the game's cost, since they ram). A player-catalogue vehicle's threat is computed, not content: its market price (chassis and loadout, [09](09-market.md)) over the price per threat (`PriceThreat.PricePerThreat`, now 3000 Scrip), rounded, at least 1. That holds for a catalogue's variant units, which may set a `threat` of their own as an override (D49), and for derived modded entries (D48).
- Seeded HIVE values: Industrial Lifter 6, Swarf 7, Lifter-RK 8, Rivet 11, Barrier 14, Rivet-CN 14, Surveyor 20, Surveyor-RK 22, Workhands 24, Anchor group 43, Slagger 63, Auger-RK 78, Bastion 78, Auger 83, Scavenger 200, Scavenger-RK 248, Snapmites 10 / 20; Haven Constable 9, Fast Response 11, Hounds 12 / 25, Cruiser 20, Monitors 21, Constable group 27, Breacher 29, RIOT 32, Enforcement 33 / 41, Interceptor 46, Enforcer 51, Mixed small 57, Warden 72, Peacekeeper 91, Armed Response 98. Variants (from the market prices): TT-Boom B-0 and T.U.V. R-0 3, Scout Car H-0 5, TT-Boom B-1 7, T.U.V. R-1 8, Scout Car S-1 9, Scout Car H-2 11, TT-Boom R-2 and Technical C-4 12, Badger G-2 and Technical B-1 13, T.U.V. R-2 and Badger-PM B-2 14, Technical R-2 16, Badger-PM E-3 17, CS-Gunner E-2 18, Badger R-3 and Raider-LT K-3 19, Badger-PM S-4 22, Raider-LT B-1 23, C Truck G-2 24, HEV-E S-1 27, Uhlan R-1 31, Raider-LT B-2 32, HT E28 L-3 34, HEV-E S-3 and Jackrabbit R-1 36, Uhlan A-3 39, Jackrabbit Q-3 and Uhlan-BL K-3 41, Jackrabbit R-2 42, Mr. Riggs B-1 47, Mathilde T-1 52, Mr. Riggs B-3 54, L1A1 B-1 58, Buster H-1S and L1A1 R-3 66, Arachne L-3 68, Mathilde T-2 69, Falcon S-3 74, Buster H-1X 80, Fury G-2 104, Conqueror HBT S-4 140, Marauder S-4 162, Marauder H-1 164, Valkyr L-3 169.
- **Calibration:** the scale reproduces the hand-written forces: `haven-patrol` (Constable group and Enforcer) costs 78 (77 at a tenth of the game's cost), `industrial-workcrew` 17, `haven-heavy` 91, `industrial-heavy` 200; `haven-garrison` fields 78 at difficulty 1 and 234 at difficulty 10 at its start.
- **Alternatives:** the game's `UnitCost` as is (wrong for the swarms and drones above); the elimination score (capped at 8: the Auger and the Scavenger score alike); a cost derived from the scene at runtime (Industrial groups aren't loaded when boards are posted, and the board must show the force).

### Squad patterns
- A pattern is a faction-neutral list of slots. A slot has a `role` (one or a list), an optional `tier` (1–4, `low` for the lowest allowed, `ceiling`, or drawn from the difficulty's mix when left out), an optional `tag` (for objectives and orders; planned) and `optional`. One catalogue entry fills one slot; a swarm group fills it with several units.
- A faction's catalogue can also hold named squads with tags (e.g. `duel-2`): specialised line-ups that recipes ask for by tag, where a pattern wouldn't do.
- Patterns: `patrol` (line, line, optional scout or swarm), `picket` (scout, line), `firebase` (fire-support ×2, line at the ceiling), `strike` (assault, line, fire-support), `heavy` (one assault or line at the ceiling), `boss` (tier 4, tagged `boss`), `command` (a leader at the ceiling tagged `target`, line ×2), `convoy` (transport tagged `convoy`, optional second transport), `escort` (scout, line), `wave` (swarm or line ×2, optional fire-support).
- **Alternatives:** faction-specific squads only, as hand-written forces are (doesn't scale to human factions and variants); a budget fill without patterns (no recognisable squads).
- **Terms:** "squad" for enemy and outfit squads alike in code and content; player-facing text says "enemy squad" where it could be read as the outfit's.

### Force recipes
A recipe spawn uses the force spawn grammar of [05](05-contracts.md) (`at`, `order`, `entry`, `when`, `times`, `delaySeconds`, `notice`, `respawn`, `target`), with a `pattern` (or a list to pick from) or a faction squad `squadTag` instead of a named squad, and a budget `share` instead of a count, up to `maxCopies`. `minDifficulty` and `chance` make a spawn conditional; both are settled when the contract is generated. A spawn the faction can't fill is left out if it is `optional` or has a `chance`; any other spawn is required, and a draw that can't fill it fails. A reinforcement's `times` may be a range `{ "min", "max" }` scaled from difficulty 1 to 10. Recipes are map-neutral: they name objectives only as `required` or `any`, and spawn near no named objective. Their orders are `defend`, `reinforce`, `hunt` and `assault` (which hunts the player while no protect site stands); `convoy` and `escort` stay with hand-written forces, which name the tags their destroy objectives count.
- A recipe has a `label` (the force kind), the template `missionTypes` it is a default of, a `weight` among those, a `payMultiplier` on the contract's pay and `ambient`.
- Template mission types ([05](05-contracts.md), "Mission types"): `strike`, `installations`, `assassination`, `convoy`, `recovery`, `defence`, `escort`, `duel`. A template whose type no recipe is a default of needs a `recipe` or hand-written `forces` (convoys).

| Recipe | Mission types | Start | Reinforcements |
|---|---|---|---|
| `garrison` | strike, installations, recovery, assassination | `patrol` or `picket` (share 0.6) and `firebase`, `strike` or `patrol` (share 0.4) copies at `sectors`, `defend`, targets | `patrol` at `nearExtraction` on `extractionAvailable`, 10 s delay, share 0.26 (HIVE Haven's cheapest patrol, two Constables at 18, fits difficulty 1's 70); from difficulty 4 with chance 0.5, `heavy` by pod at `nearPlayer`, `hunt`, on `objectiveCompleted: required` ("Heavy unit inbound."), share 0.5, one copy |
| `waves` | defence | `picket` or `patrol`, share 0.55, `defend` | `wave` every 75 s at `waveArea`, `assault`, `times` 3 to 6 by difficulty (finite), share 0.3 each; from difficulty 3 a `heavy` at `waveArea` after 200 s, `assault`, share 0.5. Every spawn point used keeps 175 units from the standing sites (a `defend` copy its sector's defend points too), and the squad drops beside the sites ([05](05-contracts.md), Defence start), so the waves (at the sectors on maps without a wave area, as Sandy Road) walk at least as far as the squad does |
| `endless-waves` | strike, installations, rarer (weight 1 to the garrison's 6) and paid × 1.3 | `patrol`, share 0.5 | `wave` every 120 s at `waveArea`, `reinforce`, `"forever"`, share 0.25 |
| `ambush` | strike, installations (weight 2), escort | ambient: the map's own spawning keeps running | `heavy`, up to 2 copies, at `nearExtraction`, `hunt`, on `nearExtraction` 150 |
| `convoy` (planned) | convoy | `convoy` (the slow crawler transports carrying the cargo) with order `convoy`, tagged `convoy`, targets; `escort` (slow heavies) with order `escort`, not targets | `strike` at `waveArea`, `hunt`, on `forceDestroyedPercent` 25 |
| `assassination` (planned) | assassination | `command` (its leader tagged `target`) and 1–2 `patrol` screens, `defend`, screens not targets | `strike` at `nearPlayer`, `hunt`, on `objectiveCompleted` of the destroy objective |
| `duel-1`, `duel-2`, `duel-4` | duel | one copy of the `duelist`, `duel-pair` or `duel-four` pattern (one, two or four slots of line, assault, fire-support or scout, tiers drawn from the difficulty's mix; share 1), `hunt`, `startUnits` 1, 2 or 4 | none; the force isn't ambient, so the map's own spawning is off |

- `garrison`, `waves`, `endless-waves` and `ambush` ship. Convoy contracts field hand-written forces (`industrial-convoy`), and assassinations the garrison or a hand-written force (`industrial-foreman`); generated `convoy` and `assassination` recipes need recipe slot tags. The duel recipes ship, one per size, and each duel template names its own. The garrison's second start spawn falls back to `patrol`, so a faction without fire support or assault units at a difficulty still fills it; its heavy drop fields one copy.

### Difficulty
- **Budget:** the start spends B(d) = 70 + 20 × (d − 1) threat (70 at difficulty 1, 150 at 5, 250 at 10), about a quarter to a third of the vanilla standing budget at the same difficulty, since a force is finite and its targets must be destroyed. Reinforcement shares come on top.
- **Tier ceiling and mix:**

| Difficulty | Ceiling | Mix tier 1 / 2 / 3 |
|---|---|---|
| 1–2 | 2 | 80/20/0 → 65/35/0 |
| 3–5 | 3 | 50/40/10 → 30/45/25 |
| 6 | 4 in slots that name tier 4 only | 25/45/30 |
| 7–10 | 4 | 20/40/40 → 10/35/55 |

- An entry has a `minDifficulty`, seeded from the game's `MinThreatLevel` (Auger 4; Scavenger, Peacekeeper and Armed Response 7).
- The force is fixed when the contract is posted; it doesn't scale with the squad deployed at launch.
- Shipped bands: one per difficulty, the mix moving from 80/20/0 at 1 to 10/35/55 at 10; difficulty 6 has ceiling 4, but its mix draws no tier 4, so only slots that name tier 4 field it.

### Generation
In Core, when the board is posted, from a sequence seeded by the contract's id (SplitMix64, as the rest of the generator), so the rest of the board doesn't depend on it (`ContractGenerator`, `ForceGenerator`):
1. The force: a hand-written force of the target faction among the template's `forces` wins; else the template's `recipe`; else a default recipe of its mission `type`, picked by weight among those the target can field at the difficulty, and another of them if that draw fields nothing; `"recipe": "none"` keeps the map's own spawning.
2. The budget B(d), the band's tier ceiling and mix, and the catalogue units allowed by difficulty (`minDifficulty`) and `maxPerForce`.
3. The start: each spawn's squad filled first, then copied. A pattern is picked among the spawn's and filled slot by slot: the tier drawn from the mix unless the slot names one, capped at the ceiling and stepped to the nearest tier the faction has for the slot's roles (down first), then a unit of that tier picked evenly. A squad over its share drops its optional slots, costliest first, then swaps its costliest unit for a cheaper one of its slot's roles, at the highest such tier; if none is left, the next pattern is tried. A squad is copied as often as its share buys, within `maxCopies`, the pod cap and the start caps, keeping room for one copy of each later squad.
4. The guardrails: reinforcements are filled the same way per firing, within the firing's unit limit (a squad over it drops optional slots, then swaps units for smaller ones no costlier). A draw whose start falls below the minimum units or has no target, or that can't fill a required spawn, is drawn again, up to 20 times, then gives no force; so a recipe's pay multiplier never applies without its defining spawn.
5. The result is the existing resolved `ContractForce` (squads by group names, copies), with `Origin`: the recipe, its label (the force kind), and the start's squads, units and threat. It is stored with the contract; the force director, the reinforcement schedule and the force targets take it as they take a hand-written force. The recipe's `payMultiplier` scales the contract's pay.

### Guardrails
- **Living units:** at most `maxLiving` (30) enemy units alive. At generation the start fields at most 24 units and one firing at most 10. At runtime a reinforcement or a respawn whose time has come is held while the force's living units plus its size would pass the cap (`LivingCap`, `ForceSchedule`, `ForceRoster.Due`): it stays pending and spawns on the first tick with room, in the order the spawns were due; a reinforcement has at most one held spawn (its further occurrences are skipped, don't use up its times, and an interval restarts when the held spawn goes), and a spawn larger than the cap spawns once no unit is alive. The count is the force's own units alive plus the units of drop pods still coming down, not the map's own spawners'; hand-written forces use the same `maxLiving`, and the start isn't held. A held spawn keeps the schedule armed, so the area isn't safe and Exit Mission doesn't count as safe. The director logs one line when a spawn is first held, and `force status` shows `Living cap: held: <n> spawn(s), living <x>/<max>`.
- **Minimum force:** the start of a force that isn't ambient fields at least 3 units and one target squad. A draw that falls short is drawn again, up to 20 times; otherwise that recipe isn't fielded. A recipe's `startUnits` replaces the minimum with an exact count: the start's squads are filled within that many units (a multi-unit entry is swapped for a single-unit one of its slot's roles that costs no more), and a draw that doesn't field exactly that many is drawn again. Such a recipe isn't ambient and has no reinforcements, and a template that names it sets `maxSquadmates` to the count minus 1; the recipes file checks both, and that a duel template names a recipe or forces. A target whose catalogue can't field the exact size at every difficulty of the template's range, one of 8 seeds, is withheld from the template.
- **Factions on offer:** a template isn't offered against a target faction whose catalogue can't field one of the template's recipes at every difficulty of its range, where fielding means one of 8 fixed seeds draws a force of it (`ForceGenerator.CanField`), so the minimum force and required reinforcements count. The 8 seeds are a sample, not a guarantee: a catalogue that fields a recipe only on rare draws can pass, and a contract whose own draw then fails picks among the type's other recipes, and with none left gets no force (the map's own spawning; a contract whose destroy objectives then count nothing can't be accepted). Shipped content generates every offered faction, recipe and difficulty for every seed tested. The game mode logs each target left out when it posts a board.
- **Spawn sites:** a start fields at most 6 squad copies (the director spreads copies over the sectors with fewest) and a pod spawn at most 2 copies. Pods carry only `heavy` and `boss` patterns by content convention.

### Board and briefing
- Little intel: the board shows the contract's difficulty and nothing of its force, and briefings don't reveal it. The force kind and size are kept in the contract (`ContractForce.Origin`) for the log (each posted board), `merc contract list` and later intel upgrades, which may give minor insights.

### Human factions
Decision D49. Human factions field variants: a catalogue entry names a `variant` instead of a unit `group`, and spawns one player-catalogue vehicle under enemy AI ([13](13-pilotable-enemy-chassis.md)). Every vanilla chassis has a stock variant and two or three others ([02](02-ownership-and-inventory.md)), so catalogues work on vanilla content alone.
- **Availability:** a faction fields the variants its catalogue lists; variants have no availability of their own for forces. Variant ids are checked against the variant files when the factions load (an unknown id is an error). When a board is posted or reposted, before anything is generated, a variant unit that can't be spawned is left out of the catalogue with an info line, with the squads naming it (`Faction.Fielding`): its variant isn't in the checked book (skipped for a missing mod, or failing its check), AI vehicles are unavailable, or the game lacks its chassis or the chassis's prefab (`EnemyVehicles.CanSpawn`). So is one without a threat of its own whose variant the market doesn't sell. A target that can then no longer field a template's recipes isn't offered for it (`ContractGenerator.Withheld`), so no posted contract names a force that can't be spawned.
- **Modded units:** a faction with `"drawsModdedUnits": true` also fields the derived entries of `ModdedUnits.Drawable` (D48) while `UseModdedUnits` is on, each as a catalogue unit of its stock variant with the derived tier, roles and threat (`DerivedEntry.AsCatalogueUnit`), unless its catalogue already has that id. All shipped human factions draw them.
- **Targets:** factions like any other: an employer is offered contracts against the factions it is hostile to. A faction whose catalogue lists variants (`Faction.FieldsVariants`) needs no `enemyType`, since the map never fields it: its contracts never use an ambient recipe, and a template that would field no force against it (`"recipe": "none"`, or no recipe and no hand-written force of it) isn't offered against it (`ContractGenerator.Withheld`).
- **Generation:** unchanged: a variant unit is a catalogue unit of one unit, with its threat computed from its variant's market price as fielding prices it ("Threat cost" above) unless it sets one. A resolved spawn lists it among its units as `variant:<id>` (`ForceUnit`), next to unit group names, so one squad can mix both; the shipped catalogues don't.
- **Fielding:** a force with variants never falls back to the map's own spawning, which would field the map's faction against a contract about another: when the mission can't spawn one of its variants or groups, `ForcePlan` makes it `Unfielded`, so the map's spawning stays off, nothing spawns, its elimination objectives never complete, its destroy objectives fail and the area is never safe. `ForceDirector` spawns each variant unit through `EnemyVehicles.Spawn` at a free spot near the copy's spawn point, or where its drop pod opened (the pod is sized by the chassis prefab), and keeps the vehicle as one of the copy's groups: `EnemyUnits` counts its `AiVehicle`, so it counts for the copy's destruction and respawn, targets and tags, the living-unit cap, the kill and its wreck's salvage like a game unit. Each vehicle engages (`AiOrder.Engage`: it closes on opponents within 150 units) and follows a goal of its own while none is in reach, an object at the scene's root apart from the vehicle: the goal stays at its spawn spot for `defend`, so the vehicle returns there once its opponent is gone, and the hunt and assault steering move it toward the player's unit (`hunt`, `reinforce`, escorts once their convoy is gone) or the nearest standing protect site (`assault`) every 2 seconds. Convoy and escort orders don't steer vehicles. A goal is removed with its vehicle's destruction or stand-down, and all of them when the force stops being fielded. A variant that fails to spawn at runtime counts as a missed unit (`ForceTargets.Missed`): it keeps the objectives counting its spawn from completing without giving up the targets, and keeps the area unsafe, so the contract ends only through withdrawal or its time limit; a vehicle whose setup fails after it spawned is removed.
- **Traits:** an enemy built from a variant uses the vehicle data a unit of the variant would (`UnitVehicles.For`): the shared chassis without data-changing traits or mounts, else the runtime copy with the variant's mounts and traits, shared by every vehicle with the same changes and never the game's chassis. Speed traits scale its engine force as it spawns (`UnitSpeed.Apply`). `dump-state` shows each enemy variant's traits, vehicle data, health pools, engine force and vehicle modifiers as `enemy-traits`.
- **Salvage:** a destroyed variant unit's wreck is read from its own loadout (`EnemyVehicles.Wreck`), so salvage offers its chassis's pieces and fitted items, as for any enemy vehicle.
- **Shipped factions:** the Planetary Militia (light and medium mechs, T.U.V. and Mathilde tracks, and a Conqueror HBT at difficulty 8), the United Earth Empire (hover craft and well-armed mechs up to two Marauders at difficulty 8), the Free Systems Coalition (technicals and stolen mechs) and the Dune raiders (scavenged technicals, trucks and light mechs, hiring no one). The Militia and the UEE are hostile to the Coalition and it to both; every employer but the HIVE broker is hostile to the raiders. Mill cleanup, Road depot defence, Flight recorder recovery, Factory salvage run and Depot demolition list human targets; their missions' own objectives stay, so a human target's installations are the map's.
- **Budget variants:** each human faction also lists cheap, lightly fitted variants as tier-1 filler: outdated patterns of the cheapest chassis with a single weapon, no modules and worn traits, which the market sells below the price of their chassis and weapon (`Content/variants/`, [02](02-ownership-and-inventory.md)). Their threat follows from that price as any variant's: TT-Boom B-0 "Rattletrap" (AC-20-HB; Patchwork frame, Worn parts; 8,500 Scrip, threat 3; line, technical), T.U.V. R-0 "Plodder" (Rocket Pod; Sluggish drive, Worn parts; 9,500, 3; fire-support, line), Scout Car H-0 "Jalopy" (MG7; Patchwork frame, Worn parts; 14,500, 5; scout). The Militia and the Dune raiders field all three, the Coalition the TT-Boom and the Scout Car, the UEE the T.U.V. and the Scout Car. Picked like any tier-1 unit, they make up a third to two fifths of a garrison's units at difficulty 1 and a fifth at difficulty 5. A threat point buys more hulls and slightly fewer weapons than a full build (a TT-Boom B-1 carries four weapons for threat 7), and "Worn parts" makes their reloads about 18% longer, so a human force of the same threat fields more vehicles that each hit less hard.
- **Catalogue variety:** each human faction lists several builds of a chassis, its stock build or older patterns next to variants with traits and loadouts of their own ([02](02-ownership-and-inventory.md)), so its forces mix designations and fittings. Beyond the earlier entries, the Militia lists the Scout Car S-1, TT-Boom R-2 "Sparkler", T.U.V. R-2 "Hedgerow" and Badger-PM B-2 "Tin Can" (tier 1), the Raider-LT B-2 "Bricklayer" and Uhlan A-3 "Sandpiper" (tier 2, from difficulty 3), the Mathilde T-2 "Groundbreaker" (tier 3, from 4) and the L1A1 R-3 "Drumroll" (tier 3, from 5); the UEE the Scout Car S-1, CS-Gunner E-2 "Matchstick" (tier 1, from 2), HEV-E S-3 "Survey" and HT E28 L-3 "Glint" (tier 2, from 3), Arachne L-3 "Lamplighter" and Falcon S-3 "Lookout" (tier 3, from 4) and Valkyr L-3 "Longsight" (tier 3, from 7); the Coalition the Scout Car S-1, TT-Boom R-2, Technical R-2 "Pinwheel" and Badger-PM E-3 "Sparkplug" (tier 1, the last two from 2), Uhlan-BL K-3 "Thornbush" and Jackrabbit Q-3 "Short Fuse" (tier 2, from 3) and Fury G-2 "Haymaker" (tier 3, from 5); the raiders the Scout Car S-1, TT-Boom R-2, C Truck G-2 "Tailgate" (tier 1, from 2), Raider-LT K-3 "Scrapper" and Jackrabbit R-2 "Bramble" (tier 2, the latter from 3) and Mr. Riggs B-3 "Crowbar" (tier 3, from 4). Entries dearer than their tier's earlier ones come in at a higher `minDifficulty`, so low-difficulty forces keep their size, and none of the added tier-2 or tier-3 entries is a scout: the `patrol` pattern drops its optional scout slot first when a squad is over its share, so a dear tier-2 scout leaves squads under the start minimum. Over 200 draws a faction's garrison at difficulty 5 fields 14 to 21 distinct variants. The variants with a removed weapon mount are listed too: the Technical C-4 "One-Gun" by the Coalition and the raiders (tier 1), the Badger-PM S-4 "Bracer" by the Militia (tier 1, from 2), and as bosses (tier 4, from 8, one per force) the Conqueror HBT S-4 "Blind Side" by the Militia and the Marauder S-4 "Lopsided" by the UEE, next to its Marauder H-1.
- **Size:** at the same difficulty a human garrison fields 6 to 8 units at difficulties 1 to 5, against 9 to 11 for a HIVE garrison at difficulties 2 to 5, each a player-grade vehicle. *(Shipped content, 200 seeds per faction, garrison start in units and weapons at difficulties 1, 3 and 5: Militia 6.1 / 16.4, 6.8 / 19.7, 6.8 / 22.0; UEE 7.0 / 16.6, 6.5 / 18.9, 6.7 / 20.8; Coalition 6.1 / 14.0, 6.3 / 17.2, 6.6 / 19.0; raiders 6.3 / 16.3, 7.2 / 21.0, 7.7 / 23.6; at most 18 units. The start threat stays within a few points of the budget.)*
- **Damage (D52):** a variant unit deals its weapons' damage times its faction's `vehicleDamage` (`Faction.VehicleDamage`, `Faction.DefaultVehicleDamage` 0.14 when a file sets none): `ForceDirector` passes the contract target's factor to `EnemyVehicles.Spawn`, which scales the vehicle's own weapons and projectile templates (`AiVehicle.ScaleDamage`, [10](10-squad-ai-and-pilots.md)). Shipped: Militia and Coalition 0.14, UEE 0.15, Dune raiders 0.12. Unscaled, the AI fires player weapons at full damage and a lone Badger G-2 killed a standing stock Badger G-2 (355 pooled HP, two 88.8 arm sections) in 6 to 7 s. *(in game, Practise Area without a contract, the player's fresh Badger G-2 standing still and one foe ordered to engage from 40 units, time from its first hit to the player's death, sampled every 0.5 s: Badger G-2 foe at x1 6.0 and 7.0 s, x0.08 80 s, x0.1 54 and 69 s, x0.12 56 and 60 s, x0.14 50 and 54 s, x0.15 46 and 46 s; at x0.1 T.U.V. R-1 48 s, CS-Gunner B-1 51 s, Badger R-3 61 s, Scout Car H-2 67 s, TT-Boom B-1 81 s, Technical B-1 98 s; at x0.12 T.U.V. 42 s, Technical 71 s. A HIVE Lifter and Rivet, threat 17 together against the G-2's 13, killed it in 73 s.)* The time to kill isn't proportional to the factor: arm sections absorb hits until destroyed, and run-to-run spread is about ±7 s.

## Content format
- **Factions and catalogues:** `Content/factions/<id>.json`, one file per faction, every file in the folder read ([05](05-contracts.md) has the faction fields). A catalogue unit has an `id`, a `group` (unit group asset name, with `units` for groups of several), `tier`, `roles`, `threat`, and optional `minDifficulty` and `maxPerForce`. `squads` are named line-ups of unit ids with `tags`. A unit may name a `variant` (its id in `Content/variants/`) instead of a `group`; it is one vehicle, and its threat comes from its variant's market price unless it sets `threat`. A unit can carry `requires` (D47), and the faction `drawsModdedUnits` (D49) and `vehicleDamage` (D52).
  ```jsonc
  { "schemaVersion": 1, "id": "hive-industrial", "name": "HIVE Industrial", "kind": "hive",
    "relations": { "hive-haven": "allied", "militia": "hostile" },
    "units": [
      { "id": "lifter", "group": "Industrial_Defense_Lifter", "tier": 1, "roles": ["line"], "threat": 6 },
      { "id": "snapmites", "group": "Industrial_Attack_SnapMite_Small", "units": 5, "tier": 1, "roles": ["swarm"], "threat": 10 },
      { "id": "scavenger", "group": "Industrial_Reinforcement_Scavenger", "tier": 4, "roles": ["boss"], "threat": 200, "minDifficulty": 7, "maxPerForce": 1 }
    ],
    "squads": [ { "id": "industrial-duel-2", "tags": ["duel-2"], "units": ["slagger", "auger-rk", "lifter"] } ] }
  ```
  A human faction's entries name variants:
  ```jsonc
  { "id": "badger", "variant": "badger-g2", "tier": 1, "roles": ["line"] }
  { "id": "<entry id>", "variant": "<variant id>", "requires": ["mod:<vehicle id>"], "tier": 2, "roles": ["scout"], "threat": 20 }
  ```
- **Shipped HIVE catalogues:** the seeded threat costs above, `minDifficulty` from the game's `MinThreatLevel` (the Defense or Attack asset's, the Warden's and Armed Response's Reinforcement asset's). Left out or replaced for the asset pitfalls: `Industrial_Defense_Scavenger-RK` isn't listed, the Warden is `Haven_Reinforcement_Warden`, the Lifter-RK and riot groups are their Reinforcement assets (the only ones). Snapmites are fielded: force targets count their cores.
- **Patterns and recipes:** `Content/force-recipes.json` with the `budget`, the `difficulty` bands, `guardrails`, `squadPatterns` and `recipes`.
  ```jsonc
  { "schemaVersion": 1,
    "budget": { "base": 70, "perDifficulty": 20 },
    "difficulty": [
      { "max": 1, "ceiling": 2, "mix": { "1": 80, "2": 20 } },
      { "max": 10, "ceiling": 4, "mix": { "1": 10, "2": 35, "3": 55 } } ],
    "guardrails": { "maxLiving": 30, "maxStartUnits": 24, "maxFiringUnits": 10, "minStartUnits": 3, "maxStartSquads": 6, "maxPodCopies": 2 },
    "squadPatterns": [
      { "id": "patrol", "slots": [ { "role": "line" }, { "role": "line" }, { "role": ["scout", "swarm"], "optional": true } ] },
      { "id": "heavy", "slots": [ { "role": ["assault", "line"], "tier": "ceiling" } ] } ],
    "recipes": [
      { "id": "garrison", "label": "Garrison with reinforcements", "missionTypes": ["strike", "installations", "recovery"], "weight": 6,
        "start": [ { "pattern": ["patrol", "picket"], "share": 0.6 }, { "pattern": ["firebase", "strike", "patrol"], "share": 0.4 } ],
        "reinforcements": [
          { "pattern": "heavy", "share": 0.4, "maxCopies": 1, "minDifficulty": 4, "chance": 0.5, "when": { "objectiveCompleted": "required" },
            "at": "nearPlayer", "entry": "pod", "order": "hunt", "notice": "Heavy unit inbound." } ] } ] }
  ```
  Checks: unknown fields, ids, roles, tiers, patterns and mission types; bands rising to difficulty 10 with a weight up to their ceiling; a spawn with both or neither of `pattern` and `squadTag`; start shares over 1; a recipe naming an objective or spawning near one; a recipe order other than `defend`, `reinforce`, `hunt` or `assault`; a template naming an unknown recipe, or with neither a recipe, forces nor a default recipe of its type.
- **Templates** (`contracts.json`) take a mission `type` (required) and an optional `recipe`. Hand-written squads and forces stay in `forces.json`.
- **Contracts** (`Contracts.json`, schema 4): the stored force gains its `Origin`; older documents read as hand-written forces. A spawn's units are unit group names and `variant:<id>` (D49). Planned: per-unit tags.
## Modded units
Decision D47. For authors of content that uses JSON vehicle mods (Workshop or local; a modded item's identifier is `mod:<vehicle id>`, its `UnlockGuid`).
- **Never by default:** `IsModded` items are left out of everything the mod picks by itself: the market's price bases, catalogue fills and generated forces, loot and contract reward tables, and starting scenarios. The vehicle builder offers only chassis the outfit owns. Lookups by identifier ignore the Mods panel's preview copies (modded items that aren't in `ItemsData.Items`).
- **Opting in:** an entry names a modded item only with `"requires": ["mod:<vehicle id>", …]` listing it. `requires` is a list of `mod:<id>` strings, with no blanks or duplicates, and is accepted on:
  - a variant (its `chassis` must be listed when it is a mod item), in the variant file next to `availability`;
  - a scenario unit (`chassis` listed when it is a mod item);
  - a faction catalogue unit;
  - a loot entry (`item` or `chassisPiece` listed when it is a mod item), in the tables and in `contractReward`.
  ```jsonc
  { "id": "jackalope-s1", "designation": "Jackalope S-1", "availability": ["market", "scenarios"], "requires": ["mod:jackalope"] }
  ```
- **Mod missing:** the entry is skipped, with one info line in the log, and nothing else changes. A variant is left out of the book, a loot entry out of its table, a catalogue unit and the squads naming it out of the faction. A scenario with a fixed unit that requires a missing mod, or is built as a variant skipped for one, isn't offered on New Game; a pick's unit option that does so is left out of the pick, and the scenario isn't offered while a pick has too few options left (D54). A faction whose catalogue can no longer fill a template's recipes at every difficulty of its range isn't offered as that template's target (`ContractGenerator.Withheld`).
- **Errors stay errors:** a mod item named without `requires` (or a `requires` entry that isn't `mod:<id>`) is a content error, as an unknown identifier is, so typos in vanilla content stay loud. Requiring a mod doesn't excuse unknown items: with the mod installed, a misspelt weapon in the entry is still an error.
- **Market:** a variant that appears on the market and requires a mod also lists that chassis on the market as a bare unit (the variant's price is derived from it). Nothing else puts a modded chassis on the market.
- Local and Workshop mods are treated alike (`IsLocalMod` only tells where the files came from). The variant book, the offered scenarios and the market are rebuilt on `JsonVehicleModLoader.OnLocalModdedVehiclesRefreshed`.
- An owned unit whose mod is no longer installed stays in the Unit Bay, shown as missing, and can't deploy.

### Derived content for modded chassis
Decision D48. A modded chassis that no variant file covers gets best-effort content, used only with the config setting `[Content] UseModdedUnits` (BepInEx config, section `Content`, default `false`, read at startup). With it off, nothing below applies and D47 holds as written.
- **Tier**, from the pooled `MaxHealth` + `MaxArmor` (shield isn't counted): up to 360 is tier 1, up to 575 tier 2, up to 1750 tier 3, above that tier 4 (`DerivedRules.TierCeilings`). The bands are fitted to the vanilla chassis table above (Badger 360 ends tier 1, the HEV-E's 570 and Raider-LT's 550 sit in tier 2, the Mathilde's 1650 in tier 3, the Conqueror's 1800 starts tier 4); the vanilla tiers also weigh weapons, so a few vanilla chassis sit one tier off.
- **Roles**, from the move controller of the chassis's prefab (`P_WheeledMoveController`, `P_TankMoveController`, `P_WalkerMoveController`, which also drives hover) and its mounts, all that apply, at least one:

| Role | When |
|---|---|
| `scout` | wheeled and tier 1 or 2, or any tier 1 chassis |
| `technical` | wheeled and tier 1 or 2 |
| `transport` | 6 or more module slots (the game has no cargo stat; module slots are the carrying capacity) and at most 2 weapon mounts |
| `fire-support` | 5 or more weapon mounts, or 2 or more mounts that take rockets only |
| `line` | tier 3 or 4; or none of the above applies |
| `assault` | tier 3 or 4 with at least 2 weapon mounts |

- **Threat**: the stock variant's market price (chassis and loadout) over the price per threat, as for any variant ("Threat cost" above, `PriceThreat.Of`). **Price** is the market's own: the chassis from its research note's resource cost (`OutfitMarket.Bases`), the stock variant the chassis plus its items. A chassis the market can't price (no research note) gets no stock variant.
- **Stock variant** `stock-<mod id>` (the id lowercased, runs of other characters as `-`), designation "<chassis> Stock", on the market, requiring its chassis. Each weapon mount takes the cheapest traded weapon whose size and type the mount accepts; each module mount is filled slot by slot with the cheapest traded modules that fit its type and the slots left, each module at most once, so uniqueness rules never apply. Ties go to the item identifier, so a build never changes between runs. Only vanilla items the market trades are used (support items are not). A mount nothing fits stays empty. The variant is checked like any other (`Variant.Checked`, `LoadoutCheck`) before it is offered.
- **Where it shows:** the stock variants join the variant book (`UnitVariants.Current`), so the market sells them and, through their `requires`, their chassis as bare units, and units bought from them show their variant name. Without the setting the book holds the content files' variants alone.
- **Explicit content wins:** a chassis that any variant of a content file is built on (with `requires`, as D47 asks) gets no stock variant, and nothing derived is sold for it. The variant file's own entries, and the catalogue entries naming its variants, give its tier, roles and threat.
- **Catalogues:** `ModdedUnits.Drawable` (plugin) lists the derived entries that have a stock variant (`DerivedEntry`: chassis, tier, roles, threat, prices, stock `Variant`), and is empty with the setting off. Factions with `drawsModdedUnits` draw them when a board is posted, as catalogue units of their stock variants (`DerivedEntry.AsCatalogueUnit`, `Faction.Fielding`), instead of listing them in the faction file.
- **Checking:** `merc modded` lists every installed modded chassis with its movement class, pooled health and armor, weapon mounts and module slots, derived tier, roles and threat, prices, the stock variant's loadout, and the variants that override it. It works with the setting off too, once the main menu has loaded.
- **For mod authors:** to change a derived value, ship a variant file for the chassis (`requires` it, D47). Tier follows from the chassis's health and armor, roles from its controller and mounts: a heavy mech with few mounts is a line unit, one with many missile mounts fire support.

## Hooks
- Generation: `ForceGenerator` and `ContractGenerator` (Core), with the factions (`FactionFile`) and recipes (`ForceRecipeFile`) parsed and checked like `ForceFile`; the faction-offer rule (`ContractGenerator.Withheld`) where the generator picks a template's targets. The game mode loads them in `ContractRules`.
- Fielding: `ForceDirector` / `ForcePlan` / `ForceRoster` / `ForceSchedule` / `ForceTargets` take unit groups and variants alike; the living-unit cap holds spawns in the schedule's pending list; variant units spawn through the enemy-side player vehicle path ([13](13-pilotable-enemy-chassis.md)), `EnemyVehicles.Spawn(variant, position)`, on the variant's vehicle data (`UnitVehicles.For`, `UnitSpeed.Apply`), and are steered by a goal (`ForceDirector.Vehicles`).
- Catalogue group names are checked in a mission scene, where all groups are loaded (`force check` lists each faction catalogue's missing groups).
- Derived content: `DerivedRules`, `StockBuild` and `DerivedUnits` (Core, `MercHavoc.Core.Derived`); `ModdedUnits` (plugin: config, `Extend` into `UnitVariants.Current`, `Drawable`), `OutfitMarket.Pricing`, `GameContent.ModdedChassis`, `merc modded`.
- Modded items: `ModRequirement` and `ContentCatalog.Missing/Allowing` (Core), `VariantBook.Checked`, `StartingScenario.Check`, `Faction.Available` / `ContractContent.Available`, `DebriefRules.Available`; in the plugin `OutfitMarket.Bases`, `GameContent.Catalog` and `GameItems` (`IsModded`, membership of `ItemsData.Items`), `StartingScenarios.Offered`, `ModRefresh`.

## Verification
Core: catalogue, pattern and recipe parsing and checks (unknown roles, tiers, entries, patterns, a modded item without `requires`); generation over many seeds per faction and difficulty (budget, ceiling, mix, `minDifficulty`, guardrails, the minimum force, the same seed giving the same force); hand-written precedence; the faction-offer rule; the living-unit cap in the schedule; `requires` skipping; variant units (parsing against the variant ids, `Fielding`, generation by difficulty, the plan falling back for a missing variant, no ambient recipe and no forceless contract against a human target). In game: `force check` in a mission lists every catalogue group as loaded; a generated contract of each recipe fields its force and reinforcements (`force`, `merc-mission enemies`); `merc contract list` and the log of a posted board name each contract's force kind and size; with modded vehicles installed, `merc market list chassis` lists none of them unless `market.json` names them; a human-faction contract spawns its variants with their traits (`enemy-traits`), they fight, `force kill` counts them for elimination, and the debrief lists their kills and salvage; a human-faction contract at low difficulty fields budget variants with their traits (`enemy-traits`: a Scout Car H-0 at 279 health, `ReloadSpeed -0.15`; a T.U.V. R-0 at 0.9 of the engine force).
