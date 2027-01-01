# 00 — Foundation

**Size:** S–M · **Phase:** P0 · **Loader:** BepInEx 5.4.23.6 (x64)

## Game facts
- Unity **6000.0.59**, Mono (`MonoBleedingEdge/`), single-player, no netcode. Developer folder: `MidDevelopment`.
- Build GUID in `MechHavoc_Data\boot.config`. The supported build is recorded in the CHANGELOG.
- Game code: `Assembly-CSharp.dll` (~20k lines of own code + the FunkyCode 2D lighting lib), `Assembly-CSharp-firstpass.dll` (small). Ships Newtonsoft.Json, DOTween, TextMeshPro, Odin serialization, AstarPathfindingProject, Destructible2D, Unity.Entities (not used by mechs, missions or damage).
- Saves: `%USERPROFILE%\AppData\LocalLow\MidDevelopment\MechHavoc\Saves\Save1\` (Steam Auto-Cloud: `steam_autocloud.vdf`). Logs: `Player.log` next to it.
- Official modding covers JSON vehicles only (`Mods\Vehicles`, `JsonVehicleModLoader`, `WorkshopPublisher`).

## Repo layout
```
MercHavoc.Common/    Shared plugin: patcher, self-check, logging, debug command registry.
MercHavoc.DevTools/  Debug command channel, dumps, screenshots, scene jumps.
MercHavoc.Damage/    Per-section damage for player vehicles (+ MercHavoc.Damage.Core, the rules).
MercHavoc.Allies/    AI-controlled player vehicles.
MercHavoc.Plugin/    The game mode: adapters, Harmony patches, UI.
MercHavoc.Core/      netstandard2.1, no Unity/BepInEx/game refs. Domain model. Unit-tested.
MercHavoc.Tests/     net10.0 NUnit + FluentAssertions.
build/GameReferences.props   game DLL references (publicized Assembly-CSharp)
tools/decompile.ps1          decompiles the game into .decomp/ (gitignored); keeps the previous output for diffing
docs/                        decisions, plan, spec
```
- `Directory.Build.user.props` (gitignored) sets `MECHHAVOC_DIR`; copy it from the `.example` file. `tools/decompile.ps1` reads it too.
- Building a plugin deploys it to `<game>\BepInEx\plugins\<AssemblyName>\`, but only when the BepInEx folder exists.
- `Patcher` applies each `[HarmonyPatch]` class separately and counts failures, so one broken patch after a game update doesn't take down the rest.

## Foundation features
1. **BepInEx.** Version 5.4.23.6 (x64) loads the plugins on Unity 6000.0.59.
2. **Debug command channel.** DevTools polls `BepInEx/config/MercHavoc/commands.txt` and runs commands from the registry in Common: `help`, `dump-state`, `screenshot`, `goto`, `ui`, `gui`, and the content dumps `dump-items`, `dump-vehicles` (prefab hierarchies: colliders, `HitHandler`s, weapon mounts), `dump-enemies`, `dump-prefabs <component type>` (every loaded prefab or scene object carrying the component, with all serialized fields of its game components, persistent UnityEvent listeners and effect subtrees) and `dump-map` (how the open mission scene's map is built). Each feature registers its own commands (`merc`, `merc-mission`, `sections`, `damage`, `ally`, ...). `DebugButtons` events are reused where they help.
3. **Startup self-check.** `Patcher` checks each feature's patch targets and `[RequiresMember]` declarations before patching, logs one report with the game build, and skips the patch classes of a feature with a missing member.
4. **Save isolation and the outfit session's boot path** (see [01](01-merc-mode-company-saves.md)).

## In-game verification
Build → deploy → launch the exe → tail `BepInEx\LogOutput.log` + `Player.log` → drive the game through the debug channel → screenshot → inspect. Domain logic is verified with unit tests (TDD). Feel and balance are the maintainer's job (playtesting).

## Decompiled source
`.decomp/Assembly-CSharp` is gitignored; regenerate it with `pwsh tools/decompile.ps1`. Diff it against the previous output after every game update.
