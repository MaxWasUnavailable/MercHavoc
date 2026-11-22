# MercHavoc design

Decisions: [decisions.md](../decisions.md) · Feature analyses: [plan/](../plan/index.html)

This spec is the picture of what MercHavoc is, how it is built, and what the first playable version contains. The per-feature analyses in `docs/plan/` hold the game facts and hook details; where they disagree with this spec on scope or phasing, this spec wins.

## 1. Vision and setting

MercHavoc is a total conversion of MechHavoc (D41) in which the player runs an independent mercenary outfit on the game's planet. The outfit is not part of the Planetary Militia, the player's side in the vanilla game. It takes contracts from whoever pays:

| Employer | Role |
|---|---|
| Planetary Militia | Main employer. The overstretched planetary defence force: outpost relief, escort, sabotage and recon against HIVE. |
| United Earth Empire (UEE) | The offworld power behind the orbital blockade. Well-paid recon, data and prototype retrieval, with strings attached. |
| HIVE | The opposing side: a rogue machine intelligence whose variants (Industrial, Haven) pursue their own goals. Hires through brokers, usually against a rival variant or the Militia. High pay, costly in standing. |
| Free Systems Coalition | Secessionist remnant thought destroyed. Covert raids on Militia and UEE assets; pays in rare chassis pieces. |
| Holdout settlements | Minor: escort, evacuation and relief jobs. Low pay, good standing. |
| Hauler convoys | Minor: convoy escort and recovery jobs. |

The outfit's mobile base is a custom eight-legged walker, far larger than any fieldable chassis, with a launch platform that catapults units into the area of operations. The walker grows with the outfit: upgrades add storage, more and better catapults, better engineering bays and better intel.

The vanilla campaign can't be reached with the mod installed, the research tree and the four vanilla resources don't exist, the vanilla save is never touched, and MercHavoc play doesn't count toward vanilla Steam stats or achievements. Terminology stays distinct from established mech franchises: the currency is **Scrip**, the company an **outfit**, a job a **contract**, a group of deployed units a **squad**, and a multi-contract arc an **operation**.

## 2. Gameplay

### Core loop
1. **Contract board.** Contracts are posted per region of the strategic map. Each has an employer, a target faction, a map, objectives, optional time limits, failure conditions, difficulty, pay and a salvage share.
2. **Preparation.** The player picks a main unit to pilot directly and, once available, AI squadmates. Every unit is an owned instance with its own loadout and damage state. Refitting in the vehicle builder draws from counted stock and takes time.
3. **Deployment.** Units launch from the base walker into the mission: a vanilla map with a contract-tuned enemy mix and objectives.
4. **Mission.** Damage is tracked per section: losing an arm or hardpoint loses its weapons. The unit is totaled through the game's own health and death flow (D28); locomotion damage and core destruction as a difficulty setting come later. Squadmates follow simple orders (follow, engage, hold).
5. **Debrief.** Pay and objective bonuses, salvage picks according to the salvage share, persistent damage, and losses. A totaled unit is gone, with a small chance of recovery as a heavy wreck; its mounted items roll for survival individually. Weapons on a destroyed section roll for survival too, even when the unit came back.
6. **Between contracts.** Repairs and refits cost funds and run as scheduled jobs; a unit in work can't deploy. Time passes through contracts and waiting, which stops at the next event on the hub's timeline (job done, upkeep due). Salvaged chassis pieces assemble into stripped units that need repair and fitting before deployment. The market buys and sells units and gear. The calendar advances; monthly upkeep is due; running out of money ends the company.

### Progression
Progression comes from growth, not research: a company starts from one of several starting scenarios with weak units and equipment and works up to better units, harder contracts and higher standing. Over time, world events and news change mission conditions, map conditions and the market. Later, mini-campaigns offer multi-contract story arcs.

### Squadmates and pilots
Squadmates are the player's own units fighting under AI control alongside the main unit. They start with simple orders; later, behaviour is partly driven by the assigned pilot's personality. Pilots (skills, injuries, experience, wages, personality) build on working squadmates.

### Enemies
All enemy unit groups in the game are HIVE (Industrial and Haven). Contracts against the Militia, the UEE or the Coalition need enemy-side player-type units (MercHavoc.Allies) or reskinned HIVE units.

## 3. Scope

### MVP (first playable version)
| Area | Contents |
|---|---|
| Outfit sessions | The title screen's Continue, New Game and Load Game (continue / retire / delete) are MercHavoc's; the vanilla campaign is unreachable. Multiple company slots on their own save root. |
| Company | Funds, ledger, calendar (travel, missions, repairs and refits take days), monthly upkeep, bankruptcy. Data-defined starting scenarios, starting with a down-on-their-luck band (one shabby small mech and a scout vehicle). |
| Contracts | Generated contracts on vanilla maps; 2–3 objective types the game supports; time limits and failure conditions; difficulty-scaled enemy mix and pay. Employers from the main and opposing factions with flat standing. |
| Units | Owned instances with own loadout and damage; counted stock; refit in the vanilla builder, filtered by stock, taking days. |
| Damage | Per-section damage on the weapon-carrying sections of the piloted unit (MercHavoc.Damage), persisted between missions; destroyed sections disable the weapons they carry. Death stays on the vanilla health flow. |
| Repair and loss | Per-section repair (funds + days); permadeath with a recovery roll; per-item survival rolls for totaled units and for weapons on destroyed sections. |
| Salvage | Loot tables per enemy type; post-mission picks by salvage share; chassis pieces as salvage and contract rewards, assembling into stripped units. |
| Market | One market; buy and sell units and gear; prices derived from item data. |
| UI | IMGUI hub: contracts, unit bay, market, ledger. |

### Unit control alongside the MVP (not blocking it)
- **Squadmates.** The player's units under AI control: a player vehicle prefab with an AI driver and isolated player events, which keeps the player's chassis, loadout and section damage ([10](../plan/10-squad-ai-and-pilots.md)). The game's escort vehicle shows an enemy-style AI unit can fight on the player's side, but it would lose the player's chassis.
- **Pilotable enemy prefabs.** An enemy-type unit driven from player input (movement, weapons, camera, death flow, HUD). Enemy prefabs already use per-section damage. It lets salvaged enemy chassis become player units ([13](../plan/13-pilotable-enemy-chassis.md)).
- **Lore** (D22–D23). In-game factions, regions and vocabulary feed employers, minor factions and terminology.

### After the MVP
Base walker upgrades (storage, catapults, engineering bays, intel), locomotion section damage, core destruction as a difficulty setting, reputation tiers and their effects, regional markets, world events and news, minor factions, squadmates with orders, player-type enemies, pilots and personalities, mini-campaigns, procedural or randomised maps, native (cloned vanilla) UI.

## 4. Architecture

### Plugins
The repository ships several BepInEx plugins. Libraries are usable on their own; the game mode wires them together.

```
MercHavoc.Common  ←  MercHavoc.DevTools
                  ←  MercHavoc.Damage
                  ←  MercHavoc.Allies
                  ←  MercHavoc.Missions
                  ←  MercHavoc (game mode) → depends on all of the above
```

| Plugin | Responsibility |
|---|---|
| MercHavoc.Common | Per-class Harmony patching, startup self-check with per-feature requirements, logging abstraction, config helpers, debug command registry (so plugins register commands without depending on DevTools). Kept small. |
| MercHavoc.DevTools | Debug command channel (runs the commands registered in Common), content dumps, screenshots, scene jumps. |
| MercHavoc.Damage | Per-section damage for player vehicles: section definitions as data, section effects (item loss, mobility), shield pre-layer, bridge to the vanilla death flow, HUD paper doll, events, section state snapshot/restore. |
| MercHavoc.Allies | Units under non-player control on any prefab: spawning with a loadout, allied or hostile side, follow/engage/hold orders, a behaviour hook for personalities. Pilotable enemy prefabs are a separate feature ([13](../plan/13-pilotable-enemy-chassis.md)). |
| MercHavoc.Missions | Runtime mission customisation: enemy mix, objectives, time limits, failure conditions; later map variation. Built inside the game mode first and extracted once its API has settled. |
| MercHavoc | The game mode: company, slots, contracts, economy, repair and loss, salvage, market, calendar, factions, events, pilots, hub UI. |

Libraries don't depend on each other except through Common; e.g. Damage and Allies integrate only in the game mode. A library has its own Core project only when it carries real domain logic (the game mode and Damage do).

### Layers inside a plugin
- **Core** (netstandard2.1, no Unity, BepInEx or game references): domain model and rules, written test-first.
- **Plugin** (BepInEx): adapters between game and domain types, Harmony patches, UI. Thin.

### Key technical approaches
| Concern | Approach | Details |
|---|---|---|
| Save isolation | Prefix `DocumentSerializer.GetPath()` to the loaded outfit's slot root; refused without one | [01](../plan/01-merc-mode-company-saves.md) |
| Vanilla progression off | Everything known, unlock gating bypassed, resource rewards suppressed, research/resource UI hidden | [01](../plan/01-merc-mode-company-saves.md) |
| Unit instances | Swap an instance's loadout in and out of the single global `PlayerLoadoutData`; diff stock around builder sessions | [02](../plan/02-ownership-and-inventory.md) |
| Section damage | Attach the game's own `UnitComponent`/`CoreComponent` system to player vehicles at spawn | [03](../plan/03-component-damage.md) |
| Contracts | Mutate a template `MissionData` before load and restore it after, so the map's `MissionHandler` activates unchanged | [05](../plan/05-contracts.md) |
| Squadmates | AI driver on the player's own vehicle prefab, player events isolated | [10](../plan/10-squad-ai-and-pilots.md) |
| UI | IMGUI first; cloned vanilla UGUI later | [11](../plan/11-ui.md) |

### Data and persistence
- Company state per slot (`Company.json` + slot metadata) with a schema version (other versions are refused) and atomic writes. Vanilla documents keep working inside the slot root.
- Content as data files: section definitions per chassis, loot tables, price table, contract templates, employers and factions, starting scenarios. Balance changes don't need a rebuild.

### Errors and game updates
Every patch class applies in isolation and every feature declares the game members it needs; the startup self-check disables a feature whose requirements are missing and reports it. Patches catch their own exceptions and fall back to vanilla behaviour, except where that would touch the vanilla save: those fail closed. After a game update: re-decompile and diff, read the self-check report, run the scripted smoke test, record the supported build.

### Verification
Domain logic: lean unit tests on primary success and failure paths. In-game: checks drive the game through the DevTools command channel (dumps, scene jumps, mission finish/fail, damage, time advance) and checks logs and screenshots. Feel and balance: maintainer playtests.

## 5. Roadmap
| Phase | Contents | Exit |
|---|---|---|
| P0 Foundation | Plugin split (Common, DevTools), debug channel and dumps, self-check, save root redirect, outfit sessions with vanilla progression off | The game can be driven unattended; an outfit's session leaves the vanilla save untouched. |
| P1 MVP | Company and calendar; unit instances, stock and refit; Damage; contracts with objectives and failure conditions; debrief with repair, loss, salvage and chassis assembly; market; IMGUI hub. Alongside: squadmates, pilotable enemy prefabs, lore. | A multi-month company run where damage, money and losses matter. |
| P2 Depth | Base walker upgrades, reputation tiers, regional markets, world events and news, minor factions, squadmates with orders, player-type enemies; extract Missions | Contracts and the market react to the world and the company's standing. |
| P3 Crew and campaigns | Pilots with skills, injuries, experience and personality-driven behaviour; mini-campaigns | A company's story carries across multi-contract arcs. |
| P4 Native UI | Cloned vanilla panels: tab header, top bar, strategic map, item cards; gamepad navigation | Looks like part of the game. |

## 6. Open questions
None open.
