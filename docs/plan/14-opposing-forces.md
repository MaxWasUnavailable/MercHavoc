# 14 — Opposing forces

**Size:** L · **Phase:** P2 · **Plugin:** MercHavoc (game mode)

## Goal
Contract enemies are generated per contract from faction catalogues instead of written per template. A catalogue lists a faction's units with a tier, roles and a threat cost; faction-neutral squad patterns are filled from it; a force recipe per mission type says which patterns spawn, where, when and with which orders; the contract's difficulty sets the threat budget, the tier ceiling and the tier mix. Hand-written forces ([05](05-contracts.md), `forces.json`) still win where a template names one. Factions beyond HIVE field player-catalogue units as variants ([13](13-pilotable-enemy-chassis.md), [10](10-lance-ai-and-pilots.md)). Modded units are used only where content opts in.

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
- Each catalogue entry carries its threat cost as content. HIVE entries are seeded from round(½ × `UnitCost` / 10 + ½ × (structure + armor) / 30) and corrected by hand where a unit's behaviour matters more than its health (Snapmites keep the game's cost, since they ram). A variant entry defaults to its market price (chassis and loadout, [09](09-market.md)) / 2000, so human catalogues need no hand-set costs; content may override it.
- Seeded HIVE values: Industrial Lifter 6, Swarf 7, Lifter-RK 8, Rivet 11, Barrier 14, Rivet-CN 14, Surveyor 20, Surveyor-RK 22, Workhands 24, Anchor group 43, Slagger 63, Auger-RK 78, Bastion 78, Auger 83, Scavenger 200, Scavenger-RK 248, Snapmites 10 / 20; Haven Constable 9, Fast Response 11, Hounds 12 / 25, Cruiser 20, Monitors 21, Constable group 27, Breacher 29, RIOT 32, Enforcement 33 / 41, Interceptor 46, Enforcer 51, Mixed small 57, Warden 72, Peacekeeper 91, Armed Response 98. Variant defaults: Scout Car about 8, Badger 12, Technical 13, Buster H-1 about 85, Marauder about 190.
- **Calibration:** the scale reproduces the hand-written forces: `haven-patrol` (Constable group and Enforcer) costs 78 (77 at a tenth of the game's cost), `industrial-workcrew` 17, `haven-heavy` 91, `industrial-heavy` 200; `haven-garrison` fields 78 at difficulty 1 and 234 at difficulty 10 at its start.
- **Alternatives:** the game's `UnitCost` as is (wrong for the swarms and drones above); the elimination score (capped at 8: the Auger and the Scavenger score alike); a cost derived from the scene at runtime (Industrial groups aren't loaded when boards are posted, and the board must show the force).

### Squad patterns
- A pattern is a faction-neutral list of slots. A slot has a `role` (one or a list), an optional `tier` (1–4, `low` for the lowest allowed, `ceiling`, or drawn from the difficulty's mix when left out), an optional `tag` (for objectives and orders) and `optional`. One catalogue entry fills one slot; a swarm group fills it with several units.
- A faction's catalogue can also hold named squads with tags (e.g. `duel-2`): specialised line-ups that recipes ask for by tag, where a pattern wouldn't do.
- Patterns: `patrol` (line, line, optional scout or swarm), `picket` (scout, line), `firebase` (fire-support ×2, line at the ceiling), `strike` (assault, line, fire-support), `heavy` (one assault or line at the ceiling), `boss` (tier 4, tagged `boss`), `command` (a leader at the ceiling tagged `target`, line ×2), `convoy` (transport tagged `convoy`, optional second transport), `escort` (scout, line), `wave` (swarm or line ×2, optional fire-support).
- **Alternatives:** faction-specific squads only, as hand-written forces are (doesn't scale to human factions and variants); a budget fill without patterns (no recognisable squads).

### Force recipes
A recipe spawn uses the force spawn grammar of [05](05-contracts.md) (`at`, `order`, `entry`, `when`, `times`, `delaySeconds`, `notice`, `respawn`, `target`), with a `pattern` (or a list to pick from) or a faction squad `squadTag` instead of a named squad, and a budget `share` instead of a count. `minDifficulty` and `chance` make a spawn conditional; both are settled when the contract is generated.

| Recipe | Mission types | Start | Reinforcements |
|---|---|---|---|
| `garrison` | strike, installations, recovery | `patrol` / `firebase` / `picket` copies at `sectors`, `defend`, targets; share 1.0 | `patrol` at `nearExtraction` on `extractionAvailable`, 10 s delay, share 0.25; from difficulty 4 with chance 0.5, `heavy` by pod at `nearPlayer`, `hunt`, on `objectiveCompleted: required` ("Heavy unit inbound."), share 0.4 |
| `waves` | survive | `picket`, share 0.3 | `wave` every 90 s at `waveArea`, `reinforce`, `times` 3 + difficulty / 3 (finite), share 0.3 each; the last firing a `heavy` |
| `defence` | protect | none, or a `picket` probe | `wave` with order `assault` every 75 s at `waveArea`, `times` by difficulty; a final `heavy` on `afterSeconds` |
| `convoy` | convoy | `convoy` with order `convoy`, tagged `convoy`, targets; `escort` with order `escort`, not targets | `strike` at `waveArea`, `hunt`, on `forceDestroyedPercent` 25 |
| `assassination` | assassination | `command` (its leader tagged `target`) and 1–2 `patrol` screens, `defend`, screens not targets | `strike` at `nearPlayer`, `hunt`, on `objectiveCompleted` of the destroy objective |
| `duel` | duel | the faction squad tagged `duel-1`, `duel-2` or `duel-4` after the template's `maxSquadmates`, `hunt` | none; the force isn't ambient, so the map's own spawning is off |
| `ambush` | strike, as an alternative | ambient: the map's own spawning keeps running | `heavy` at `nearExtraction` on `nearExtraction` 150 |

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
- To be decided: whether the force also scales with the squad deployed at launch, or stays fixed when the contract is posted.

### Generation
In Core, when the board is posted, seeded by the contract's id (SplitMix64, as the rest of the generator):
1. The force: a hand-written force of the target faction among the template's `forces` wins; else the template's `recipe`; else the default recipe of its mission type; `"recipe": "none"` keeps the map's own spawning.
2. The budget B(d), the tier ceiling, and the catalogue entries allowed by difficulty and installed content.
3. Per recipe spawn: its pattern filled slot by slot (tier from the mix unless the slot names one, then a weighted pick among the entries of that role and tier, with a cheaper tier when the slot's budget runs out), then as many copies as its share of the budget buys (at least one unless the spawn is optional).
4. The guardrails.
5. The result is the existing resolved `ContractForce` (groups by asset name, counts), plus the recipe (id and kind label) and per-unit tags, stored with the contract; the force director, the reinforcement schedule and the force targets take it as they take a hand-written force.

### Guardrails
- **Living units:** at most `maxLiving` (30) enemy units alive. At generation the start fields at most 24 units and one firing at most 10; at runtime a spawn that would pass the cap waits, still armed, until units are destroyed (which keeps endless recipes bounded).
- **Minimum force:** the start fields at least 3 units and one target squad. The generator drops optional slots and steps tiers down to get there; otherwise the template fields no generated force for that faction.
- **Factions on offer:** a faction whose catalogue, with what is installed, can't fill the patterns of the recipes that target it at the templates' difficulties isn't offered as a target.
- **Spawn sites:** a start fields at most 6 squad copies (the director spreads copies over the sectors with fewest), a pod spawn at most 2 copies, and pods carry only `heavy` and `boss` patterns.

### Board and briefing
- The contract details show the force in one line: its kind label and size, e.g. "Garrison with reinforcements · 3 squads, 11 units · up to heavy · heavy drop possible".
- Briefings get the placeholders `{forceKind}`, `{forceSize}` and `{heaviest}` and the condition `when.forceKind`.
- To be decided: whether unit names and the tier ceiling show always or depend on the base's intel upgrades.

### Human factions
Human factions field variants: a catalogue entry names a variant, whose availability includes `forces`; its units are player-catalogue vehicles under enemy AI ([13](13-pilotable-enemy-chassis.md)), and a resolved spawn holds units of two kinds, a unit group or a variant. Every vanilla chassis has at least one variant, so catalogues work on vanilla content alone.
- To be decided: whether the targets are the employer factions themselves (with standing consequences) or separate hostile human factions.

### Points to be decided
- Player-facing name of enemy squads next to the outfit's own squad.
- HIVE convoy transports: the slow crawler groups (Anchor group, Workhands; Haven Enforcement groups) or slow heavies (Bastion, Armed Response).
- Whether endless recipes (respawning or repeating "forever", ended only at the extraction) are kept.

## Content format
- **Catalogues:** `Content/catalogues/<faction>.json`, one file per faction, every file in the folder read. A unit entry has an `id`, either a `group` (unit group asset name, with `units` for groups of several) or a `variant` (variant id), `tier`, `roles`, `threat` (default for variants: price / 2000), optional `minDifficulty`, `maxPerForce` and `requires`. `squads` are named line-ups of entry ids with `tags`.
  ```jsonc
  { "schemaVersion": 1, "faction": "hive-industrial",
    "units": [
      { "id": "lifter", "group": "Industrial_Defense_Lifter", "tier": 1, "roles": ["line"], "threat": 6 },
      { "id": "snapmites", "group": "Industrial_Attack_SnapMite_Small", "units": 5, "tier": 1, "roles": ["swarm"], "threat": 10, "minDifficulty": 2 },
      { "id": "scavenger", "group": "Industrial_Reinforcement_Scavenger", "tier": 4, "roles": ["boss"], "threat": 200, "minDifficulty": 7, "maxPerForce": 1 }
    ],
    "squads": [ { "id": "industrial-duel-2", "tags": ["duel-2"], "units": ["slagger", "auger-rk"] } ] }
  ```
  A human faction's entries name variants; a modded one carries `requires`:
  ```jsonc
  { "id": "badger-g2", "variant": "badger-g2", "tier": 1, "roles": ["line"] }
  { "id": "<entry id>", "variant": "<variant id>", "requires": ["mod:<vehicle id>"], "tier": 2, "roles": ["scout"] }
  ```
- **Patterns and recipes:** `Content/force-recipes.json` with the `budget`, the `difficulty` table, `guardrails`, `squadPatterns` and `recipes`.
  ```jsonc
  { "schemaVersion": 1,
    "budget": { "base": 70, "perDifficulty": 20 },
    "difficulty": [
      { "max": 2, "ceiling": 2, "mix": { "1": 80, "2": 20 } },
      { "max": 5, "ceiling": 3, "mix": { "1": 40, "2": 45, "3": 15 } } ],
    "guardrails": { "maxLiving": 30, "maxStartUnits": 24, "maxFiringUnits": 10, "minStartUnits": 3, "maxStartSquads": 6, "maxPodCopies": 2 },
    "squadPatterns": [
      { "id": "patrol", "slots": [ { "role": "line" }, { "role": "line" }, { "role": ["scout", "swarm"], "optional": true } ] } ],
    "recipes": [
      { "id": "garrison", "label": "Garrison with reinforcements",
        "start": [ { "pattern": ["patrol", "firebase"], "share": 1.0, "order": "defend" } ],
        "reinforcements": [
          { "pattern": "heavy", "share": 0.4, "minDifficulty": 4, "chance": 0.5, "when": { "objectiveCompleted": "required" },
            "at": "nearPlayer", "entry": "pod", "order": "hunt", "notice": "Heavy unit inbound." } ] } ] }
  ```
- **Templates** (`contracts.json`) take an optional `"recipe"`. **Variants** take the availability `forces`, which catalogues require. Hand-written squads and forces stay in `forces.json`.
- **Contracts** (`Contracts.json`): the stored force gains its recipe and per-unit tags, and a spawn's units become groups or variants; the schema version goes up, and older documents read as hand-written forces.

## Modded units
- **Never by default:** `IsModded` items are left out of everything the mod picks by itself: the market's price bases, catalogue fills and scenario picks.
- **Opt-in by naming:** content may name a modded item only on an entry with `"requires": ["mod:<vehicle id>", …]` (the item's `UnlockGuid`): variants, scenario units and picks, catalogue entries, loot table entries, and a `"modded"` list in `market.json` for bare chassis. Without the marker, naming a modded item is an error, as an unknown identifier is, so typos in vanilla content stay loud. With it, an entry whose required items aren't installed is skipped with one info line.
- Local and Workshop mods are treated alike (`IsLocalMod` only tells where the files came from). Lookups by identifier ignore the Mods panel's preview copies (items not in `ItemsData.Items`).
- The variant book and the market are rebuilt on `JsonVehicleModLoader.OnLocalModdedVehiclesRefreshed`.
- An owned unit whose mod is no longer installed stays in the Unit Bay, shown as missing, and can't deploy.

## Hooks
- Generation: `ContractGenerator.PickForce` (Core), with the catalogues and recipes parsed and checked like `ForceFile`; the faction-offer rule where the generator picks a template's target.
- Fielding: unchanged `ForceDirector` / `ForcePlan` / `ForceRoster` / `ForceSchedule` / `ForceTargets` for unit groups; the living-unit cap holds spawns in the schedule's pending list; variant units spawn through the enemy-side player vehicle path ([13](13-pilotable-enemy-chassis.md)), `EnemyVehicles.Spawn(variant, position)`, which counts them as enemies, targets and kills ([10](10-lance-ai-and-pilots.md)).
- Catalogue group names are checked in a mission scene, where all groups are loaded (`force check`).
- Modded items: `OutfitMarket.Bases`, `GameContent.Catalog` / `GameItems` (`IsModded`, membership of `ItemsData.Items`), `VariantBook.Checked`, `StartingScenario` checks, `debrief.json` loot entries.

## Verification
Core: catalogue, pattern and recipe parsing and checks (unknown roles, tiers, entries, patterns, a modded item without `requires`); generation over many seeds per faction and difficulty (budget, ceiling, mix, `minDifficulty`, guardrails, the minimum force, the same seed giving the same force); hand-written precedence; the faction-offer rule; the living-unit cap in the schedule; `requires` skipping. In game: `force check` in a mission lists every catalogue group as loaded; a generated contract of each recipe fields its force and reinforcements (`force`, `merc-mission enemies`); the board's details line names the kind and size; with modded vehicles installed, `merc market list chassis` lists none of them unless `market.json` names them.
