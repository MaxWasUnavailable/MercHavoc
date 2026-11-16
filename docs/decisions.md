# Decision log

Design decisions for the project, in the order they were made. The agreed overall design is in [specs/2026-11-15-merchavoc-design.md](specs/2026-11-15-merchavoc-design.md).

## 2026-11-15

| # | Decision | Notes |
|---|---|---|
| D1 | **Loader: BepInEx 5** (Mono). | Runtime 5.4.23.x; API packages 5.4.21 from nuget.bepinex.dev. |
| D2 | **Mod name: MercHavoc.** Plugin GUID `MaxWasUnavailable.MercHavoc`, LGPL-3.0-or-later. | |
| D3 | **Distinct identity, not a MechWarrior/BattleTech clone.** No C-Bills, MRB, etc. Own currency and terminology. | Terminology in D23. |
| D4 | **Vanilla game disabled entirely in merc mode:** story/campaign, research tree, and the four vanilla resources (Salvage, Plasteel, Red Mercury, Computronium) are not used. | Vanilla UI building blocks may be reused (strategic map, item cards, tab header, top bar). |
| D5 | **Vanilla save is never touched.** Merc mode uses its own save root. | `DocumentSerializer.GetPath()` hard-codes `Saves/Save1`; redirect it. |
| D6 | **Multiple company save slots.** | |
| D7 | **Player component (location) destruction is a core project**, not a stretch goal. | Player mechs currently use pooled HP; see `plan/03-component-damage.md`. |
| D8 | **Player-unlockable units must be fieldable as AI** (enemies and lancemates). | See `plan/10-lance-ai-and-pilots.md`. |
| D9 | **Mech loss:** totaled = permadeath, with a small recovery chance; otherwise lost. Chassis **salvage pieces** (e.g. 3 of one chassis) build a **stripped** chassis that still needs repair time and must be fitted with weapons/modules. | |
| D10 | **Pilots are in scope if lance AI works properly.** | Pilots need lancemates. |
| D11 | **Map repetition is not a concern.** Procedural or randomised map generation is interesting as a research spike. | `plan/06-procedural-maps.md`. |
| D12 | **The maintainer handles playtesting.** In-game checks run through the debug command channel, alongside unit tests, logs and screenshots. | |
| D13 | **Repo conventions:** Directory.Build.props + user props, central package management, GameReferences.props with publicizer, per-class Harmony patching with failure count, logger abstraction, NUnit + FluentAssertions tests, Keep-a-Changelog. | |
| D14 | **Setting:** an independent mercenary company on the game's planet, working for the main faction, the opposing faction and several minor factions. Its base is a large eight-legged walker with a launch platform that catapults units into the area of operations. | Employers in D22, base in D24. |
| D15 | **Deployment:** one directly controlled main unit plus AI lancemates, which are the player's own units. Lancemate orders start as follow / engage / hold; later behaviour is partly driven by pilot personality. | |
| D16 | **MVP = attrition company management with per-section damage** (spec §3). Lancemates are part of it. | |
| D17 | **Salvage-built chassis are in the MVP**, from salvage and as contract rewards. | Until player-type enemies exist, loot tables map enemies to pieces of comparable player chassis. |
| D18 | **Progression:** starting scenarios with weak units and gear; growth through money, better units, harder contracts and standing. World events and news affect missions, maps and the market. Mini-campaigns later. | |
| D19 | **Multi-plugin repository:** MercHavoc.Common, .DevTools, .Damage, .Allies, .Missions and the MercHavoc game mode, each its own BepInEx plugin. Libraries depend only on Common. | Missions is built inside the game mode first and extracted once its API settles. |
| D20 | **Merc-mode entry: a separate main-menu entry** with a slot picker; returning to the menu restores vanilla. | |
| D21 | **Alongside the MVP:** lancemates as AI-driven player vehicle prefabs (not enemy-style AI units), and pilotable enemy prefabs. | |
| D22 | **Employers:** Planetary Militia (main), United Earth Empire, HIVE as the opposing side hiring through brokers, the Free Systems Coalition, and the minor factions holdout settlements and hauler convoys. | All enemy unit groups are HIVE; contracts against human factions need enemy-side player-type units or reskinned HIVE units. Until then a HIVE broker's contracts target a HIVE faction too: one HIVE strain hiring against another. |
| D23 | **Terminology:** currency **Scrip**, the company an **outfit**, a job a **contract**, deployed units a **squad**, a multi-contract arc an **operation**. | "Section" stays reserved for per-section damage. |
| D24 | **The base walker is a custom chassis far larger than any fieldable unit**, not a variant of an existing one (e.g. not the Arachne). | |
| D25 | **Merc mode doesn't count toward vanilla Steam stats or achievements.** The game mode suppresses them itself while merc mode is active, independent of DevTools. | |
| D26 | **Starting scenarios are data-defined** (funds, starter units and their loadouts, gear). The first is a down-on-their-luck mercenary band with one shabby small mech and a scout vehicle; further scenarios and difficulty presets come later. | |
| D27 | **The base walker is upgradeable:** more storage, more and better catapults, better engineering bays, better intel. | Planned for P2. Upgrades are where storage limits, squad size, refit and repair speed, and contract information can hook in. |
| D28 | **Per-section damage targets weapon-carrying sections first** (arms, hardpoints): losing one disables its weapons. A unit still dies through the vanilla pooled-HP flow; death by core or section destruction is a possible later difficulty setting. | Locomotion sections come after the arm sections work. |
| D29 | **Weapons on a destroyed section risk loss after the mission**, even when the unit survives: each rolls for survival in the debrief, like the items of a totaled unit (D9). | |
| D30 | **Losing units never ends a run automatically**, even with no unit left and none affordable. Only bankruptcy ends an outfit; the player can also retire (forfeit) it. A retired or bankrupt outfit stays readable but can't be continued. | |
| D31 | **Time runs on a timeline.** Refits and repairs are scheduled jobs with completion dates; a unit in work can't deploy. Time passes through contracts and an explicit wait that stops at the next event (job done, upkeep due). The hub shows the queue. | Engineering-bay upgrades (D27) add parallel or faster jobs. |

## 2026-11-16

| # | Decision | Notes |
|---|---|---|
| D32 | **Merc screens live in the game's own menu tabs**, built from copied game UI: the contract board on the Strategic Map, the outfit (timeline, ledger, market) on the Hub tab and the units on the Unit Bay tab. Only a status bar and the ended-outfit window stay IMGUI. When a game update disables the native tabs, they switch off with a log line and no IMGUI fallback. | Notices go to the refusal line of the tab or popup shown. See `plan/11-ui.md`. |
| D33 | **Post-mission flow: one screen per step.** A mission ends in a facts-only debrief on the game's extraction screen. Returning to base opens a mandatory after-action report over the menu: salvage picks up to the share, optional repairs with the funds and next upkeep in view, and the units chassis pieces assemble; one confirm claims the picks and closes it. Until then nothing else in the menu can be used, and it reopens after a restart. The Hub has no debrief page. | See `plan/04-repair-loss-salvage-assembly.md` and `plan/11-ui.md`. |
| D34 | **A section with its own hitbox absorbs most of a hit:** 90% damages the section and 10% the vehicle's pooled hull health; once the section is destroyed, hits on that side reach the hull in full. The hit that destroys a section doesn't carry its excess into the hull. The shield covers only the pooled hull health, so it never shields a section's part. Sections inside the hull outline keep their share of the hull's hits. | The pass-through share is data in `sections.json` (default and per section). See `plan/03-component-damage.md`. |
| D35 | **One supported game build.** The mod targets the game build listed in the README. Outside it things may break: a game update is handled by updating the mod, not by fallbacks written ahead for it. The startup self-check stays, so a missing member disables its feature with a log line instead of throwing. | |
| D36 | **Elimination in a force contract counts the force's targets**, not the game's score quota. Targets are the units of the force's start spawns unless content says otherwise (`"target"` on a spawn); a spawn that respawns is never a target, so a respawning lance is pressure rather than a quota that grows or never ends. Every elimination objective of the contract completes once every target fielded so far is destroyed, and its HUD counter reads targets destroyed / fielded. A target reinforcement adds to the total when it arrives and doesn't hold the objective open before. Contracts without a force, or whose force has no targets or fields none of its start targets, keep the game's elimination. | A force is fielded as its content asks whatever the mission's quotas. See `plan/05-contracts.md`. |
| D37 | **Variants are named builds of a chassis, defined as content:** one file per chassis in `Content/variants/` (every file is read; several may hold variants of one chassis; a variant id is used once across all files). A variant has an id, a designation and an optional nickname, a loadout, and where it appears: the market, starting scenarios or both (faction use is planned). The market sells it as a unit with its loadout fitted, at the chassis's price plus its items' unless it fixes its own, which must be at least what the market pays for them; a scenario unit may name a variant instead of a chassis and loadout. A unit records the variant it was built as next to its chassis and keeps it through refits. | Content loadouts are checked against the mounts the way the vehicle builder places items (sizes, types, module slots). The mounts are an input to the check, so a variant can bring its own later. See `plan/02-ownership-and-inventory.md` and `plan/09-market.md`. |
| D38 | **Contracts field their own enemy forces**, defined as content in `forces.json`: lances of one faction's unit groups, and forces that spawn copies of them at the start and as reinforcements on mission events (time, objectives, lost units, the approach to the extraction), finite, in endless waves or respawning. A template lists the forces its contracts can field, and a contract fields one of its target faction's. A force that isn't ambient replaces the map's own sector and wave spawning; spawns enter at spawn points out of the player's sight or by drop pod in view. Enemies the map places itself are removed before anything spawns, except the targets of the contract's own objectives; units the map keeps inactive until a scene event activates them stay. | Distances to the player are measured at the player's unit. See `plan/05-contracts.md`. |

## Open questions

| # | Question |
|---|---|
| – | None open. |
