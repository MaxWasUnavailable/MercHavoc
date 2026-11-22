# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added
- Variants can remove weapon mounts: `{ "mount": n, "removed": true }` under a variant's `mounts`. A removed mount takes nothing, so no loadout, locked item or refit fits a weapon there, and at least one weapon mount must remain. The vehicle builder hides its slot and its weapon groups column, and the Unit Bay, the squad selection's unit cards and the market show the weapon mounts left ("3 of 4"). Four new variants use it, each with the new "Sealed mount" trait (armor +25): the Technical C-4 "One-Gun", the Conqueror HBT S-4 "Blind Side", the Marauder S-4 "Lopsided" and the Badger-PM S-4 "Bracer".
- The Badger-PM S-4 "Bracer": its left arm's mount is removed, leaving a bare arm beside an AMR on the right arm and an MRL4 in the torso, with two Plasteel Plating I, a Reinf. Structure I and the "Sealed mount" and "Reinforced plating" traits (armor +65, top speed -5%); 66,050 Scrip, threat 22, on the market and open to scenarios. The bare arm is a section like any other on the HUD, the squad strip and the chassis pictures. The human factions list the variants with a removed mount: the Militia the Badger-PM S-4 (tier 1, from difficulty 2) and the Conqueror HBT S-4 (tier-4 boss, from 8), the United Earth Empire the Marauder S-4 (tier-4 boss, from 8), the Coalition and the Dune raiders the Technical C-4 (tier 1).
- Scenario picks: a starting scenario's `units` and `gear` take, next to fixed entries, `{ "pick": n, "from": [ ... ], "repeats": false }`, which draws n options when the outfit is founded. A unit option is a variant id or a unit, a gear option an item id or an item with a count; each takes an optional `weight`. Without repeats a pick needs at least n options. Options are checked as fixed entries are, and a unit option needing a mod that isn't installed is left out of its pick. The draw comes from a seed stored in `Company.json` (schema version 15) and logged at founding; the New Game window then shows the outfit's start (funds, units and stock) before it starts, and there is no reroll. A scenario unit of a variant may leave out its name and is named after the variant.
- The "Sight Unseen" starting scenario: 13,000 Scrip, a worn Scout Car P-1, one more worn unit drawn from a Technical B-1, T.U.V. R-1, TT-Boom B-1 or Badger R-3, and three items drawn from nine weapons and modules.
- Budget variants of three cheap chassis, each with a single weapon, no modules and the new "Worn parts" trait (reload speed -15%, repair cost +10%): the TT-Boom B-0 "Rattletrap" (AC-20-HB, Patchwork frame, 8,500 Scrip, threat 3), the T.U.V. R-0 "Plodder" (Rocket Pod, Sluggish drive, 9,500 Scrip, threat 3) and the Scout Car H-0 "Jalopy" (MG7, Patchwork frame, 14,500 Scrip, threat 5). The market sells them below the price of their chassis and weapon. The human factions field them as tier-1 units: the Militia and the Dune raiders all three, the Coalition the TT-Boom and the Scout Car, the United Earth Empire the T.U.V. and the Scout Car. A garrison at difficulty 1 fields about 7 units instead of 5 for the same threat, with slightly fewer weapons in all.
- Two or three variants besides the stock build for every chassis, 61 new in all, each with traits and a loadout of its own for a role: scouts, line units, brawlers, fire support, sensor and command builds. Six carry locked items (an MRL10 welded onto the Uhlan-BL K-3 "Thornbush"'s gun mount, a plasma jet built into the Mathilde E-3 "Furnace"), six an extra or retyped module slot (a fourth armour slot on the Marauder B-3 "Breakwater"), and three rewired weapon mounts (the REX R-3 "Hailstorm" takes light launchers on its portable mounts). The Badger, Buster H-1 and Scout Car get a plain stock build (Badger B-1, Buster H-1B, Scout Car S-1). Two new traits: "Heavy frame" (health +10%, top speed -5%) and "Loose mounts" (recoil +25%). The market sells 91 of the 102 variants at the price of their chassis and items; the rest are for starting scenarios. The human factions list 23 of the new variants, the dearer ones from difficulty 2 to 7; a garrison fields 6 to 8 units at difficulties 1 to 5 and 14 to 21 distinct variants at difficulty 5. A shipped-content test fails a variant that doesn't differ from its chassis's stock build.
- `turrets` on protect objectives: the game's drop-pod turrets (HMG, MG and laser) dropped around the objective's sites at the start as mission fixtures on the player's side, a number or `{ "min", "max" }` from difficulty 1 to 10 for a 300 s hold, scaled by the hold's length, at most 8. They are no items and leave no salvage (D46 amended by D53). Road depot defence drops 2 to 6.
- `artillery` on protect objectives: HIVE Armed Response units on the player's side, placed beyond the turrets at the start and held on their spots as mission fixtures (D53), a number or `{ "min", "max" }` scaled as the turrets, at most 4. They fire on the attackers, the attackers fire on them, and they count for no objective, kill or salvage and show no radar dot. Road depot defence places one from difficulty 4. `merc contract objective <n> protect` takes `artillery=<n>`; `dump-state` shows `protect-artillery`.
- Market filters: under the Chassis, Weapons and Modules filters, a row of filter buttons per property the kind's items differ in, each with "All" first: a chassis's movement type (Mech, Wheeled, Tracked, Hover) and tier (1 to 4, from its pooled health and armor as derived units are tiered), a weapon's type and size, and a module's type and slot cost, named as the game's stat card names them; pressing the selected button again clears it. "Affordable" shows only what the funds cover. The number of entries shown ("11 of 127") sits under the filters, and the view and each kind's filters are kept while the outfit is played. The filter rules are Core's `MarketFilter`.
- Force spawns take `"at": "objectives"` and the orders `guard` and `patrol`, in recipes and hand-written forces (D55). A copy placed at the objectives takes a post 30 to 60 units from the objective spot the fewest copies hold (an objective's targets, or a reach or recover objective's place), on clear ground and 175 units from standing protect sites, and enters on it when the post is 175 units from the player's unit, else at the nearest spawn point. A guard holds its post; a patrol walks a route through a post at each objective spot, stays 8 s at each and keeps its post while an opponent is within 120. `force contest` shows each objective spot's nearest force unit and the units within 80; each objective's completion is logged with them, and `force status` lists the posts.
- Stat cards on hover: every tile of the market, the Unit Bay, the after-action report's salvage and the squad selection shows a card beside it while the pointer is over it. An item's card has the game's stat rows; a chassis piece's has its variant's traits and the stat rows of the chassis it builds; a unit's or a market variant's has its health, armor, shield and top speed as fitted, its loadout and its traits. The squad selection's unit card is the same card. The vehicle builder keeps its own item information panel. `ui hover <label> [n]` and `ui leave` send a control pointer enter and exit; `dump-state` shows `hover-card`.
- `merc contract places` lists the mission scene's player spawn and exit points, the extraction, the sectors' spawn and defend points and the wave areas' spawn points, each with its distance to the protect sites and the player's unit; `merc contract objective <n> protect` takes `turrets=<n>`; `dump-state` shows `protect-turrets`.

### Changed
- What the vehicle builder fits is a pending refit of the active unit until it is confirmed. The builder's Confirm button, above Close, and closing the builder (Close, Escape or Back) with a refit pending open the refit dialogue: each changed mount with what it removes and fits, "Weapon groups: Changed", the refit's cost and days in work, and Confirm (carries the refit out; a refusal shows in the dialogue and the refit stays pending), Cancel (puts the unit's loadout back) and Back (returns to the builder with the changes kept). A chassis card picked with a refit pending opens the dialogue instead of switching. A mission load and leaving the outfit cancel a pending refit, no other unit is swapped in while one is pending, and a mission doesn't launch with one, whatever the refit's days. `merc refit` lists the changes per mount.
- Chassis pieces carry their variant. A destroyed enemy variant leaves pieces of that variant, and a full set of them (as many as its chassis takes) assembles a bare build of it: named after the variant and recorded as built as it, with its changed mounts, traits and locked items, nothing removable fitted, a wreck at `salvage.strippedCondition`. Loot table and contract reward pieces stay pieces of the base chassis and assemble it. Pieces of different variants of a chassis and its plain pieces don't count toward each other. The after-action report (tiles and the line per kind of piece), the Unit Bay's Pieces filter and `merc debrief` name variant pieces by the variant's designation. `Company.json` is version 14 (chassis pieces and debrief salvage with their variant); earlier versions aren't read.
- Chassis pieces no longer assemble on their own. Claimed salvage adds pieces to stock, and a chassis piece tile in the Unit Bay's Pieces filter has "Assemble", enabled with a full set in stock: it uses one set and builds the stripped unit, free and immediately, and the Unit Bay shows the new unit under Units. The after-action report shows each kind of piece in the pool as "<name> <in stock and picked>/<a full set>" and no longer lists assembled units. `merc pieces [assemble <chassis-guid>/[<variant>]]` lists the chassis pieces and assembles a unit.
- A starting scenario's stock can't name JSON-modded items. `merc scenarios` lists each pick with its options and weights; `merc new` takes `scenario=<id>`, founds as the New Game window does and reports what the picks drew.
- `dump-state` shows `outfit-session` (the loaded slot, or `none`) in place of `merc-mode`, and the startup self-check lists the save root redirect and the session flow under the feature "Outfit sessions".
- Squadmates on Follow keep a rough formation around the leader instead of bunching up behind it: each holds its own slot on an arc behind the leader's heading, spread one follow distance apart, and keeps it for the mission. Where walls leave no room at a slot, the squadmate keeps station in a column behind the leader. While the leader stands still and no opponent is near, squadmates roam between reachable points near their slots, apart from each other; they close up to their slots when the leader moves off, and engage and hold as before. Tanks and wheeled vehicles roam to points ahead of them. `AiTuning.RoamRadius` (8) sets how far a vehicle roams; the `ally` status line shows each vehicle's slot, roam offset and goal. Enemy-side vehicles follow their goals as before.
- Damage colours follow the condition in steps: green from 85%, yellow from 65%, amber from 40%, orange from 20%, red below, and grey for a destroyed part. One rule (`DamageShades`) colours the chassis pictures and the schematic doll, the hull and section percentages on the HUD, the squad strip, the Unit Bay and the after-action report, the condition badge of unit tiles in the Unit Bay and the squad selection, and the Condition row of the Unit Bay's detail and the squad selection's unit card, which showed low condition in the game's negative colour. A unit at 55% reads amber instead of green.
- In-game text is terse: buttons, headers and row names are title case ("Found Outfit", "Wait Until Next Event", "Open Vehicle Builder"); disabled controls, empty lists and status lines lose their explaining sentences ("Short 3,500 Scrip: bankrupt on Day 31 (month 2)" replaces the bankruptcy warnings, a wreck's state reads "Wreck", unit fates read "returned", "recovered as a wreck" and "lost"); refusals keep only the reason ("Engineering bay busy (2 jobs)."); briefings no longer restate the objectives and terms the contract details list; trait descriptions and the Sight Unseen blurb no longer explain their effects.

### Fixed
- The vehicle builder's top speed includes the unit's speed traits, as the spawned unit and the hover cards' Top Speed have it; the weight modifier beside it stays the change the loadout's weight makes.
- Garrisons contest their contract's objectives: the garrison recipe's first start spawn guards posts at the objectives and its second patrols between them, instead of both holding the sectors' defend points, which on large maps could lie far from the objectives.
- Distances to HIVE units are measured where the unit is, not where its core object stayed (`EnemyUnit.Position`): `merc-mission kill` picks the nearest units and `merc-mission enemies` lists them where they are.
- The Militia fields the Uhlan A-3 "Sandpiper" and the L1A1 R-3 "Drumroll" again: both are offered only to starting scenarios, so the market doesn't price them and contract boards left them out of the Militia's catalogue. Their catalogue entries set their threat (39 and 66). A shipped-content test fails a faction entry whose variant the market doesn't sell and that sets no threat.
- Defence contracts can be held. In a contract with a required protect objective the squad drops beside the sites instead of at the map's spawn point, and the contract's force spawns at spawn points 175 units or more from the standing sites (a defending squad also with its sector's defend points), so the attackers no longer start next to the depots. Drop pods that content sends near a place still land near it.
- Briefings agree with plural faction names: "Holdout settlements want a score settled", "Dune raiders send a squad". A faction file's `"plural": true` marks a name that reads as a plural (the Hauler convoys, the Holdout settlements and the Dune raiders), and a briefing line writes a verb or pronoun agreeing with a faction as a form, `{target:has|have}` or `{employer:its|their}`. A shipped-content test fails a line that follows a plural faction name with a singular verb.
- `force status` shows the distance of hunting and assaulting vehicle forces from the player's unit or the nearest protect site instead of NaN.

## [0.5.2] - 2026-11-17

### Added
- `pathing graphs | agents | vehicles | obstacles` shows the scene's A* graphs, the graph mask and radius of the units that path on them, the AI vehicles' hull sizes, and the colliders on the graphs' obstacle layers; `ally teleport <index> <dx> <dy> exact` moves a vehicle to the exact spot.

### Fixed
- A stat card row whose name or value wraps grows to fit it, with the name level with the value's first line: in the contract details (Employer, At stake, objectives), the Unit Bay, the Hub pages and the squad selection's unit card. The contract details' rows ran their wrapped line under the next row, and the game's whole-row growth left the name centred below the value's first line. Single-line rows are unchanged.
- A scroll list keeps its content clear of its vertical scroll bar: while the bar shows, rows, headers and text stop a gap short of it instead of running under it. This covers the Unit Bay's detail column and the scroll lists of the Hub, the squad selection, the after-action report and the mission end screen.
- A page showing an item's stat card (the Unit Bay, the Market) is laid out only when it changes instead of every frame.
- AI vehicles (squadmates and enemy-side vehicles) no longer get stuck on walls, doorways and corners. They path on the grid whose clearance fits their size, as the game's units do, instead of the finest grid, whose paths run along walls. They steer at the furthest waypoint in clear reach, don't drive straight at a destination behind a wall, head for the leader itself when their follow point is out of its sight, and back off and path again after 2 seconds without progress.

## [0.5.1] - 2026-11-17

### Added
- The squad order keys are listed in the game's key rebinding page (Options, Key bindings) under "Squad orders" (Follow, Engage, Hold, Address next squadmate), copied from the game's rows: they rebind and reset as the game's keys do, and the page scrolls. Rebinding a squad key to a game action's key, or a game action to a squad key, asks the game's duplicate question. The overrides are saved to `BepInEx/config/MercHavoc/squad-keys.json`, never to the game's saved bindings.
- `key <key> [frames]` holds a keyboard key through the Input System, by its position on a US layout.
- `vehicleDamage` in faction files: the factor on the damage a faction's variant units deal, 0.14 when left out. The Planetary Militia and the Free Systems Coalition deal 0.14, the United Earth Empire 0.15 and the Dune raiders 0.12, so a lone Badger G-2 foe takes about 50 seconds to destroy a stock Badger instead of 6 to 7. HIVE units are unchanged.
- `AiVehicle.ScaleDamage` scales the damage an enemy-side AI vehicle deals through its own weapons and projectile templates, plasma dissipation included; `EnemyVehicles.Spawn` takes the factor.
- `merc-mission foe` takes a faction or `x<factor>` for the foe's damage; `ally` and `foe` take `explode <damage> [radius] [index]`, which reports the health an explosion took and the pooled hit handlers it overlapped.

### Changed
- The squad order keys are Input System actions bound to physical keys (defaults at the Z, X, C and V positions of a US layout), so they follow the keyboard layout as the game's controls do: on AZERTY Follow is W and no longer the forward key. The squad strip shows each key by the active layout's name.

### Removed
- The `[Squad] FollowKey`, `EngageKey`, `HoldKey` and `AddressNextKey` config entries.

## [0.5.0] - 2026-11-17

### Added
- A squad selection screen between accepting a contract and its mission. Accepting a contract from the Strategic Map popup or with `merc contract accept` opens it; Deploy accepts the contract and loads its mission with exactly the chosen main unit and squadmates, and Cancel, Escape or Back leave the contract on the board. The slots are one for the main unit plus the contract's `maxSquadmates`, within the outfit's squad limit of 4. The roster shows every unit as a Unit Bay tile with movement filters (Mech, Wheeled, Tracked, Hover, as the vehicle builder groups chassis) and sorting by number, name, condition or threat; a unit in work or a wreck is faded with its reason and can't be chosen, and units already in a slot are marked. Clicking a unit fills the first empty slot, dragging it onto a slot places it there (swapping with its own slot), dragging a slot onto another swaps them, and clicking a filled slot empties it. Hovering a unit shows a card with its condition, state, threat, health, armor, shield and top speed as fitted (traits included), loadout and traits. The screen starts from the last deployed squad, minus units that can't deploy now. Deploy checks the slots and the active loadout before anything changes, and is refused while the vehicle builder holds a pending refit.
- `merc deploy` lists, fills, empties, drags, filters, sorts, hovers, confirms or cancels the squad selection.
- `section-masks check` reports for every loaded vehicle whether each picture is shown tinted or as the doll.

### Changed
- The squad document (`Squad.json`, schema version 3) holds the last deployed squad, main unit included, and only seeds the next selection; one that can't be read starts the selection empty and is replaced on the next deployment.
- The main unit comes from the deployed squad: it is swapped into the active loadout at deploy time and is the one the mission, the debrief and the squad strip use. The vehicle builder fits the unit it was opened on.
- A template's `maxSquadmates` only has to be at least 0; the outfit's squad limit caps the slots.
- Selling the unit in the active loadout is allowed; another unit is swapped in.

### Removed
- The selected unit: `Company.SelectedUnit` and its saved field (`Company.json` schema version 13; outfits saved before can't be loaded), the Unit Bay's Select button, its squad section and its Add to squad and Remove from squad buttons, `merc units select` and the `merc squad add|remove|clear` commands. `merc squad` shows the deployed or last deployed squad and keeps `order`.

### Fixed
- A unit whose chassis has no weapon mounts (the TT-Boom) showed no picture in the mission HUD's squad strip as a squadmate, and no strip at all as the main unit. Its card now shows the chassis drawing tinted by the hull's condition. A fully transparent picture shows the schematic doll instead of nothing.

## [0.4.2] - 2026-11-17

### Added
- Unit numbers in the Unit Bay's tiles, unit header and squad list are shaded to half the text's opacity, so the names stand out.
- A unit in work shows the Unit Bay's cogwheel and its remaining days ("2 days") on its tile in the Unit Bay list, and nothing once it is ready. The count follows the outfit's calendar while the tab is open.

### Removed
- The escape menu's "Report a Problem" and "Feedback Form" buttons are hidden wherever the mod is loaded, so reports from a modded game don't reach the game's developer.

### Fixed
- The Unit Bay opens in well under a tenth of a second instead of a couple of seconds. The native tab widgets are copied from prepared, already stripped copies of the game's templates instead of being stripped again for every widget, the loaded-item lookup and the support-item test are kept until a scene change, the installed mods change or an item is destroyed, and the mod check no longer searches every loaded object once a second.

## [0.4.1] - 2026-11-17

### Changed
- A contract's start force is fielded once the main unit is out of its drop pod, so a force that spawns close to the landing, as in the Arena, can't shoot at the unit while its input is held.

### Added
- The `duel` mission type: a contract in the Arena at Militia HQ against one squad of the target faction, as large as the player's own (1v1, 2v2 or 4v4: the Arena duel, Arena pairs and Arena skirmish templates, `maxSquadmates` 0, 1 and 3). The squad is generated by the `duel-1`, `duel-2` or `duel-4` recipe from the target's catalogue, hunts the player, has no reinforcements, and replaces the map's own spawning and enemies; the contract is completed by eliminating it. HIVE factions and the human factions can be targets; a target whose catalogue can't field a duel's size isn't offered for its template. The board, details, popup, `merc contract list` and briefings (`"type": "duel"`, with duel task and intel lines) show the type.
- A recipe in `force-recipes.json` can set `startUnits`, the exact number of units its start fields in place of the guardrails' `minStartUnits`; such a recipe isn't ambient and has no reinforcements, and a template that names it must set `maxSquadmates` to one less. A template of type `duel` needs a recipe or forces.

## [0.4.0] - 2026-11-17

### Added
- Contract forces keep at most `maxLiving` of their units alive at once (30, in the `guardrails` of `force-recipes.json`). A reinforcement wave or respawn that would pass it waits until enough of the force is destroyed, which bounds endless-waves contracts; while one waits the area counts as unsafe. `force status` shows the held spawns and the living count.
- JSON-modded vehicles (Workshop or local) are left out of everything the mod picks by itself: the market, the faction catalogues and generated forces, loot and the contract reward, and starting scenarios. Content opts in by naming a mod item in `"requires": ["mod:<id>"]` on a variant, scenario unit, catalogue unit or loot entry; an entry whose mod isn't installed is skipped with one info line, and a mod item named without `requires` is an error. A market variant that requires a mod also puts that chassis on the market. A starting scenario with a fixed unit that needs a missing mod isn't offered, and a faction whose catalogue can no longer fill a template's recipes isn't a target for it. What was worked out from the installed mods is rebuilt when they change.
- Human factions as contract targets. A faction file's catalogue can list variants (`"variant": "<id>"` instead of `"group"`), which its forces field as player-catalogue vehicles under enemy AI with the variant's loadout and traits (on their own copy of the chassis data, speed traits included); `drawsModdedUnits` adds the stock variants of `[Content] UseModdedUnits`. The Planetary Militia, the United Earth Empire and the Free Systems Coalition field variants, the Militia and the UEE hire the outfit against the Coalition and the Coalition against both, and the new Dune raiders, a faction that never hires the outfit, are the target of every employer but the HIVE broker; the Mill cleanup, Road depot defence, Flight recorder recovery, Factory salvage run and Depot demolition templates can target them. A variant unit's threat is computed from its market price, one point per 3000 Scrip as for derived modded units, unless the catalogue sets one; variant units that can't be spawned are left out before a board is posted, and a target that then can't field a template isn't offered for it. Their forces are generated from the recipes like HIVE forces, replace the map's own spawning (no ambient recipe, no contract without a force, and no fallback to the map's own enemies when the mission can't field them), count for targets, elimination, respawns, the living-unit cap, kills and salvage, and hold their ground or hunt as their orders say. Briefings have lines for human targets. `dump-state` shows the enemy variants' traits as `enemy-traits`, and `force check` checks catalogue variants.
- Modded chassis that no variant file covers get derived content: a tier from pooled health and armor, roles from how they move and what they mount, a threat from their price and a generated stock variant filled with the cheapest fitting vanilla items. The config setting `[Content] UseModdedUnits` (default off) puts the stock variants and their chassis on the market and exposes the entries to faction catalogues; variants of a content file that cover a chassis replace its stock variant. `merc modded` lists the derived entries.

### Fixed
- The item lookups no longer return the Mods panel's preview copies of modded vehicles.
- A contract force counts a refused map wave once per request, not on every physics step, so `force status` no longer reports tens of thousands of refused waves.

### Removed
- Support items (artillery and rocket barrages, drop-pod turrets, drones) are out of merc mode. Units, variants and starting scenarios have no support slots (the `supports` field of the variant and scenario files is gone, and so is the `RearmSpeed` vehicle modifier of traits, which only acted on supports), the vehicle builder hides its Support Slots panel and leaves the items out of its lists, the market doesn't trade them, and loot tables, contract rewards and enemy wrecks yield none. The company document has a new schema version; documents of earlier versions are refused. The game's support data is untouched.
- Older outfit saves don't load. Each save document (company, contracts, squad, slot metadata) reads exactly its current schema version and refuses any other, and a slot saved by another version shows "Saved by another version of MercHavoc". The company and contracts documents have new schema versions; fields that older documents could leave out are now required.

### Changed
- The player-side AI units are called squadmates and their group the squad; enemy force content calls its groups of units squads (`squads`/`squad` in `forces.json`, `squadmateLost` trigger). The squad document and the contracts document have new schema versions; documents of earlier versions are refused.

## [0.3.0] - 2026-11-17

### Added

- `just package [version]` (`tools/package.ps1`) builds Release from clean into `artifacts/MercHavoc-<version>.zip` on any checkout, with a root `README.txt` for the recipient (the text is `tools/package-readme.txt`, filled from the Compatibility paragraph of `README.md`) and a layout check; `just release` packages through it.

- Contracts can add objectives of their own to a mission (`kind` in `contracts.json`): survive, holding out for a time with a countdown on the HUD, and reach, bringing the unit to a marked place on the map. They show on the mission HUD and tac map, complete or fail the mission and count as bonus objectives like the game's own.
- MercHavoc.Allies fields player vehicles under AI control on the enemy side as well: an enemy-side vehicle and its projectiles are moved to the enemy layers, it fights the player and the squad, and it stays out of the player's events, death flow and mission triggers. The library's API is named for both sides (`AiVehicles.Spawn(loadout, position, side, leader, name, behaviour)`, `AiVehicle`, `AiOrder`, `IAiBehaviour`), and the `foe` debug command spawns and inspects enemy-side vehicles.
- Destroy objectives (`"kind": "destroy"`) count the units of the contract's force tagged for them (`"tag"` on a spawn in `forces.json`), or its targets, with the hunted unit marked on the tac map, radar and HUD; the Foreman hit contract at Dune Compound sends the outfit after a HIVE foreman.
- Convoy and escort force orders (`"order": "convoy"` / `"escort"` in `forces.json`, with a `"speed"` factor): the convoy drives a route across the map (the map's escort path where it has one, else between two spawn points away from the player) and fires on what it sees on the way; a convoy unit that reaches the route's end escapes and fails the destroy objective counting it. Escorts keep station around the convoy's lead and hunt the player once the convoy is gone. The Convoy intercept contract at Dune Gateway sends the outfit after a HIVE crawler convoy and its heavy escorts.
- Debug command `force escape` lets the running contract's convoy escape as if it reached its route's end; `force status` shows the convoy's route and progress.
- Contract templates can cap the squadmates that deploy beside the main unit (`maxSquadmates`); the contract details show the cap.
- Debug command `merc contract template <n> <id>` replaces a board contract with one from the given template.
- Recover objectives (`"kind": "recover"` in `contracts.json`): pick up cargo at a marked place with the interact key, then deliver it, by default to the extraction; the HUD switches from the pick-up label to the delivery label once the cargo is aboard. The debug command `merc-mission interact` presses the interact key.
- Enemy-side player vehicles count as enemies in the game mode as HIVE units do: they keep the area from being safe for the escape menu's Exit, show on the radar until destroyed, appear in the kill feed and the debrief's enemies destroyed, score for the game's elimination objectives and can be the contract force's targets; their wrecks' lights and radar dots go off. The debug command `merc-mission foe <variant>` spawns a variant on the enemy side, and `merc-mission enemies`, `kill` and `force kill` include enemy vehicles.
- The debug command `screen [<width> <height>]` shows the resolution or changes it for the session.
- Variants can change their chassis's mounts (a weapon mount's sizes, types and modifiers; a module mount's type and slot count) and lock items on their mounts. A locked item can't be removed, replaced or moved in the vehicle builder, never risks loss with a destroyed section (repairs restore it for `lockedItemShare` of its price, in `economy.json`), and is sold with its unit (for nothing while its section is destroyed). Units keep the mounts and locked items they were built with in the save. New starter variant: Buster H-1X "Needle", with a locked railgun.
- Protect objectives (`"kind": "protect"` in `contracts.json`): the contract builds depots with health on the map, or puts the installations of one of the mission's objectives on the player's side, and enemies attack them. Losing too many of them (`lose`: any, all or a number) fails the objective; it completes after `until` seconds, once the area is cleared (`"until": "cleared"`), or, as a bonus objective without either, when the mission is completed with its sites standing.
- Force order `assault` in `forces.json`: the enemies go for the nearest standing site of the contract's protect objectives, and close on the player's unit when none stands.
- Variant traits: named differences of a variant from its stock chassis, for better or worse, defined in `traits.json` and listed by id in the variant files (`traits`). A trait's effects come from a fixed set of kinds: a chassis stat (health, armor, shield or their regeneration), the game's vehicle modifiers (reload speed, rearm speed, radar range) and mount modifiers (reload speed, recoil), top speed, repair cost, upkeep, and the share of a hit on a weapon section that reaches the hull. A variant naming an unknown trait fails its check and isn't offered. The Unit Bay and the market list a unit's or variant's traits with their effects, and units keep their traits in the save (`Company.json` schema 10; schema 9 isn't read). The starter variants and several market variants have traits; the repair cost and upkeep percentages are placeholders until the economy is balanced.
- A stock variant for every chassis the game ships that had none, 30 in all, each sold on the market and open to starting scenarios, so the variants need no vehicle mods. The debug command `merc variants` checks the shipped variants and starting scenarios against the game's own items alone and lists the vanilla chassis without a variant.
- A destroyed enemy vehicle leaves its wreck in the salvage pool of a completed contract: pieces of its chassis (`wreckPieces` in `debrief.json`) and each item it was fitted with that survives the item survival chance, except the weapons on its destroyed sections. A wreck that can't be read leaves nothing, and enemy vehicles never take a loot table, whatever their name.
- The vehicle builder names the unit being fitted after the chassis name: its number and name, and for a unit built as a variant its designation and nickname.
- Contracts generate their enemy force from the target faction's unit catalogue: a garrison with reinforcements, an ambush at the extraction, or, rarer and better paid, endless waves, sized by difficulty and fixed when the contract is posted (`force-recipes.json`, a mission `type` or `recipe` on templates). Generated forces stay within a threat budget, a tier ceiling and limits on squads and units. HIVE Industrial and HIVE Haven have catalogues; `merc contract list` and the log name each contract's force kind and size, and `force check` lists a scene's missing catalogue groups.
- Contract mission types: strike, installations, assassination, convoy, recovery, defence and escort (`type`, required on every template in `contracts.json`). The contract board shows a contract's type on its row and in its details, briefings match it with `when.type`, and it picks the default force: defence contracts face waves that assault the protected sites (`assault` is a recipe order), and convoy contracts field their hand-written convoy. New contracts: Road depot defence at Sandy Road, holding three depots for five minutes, and Flight recorder recovery at Lost Field, carrying a downed courier's recorder to the extraction.

### Changed

- The mission HUD in merc mode docks to the screen edges without panels: a squad strip at the bottom left shows the player's unit and each squadmate on its chassis drawing, turned to face up and tinted live by the state of each section and the hull (the schematic doll for a drawing that can't be tinted), with the player's hull and section percentages, each lancemate's order, hull and armor, the "All" toggle and the order buttons; pressing a lancemate's card addresses orders to it. The contract line is a tab hanging from the top edge with the time left, amber under two minutes and flashing red under thirty seconds. Outside merc mode the Damage plugin shows the player's picture and readout in the bottom-left corner in place of the boxes.
- MercHavoc is a total conversion: the title screen's Continue (the most recently played outfit), New Game (a starting scenario and the outfit's name) and Load Game (continue, retire or delete an outfit) are MercHavoc's, and the vanilla campaign can't be reached. Options and Exit stay the game's.
- Without a loaded outfit the game has no save folder: any read, write or delete of its save is refused and logged, so the vanilla save is never used.
- `merc continue` without a slot continues the most recently played outfit.
- Factions are defined one per file in `factions/`, employers and targets alike, with relations toward each other: an employer offers contracts against the factions it is hostile to. `contracts.json` no longer lists factions or employers. A template isn't offered against a faction whose catalogue can't field its force.
- In every contract, the enemy units the map places itself (active at load, or in the contract mission's own objects) are removed as the mission loads, before anything spawns, so units of another faction than the contract's target appear only as objective targets; the targets of the contract's objectives stay, with a warning in the log for each one of another faction. `merc-mission enemies` lists the enemy units alive with their position as force, objective target, left or from a map spawner.
- The merc-mode status bar is part of the game menu's header, in the game's font, beside the tab toggles: the outfit, the date, the funds, the next upkeep with a countdown and the next job when it comes first, each a value over a caption. The funds are green when they cover the next two upkeeps, orange when they cover only the next and red when they don't (the upkeep turns red with them), and a countdown of three days or less is orange. The fields shrink or drop the job and outfit name rather than run into the toggles. `dump-state` shows `status-bar` with each field's value, caption and tones.
- Merc mode has no "Title screen" button in the game menu: the escape menu in the base shows "Exit to Title", which saves the outfit and returns to the title screen, and its Quit Game saves the outfit before the game closes. The ended-outfit window keeps its own "Title screen" button.
- A destroy objective fails, with an error and the count it had, when the contract's force stops being fielded after an error, as a protect objective until cleared does; a required one fails the mission.

### Removed

- The title screen's separate "Mercenaries" entry and its outfit picker, the vanilla game menu's "Title screen" button, the `merc picker` debug command and the `[Development] ForceMercModeSlot` config entry.

### Fixed

- The merc-mode status bar shows beside the tab toggles in a session started from the title screen; its fields no longer stay laid out for the size the bar had before the header's first layout.
- The Unit Bay no longer shows through the vehicle builder: while the builder is open, the tab shows only its dark window behind it.

## [0.2.0] - 2026-11-16

### Added

- Enemy forces of a contract can enter by drop pod (`"entry": "pod"` in `forces.json`): the pod comes down in view near the player, an objective or the extraction and the enemies come out as it opens; the garrison force's heavy unit drops in next to the player once a required objective is done.
- A contract's mission logs a warning for each enemy unit placed on the map rather than spawned for the contract or targeted by its objectives; the debug command `merc-mission enemies` lists the enemy units alive by origin.
- Unit variants: named, ready-fitted builds of a chassis, defined per chassis in `variants/`, with starter variants of the Badger, Scout Car and Buster H-1. The market's Chassis page lists them after their chassis with their loadout and price, starting scenarios can name them (Scraping By's units are variants), and the Unit Bay shows a unit's variant.
- Loadouts in scenarios and variants are checked against the chassis's mounts the way the vehicle builder places items.

### Fixed

- A newly founded or loaded outfit no longer shows the squad report of the previous outfit's last mission.
- Contract forces measure from where the player's unit is rather than where it spawned: enemies placed near the player, drop pods, hunting enemies, the spawn distance and the distance to the extraction follow the unit as it moves.

## [0.1.0] - 2026-11-16

### Added

- Mercenary-company game mode with its own save slots; the regular MechHavoc save is never touched.
- "Mercenaries" entry on the title screen to found, continue, retire or delete outfits, and a "Title screen" button in the game menu to switch between outfits and the regular game without restarting.
- Data-defined starting scenarios, beginning with "Scraping By".
- Vanilla progression is switched off in merc mode: every item is available, and missions award no vanilla resources.
- Merc-mode play does not count toward Steam stats or achievements.
- Outfit company with a calendar, a Scrip ledger, monthly upkeep and bankruptcy, saved after every completed action.
- A status bar over the game menu's header shows the outfit's date, Scrip and next event; notices such as a refused refit or mission launch show on the menu tab or contract list in view.
- Owned unit instances with their own loadouts, and counted stock for unfitted items.
- Market for buying and selling units and gear, with prices derived from the game's item data.
- Timeline: refits and repairs are jobs that take days, and time passing completes jobs and charges upkeep.
- "Wait until next event" asks for confirmation before a wait that runs into an upkeep the funds don't cover.
- Contracts with employers, target factions, objectives, bonus objectives, time limits, pay and standing; missions run only as contracts.
- Debrief after each contract with pay, unit fates and destroyed enemies.
- Permadeath for totaled units, with a chance to recover wrecks, item survival rolls and chassis assembled from salvaged pieces.
- Repairs for damaged weapon sections and hulls, with Scrip and time costs.
- Per-section weapon damage for player vehicles: an arm absorbs 90% of a hit on it and passes 10% to the hull (share set in `sections.json`), destroyed sections take their weapons offline, with a paper doll on the mission HUD. Hull condition carries over between missions.
- Unit tiles, unit details, debrief rows and the after-action report show section damage on the chassis picture, each section coloured by its state, with the section conditions and lost weapons beside the larger picture.
- MercHavoc.Allies plugin: AI-controlled allied units.
- Squadmates: up to three of the outfit's units deploy with the player and take follow, engage and hold orders from a mission HUD panel.
- The squad enters a contract's mission by drop pod: each unit lands at its spawn point in one of the game's support pods and takes orders once the pod opens.
- Menu branding with the MercHavoc title, a burning logo stamp and the mod version.
- The mod's menus and panels use the game's pixel font.
- In merc mode the game menu's tabs read Strategic Map, Hub and Unit Bay; the Hub and Unit Bay tabs replace the tech tree and engineering list with merc screens built from a widget kit copied from the game's own UI parts.
- The Unit Bay tab shows the outfit's units, stock and chassis pieces as item tiles; a unit's details show its condition, state, damaged sections, loadout, repair quote, squad and chassis stats, with buttons to select it, open the vehicle builder, repair it and add it to or remove it from the squad.
- The Hub tab holds the outfit's Timeline, Ledger (with standing per employer and recently settled contracts) and Market as sub-tabs in the game's own look.
- Returning to base after a contract opens an after-action report over the menu that must be confirmed before anything else: salvage picks up to the share, optional repairs with the funds and next upkeep in view, and the units the picked chassis pieces assemble.
- The Strategic Map is the contract board: regions show their contract count, maps with contracts get pins, and a region's list shows each contract's terms in the game's mission panel with an Accept button.
- Contracts come with a briefing from data-defined lines (`briefings.json`) matched to their employer, target, map, objectives and difficulty, shown on the contract board in place of the vanilla mission story.
- A contract's mission ends on the game's end screen with its debrief: outcome, objectives, pay, bonus and standing, each deployed unit's fate, damage and lost items, and the enemies destroyed, with one Return to Base button and the mission HUD hidden. The escape menu's Exit ends on the same screen and abandons the contract, saying why, unless every objective, bonus ones included, is done and the area is safe: the contract's own enemy force can bring in no more enemies and no enemy remains. A contract without such a force is completed only at the extraction.
- Release notes for each version, opened by clicking the MercHavoc version in the menus.
- Shared MercHavoc.Common plugin with per-feature Harmony patching and a startup self-check that disables only the features whose game members are missing.
- MercHavoc.DevTools plugin: a debug command channel (`help`, `dump-state`, `screenshot`, `goto`, `ui`, `gui`, and `merc` commands for driving every merc-mode feature), content dumps, Steam stat suppression and background running.
- Unit-test project for the domain model, and tooling for decompiling the game, launching it for in-game checks and cutting releases with a player package.

[Unreleased]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.5.2...HEAD
[0.5.2]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.5.1...v0.5.2
[0.5.1]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.5.0...v0.5.1
[0.5.0]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.4.2...v0.5.0
[0.4.2]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.4.1...v0.4.2
[0.4.1]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.4.0...v0.4.1
[0.4.0]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/MaxWasUnavailable/MercHavoc/releases/tag/v0.1.0
