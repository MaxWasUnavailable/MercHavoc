# MercHavoc

BepInEx 5 mod for **MechHavoc** (Unity 6000.0.59, Mono) that turns it into a mercenary-company game (a total conversion): contracts, owned unit instances with per-section damage, permadeath and salvage-built chassis, markets, reputation, AI squadmates and pilots. The title screen's Continue, New Game and Load Game are the mod's, the vanilla campaign, research and resources are unreachable, and the vanilla save is never touched: without a loaded outfit the game has no save folder.

This file covers how to work in the repo and gives a high-level overview. It holds no status, progress or next steps; those live in `docs/plan/` and `CHANGELOG.md`.

## Start here
- `docs/decisions.md`: design decisions and open questions. **Read it before designing anything.**
- `docs/plan/index.html`: roadmap overview. `docs/plan/NN-*.md`: per-feature analysis with game facts (class/member names), design, hooks, verification.
- `.decomp/Assembly-CSharp/`: decompiled game source (gitignored, reference only). Regenerate with `pwsh tools/decompile.ps1`. Grep it before assuming how the game works, and cite the class/member when a design depends on it.

## Layout
| Path | Purpose |
|---|---|
| `MercHavoc.Common` | Shared library plugin (`CommonPlugin`, GUID `MaxWasUnavailable.MercHavoc.Common`): `Patching/Patcher` (applies an assembly's patch classes one by one with the caller's `Harmony` instance, returns a failure count), `Requirements/` (startup self-check: `SelfCheck`, `[Feature]`, `[RequiresMember]`, `Features.IsEnabled`, `GameBuild`), `Logging/ILogger` and its BepInEx adapter, `Commands/` (debug command registry: `ICommand`, `CommandRegistry.RegisterAll(assembly)`, `DebugState` values for `dump-state`), `Units/` (`PlayerUnit`, `UnitSide` and the side layers in `UnitSides`), `Items/` (`ItemCopies`: runtime copies of game items, left out of loaded-item lookups, and their projectile templates; `PrefabReferences`: the prefabs the game's components reference), `Gui/` (synthetic IMGUI clicks for the debug channel, `HudPaint`, `HudShapes`, `HudCache` and `GuiGuard` for the mission HUD, `HudCover` for screens over it, `NativeClone`: copies of the game's UI parts; `SpritePixels`: reads a sprite's pixels and makes sprites from pixels; `ScrollListFit`: scroll views laid out with the right bar from their first frame; `OptionsParts`, `OptionsModal` and `ConfirmDialog`: modal screens built from the options panel's parts and the title screen's confirmation panel), `Plugins/` (`InstalledPlugins`: the install's BepInEx plugins and those left out), `Profiling/` (frame statistics, timed methods and the profile pass mark). Patch-free. |
| `MercHavoc.DevTools` | Developer tools plugin (`DevToolsPlugin`, GUID `MaxWasUnavailable.MercHavoc.DevTools`): debug command channel, dumps, screenshots, scene jumps, the profiler (`profile`: times frames and the frame callbacks of the mod and the game). Depends on Common only. |
| `MercHavoc.Allies` | Allies library plugin (`AlliesPlugin`, GUID `MaxWasUnavailable.MercHavoc.Allies`): player vehicles under AI control on either side (`AiVehicles.Spawn` with a `UnitSide`, `AiVehicle` driver with follow/engage/hold orders, `IAiBehaviour` hook, `SideFlip` moving an enemy-side vehicle and its projectiles to the enemy layers), guards that keep them out of the player-scoped static events and mission triggers, and the `ally` and `foe` commands. Depends on Common only. |
| `MercHavoc.Damage` | Per-section damage library plugin (`DamagePlugin`, GUID `MaxWasUnavailable.MercHavoc.Damage`): `SectionDamage.Attach` (weapon sections on a spawned vehicle, restored from `SectionState`), `SectionedVehicle`/`WeaponSection`, events, the explosion hit filter patches, the live section picture of the mission HUD (`SectionHud`, which another plugin can host), chassis pictures tinted by section damage (`SectionPictures`), `Content/sections.json`, `Content/section-pictures.json` (section masks of the chassis pictures) and the section debug commands. Depends on Common only. |
| `MercHavoc.Damage.Core` | netstandard2.1 rules of the Damage library (section map file, arm discovery, section plan and state, hull hit shares, explosion hit filter, player-facing section names); same restrictions as `MercHavoc.Core`, which references it. |
| `MercHavoc.ModMenu` | Mods menu plugin (`ModMenuPlugin`, GUID `MaxWasUnavailable.MercHavoc.ModMenu`): the Mods button of the title screen and the escape menu, its screen (`UI/`), the Unity-free model of mods and settings (`Model/`, unit-tested) and `ModMenuApi` for other mods (`docs/modmenu.md`). Patch-free, depends on Common only and works without the game mode. |
| `MercHavoc.Fixes` | Fixes for issues of the base game (`FixesPlugin`, GUID `MaxWasUnavailable.MercHavoc.Fixes`), each a class and self-check feature of its own: `SubEmitterCollisionFix` (crash while explosions throw debris), `LoadingWaitFix` (a fixed second of waiting on the loading screen). Depends on Common only and works without the game mode. |
| `MercHavoc.Plugin` | Game mode plugin (`MercHavocPlugin`, GUID `MaxWasUnavailable.MercHavoc`): `Patches/`, adapters, UI, and `Content/` data files (`ModContent` items, deployed next to the plugin and read at startup). Depends on Common and the library plugins (Allies, Damage). |
| `MercHavoc.Core` | netstandard2.1 domain model of the game mode. **No Unity, BepInEx, game or logging references** (only Newtonsoft.Json, which the game ships, for content files), so it stays unit-testable; domain code returns results and the plugin layer logs. |
| `MercHavoc.Tests` | net10.0 NUnit + FluentAssertions; references the Core projects, Common, Allies and ModMenu (for their Unity-free code, such as the command registry, the profile pass mark, how a stance changes a vehicle's conduct and the mods menu's model). |
| `build/GameReferences.props` | Game DLL references; `Assembly-CSharp(-firstpass)` are publicized. Add Unity module refs here as needed. |
| `Directory.Build.user.props` | Local `MECHHAVOC_DIR` (gitignored; template in the `.example` file). |

Assembly names are the project names prefixed with `MaxWasUnavailable.` (the game mode's is `MaxWasUnavailable.MercHavoc`). Plugins declare `[BepInDependency(CommonPlugin.Guid)]` and reference Common with `Private="false"`, so Common ships only in its own folder. Each plugin project sets `CopyToBepInEx` and deploys to `<game>\BepInEx\plugins\<AssemblyName>\`.

## Commands
The Justfile wraps the common ones (`just --list`).
```
dotnet build                      # builds all; each plugin deploys to <game>\BepInEx\plugins\<AssemblyName>\ if BepInEx exists
dotnet build -p:DeployToGame=false   # build without touching the game folder
pwsh tools/game.ps1 start|stop|path|send|status -Owner <name>   # deploy + launch in a copy of the game for in-game checks
pwsh tools/game-copies.ps1        # make or refresh the copies (.game/, gitignored)
dotnet test                       # unit tests (Core, Common)
pwsh tools/reference-assemblies.ps1 -OutDir <dir>   # stripped game assemblies for the release workflow's private repository; never commit them here
pwsh tools/decompile.ps1          # refresh .decomp/ (keeps the previous output as .decomp-<stamp> for diffing)
uv run tools/base-drawing/draw.py # redraw the pictures of the outfit's base (MercHavoc.Plugin/Content/base)
just profile [owner]              # play six contracts in a copy and write artifacts/profile/<commit>.md; just release needs it passed
just package [x.y.z]            # clean Release build, artifacts/MercHavoc-<version>.zip with README.txt, layout check; any checkout, changes no tracked file
just release x.y.z [-DryRun]      # tests, version stamps, commit, tag vx.y.z, artifacts/MercHavoc-x.y.z.zip; clean main only; checklist in docs/release.md
```
The version lives only in `Directory.Build.props` (`<Version>`); the newest `release-notes.json` entry must match it.
Debug channel (while the game runs): append command lines to `<game>\BepInEx\config\MercHavoc\commands.txt`; results go to `responses.txt` next to it and the BepInEx log, screenshots to `screenshots\`. `help` lists the commands. A new command is a class implementing `ICommand` in a plugin that calls `CommandRegistry.RegisterAll`. Commands in one batch run in the same frame, so send `screenshot` after a `goto` in a later write. `gui list` / `gui click <label> [n]` press the mod's IMGUI buttons (the squad strip's); `merc tab <map|hub|bay> [<sub-page>]` shows a menu tab, `ui list` / `ui click <label> [n]` press UGUI buttons and toggles, open dropdowns and focus text fields (the game's, the title screen's and the native merc tabs'), `ui type <text>` types into the focused field, `ui slide <index> <value>` moves a slider, `ui deselect` clears the focus as a click on empty space does, `ui scroll` moves a scroll view, `ui tree <path>` dumps a hierarchy, `key <key>` holds a keyboard key through the Input System (by its US-layout position), `mouse <x> <y> [left|right] [frames]` puts the pointer at a part of the screen and holds a button there. `profile <seconds> <label>` times the frames and the mod's and the game's frame callbacks (`profile last` shows the result), `invulnerable [off]` keeps the player's side from health damage.
DevTools suppresses the game's Steam stat increments (config `[Steam] SuppressStats`, default on; `dump-state` shows `steam-stats-suppressed`), keeps the game from connecting to Steam when `[Steam] Offline` is on (default off; `tools/game.ps1` turns it on in the copies; `dump-state` shows `steam-offline`) and keeps the game running while unfocused (`[Session] RunInBackground`, default on; otherwise scene loads stall). Content dumps need a scene: items and vehicles from `MainGameMenu`, enemies from any mission scene.
Paths: `<game>` is `MECHHAVOC_DIR`. Saves and `Player.log` are in `%USERPROFILE%\AppData\LocalLow\MidDevelopment\MechHavoc\`; the BepInEx log is `<game>\BepInEx\LogOutput.log`.

## Way of working
- Every change goes on a branch of its own, named `<type>/<what it does>` (`feat/squad-order-wheel`, `fix/crate-pathing`) with the type `feat`, `fix`, `perf`, `refactor`, `docs`, `test`, `ci` or `chore`. Commit messages have no such prefix. The branch reaches `main` through a pull request that the maintainer approves. Nothing is committed to `main` directly, except the release commit `tools/release.ps1` makes once the maintainer has asked for a release.
- Domain logic goes in Core and is written test-first. The plugin layer stays thin: adapters between game and domain types, patches, UI.
- Keep tests lean: cover the primary success and failure scenarios, share fixtures and builders where they help, and skip edge cases a player can't actually reach.
- The maintainer playtests; unit tests, the debug channel, logs and screenshots cover the rest.
- Build and test with `-p:DeployToGame=false`, and run in-game checks only between `tools/game.ps1 start` and `stop`. The script gives each owner a copy of the game (`.game/` in the main checkout, shared by all worktrees), deploys and launches there, muted and on a hidden desktop (`-Visible` shows it), and touches no other game. `path` prints the copy's folder, which holds its BepInEx log, config and debug channel. The copies share one save folder, so each owner uses outfits of its own.
- Changing the game install (installing or updating BepInEx, editing its config) needs the maintainer's go-ahead. Back up `Saves/` before the mod first runs against a new game build.
- Never write into `Saves/Save1`. Each outfit has its own save root, and without a loaded outfit there is none.
- Terminology must stay distinct from established IP (e.g. BattleTech/MechWarrior: no C-Bills, MRB, etc.)
- Conventions: central package versions (`Directory.Packages.props`), shared build props, LGPL-3.0-or-later, Keep-a-Changelog.

## Harmony / BepInEx practices
- **Plugin lifecycle.** `[BepInPlugin]` with `MyPluginInfo` constants and `[BepInProcess("MechHavoc.exe")]`. A plugin that patches owns its `Harmony` instance and patches once in `Awake` with `Patcher.ApplyPatches(typeof(ThePlugin).Assembly, harmony, logger)`. Never unpatch and put no logic in `OnDestroy`: the game can destroy the BepInEx manager GameObject, and anything tied to it silently stops.
- **Runtime behaviour** (update loops, coroutines, the debug channel) runs on a dedicated mod GameObject with `DontDestroyOnLoad` and `HideFlags.HideAndDontSave`, not on the plugin component.
- **Events before patches.** Subscribe to the game's static events where they exist; patch only when unavoidable.
- **Patch classes** are `static`, target one game type each, and use `[HarmonyPatch(typeof(T), nameof(T.Member))]`. They're applied only through `Patcher` (no `PatchAll`), so each class fails in isolation. A patch class must not be needed for unrelated patch classes to work.
- **Postfix by default.** A skipping prefix (`return false`) only when replacing behaviour, with a comment saying why. Transpilers only as a last resort, and they must verify the IL pattern and leave the method untouched if it doesn't match.
- **Thin patches, outfit-session checks.** MercHavoc's behaviour is the only behaviour: no check falls back to the game's own as an alternative mode. Patches delegate to a service. What needs a loaded outfit checks for one and does nothing without it: `OutfitSession.IsActive` for the slot and save root, `ActiveOutfit.Company` for the company, `ContractRun` for a contract's mission. The title screen has no outfit, so code that runs there too (scene-load handlers, update loops, debug commands) checks; the check sits in the service where it can, and in the patch only where the service has none. Exceptions in a patch propagate into game code: catch, log and fall through to the game's behaviour, except where the game's path would write the vanilla save: those patches fail closed (log and rethrow).
- **Private members** through the publicizer (`__instance._field`), not reflection. `AccessTools` only for what the publicizer can't reach (compiler-generated or generic members).
- **Startup self-check.** `Patcher.ApplyPatches` first runs `SelfCheck` over the plugin assembly and logs one report (game build, requirements per feature, missing members). Requirements are declared on the class that needs them: a patch class's `[HarmonyPatch]` targets are checked automatically, and other game members a class uses (publicized private ones especially) are declared with `[RequiresMember(typeof(T), nameof(T._member))]`. `[Feature("name")]` groups patch classes and the services that depend on them; an unmarked class is its own feature. A feature with a missing requirement is disabled: none of its patch classes are applied, and its services gate on that: a service that uses game members without a patch (event subscriptions, publicized fields) declares them and checks `Features.IsEnabled(typeof(TheService))` before hooking in; `OutfitSession.TryStart` refuses while the save root redirect is not applied.
- **Unity objects:** compare with `== null` (Unity's overloaded null check), never `is null` or `?.`/`??` on `UnityEngine.Object`.
- **Config** via `Config.Bind` (BepInEx config file). **Logging** via Common's `ILogger` (`BepInExLoggerAdapter` over the plugin's `ManualLogSource`), not `Debug.Log`.

## Repository hygiene
Applies to code, docs, comments, commit messages, issues, PRs and release notes.
- **No secrets:** tokens, keys or credentials, not even in examples.
- **No machine-specific details:** no absolute local paths, host names or IPs. Use placeholders (`<game>`, `%USERPROFILE%`, `$(MECHHAVOC_DIR)`); local configuration lives in gitignored files such as `Directory.Build.user.props`.
- **No generated or local artefacts:** logs, save files, crash dumps, scratch files.
- **No game IP:** decompiled code, extracted assets or bulk string dumps. Class/member names and short descriptions in docs are fine.
- **As-is writing:** docs, the changelog and commit messages describe the result as it is, not the reasoning or process behind it (no agents, sessions, spikes-as-history or how something was arrived at). Reasoning goes only in docs, and only where something is complicated enough to need it.
- Review the staged diff against these rules before committing.

## Key game facts (details in docs/plan)
- Persistence: `DocumentSerializer.GetPath()` → `Saves/Save1` (hard-coded); Newtonsoft JSON documents.
- Flow events: `SceneLoadManager.OnMissionSceneLoaded/OnExitMission`, `MissionHandler.OnMissionCompleted`, `PlayerExitHandler.OnMissionFinish/OnMissionFailed`, `PlayerHealthManager.OnPlayerDeath`, `P_VehicleSpawner.OnPlayerSpawned/OnPlayerLoadoutSpawned`, `RewardData.OnReward`.
- Damage: `HitHandler` routes to `UnitComponent` ("Damage 2.0") if present, else to pooled `HealthHandler`. The player currently uses the pooled path.
- Player prefabs read global static input (`PlayerInputController.OnMove/OnShoot`) and aim at the `"Pointer"`-tagged object; `P_MoveController.MoveVector/Target` are public. Enemy detection is layer-based (layer 6 = player side).
- Missions: `MissionHandler` activates only when `MissionsData.SelectedMission` is its serialized `_missionData`, so contracts mutate and restore template `MissionData`.
