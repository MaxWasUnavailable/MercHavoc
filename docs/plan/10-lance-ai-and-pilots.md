# 10 — Player units under AI: lancemates, enemies, pilots

**Size:** L · **Phase:** lancemates P2 (spike done in P1), pilots P3 · **Plugin:** MercHavoc.Allies · **Pilots gated on this (D8, D10)**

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
- `RVOHandler.Start` reparents the vehicle's `LocalAvoidance` object to the scene root.

## Lancemate spike (T-025)
**Question:** cheapest robust way to field one of the player's units under AI control beside the main unit.

**Answer: route (a), the player's own prefab with an AI driver.** It needed no Harmony patch, keeps the chassis, weapons, ammo, modifiers and pooled health of the real unit (so per-section damage from [03](03-component-damage.md) applies unchanged), and works for walkers, tanks and wheeled vehicles alike. Route (b) is what the game did for the escort: a separately authored enemy-style prefab with every mask flipped. Built from a player loadout it would either lose the player's chassis (enemy chassis with player weapons, against D15) or need the same isolation work on top of a re-implemented chassis, plus remapping every projectile's side.

Verified in merc mode *(in game, Canyon Cargo and Escort)* with Badger, Raider-LT and Fury lancemates carrying a copy of the player's Badger loadout:
- **Input isolation:** after spawn, the 11 player-scoped handlers of the lancemate are removed and the global counts are unchanged; raising the player's move and shoot input for 90 frames moved and fired the player only.
- **Follow:** A* paths (`ABPath.Construct` + `AstarPath.StartPath`) over the scene graph; walker, tank and wheeled lancemates kept formation behind a teleported player.
- **Engage:** the lancemate detected layer-9 hitboxes, aimed its arm turrets and fired both weapons (RPG 15, MG 248 real shots) while the player's HUD ammo stayed untouched. On Canyon Cargo it destroyed an MX-SP-10 Lifter with no other player-side unit firing; on Escort it fought beside the escort's cannon. Enemies targeted it (9 hits, 360 → 333).
- **Damage and death:** hits reduce the lancemate's own pool; at 0 the prefab's death effects play, the player's HP bar, HUD and mission flow are unaffected.

Screenshots `t025-01..12` under `<game>/BepInEx/config/MercHavoc/screenshots/` (spawn, input isolation, follow, combat, destruction, mixed squad).

## Design (MercHavoc.Allies)
- **Spawn:** instantiate `SelectedVehicleItem.ItemPrefab` under an inactive holder; before `Awake`, destroy `PlayerHealthHandler` and then `CameraImpulseHandler`; collect the `RVOHandler` objects (they leave the hierarchy); activate; set the body mass from `TotalWeight`; call `LoadWeapon`/`LoadModule`/`LoadSupport` on the active spawners with the lancemate's own runtime `PlayerLoadoutData` (built from the unit instance, never the persisted one); size the pooled `HealthHandler` from `ModifierHelperClass.CalculateMax*` and the regen rates.
- **Side:** keep layer 6. Perception and fire use Enemy (9) as target and Default | Enemy as sight blockers, the masks of the vanilla HMG turret brain.
- **Isolation:** one sweep over the static delegate fields of `PlayerInputController`, `P_VehicleSpawner`, `PlayerHealthManager`, `PlayerHealthHandler`, `PlayerWeaponGroupsHandler`, `AmmoManager`, `PlayerAmmoManager` and `DebugButtons`, removing every handler whose target is a component below the lancemate. Plus a guard for re-enables (below). Remap each weapon's id (`SetWeaponId`) to one no HUD row uses, and disable its `AimLine` (`_aimline`).
- **Driver:** a component writing `MoveVector` with `ControllerInput = true` in `FixedUpdate`; one aim transform per lancemate assigned to every `P_TurretHandler.Target`, `P_MoveController.Target` and `P_WalkerMoveController._mouseTarget`; perception by `OverlapCircle` on layer 9 with a line-of-sight ray (or a vanilla `UnitBrain` + `UnitDetector` child configured like the HMG turret); fire through `PlayerWeaponHandler.Shoot` when a weapon's forward vector is within a cone of the target; A* paths to the order's destination.
- **Orders:** follow (formation point near the main unit), hold (stay, still fire), engage (move on the nearest known enemy) fall out of the driver; the spike has all three. Personalities later tune ranges, cones and retreat thresholds.
- **Death:** on `HealthHandler.OnDeath` invoke the lancemate's `OnPlayerDeath.OnPlayerDeathEvent` (vanilla effects), stop the driver, disable its layer-6 colliders so enemies stop targeting the wreck, and report the loss to the game mode. Destroy the detached avoidance objects with the lancemate.
- **Enemy-side player units** (player-type enemies): same spawner and driver with hitboxes moved to layer 9, perception on layer 6, and the weapons' projectiles moved to the enemy side (player projectiles use layer 7); plug into kill rewards and salvage ([08](08-salvage.md)). The side flip of [13](13-pilotable-enemy-chassis.md) (layers, serialized masks, projectile templates) does the move in one pass. Needs its own check.
- **Pilots:** `Pilot { Name, Skills (gunnery → aim error/spread, piloting → speed/turn, tactics → AI aggression/retreat), Injuries, XP, Wage }`. Injuries come from core/cockpit section hits and totaling, with a death chance on totaled units.

## Open issues and risks
- **Re-enables resubscribe.** The sweep runs once; any later `OnEnable` (a weapon object reactivated, the vehicle toggled) subscribes to the player's input again. Production needs Harmony postfixes on the `OnEnable` of the subscribing types that unsubscribe for lancemates, or a re-sweep after activation changes. `P_WalkerMoveController` declares its own `OnDisable`, hiding `P_MoveController.OnDisable`, so a disabled walker never leaves `OnMove`.
- **Mission triggers:** `CollisionTrigger` raises `OnPlayerEnter` for any collider the physics matrix lets through, so a lancemate may trip "reach location" or extraction triggers. Not checked.
- **Kill credit:** the kill feed ("… Destroyed") reports lancemate kills like player kills; check reward and statistics hooks when contracts count kills.
- **Visuals:** tank and wheeled lancemates show a white direction marker; hide it. Lancemates keep their headlights.
- **Chassis swaps** copy weapons by mount index without checking mount size or type; the real loadout comes from the unit instance.
- **Pathing:** the spike paths on the default graph; enemies pick graphs by size (`AI_AStarPathfinding._mainGraphIndex/_backupGraphIndex`). Fast wheeled units overshoot waypoints.
- **Fire control** bypasses salvo order and the hold grace of dynamic fire rate; beam weapons and supports (abilities) are untested under AI.
- Friendly fire between lancemates and the player was not observed but not tested deliberately.
