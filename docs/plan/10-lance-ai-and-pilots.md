# 10 — Player units under AI: lancemates, enemies, pilots

**Size:** L · **Phase:** lancemates P2, pilots P3 · **Plugin:** MercHavoc.Allies · **Pilots gated on this (D8, D10)**

## Goal
Spawn any player-unlockable vehicle (with a loadout) under AI control, both as an allied lancemate and as an enemy. Pilots (skills, injuries, XP) only if the AI works well.

## Game facts
Verified against the decompiled game; in-game checks are marked *(in game)*.

### Sides and layers
- Layers *(in game, `LayerMask.LayerToName`)*: 0 Default (terrain, buildings; blocks sight), 6 Player, 7 PlayerProjectile, 8 Trigger (detectors), 9 Enemy, 10 EnemyProjectile, 15 Objects, 20 PlayerAvoidance, 21 PathfindingObstacle.
- Player vehicle prefabs sit on layer 6 including their hitboxes; enemy hitboxes are on layer 9 (`dump-enemies`, all HIVE groups).
- Every AI component carries its side in serialized masks, not in code: `UnitBrain._targetLayer`/`_checkLayers` (defaults 64/65, i.e. targets the player side), `UnitDetector._detectionLayers` (64) and `_losBlokLayers` (1), `UnitWeaponHandler._targetLayer`/`_checkLayers` (64/65), `MissileGuidance._targetLayer` (512 on player missiles). `UnitTargetHandler.GetBestTarget` weighs distance (`_distanceToTarget = -1`), so enemies engage whichever layer-6 unit is nearest.

### The game's own AI on the player side
- **Escort unit** (`Unit_Militia_ResourceCrawler_escortee`, core "Tortoise-C1", M_DuneGateway, missions "Escort"/"Dune Gateway"): an enemy-style unit (`UnitBrain`, `UnitPathfinder` + `FollowerEntity`, `UnitDetector`, `UnitStateMachine`, `UnitComponent` sections, `CoreComponent`) authored as a separate prefab with every mask flipped *(in game)*: root and body hitbox on layer 6; brain target 512 / check 33281 (Default, Enemy, Objects); detector 512, radius 100, line of sight blocked by Default; transport cannon `UnitWeaponHandler` (an enemy `WeaponHandler`) target 512, range 70. Its turret section was left on layer 9 with its colliders inactive.
- The escort's only behaviour, `UnitEscorteeBehaviour`, is registered as the **Combat** state, so `UnitBrain.CheckActiveCombat` holds whenever it has a target and the cannon fires while it drives. It moves only while the player is within `_startPlayerDistance` 30 / `_maximumPlayerDistance` 60 (`GameData.PlayerPosition`); `EscortController` feeds its waypoints through `SetTargetPoint`. *(in game: cannon 10 shots, point defence 43 shots during one engagement.)*
- **Point defence and auto-turrets on player prefabs** use the same parts: Tortoise-C1b, Goblin and Photon carry `APS_LAPS` (own `UnitBrain` without a state machine, target 1024 = EnemyProjectile, check 1025; `UnitDetector` 1024, radius 60), and Tortoise-C1b an HMG turret (target 512, check 513; detector 512, radius 75). So player-side AI is the enemy AI with masks pointed at layers 9/10.

### Player vehicle prefabs
- **Input** reaches a vehicle only through static events. Subscribers inside a vehicle and its loadout: `P_MoveController.Move` and `P_WalkerMoveTankHelper.UpdateMoveVector` (`PlayerInputController.OnMove`), `PlayerWeaponHandler.CheckShoot/CheckReload` (`OnShoot/OnReload`), `PlayerWeaponHandler.SetWeaponActive` (`PlayerWeaponGroupsHandler.OnUpdateActiveWeapons`), `P_WeaponHandler`, `PlayerSupportHandler` (`OnAbility`). *(in game: a Badger and its two weapons subscribe 11 handlers.)*
- **Movement in controller mode is a world-space direction for every chassis.** `P_WalkerMoveController` (simple mode) pushes the body along `MoveVector`; `P_TankMoveController` and `P_WheeledMoveController` steer toward `MoveVector` when `ControllerInput` is true. Setting `ControllerInput = true` also bypasses the tank-controls setting (`PlayerPrefKeys.VehicleMechUseTankControls`).
- **Aim:** `P_TurretHandler.Start`, `P_MoveController.Start`, `P_WalkerMoveController.Start` (`_mouseTarget`, reassigned to the body turret every `FixedUpdate`) and `AimLine.Start` (`_pointer`) look up the first `"Pointer"`-tagged object. Assigning another transform after `Start` retargets them.
- **Loadout:** `P_VehicleSpawner.SpawnPlayerVehicle` instantiates `SelectedVehicleItem.ItemPrefab`, sets the body mass to `TotalWeight`, then raises `OnPlayerLoadoutSpawned`, which `P_WeaponSpawner.LoadWeapon`, `P_ModuleMountSpawner.LoadModule` and `P_SupportSpawner.LoadSupport` handle per mount from the loadout passed in. Calling those directly with another `PlayerLoadoutData` loads a vehicle without the event.
- **Weapons:** `PlayerWeaponHandler.Shoot` fires the weapon's `IWeaponHandler` (rate of fire gated by e.g. `ProjectileWeaponHandler._canFire`); ammo, reload and recharge stay per weapon (`ConsumeAmmo` via the weapon's own events). Salvo order lives in the vehicle's own `GroupFireCoordinator`. `OnAmmoConsumed/OnReloadAction` are static and carry only the weapon id; `HudWeaponGroupRowHandler.UpdateAmmo` matches rows by `_weaponId`.
- **Health:** `PlayerHealthHandler` is the only bridge from the vehicle's pooled `HealthHandler` to `PlayerHealthManager` (HUD, `OnPlayerDeath`, debug buttons); it sizes the pool from its serialized global loadout in `Start`. `HealthHandler.Awake` caches a sibling `CameraImpulseHandler`, whose static `OnCameraImpulse` shakes the camera. Player prefabs keep `_deleteOnDeath = false`; their death effects hang off the `OnPlayerDeath` component (`DeathEffects`), which listens to `PlayerHealthManager.OnPlayerDeath`.
- **Static events:** every player-scoped event above is a C# `event`, so each subscription goes through its static `add_` accessor. `P_WalkerMoveController` declares its own `OnDisable`, hiding `P_MoveController.OnDisable`, so a disabled walker never leaves `OnMove`.
- **Direction marker:** the white triangle on tanks and wheeled vehicles is an object (`Triangle`) shown by a `SettingObjectEnabler` for `PrefKeys.VehicleDirectionIndicator`, which sets it active every `LateUpdate`.
- `RVOHandler.Start` reparents the vehicle's `LocalAvoidance` object to the scene root.

### Missions
- **Triggers:** `CollisionTrigger` raises `OnPlayerEnter/Stay/Exit` (serialized `UnityEvent`s that drive objectives) for any collider the physics matrix lets through; it is the only trigger type that stands for "the player reached a place" (the others are AI detectors, projectiles and `SectorCollider`). *(in game: none of Canyon Cargo, Canyon Checkpoint, Stranded Ships, Town Turmoil, Convoy, Dune Gateway, Escort, Militia Outpost, Respite, Crossing, Field Test, Signal Jam and City Gates has one.)*
- **Kill feed:** `HudCombatLogHandler` prints "[name] Destroyed" from `CoreComponent.OnCoreDestroyed`, which carries only the destroyed unit's name. Elimination objectives count through `EliminationScoringHandler.OnEliminationScore` when the enemy is disabled. Nothing records who dealt the killing blow, and the game keeps no kill statistics (`SteamStatIterator` counts only spawned items and mission results), so a kill by an allied unit counts for the player's side exactly like the player's own.
- **Order of events:** in a mission the player's vehicle can spawn (`P_VehicleSpawner.OnPlayerSpawned`) before `SceneLoadManager.OnMissionSceneLoaded` is raised.

## MercHavoc.Allies
A library plugin (Common only) that fields a player vehicle prefab with a given loadout under AI control on the player's side. It keeps the chassis, weapons, ammo, modules and pooled health of the real vehicle, so per-section damage from [03](03-component-damage.md) can attach to it unchanged, and it works for walkers, tanks and wheeled vehicles alike. The alternative, an enemy-style unit authored like the escort with every mask flipped, would either lose the player's chassis (against D15) or need the same isolation on top of a re-implemented chassis, plus remapping every projectile's side.

### API
- `AlliedUnits.Spawn(loadout, position, leader, name, behaviour?)` returns an `AlliedUnit`. The loadout is the unit's own runtime `PlayerLoadoutData` (never the game's active one); the unit destroys it with itself. `AlliedUnits.All`, `Owns(component)` and `FreeSpotNear(position)` support callers.
- Events `AlliedUnits.Spawned`, `Damaged`, `Destroyed`. `Spawned` is raised once the unit is set up (loadout loaded, health sized, isolated): the place to attach per-unit systems such as section damage.
- `AlliedUnit`: `Command(AllyOrder)`, `Order`, `ActingOn`, `Leader`, `HoldPosition`, `Teleport`, `Status` (`AllyStatus`: health, armor and shield pools, destroyed, hits taken), `Health` (the pooled `HealthHandler`), `Behaviour`.
- Behaviour hook: `IAllyBehaviour { AllyTuning Tuning; AllyOrder Decide(AllyOrder ordered, AllySituation situation); }`, asked a few times per second. `AllyTuning` holds the detection and engage radii, the engage standoff, the fire cone and the follow distance; `AllySituation` the health fraction, whether an enemy is known and the leader's distance. `StandardBehaviour` carries out the order as given. Pilot personalities implement it.

### Spawn
Instantiate `SelectedVehicleItem.ItemPrefab` under an inactive holder; before any `Awake`, destroy `PlayerHealthHandler` and `CameraImpulseHandler`, hide the objects of every `SettingObjectEnabler` (the direction marker) and remove the enablers, and add the `AlliedUnit` (disabled) so the vehicle and its `RVOHandler` objects count as allied from the first `OnEnable`. Then activate, set the body mass from `TotalWeight`, call `LoadWeapon`/`LoadModule`/`LoadSupport` on the active spawners with the unit's loadout, size the pooled `HealthHandler` from `ModifierHelperClass.CalculateMax*` and the regeneration rates, offset each weapon's id (`SetWeaponId`, 100 per unit) so no HUD row matches it, and disable its `AimLine`.

### Isolation
- **Player events:** a Harmony prefix on the `add_` accessor of every static event of `PlayerInputController`, `P_VehicleSpawner`, `PlayerHealthManager`, `PlayerHealthHandler`, `PlayerWeaponGroupsHandler`, `AmmoManager`, `PlayerAmmoManager` and `DebugButtons` refuses a handler whose target is a component of an allied unit. This covers the first activation and every later re-enable (including the walker's hidden `OnDisable`). A sweep of those events after spawn removes anything the guards missed and logs it. `dump-state` shows the refused subscriptions as `ally-subscriptions-blocked`. *(in game: 36 handlers refused for a Badger, a Conqueror HBT and a Scout Car, 72 after disabling and re-enabling all three; handler counts unchanged; the player's move and shoot input moved and fired the player only, before and after.)*
- **Mission triggers:** a skipping prefix on `CollisionTrigger.OnTriggerEnter2D/Stay2D/Exit2D` ignores colliders of allied units (their detached avoidance objects included); `ally-triggers-ignored` counts them. `ally teleport <index> trigger` moves an allied unit into the nearest one. Its own feature ("Ally mission triggers"), so a game update that breaks it leaves allied units available.
- **Side:** allied units stay on layer 6, so enemies target them like the player; perception and fire use Enemy (9) as target and Default | Enemy as sight blockers.

### Driver and orders
`AlliedUnit` writes `MoveVector` with `ControllerInput = true` in `FixedUpdate`, assigns its own aim transform to every `P_TurretHandler.Target`, `P_MoveController.Target` and `P_WalkerMoveController._mouseTarget`, perceives by `OverlapCircleAll` on layer 9 with a line-of-sight ray, fires through `PlayerWeaponHandler.Shoot` when a weapon faces the target within the fire cone, and paths with `ABPath.Construct` + `AstarPath.StartPath`.
- **Follow:** keep within the follow distance of the leader, firing on enemies in reach.
- **Engage:** close in on the nearest enemy within the engage search radius until it is visible within the standoff; follow while there is none.
- **Hold:** stay where the order was given, still firing.
*(in game, Canyon Cargo: walker, tank and wheeled allies kept formation behind a teleported player, engaged on order and destroyed an MX-SP-14 Barrier with the player's HUD ammo untouched, and held position while the player moved away.)*

### Death
On `HealthHandler.OnDeath` the unit invokes its own `OnPlayerDeath.OnPlayerDeathEvent` (vanilla effects), stops, disables its weapons and its layer-6 colliders so enemies stop targeting the wreck, and raises `Destroyed`. The detached avoidance objects go with the unit. *(in game: the player's HP, HUD and mission flow were unaffected.)*

### Debug command
`ally spawn [vehicle] | status | order <follow|engage|hold> [index] | damage <amount> [index] | toggle <index> | listeners | input-test [frames] | teleport <index> (<dx> <dy> | trigger) | player-warp (<dx> <dy> | enemy [distance]) | despawn`. `spawn` copies the player's loadout (on another chassis if named); `toggle` disables or enables a unit; `listeners` shows the player-event handler counts and any handler still subscribed per unit; `input-test` raises the player's move and shoot input.

## Game mode: squads
- **Squad (Core):** `Squad` holds the units the outfit fields as lancemates beside the selected unit, at most `Squad.MaxLancemates` (3). `Squad.Refusal` says why a unit can't deploy (no such unit, the selected unit, in work); `Deployable(company)` lists those that can now. The game mode keeps the squad in memory per outfit (`SquadDeployment.Squad`); it isn't saved. `merc squad [add <unit-id> | remove <unit-id> | clear]` sets it.
- **Deployment:** `SquadDeployment` builds each deployable lancemate's runtime loadout from its unit instance (`UnitLoadouts.Build`) and spawns it beside the player once both the player's vehicle has spawned and the mission scene is loaded, in merc mode only. `SquadDeployment.LancemateDeployed(unit, ally)` is raised for each: per-section damage attaches there with the unit's own section state.
- **Report:** the game mode records each lancemate's `AllyStatus` on damage and destruction and, when the mission is left (before the contract settles) or another scene replaces it, publishes a `SquadReport` (per lancemate: unit id, destroyed, health and armor left as fractions) through `SquadDeployment.Reported` and `LastReport`. The debrief consumes it; nothing is applied to the company yet.

## Pilots
`Pilot { Name, Skills (gunnery → aim error/spread, piloting → speed/turn, tactics → AI aggression/retreat), Injuries, XP, Wage }`, driving an `IAllyBehaviour`. Injuries come from core/cockpit section hits and totaling, with a death chance on totaled units.

## Enemy-side player units
Player-type enemies use the same spawner and driver with hitboxes moved to layer 9, perception on layer 6, and the weapons' projectiles moved to the enemy side (player projectiles use layer 7); they plug into kill rewards and salvage ([08](08-salvage.md)). The side flip of [13](13-pilotable-enemy-chassis.md) (layers, serialized masks, projectile templates) does the move in one pass. Needs its own check.

## Open issues and risks
- **Orders in play:** orders are given through the API and the `ally` command; the player has no in-game control for them yet.
- **Chassis swaps** in `ally spawn` copy weapons by mount index without checking mount size or type; the game mode's lancemates use their own unit's loadout.
- **Pathing:** paths use the default graph; enemies pick graphs by size (`AI_AStarPathfinding._mainGraphIndex/_backupGraphIndex`). Fast wheeled units overshoot waypoints and take collision damage when they hit terrain.
- **Fire control** bypasses salvo order and the hold grace of dynamic fire rate; beam weapons and supports (abilities) are untested under AI.
- **Section damage on allies:** `InternalComponent.OnComponentDamaged` feeds the player's combat log for any unit, so once sections attach to allies their component damage shows there too.
- Lancemates keep their headlights. Friendly fire between allied units and the player was not observed but not tested deliberately.
