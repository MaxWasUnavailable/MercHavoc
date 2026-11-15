# 10 — Player units under AI: lancemates, enemies, pilots

**Size:** L (spike first) · **Phase:** spikes in P1, lancemates P2, pilots P3 · **Plugin:** MercHavoc.Allies · **Pilots gated on this (D8, D10)**

## Goal
Spawn any player-unlockable vehicle (with a loadout) under AI control, both as an allied lancemate and as an enemy. Pilots (skills, injuries, XP) only if the AI works well.

## Game facts (key findings)
- **Player vehicle prefabs listen to static global input.** `P_MoveController` subscribes to `PlayerInputController.OnMove` in `OnEnable` and aims at the GameObject tagged `"Pointer"` (`SetTarget`). `PlayerWeaponHandler` / `P_WeaponHandler` subscribe to `PlayerInputController.OnShoot` / `OnReload`. A second player prefab in the scene would mirror the player's input.
- `P_MoveController` exposes `public Vector2 MoveVector`, `public Transform Target` and `ControllerInput`, so an AI driver can write movement and aim directly.
- Player-scoped static events would leak AI units into the HUD and game flow: `PlayerHealthHandler.On*` / `PlayerHealthManager.OnPlayerDeath` / `OnHPStatsChanged`, `PlayerWeaponHandler` ammo/reload events, `P_VehicleSpawner.OnPlayerSpawned / OnPlayerLoadoutSpawned`.
- **Loadout source is global:** the spawner chain reads the single `PlayerLoadoutData` ScriptableObject (`P_VehicleSpawner._playerLoadoutData`; check `P_WeaponSpawner` / `P_ModuleMountSpawner` too). AI units need their own `PlayerLoadoutData` instance injected, or the global one swapped temporarily during spawn.
- Enemy AI detects targets **by layer** (`AI_Detector._detectionLayerId = 6`, `UnitDetector._detectionLayers = 64`, i.e. layer 6 = player side). Allies on layer 6 get targeted automatically.
- The existing enemy AI stack (`AI.Units`: `UnitBrain`, `UnitStateMachine`, `UnitPathfinder` (A*), `UnitDetector`, `UnitTargetHandler`, behaviours incl. `UnitEscorteeBehaviour`, plus `EscortController`) is reusable for pathing, detection and following.

## Design
- **AiDriver component** on a spawned player prefab:
  - marks the instance as AI (Harmony prefixes on the `OnEnable` subscriptions skip marked instances)
  - owns a per-instance aim target transform (replaces `"Pointer"`)
  - writes `MoveVector`/`Target`, triggers fire through the weapon handlers (publicized `CheckShoot`/`Shoot`)
  - uses `UnitPathfinder`/A* for movement and `UnitDetector`-style perception
- **Event isolation:** filter player-scoped static events by instance (prefix: `if (IsAi(__instance)) return false;` or re-route to per-unit events), so the HUD and death flow only track the real player.
- **Lancemate behaviours:** follow/formation, engage the player's target, hold position, retreat when crippled. Simple orders (formation / attack my target / hold) on hotkeys.
- **Enemy-side player units:** remap the unit's layer **and its projectiles' collision layers** to the enemy side, register with `AICommand` sectors or spawn as mod-defined groups, and plug into kill rewards and salvage ([08](08-salvage.md)).
- **Component damage** ([03](03-component-damage.md)) applies to AI-driven player units the same way.
- **Pilots:** `Pilot { Name, Skills (gunnery → aim error/spread, piloting → speed/turn, tactics → AI aggression/retreat), Injuries, XP, Wage }`. Injuries come from core/cockpit section hits and totaling, with a death chance on totaled units.

## Spike (first task of the phase)
1. Spawn a second vanilla walker with its own `PlayerLoadoutData` next to the player via `spawn-ally`.
2. Prove input isolation: it doesn't mirror the player.
3. Scripted driver: follow the player, aim at and shoot the nearest enemy.
4. Check the HUD and death flow ignore it, and enemies target it.
5. Report what broke: aim line, camera, salvo registration, ammo HUD.

## Risks
The amount of player-specific static state is the main unknown. If isolation turns out to be too invasive, the fallback is enemy-style lancemates: build allied units from *enemy* prefabs with player weapons. That's easier, but they wouldn't be the player's own units.
