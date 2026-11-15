# Decision log

Design decisions for the project. Newest first within each date.

## 2026-11-15

| # | Decision | Notes |
|---|---|---|
| D1 | **Loader: BepInEx 5** (Mono). | Runtime 5.4.23.x; API packages 5.4.21 from nuget.bepinex.dev. |
| D2 | **Mod name: MercHavoc.** Plugin GUID `MaxWasUnavailable.MercHavoc`, LGPL-3.0-or-later. | |
| D3 | **Distinct identity, not a MechWarrior/BattleTech clone.** No C-Bills, MRB, etc. Own currency and terminology. | Currency name still open (see Q1). |
| D4 | **Vanilla game disabled entirely in merc mode:** story/campaign, research tree, and the four vanilla resources (Salvage, Plasteel, Red Mercury, Computronium) are not used. | Vanilla UI building blocks may be reused (strategic map, item cards, tab header, top bar). |
| D5 | **Vanilla save is never touched.** Merc mode uses its own save root. | `DocumentSerializer.GetPath()` hard-codes `Saves/Save1`; redirect it. |
| D6 | **Multiple company save slots.** | |
| D7 | **Player component (location) destruction is a core project**, not a stretch goal. | Player mechs currently use pooled HP; see `plan/03-component-damage.md`. |
| D8 | **Player-unlockable units must be fieldable as AI** (enemies and lancemates). | See `plan/10-lance-ai-and-pilots.md`. |
| D9 | **Mech loss:** totaled = permadeath, with a small recovery chance; otherwise lost. Chassis **salvage pieces** (e.g. 3 of one chassis) build a **stripped** chassis that still needs repair time and must be fitted with weapons/modules. | |
| D10 | **Pilots are in scope if lance AI works properly.** | Gated on the lance AI spike. |
| D11 | **Map repetition is not a concern.** Procedural or randomised map generation is interesting as a research spike. | `plan/06-procedural-maps.md`. |
| D12 | **The maintainer handles playtesting.** The agent covers automated verification (unit tests, debug channel, logs, screenshots). | |
| D13 | **Repo conventions:** Directory.Build.props + user props, central package management, GameReferences.props with publicizer, per-class Harmony patching with failure count, logger abstraction, NUnit + FluentAssertions tests, Keep-a-Changelog. | |

## Open questions

| # | Question |
|---|---|
| Q1 | Currency name and overall terminology (company, contracts, lance…). Pick something that fits MechHavoc's world. |
| Q2 | Employers/factions: who hires the company? Check in-game lore (mission descriptions, localization tables) first. |
| Q3 | How does the player enter merc mode: a separate main-menu entry, or does the mod replace the menu entirely? |
| Q4 | Starting conditions per new company (starting funds, starter units, difficulty presets). |
