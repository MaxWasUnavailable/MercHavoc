# 03 — Player component (location) damage

**Size:** L · **Phase:** P1 (spike first) · **Plugin:** MercHavoc.Damage · **Core project (D7)**

## Goal
Player units take damage per section (e.g. torso, arms, legs; hull, turret, drive). Losing a section disables what's mounted on it, can cripple movement, and can destroy the unit. Section state persists between missions.

## Game facts (key finding)
- **The game already has this system and uses it for enemies.** `HitHandler.HandleHit` (marked "Damage 2.0") routes damage to a `UnitComponent` when one is attached to the hit collider, and only falls back to the "deprecated" pooled `HealthHandler` otherwise.
- `UnitComponent`: armor → structure → overflow passed to `_connectedComponents`; `_attachedComponents` are destroyed with it; `_destroyGameObjects` are disabled on destruction; crits via `InternalComponentsHandler`; EMP stun; hit-flash and dissolve visuals; events `OnArmorDestroyed / OnStructureBloodied / OnStructureCritical / OnStructureDestroyed`. `CoreComponent` sums its "essential" components and dies when they reach 0 (`OnDeath`, static `OnCoreDestroyed(name)`).
- Internal components: Engine, Sensors, Servo, Movement, AmmoCrate, FuelCell, WeaponMount, with Damaged/Critical/Destroyed states. **`InternalComponent_WeaponMount` controls `UnitWeaponHandler` (the enemy weapon type), not the player's `PlayerWeaponHandler`/`P_WeaponHandler`.** Modifier interfaces `IMovementSpeedModifier`, `IRotationSpeedModifier`, `IDetectionRangeModifier`, `ISensorDriftModifier` (via `ComponentModifier`).
- **Player today:** colliders → `HitHandler` → one `HealthHandler` (health, armor, shield, regen), set up by `PlayerHealthHandler.SetupHealthHandler()` from `ModifierHelperClass.CalculateMax*(loadout)`. Death: `PlayerHealthManager.OnPlayerDeath` (fired from HealthHandler updates) → `RewardPanelHandler` → exit. The HUD reads `PlayerHealthManager.OnHPStatsChanged`.
- JSON-modded vehicles are assembled by `ModdedVehicleBuilder` / `JsonVehicleModLoader` (`LimbDto.limbGroup`, `weaponSlots`, colliders get `HitHandler` + the player `HealthHandler`). This shows how vehicles are put together.

## Design
- **Section definitions per chassis** (data file): sections with structure/armor share of the chassis totals, which colliders belong to which section, which weapon mounts and module groups sit in it, flags (`essential`, `locomotion`), and adjacency (damage transfer). The agent drafts them from `dump-vehicles` output and the maintainer reviews.
- **Runtime attach at spawn:** for each section, add a `UnitComponent` (or one per collider, linked via `_connectedComponents`) and point the collider's `HitHandler._unitComponent` at it. Add a `CoreComponent` with the essential sections. Initialise current values from the persisted `SectionState`.
- **Shield** stays a pooled pre-layer: a prefix on `HitHandler.HandleHit` absorbs damage into the shield before the `UnitComponent` path.
- **Effects:**
  - Section destroyed → disable its weapons (a mod `InternalComponent` subclass or a direct handler that disables `P_WeaponHandler`/`PlayerWeaponHandler` under that mount and removes them from weapon groups and the HUD).
  - Locomotion sections → move-speed modifier. Check whether the player move controllers (`P_WalkerMoveController`, `P_TankMoveController`, `P_WheeledMoveController`) read `IMovementSpeedModifier`; if not, patch speed directly.
  - Core destroyed → bridge to the vanilla death flow (drive `HealthHandler` to 0 or raise `PlayerHealthManager.OnPlayerDeath`). Later, as a difficulty setting (D28); by default the unit dies through the pooled HP.
- **HUD:** feed the aggregate into the existing HP bar via `OnHPStatsChanged`, and add a section paper-doll widget.
- **Regen:** vanilla health/armor regen (vehicle stats and modules) has to be redefined per section or rebalanced (e.g. armor regen only, field-repair modules).
- **Persistence:** `SectionState { StructureFrac, ArmorFrac, Destroyed }`; destroyed mounted items roll for loss.

## Spike (first task of the phase)
Using one vanilla walker prefab: attach a `UnitComponent` to one arm (or hardpoint) at spawn, check hits on its colliders land on it while the rest of the vehicle keeps the pooled `HealthHandler`, and check its destruction disables the weapons mounted there (firing, weapon groups, HUD). Death stays on the vanilla pooled-HP flow (D28), so no `CoreComponent` and no death bridge in the spike. Decide how damage to the section relates to the pooled HP (both, or section only). Use the debug channel `damage <section>` and screenshots.

## Risks
- Enemy weapon damage is balanced for pooled HP. Section totals need tuning (maintainer playtests).
- Prefab hierarchies differ per vehicle class, so section maps are content work for every chassis, including modded JSON vehicles (these could be auto-derived from `limbGroup`).
- `HitHandler` might be cached elsewhere, e.g. for projectile pierce (`PierceResistance` already reads from `UnitComponent`).
