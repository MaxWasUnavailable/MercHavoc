# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.13.0] - 2027-01-02

### Changed
- Installed vehicle mods are on the market and in the forces of some factions by default. The setting is now `ModdedUnits` (was `UseModdedUnits`, off by default).

### Fixed
- Vehicle mods show their own drawing on the mission HUD and in the after-action report, instead of a plain block.

## [0.12.3] - 2027-01-01

### Removed
- The Wrecking Machine contract.

## [0.12.2] - 2026-12-30

### Changed
- Radio lines fit the kind of contract, and there are about twice as many.

### Fixed
- On defences, pods land on another side than the attackers before them, and attackers no longer avoid the side you are on.

## [0.12.1] - 2026-12-30

### Changed
- Squadmates answer orders under their pilot's callsign.
- Unit cards list reload speed, radar range and the like under Properties.

### Fixed
- Mission notices no longer cover the order wheel.
- Units no longer get stuck beside the crates a defence protects: only the crate itself is in the way, and squadmates, allies and enemies drive round it.

## [0.12.0] - 2026-12-29

### Added
- The Strategic Map shows who holds each sector and which are contested. A front moves once a week, and with the contracts you complete there.
- Five more sectors on the map: Foundry Belt, Far Shore, Copper Flats, Grand Harbour and White Shelf.
- Contracts are listed beside the map, sorted by pay, difficulty or distance, and each has a pin where it takes place.
- News beside the map reports what happens at the fronts.
- Contracts in contested sectors pay more.
- Hand-made maps can have water: units can't cross it, but shots can.
- A new map in the Open Dunes, Tollgate, with six contracts: Closed Road, Shell Stock, Toll Box, Toll House, Toll Keeper and Pass Traffic.
- A new map in the Foundry Belt, Sawpit, with six contracts: Second Trench, Track Charges, Wrong Train, Track Gang, Yard Freight and Scrap Run.
- A new map in the Grand Harbour, Ropewalk, with seven contracts: Inner Square, Left Luggage, Boat to Catch, Dead Air, Late Barge, Round the Walls and Market Day.
- A new map in the Copper Flats, Overburden, with four contracts: Bench by Bench, Blasting Powder, Long Way Up and Pit Boss.
- A new map on the Far Shore, Slipway, with four contracts: Street by Street, Fuel Ashore, Cross Street and Both Banks.
- A new map on the White Shelf, Overwinter, with five contracts: Indoor Work, Supply Flight, House Call, Bags Packed and Winter Post.
- The outfit's walker travels to its contracts on the Strategic Map. Repairs, refits and upkeep go on during the trip, and the squad is chosen on arrival.
- An accepted contract can be given up on the way or on arrival. It counts as failed.
- The market depends on the sector the outfit is in: its offers, whose faction gear is sold, and prices in contested sectors.
- Encounters come up on the road and while days pass, with a choice of what the outfit does.
- Contracts with Allied Support while two sides fight over the Open Dunes: attack Dune Compound with the employer's troops, or help them hold it. Keeping half of them alive pays a bonus.
- More contracts with Allied Support, so that every sector that can be contested has one: Free Passage and Drinking Water at Tollgate, Opposite Trench and Pump Duty at Sawpit, Old Key at PMO OS-4, Good Reception at Canyon Checkpoint, Between the Walls at Zwinger, Daily Bread at Grid Gates, Winter Coats at Frozen Wastes and Up the Lane at Holloway.

### Fixed
- The gates of Cold Fork are drawn open on the map.
- Keys no longer work on the Strategic Map, the Hub, the Unit Bay and in a contract's window while the escape menu is open over them.

## [0.11.0] - 2026-12-29

### Added
- Squadmates can be told to take a position in an arc, line, wedge or column, facing the way you drag.
- Squadmates can be told to flank an enemy, attacking it from the side.
- Squadmates can be told to focus their fire on one enemy.
- Squadmates can be told to guard an escorted unit or a site.
- Orders can be given on the tac map: hold F or the right mouse button on a spot. Time slows while the map is open and there is someone to order.
- The tac map shows your squadmates, where each is going and the way there.
- The tac map shows the enemies your squad has seen. One out of sight is dimmer, at the place it was last seen.
- Pilots can be hired on the Hub's Pilots page. They are paid with the monthly upkeep and earn skill points by completing contracts.
- A new outfit starts with a pilot, whose wage comes out of the outfit's own upkeep.
- The squad selection has a seat beside each squadmate, for one of your pilots or else the base crew. The last pairing is remembered.
- The squad selection opens with your usual squad, also after a contract that takes fewer units. A unit in repair is back in its slot once it is repaired.
- A squadmate shoots as well as its pilot's Gunnery.
- In a fight a squadmate moves as well as its pilot's Piloting: sidestepping under fire, shielding a damaged arm or rolling, and dodging slow shots.
- A squadmate picks its fights by its pilot's Tactics: finishing a target, keeping to its weapons' best range, and aiming at weak spots.
- Each pilot has a habit: shooting at your target, picking the toughest enemy, firing on at one that ducked out of sight, watching the rear, or bailing out more often.
- The squad strip shows each squadmate's pilot.
- A pilot whose unit is destroyed bails out or is killed: a 20% chance in a completed contract, 40% in any other, half that for a pilot with Gets Out.
- The mission's end screen and the after-action report show what became of each pilot. Skill points can be spent in the report.
- Loading tips on pilots.

### Changed
- The tac map is larger, and your weapons don't fire while the pointer is on it.
- Squadmates react only to enemies that were on your screen or in their sight, whatever their order. On Engage they stay with you without any.

### Fixed
- Closing the game on a contract's end screen no longer abandons the contract: it ends as the screen showed.
- Squadmates no longer fire a Petard, Bombard or PL-S-Catapult where its blast would hit you, each other or what you protect. Enemy vehicles hold such fire near their own side too.
- An HT C32 B-3 under AI control fires its lasers sooner at a target beside it: its rifles wait instead of spinning it with their recoil.
- Squadmates attacking an enemy pick places with a clear view of it and leave one that turns out to have none.
- Squadmates attacking an enemy drive round you in a narrow street instead of waiting behind you for the whole fight.

## [0.10.0] - 2026-12-29

### Added
- The Hub has a Base page, where the sections of the outfit's base are upgraded for Scrip and days of work.
- The Base page shows the base as a drawing with what is fitted; its sections can be clicked.
- Catapults raise the units in a squad, and Engineering the units repaired or refitted at once, up to four of each.
- Sensors show in the contract window roughly how many enemies to expect, and at higher levels how heavy they are and their reinforcements.
- A comms dish adds offers to the market and shortens the days between its restocks.
- Artillery gives you one strike per contract, called with the Ability 1 key, but not in duels.
- Levels and modules of the base can be taken down again at once, without a refund, to lower the upkeep.
- New outfits start with damaged sections on their base, which are repaired for Scrip and days before they can be upgraded.
- New Game shows the damaged sections a scenario starts with.
- Some defences are shelled by guns that set up out of sight of the site. They are marked on the map, and the shelling stops once they are destroyed.
- In some defences the attackers come down in pods round the site.
- A convoy contract against the raiders, the Coalition or the Militia: Supply Trucks, at Forest Factory. Two of its three marked trucks have to be stopped.

### Changed
- Loading is shorter: about five seconds on the way back to the menu after a contract and for a new outfit, and about half a second into a mission.
- A new outfit fields two units in a squad, your own included, and repairs or refits one at a time.
- HIVE fields more units, whose light weapons hit harder, and human enemies hit less hard up to difficulty 7.
- HIVE convoys have more escorts, and Foreman Hit more guards, the higher the difficulty.
- Hull repairs cost a quarter less.
- Selecting, filtering and sorting in the menus changes only what differs, without the page jumping or the selected control losing its focus.
- Choosing units on the squad selection responds much faster with many units.
- Objective marks on the map, on the radar and in the field show what to do: defend, attack, go there, or pick up and use. Bonus marks are dimmer.
- In duels both sides start out of sight of each other, and the opposing squad waits a few seconds before it comes for you. The corner it starts in is marked on the radar and map.
- Enemy guards stand at a contract's required objectives before its bonus ones, where they can see them.
- Enemy patrols, and guards where there are too few, split up to guard the required objectives. The number of enemies is the same.
- When you pick up cargo, the enemy reacts at once: counterattacks and a garrison's heavy units come in between you and the exit instead of at the delivery.
- Defences start sooner: the enemies on the map attack at once, the first wave comes after 40 seconds, and the heavy unit from difficulty 4 after 90. Checkpoint Watch has one or two more turrets, and Relief Stores two or three more.
- Rearguard and Gate Stand count the time only in the outpost's yard and at the main gate, and are 150 and 200 seconds long.
- Ridge Survey's scans take 8 seconds on the spot, and Door to Door has a prompt to knock at each house.
- The strongbox of Stolen Strongbox lies in one of the checkpoint's two walled yards, with a guard on it.
- The core sample lies in one of three compounds round the ice, and Door to Door leads to the front doors of three houses.
- The targets of Cell Leader, Inspection Tour and Envoy's Detail stand at the stores, yards and courts of their maps.
- Cold Haul, Ice Works, Factory Salvage Run, Field Sabotage, Compound Strike and Compound Siege are completed with about 60% of their crates, cargo or ordnance. They pay 80% of what they did for that and an amount for each further piece, a little more than before for all of them.
- The escape menu's Exit completes a contract with bonus objectives open, once the required ones are done and no enemies remain or are on their way. "Safe to exit mission" says which bonus is open, or how many.
- Squadmates on Follow keep your pace: they speed up only to catch up with their places.
- While you stand, squadmates stay at their places instead of driving about near them.
- On Follow, squadmates keep to your sides, out of your line of fire, and the squad faces the enemies it sees.
- Squadmates slow down smoothly for each other and for you, and drive round you to a place on your other side.
- Where walls leave no room, only the squadmates without room line up behind you, not the whole squad.
- Squadmates' tanks and wheeled vehicles turn round for places further behind them, instead of reversing all the way.
- Mill Cleanup and Zwinger Artillery no longer pay a bonus for a second Elimination that was done together with the main one.
- Cards and details show their numbers in one table, with the same rows in the same order for items, chassis, builds, pieces and units.
- A weapon or module variant's changes stand in brackets on the rows they change, in green or red, also in the vehicle builder.
- An empty chassis shows how many mounts and slots it has.
- Speed is in km/h everywhere, also in the vehicle builder.
- Pointing at a trait's name in the details explains it.
- An empty chassis is tagged "Empty" in the market.
- Tiles name a build, and a unit you haven't renamed, by its designation only, and long names shrink before they are cut off. The nickname is on the card and in the details.
- A unit's hull percentage stands on a dark backing on its tile.
- The market's Your Units shows the Unit Bay's tiles, with the sale price.
- The after-action report's button says when it leaves salvage behind.
- Repairs and refits show how many berths are busy, and their buttons are off while no berth is free or the funds don't cover them.
- The refit dialogue's Cancel is called Discard.
- The squad selection shows the contract's difficulty, type and target.
- The Timeline has no second wait button for an event on the same day as the next one.
- Each thing has one word and one number format on every screen, and the mods menu puts spaces between the words of setting names.
- Labels, objectives and the names of contracts, traits and factions have capitals, as the game's own labels do.

### Fixed
- The details of units and chassis pieces show the same numbers as their cards, with what is fitted, in place of the bare chassis's.
- A weapon variant shows its own damage in place of the base weapon's, and a unit its Reload Speed.
- The Market no longer leaves a listing highlighted after a switch to another view and back.
- A long contract briefing no longer hides the employer, the target and the facts beside the contract's name; it is shown in smaller text instead.
- Pages and windows no longer flash a scroll bar and shift for a moment when a tab, a view or an item is clicked.
- Shortening the market's restock interval in the outfit's settings no longer delays the next restock.
- Lengthening the market's restock interval in the outfit's settings no longer brings back an earlier stock.
- The end of a contract lists the pay, the bonus and the total, in place of a pay that already had the bonus in it.
- Cargo to recover no longer lies next to its delivery point, and picking it up no longer fails the contract.
- A unit's hull reads the same percentage in a mission, on the end screen and in the Unit Bay. It could be one lower in the mission.
- The squad strip no longer shows armor for a unit that has none.
- The squad selection's slots no longer move when the first one is filled.
- An open tactical map no longer shows through the end screen.
- The end screen's "Contract Failed" is red, and the line under the contract's name gives only the reason.

## [0.9.0] - 2026-12-22

### Changed
- The contract details group a contract's outcomes: If Completed and If Failed list the pay, salvage and each change in reputation and standing, gains in green and losses in red. The standing with the employer and the target is a word under their names, and Time Limit shows only when there is one.
- A region's contracts open in one window over the whole map: a list at the left, and the contract with a large satellite image, larger text, and its objectives and outcomes side by side. The first contract is selected at once, and the arrow keys move through the window.
- Notoriety is called Reputation in the menus, the debrief and the feedback report. The Overview's section of it and the factions is headed Standing.
- Contract briefings are rewritten: one to three sentences that say who wants what and why, with at least two versions per contract.
- Radio lines say what is happening in the mission in place of jokes about pay and paperwork.
- The Hub lists its pages down the left side, each with a status line: the next event, the funds or the shortfall, and the market's restock.
- The Market's views are underlined text tabs, apart from its filters, and the restock is given only in the Hub's side list.
- Action buttons light up under the pointer, and a page selected in the Hub fades in.
- The loading screen shows MercHavoc's own tips, some of them picked for the contract being loaded, next to the game's one on plasma damage.
- The Timeline shows the month as a track with today and every event, over the list of events and the funds against the next upkeep.
- The Timeline waits one day, until the next event or until an event selected on the track or in the list, and today's marker slides to the new day.

### Fixed
- The contract details show Per Bonus only on contracts with bonus objectives.

## [0.8.1] - 2026-12-22

### Fixed
- MercHavoc.Fixes, a new plugin for base-game issues, fixes a rare crash while drop pods land or explosions throw debris.

## [0.8.0] - 2026-12-21

### Added
- Outfit settings, chosen on New Game's Settings tab, kept with the outfit and changeable on the Outfit page of the main menu's options; the first is the market's restock interval.

### Changed
- The market sells 12 basics in any amount and 18 offers redrawn every 7 days by default, better ones as notoriety grows, instead of everything it trades; the Timeline lists the restock and Wait stops at it.
- The Militia, UEE and Coalition keep a market stock of their own, with their builds of tier 3 and up and six pieces of their gear, 10% off from Favoured.
- The Market page shows Offers, Basics, Factions, Your Units and Your Stock, entries grouped by kind with counts left, sold-out and locked entries stamped, and the next restock day.
- The market sells plain chassis pieces in its offers and buys any piece from Your Stock.
- Card keywords are stat rows like the others: an underlined name with a tooltip on hover, and the value beside it.
- Load Game is a screen in the game's own style: the outfits with their status, the chosen one's details, and retire and delete confirmed in the title screen's confirmation panel, and a Continue that fails says why there; it is disabled while there are no outfits.
- Escorted units walk in the squad's formation, spaced out behind the squadmates, out of the line of fire and the player's way, and wait behind the squad while it fights.
- New Game and Outfit Founded are screens in the game's own style: each start's units with their pictures tinted by condition, random units shown as "Random mech" and the like, and the settings on a tab of their own.
- The release notes and the ended outfit's window are screens in the game's own style.

### Fixed
- Escorted units walk close behind the squad, and squadmates pass them instead of trailing behind them.

## [0.7.0] - 2026-12-20

### Added
- The UEE fields shielded energy builds: the HEV-E L-4 "Lantern" and HT E28 D-4 "Bubble" from difficulty 3, HT C32 D-4 "Spindle" from 5, Photon D-4 "Kiln" from 6 and the Valkyr D-4 "Halo" boss from 8.
- The Planetary Militia fields the Mathilde-H R-4 "Landslide" and B-5 "Chatterbox" from difficulty 4 and the Mathilde T-4 "Anvil" from 5.
- The Free Systems Coalition fields the Uhlan-BL A-3 "Jerrycan" from difficulty 3, Fury A-5 "Second Wind" from 5, Fury X-4 "Dust Devil" and X-5 "Sirocco" from 6 and the REX R-4 "Wasp Nest" boss from 7.
- The Dune raiders field the Lancer K-4 "Doorbuster" from difficulty 4 and the Mr. Riggs K-4 "Jackhammer" from 5.
- The market sells these builds, all but the Sirocco, and the Dragonder S-4 "Weathervane", a spotter with an M-Radar and an M-Shield that no faction fields.
- Heavy HIVE units and HIVE bosses can drop the Breaker, Needle Swarm, Rail Lance, Bombard, Sandblaster, Compact Shield and Shield Generator.
- Escort objectives: unarmed units that follow the main unit to the extraction or a site, with a bonus for bringing all of them home; those the bonus still needs walk on once the contract is done.
- Stranded escorts start damaged beside a work objective and hold there until it is done.
- Escorted columns: unarmed vehicles drive the map's road while the main unit is with them, waiting for the last of them.
- Escort objectives can field another variant or keep the units' weapons by difficulty (`byDifficulty`); armed escorts fire at what they see but take no Engage order, and hold fire while stranded.
- Escort contracts: walk-outs on Canyon Checkpoint, Lost Field, Depot and Barbican, stranded escorts on Small Town, Ice Circle and Zwinger, and columns on Dune Gateway and Cold Fork.
- Gateway haul on Dune Gateway escorts the unarmed Tortoise-C1b C-0 "Packhorse", and from difficulty 7 the H-1 "Bandwagon" with its two turrets.
- Force recipes `road-block`, `gauntlet` and `cut-off` for escort contracts, and comms lines for an escorted unit lost or home.
- Cold outpost: hold three heaters on Frozen Wastes for 300 s, difficulty 6 to 8.
- Autoloaders, which take rounds back while the weapon isn't firing: the Hooligan Carousel, the Burst Cannon Auto-Feed and the HMG Hopper, a trickle feed of 3 rounds a second; all on the market.
- Power modules Plate Mender (armour regeneration), Patch Rig (health regeneration) and Torque Cell (lighter and faster, less health), on the market and on Militia, raider and Coalition units.
- Power modules Capacitor Bank (faster recharge for lasers and autoloaders) and Flicker Ward (a small shield back 1 s after a hit), one per vehicle, on the market and on UEE units.
- Item variants on the market: Heavy Emitter (double shield, triple weight), C.L.B. Scorch, Tight Prism, Needle Storm, Bombard Heavy Fill and Rust Breaker; the Sandblaster Twin-Load only from wrecks.
- Item variant files take an `autoloader`, and module item variants can set their own modifiers, weight and uniqueness.
- Item cards name rules as keywords with a tooltip on hover (Unique, Autoloader, Jams, Overheats), and module ability rows explain their names the same way.
- Unit nicknames: click a unit's name in the Unit Bay to rename it; the nickname shows wherever the unit is named.
- The squad strip shows escorted units as one row: a pip per unit, whether they come or wait, how many are home and lost, and the distance to go.
- The order keys address the escort as one with Follow and Hold.
- Escort destinations are marked on the tac map, the radar and, off screen, at the screen's edge with the distance to go; escorted units have faint green brackets.
- A "Safe to exit mission" notice that stays up while Exit Mission would complete the contract.
- Debug commands `merc-escort`, `merc-mission damage`, `invulnerable [player]` and `profile`; `dump-state` shows the player's unit's health, armour, shield, regeneration, mass and speed.
- Debug command `pathing bench` and `tools/pathing-bench.ps1` measure how AI vehicles get stuck and, with `fight`, how long squadmates on Engage stand in the player's line of fire.
- `just profile` plays five contracts in a copy of the game and writes a profile report with a pass mark; `just release` requires a passing report of the commit.
- An AI vehicle stuck for good in one place logs one warning.

### Changed
- Supports the MechHavoc build of 18 December (`2b4ae374d3814488a43855089391f1f5`).
- A unit's shield takes hits on its arms and turrets first: sections take damage only once the shield is down.
- Fire hits build up on a weapon section and set it burning, as on the game's own units, instead of damaging it at once.
- The Compact Shield sells for 14,000 Scrip and the Shield Generator for 24,000.
- A start fields at most 6 units at difficulty 1 and 7 at difficulty 2, and no tier-2 unit of a human target at difficulty 1 unless the contract asks for one; costlier units make up the threat.
- The UEE fields its CS-Gunner E-2 from difficulty 1.
- Barbican's Tortoise escort is replaced by a walk-out, and Dune Gateway's by Gateway column and Gateway haul.
- A contract escorting units to the extraction puts it at least 200 from the squad's drop where the map allows.
- No enemy notices or goes for stranded escorted units until the main unit is within 175: waves hold, hunters wait 180 or more away, and guards and patrols keep 100 off.
- Squadmates on Engage stand on an arc round the opponent, out of the player's line of fire.
- Hunting and assaulting enemy vehicles head for fixed spots round their target instead of new random points every 2 s.
- Squadmates stop short of a place by the player only once the player has stood for 2 s.
- Greyed-out squad order buttons are dark grey with a thin frame; Follow and Hold are greyed out while escorted units are stranded.
- The Next Squadmate key binding row reads Address Next.

### Fixed
- AI tanks turn their hull to fire weapons on narrow-arc mounts, such as the Mathilde-H's rocket turret.
- AI tanks turning in place are no longer taken for stuck, so tank squadmates keep their formation slot.
- Wheeled AI vehicles keep clear of wall corners, take a wider path after getting stuck three times on one way, and turn forward instead of reversing into a wall behind them.
- AI vehicles drive out of a cut-off pocket of their path grid instead of waiting there.
- Player-side AI vehicles keep clear of each other and give way to the player; vehicles meeting head-on pass on their right, and a group sent to one point stops round the first there.
- Squadmates take fresh places by least travel when the player turns, file through openings too narrow for the arc with tank hulls apart, and keep a little apart where there is room.
- Defences at an extraction in a map corner, such as Cold outpost's, drop all their turrets.
- Exit Mission completes the contract after a failed bonus objective.
- The contract tab and the mission HUD's notices stay clear of the game's "Health Critical" banner.
- The first New Game click opens its window at once.
- The market switches views, selects and filters without a pause, and reopens quickly.
- The market opens without a pause the first time too.
- Hovering or pressing a unit or item card no longer hides its picture.

## [0.6.2] - 2026-11-25

### Added
- Hovering a fitted weapon in the vehicle builder shows its stats.

### Removed
- The vehicle builder's vehicle list.

### Fixed
- Moving the pointer over tiles no longer drops the frame rate.

## [0.6.1] - 2026-11-25

### Fixed
- Contract missions run at full speed on large maps: the mod no longer searches the whole scene every frame.

## [0.6.0] - 2026-11-25

### Added
- Three hand-made maps with 13 contracts: Weighbridge (a desert pit and yard), Cold Fork (a winter road that splits) and Holloway (a walled gun yard in the woods).
- Maps as data: layouts in `maps/`, which a contract template names with `layout`. Debug commands `layout pieces`, `layout reach` and `layout shot` help to write one.
- Contracts can have up to four stages (`stage` on a template's objectives). What later stages target stands from the start.
- Escorts can be brought to a marked point of the map (`site` and `escortTo` on a template), where the Tortoise stays. Objectives and forces can be placed there.
- `unit` on protect objectives holds an escort that arrived, and `guns` places pylons that stand cold and switch on, on the player's side, with their stage.
- Force order `hold`: guards that aren't called away from their post.
- Objective time limits (`within`), and reach objectives to stay at (`seconds`) and keep clear of enemies (`clear`).
- `work` objectives: up to four marked spots to interact with and stay at, or with `find` to search until one has it.
- Reinforcement triggers `contact` and `pickedUp`.
- Marked units: destroy objectives can ask for some of a column's vehicles (`need`), each marked on the map from the start or only up close (`reveal`). `spare` is a bonus for leaving decoys alone.
- Force recipes can field convoys and escorts, and squad pattern slots take a `tag` and `same`.
- Human factions' vehicles can drive convoys and escort them, firing on the move (D74).
- Force recipe `convoy`: a column of a human faction's haulers, three of them marked, with escorts.
- The C Truck B-4 "Quartermaster" and R-5 "Freeloader", the Militia's and the Coalition's haulers, also on the market.
- Columns react once they see the player's side or are hit (`onContact`): they run, send escorts after the player, and split. Forces can field several columns with escorts of their own (`column`).
- Variants can remove weapon mounts: `{ "mount": n, "removed": true }` under a variant's `mounts`. A removed mount takes nothing, so no loadout, locked item or refit fits a weapon there, and at least one weapon mount must remain. The vehicle builder hides its slot and its weapon groups column, and the Unit Bay, the squad selection's unit cards and the market show the weapon mounts left ("3 of 4"). Four new variants use it, each with the new "Sealed mount" trait (armor +25): the Technical C-4 "One-Gun", the Conqueror HBT S-4 "Blind Side", the Marauder S-4 "Lopsided" and the Badger-PM S-4 "Bracer".
- The Badger-PM S-4 "Bracer": its left arm's mount is removed, leaving a bare arm beside an AMR on the right arm and an MRL4 in the torso, with two Plasteel Plating I, a Reinf. Structure I and the "Sealed mount" and "Reinforced plating" traits (armor +65, top speed -5%); 66,050 Scrip, threat 22, on the market and open to scenarios. The bare arm is a section like any other on the HUD, the squad strip and the chassis pictures. The human factions list the variants with a removed mount: the Militia the Badger-PM S-4 (tier 2, from difficulty 3) and the Conqueror HBT S-4 (tier-4 boss, from 8), the Dune raiders the Technical C-4 (tier 1) and the Marauder S-4 (tier-4 boss, from 8).
- Scenario picks: a starting scenario's `units` and `gear` take, next to fixed entries, `{ "pick": n, "from": [ ... ], "repeats": false }`, which draws n options when the outfit is founded. A unit option is a variant id or a unit, a gear option an item id or an item with a count; each takes an optional `weight`. Without repeats a pick needs at least n options. Options are checked as fixed entries are, and a unit option needing a mod that isn't installed is left out of its pick. The draw comes from a seed stored in `Company.json` (schema version 16) and logged at founding; the New Game window then shows the outfit's start (funds, units and stock) before it starts, and there is no reroll. A scenario unit of a variant may leave out its name and is named after the variant.
- The "Sight Unseen" starting scenario: 13,000 Scrip, a worn Scout Car P-1, one more worn unit drawn from a Technical B-1, T.U.V. R-1, TT-Boom B-1 or Badger R-3, and three items drawn from nine weapons and modules.
- Budget variants of three cheap chassis, each with a single weapon, no modules and the new "Worn parts" trait (reload speed -15%, repair cost +10%): the TT-Boom B-0 "Rattletrap" (Double Tap, Patchwork frame, 8,500 Scrip, threat 3), the T.U.V. R-0 "Plodder" (Rocket Pod, Sluggish drive, 9,500 Scrip, threat 3) and the Scout Car H-0 "Jalopy" (MG7 Scrap-Built, Patchwork frame, 14,500 Scrip, threat 5). The market sells them below the price of their chassis and weapon. The Dune raiders field the TT-Boom and the Scout Car as tier-1 units, the Militia the T.U.V.
- Two to four variants besides the stock build for every chassis, each with traits and a loadout of its own for a role: scouts, line units, brawlers, fire support, sensor and command builds. Six carry locked items (an MRL10 welded onto the Uhlan-BL K-3 "Thornbush"'s gun mount, a plasma jet built into the Mathilde E-3 "Furnace"), six an extra or retyped module slot (a fourth armour slot on the Marauder B-3 "Breakwater"), and three rewired weapon mounts (the REX R-3 "Hailstorm" takes light launchers on its portable mounts). The Badger, Buster H-1 and Scout Car get a plain stock build (Badger B-1, Buster H-1B, Scout Car S-1). Two new traits: "Heavy frame" (health +10%, top speed -5%) and "Loose mounts" (recoil +25%). A shipped-content test fails a variant that doesn't differ from its chassis's stock build.
- `turrets` on protect objectives: the game's drop-pod turrets (HMG, MG and laser) dropped around the objective's sites at the start as mission fixtures on the player's side, a number or `{ "min", "max" }` from difficulty 1 to 10 for a 300 s hold, scaled by the hold's length, at most 8. They are no items and leave no salvage (D46 amended by D53). Road depot defence drops 2 to 6.
- `artillery` on protect objectives: HIVE Armed Response units on the player's side, placed beyond the turrets at the start and held on their spots as mission fixtures (D53), a number or `{ "min", "max" }` scaled as the turrets, at most 4. They fire on the attackers, the attackers fire on them, and they count for no objective, kill or salvage and show no radar dot. Road depot defence places one from difficulty 4. `merc contract objective <n> protect` takes `artillery=<n>`; `dump-state` shows `protect-artillery`.
- Market filters: a search field, dropdowns for type, tier, size and slots, and an Affordable filter, kept while the outfit is played.
- MercHavoc.ModMenu: a Mods button on the title screen and in the escape menu lists the installed mods and edits their settings, with or without the game mode.
- Mods can mark settings as advanced or not changeable in game, and register a switch with the mod menu (`docs/modmenu.md`).
- A Feedback button in the escape menu: a form that saves or copies a report of the outfit, the mission and the installed mods with the player's text.
- Force spawns take `"at": "objectives"` and the orders `guard` and `patrol`, in recipes and hand-written forces (D55). A copy placed at the objectives takes a post 30 to 60 units from the objective spot the fewest copies hold (an objective's targets, or a reach or recover objective's place), on clear ground and 175 units from standing protect sites, and enters on it when the post is 175 units from the player's unit, else at the nearest spawn point. A guard holds its post; a patrol walks a route through a post at each objective spot, stays 8 s at each and keeps its post while an opponent is within 120. `force contest` shows each objective spot's nearest force unit and the units within 80; each objective's completion is logged with them, and `force status` lists the posts.
- Contracts at difficulty 6 to 8 against every target faction: Compound siege (Dune Compound, strike), Outpost offensive (Frozen Wastes, installations), Pass breakthrough (Barbican, installations) and Data core recovery (Dune Gateway, recovery). Every employer offers at least one.
- Twelve contract templates against human targets: Town clearance, Rearguard, Grid sweep and Zwinger seizure (strikes), Canyon cargo and Path blockade (installations), Stolen strongbox, Cold haul, Ridge survey and Crossing stores (recovery), Relief stores and Shelter defence (defence). Five start at difficulty 1, none of them a duel. Small Town, Forest Canyon and PMO OS-4 are new to contracts.
- Boss drops: from difficulty 7 a garrison, a counterattack and a last ring have a 30% chance of a tier-4 unit of its faction, dropped by pod near the player's unit once a required objective is done and hunting it ("Elite unit inbound."), on top of their other reinforcements: the Armed Response for HIVE Haven, the CR-EX-34 Scavenger and, from difficulty 8, the CR-RK-34 Scavenger-RK for HIVE Industrial, the Valkyr E-1 and, from 8, L-3 for the United Earth Empire, and from 8 the Conqueror HBT S-4 for the Militia, the REX R-3 for the Coalition and the Marauder S-4 or H-1 for the Dune raiders. The Scavenger-RK (threat 214) joins HIVE Industrial's catalogue. A recipe reinforcement's `share` may be up to 2; a start's shares still add up to at most 1.
- Stat cards on hover: every tile of the market, the Unit Bay, the after-action report's salvage and the squad selection shows a card beside it while the pointer is over it. An item's card has the game's stat rows; a chassis piece's has its variant's traits and the stat rows of the chassis it builds; a unit's or a market variant's has its health, armor, shield and top speed as fitted, its loadout and its traits. The squad selection's unit card is the same card. The vehicle builder keeps its own item information panel. `ui hover <label> [n]` and `ui leave` send a control pointer enter and exit; `dump-state` shows `hover-card`.
- `merc contract places` lists the mission scene's player spawn and exit points, the extraction, the sectors' spawn and defend points and the wave areas' spawn points, each with its distance to the protect sites and the player's unit; `merc contract objective <n> protect` takes `turrets=<n>`; `dump-state` shows `protect-turrets`.
- Item variants. Every file in `item-variants/` (`weapons.json` and `modules.json`) lists `itemVariants`, named builds of a stock weapon or module: `id`, base `item`, `name`, `effects`, `traits`, `jam` and `heat` (at least one of the four), `availability` (`market` or an empty list) and either a `price` or a `priceFactor` of the base item's market price. Ids and names are used once across the files; a problem leaves the item variant out and is logged, as does an effect that changes nothing on the base item or leaves a salvo weapon without whole salvos. Each one is an item of its own under its key (`item:<id>`): chassis variants can fit it, and it spawns with its changed stats for the player's unit, squadmates and enemy variants, comes back from wrecks, and shows its name, its stats and a row per effect, trait, jam and heat on the stat cards, and its name and magazine on the HUD. The vehicle builder lists a stocked item variant as a card of its own, after its base item's, with its count; swapping the two is a refit. The market lists those offered to it after their base items, at their own prices, and buys any from stock; a chassis variant's price, a unit's value and an enemy variant's threat count them at their prices. `merc item-variants` lists them with their problems, `merc stock add` and `merc market` take their keys, and `dump-state`'s `weapons` shows the stats of every spawned vehicle's weapons. Starting scenarios, loot tables and the contract reward can't name an item variant's key (`item:<id>`).
- Item variant `effects`, the stat changes of a build: `damage`, `fireRate`, `magazine`, `reloadTime`, `spread` and `recoil` for weapons, `strength` and `weight` for modules, by `percent`; `magazine` also takes an `amount` of rounds. The stat cards show one as "Damage -40%", in that order. Several item variants can share a named set of effects as a trait (`traits/weapons.json`, `traits/modules.json`), shown under its name; traits and the item variant's own effects add up. An effect's `percent` is at most 9900, its `amount` at most 10000 and a `priceFactor` at most 100.
- A weapon's item variant can have a jam and heat of its own, which lock the weapon for a while and keep its magazine: `jam` (`chancePercent` per round fired and `clearSeconds`) and `heat` (`perShot`, what a round adds, and `coolPerSecond`; the weapon is locked from 100 until cold, and heat falls while it isn't firing). An AI vehicle's weapons lock like the player's. A thin strip along the ammo bar of the player's weapon shows the heat and, in red, the lockout. `dump-state`'s `weapons` shows the rounds, jams, overheatings and lockout. Both leave the item variant out on a weapon whose every shot empties the magazine.
- 39 weapon and 5 module item variants. The market sells all but five weapons, which only wrecks yield, and each human faction fields builds of its own.
- The weapon effect `damage` changes everything the weapon deals, its hits, explosions, sub-munitions and beam, for the player's unit, squadmates and enemy vehicles, whose faction's `vehicleDamage` applies on top. The base weapon's projectiles don't change. Explosions and beam projectiles deal whole numbers, and a `damage` too small to change one leaves the item variant out. `dump-state`'s `weapons` shows the damage of each weapon and of what it spawns.
- Reputation (D58). Notoriety, 0 to 100 and kept with the outfit, rises with completed contracts and falls with failed ones, by the contract's difficulty against the ceiling the notoriety allows; the stakes are stored with a contract. The mission end debrief shows its change. The values (ceilings, stakes, standing cap and bands) are in `reputation.json`; market access is read but not yet in play. `merc reputation` lists notoriety and the standing, band, hostility and market access per faction, and sets notoriety or a standing for testing, which posts a new board.
- Standing with target factions: a faction file's `opposition` (`standingLoss`, `failedStandingLoss`, `recoveryDays`) makes the faction keep standing as the opposing force. Completing a contract against the Militia, the United Earth Empire, the Coalition, the Dune raiders or a HIVE strain costs 5 with it and failing one 2. A standing below 0 recovers by 1 every 10 days with the raiders and every 7 days with the HIVE strains. The mission end debrief and the Overview show it.
- Reinforcements and kill squads (D58). A contract posted against a Hostile faction (standing -20 or lower) brings a squad of its units, 2 or 3 vehicles for the human factions, after 90 s ("Reinforcements inbound."), one against a Hunted faction (-40 or lower) also a kill squad after 150 s ("Kill squad inbound."): two vehicles or HIVE groups of tier 2, up to tier 3 from difficulty 4, often with a scout, hunting the player's unit. They walk in over the sectors on top of the contract's force; the reinforcements of a defence attack its sites. They are no elimination targets, count as kills and leave salvage. Duels and contracts without a force get none. They are drawn when the contract is posted and stored with it. The spawns are the `hostility` list of `force-recipes.json`, by the hostility `levels` of the standing bands in `reputation.json`. `merc contract list` and the log of a posted board show a contract's hostility.
- Reputation in the menus (D58). A contract's row starts its second line with its difficulty ("D4"), green up to 2, white up to 4, orange up to 6 and red above, and ends it with "Reinforced" or "Kill squad" when its target sends them. Its details show the employer's standing as word and number ("Trusted, +32"), what is at stake with it ("+3 / -5"), in notoriety and with the target, and the target's word where it keeps standing. The Overview has a notoriety bar with the difficulty ceiling at its end, and a word and a bar for every employer and every faction that keeps standing as an opposing force; hovering a bar shows the exact number. Its settled contracts list the changes in notoriety and the target's standing.
- Six variants for the human factions: the Scout Car E-4 "Outrider", CS-Gunner E-0 "Footman", Badger E-4 "Pinpoint", Technical R-0 "Hand-Me-Down", Badger-PM R-0 "Potluck" and Raider-LT S-4 "Can Opener".
- `force catalogue <faction>` lists the units a faction fields on the next board with their threats, each from its variant's price or set, and those left out; `dump-state`'s `enemy-vehicles` shows each enemy vehicle's fitted items, item variants by their keys.
- `ui hover /<path>` hovers an object by its path, for widgets that aren't buttons; the widget kit has a bar (`NativeWidgets.Bar`).
- `dump-map` (DevTools) writes how the open mission scene's map is built to `dumps/map-<scene>.json`: grids and tilemaps with their tiles, colliders, destruction and light occluders, the A* graphs, AI sectors and wave areas, missions with spawn and exit points and objective targets, the camera bounds, lights, and the objects under each scene root.
- Contract template `vars` (D64): placeholders of a template's own, each a word, a list of words or a list of the new `words.json` (`"@clerks"`), picked once per contract from its id and stored with it. `words.json` ships without lists.
- Objective labels, `deliverLabel`s and reinforcement notices take the placeholders and forms of briefing lines.
- Your base and employer speak on the radio in contract missions (D65), one line after another, and call units by nickname or short designation. Lines are content; faction files take `short`.
- `comms` lists, says, previews, raises, logs, checks and rereads (`reload`) the comms lines; `dump-state` shows `comms`.
- Half the contracts are played on their map turned by 180 degrees, as the contract details and the tac map show it. `merc contract turn <n>` turns one on the board.
- Five assassination contracts against human factions: destroy a whole command squad, led by a boss on the hardest. Recipe spawns take a `tag`, pattern slots a `minDifficulty`.
- Enemy forces fight in more ways: dug in, screened by pickets, hunting, striking back, calling up a reserve or relief, or dropping in. Each faction favours its own.
- Twists: about a third of the contracts have one change, a term shown on the board or an event met in play.
- `merc contract template <n> <id> <twist>` posts a contract with a twist.
- Six contracts in stages: Gun yard, One door and Four roads (bring a Tortoise in, then hold it), Burn the stores, Gate guns and Three marks.
- 24 contract templates: seven recoveries, four defences, four to hold out, three escorts, two demolitions, two assassinations, a 3v3 duel and a double convoy.
- HIVE Industrial drops Ice Circle's two-armed Scavenger as a boss on other maps, from difficulty 7.
- Factions can field units that stand on one map only.

### Changed
- Contract templates are in `contracts/`, one file per mission type; `contracts.json` (schema version 3) keeps the board size, pay and enemy scaling.
- A contract template carries its own task lines, which take the place of the general ones.
- A contract template with a problem is left out and the others are offered; the log names its file, line and id.
- A board seed draws other contracts; the contracts and their texts are the same.
- The game's own dialogue is silenced (D62), and the skip dialogue key does nothing while no line plays. `dump-state` shows `silenced-dialogue`.
- `forces.json`: unknown variant ids and ambient forces with variants are errors, and a force with a variant that can't be spawned isn't fielded (D49).
- Enemy vehicles fight at their faction's distance (D60): `fightingDistance` in faction files (5 to 60, 36 when left out), which a variant entry of the catalogue can set for itself. The Dune raiders close in to 15 units, the Planetary Militia to 36, the Free Systems Coalition to 48 and the United Earth Empire to 54; a unit whose damage comes mostly from short-ranged weapons closes in until they reach. Enemy vehicles at their distance step aside to stand 6 units apart. AI vehicles on both sides don't fire a weapon at a target out of its reach. `ally status` and `foe status` show the engage distance and each weapon's reach and damage, and `force catalogue` the fighting distances.
- The Hub's Ledger page is the Overview.
- `[Hud] PaperDoll` takes effect as it is changed.
- Failing a contract costs standing with its employer by what completing it would have gained and its mission type; the debrief names the employer.
- A contract board holds a map once and at most two contracts of a mission type while templates of others are left (D63).
- The 36 contract templates that reach difficulty 5 go up to difficulty 8. Pay follows the difficulty; the hand-written convoy and foreman forces and the 1v1 duel grow little with it.
- The map of City gates is shown as "Grid gates", that of Signal jam and Grid sweep as "Grid blocks"; both were "Grid".
- The contract board follows reputation (D58). No contract is above the ceiling, 2 for a new outfit. A board draws an employer by its share of the templates, a difficulty from the offers of the standing with it, and one of its templates that covers it, or the nearest difficulty it has; no template is on a board twice while others are left. From ceiling 4 the fifth contract is easy: difficulty 1 to the ceiling minus 3, for 1 notoriety and at most 1 standing. Pay and bonuses take the standing band's factor: half from a Hunted employer, three quarters from a Hostile one.
- Standing is capped at 50 either way, and a settled contract records what actually changed. `Contracts.json` has schema version 7 and `Company.json` 16; outfits saved before can't be loaded.
- What the vehicle builder fits is a pending refit of the active unit until it is confirmed. The builder's Confirm button, above Close, and closing the builder (Close, Escape or Back) with a refit pending open the refit dialogue: each changed mount with what it removes and fits, "Weapon groups: Changed", the refit's cost and days in work, and Confirm (carries the refit out; a refusal shows in the dialogue and the refit stays pending), Cancel (puts the unit's loadout back) and Back (returns to the builder with the changes kept). A chassis card picked with a refit pending opens the dialogue instead of switching. A mission load and leaving the outfit cancel a pending refit, no other unit is swapped in while one is pending, and a mission doesn't launch with one, whatever the refit's days. `merc refit` lists the changes per mount.
- Chassis pieces carry their variant. A destroyed enemy variant leaves pieces of that variant, and a full set of them (as many as its chassis takes) assembles a bare build of it: named after the variant and recorded as built as it, with its changed mounts, traits and locked items, nothing removable fitted, a wreck at `salvage.strippedCondition`. Loot table and contract reward pieces stay pieces of the base chassis and assemble it. Pieces of different variants of a chassis and its plain pieces don't count toward each other. The after-action report (tiles and the line per kind of piece), the Unit Bay's Pieces filter and `merc debrief` name variant pieces by the variant's designation. `Company.json` is version 14 (chassis pieces and debrief salvage with their variant); earlier versions aren't read.
- Chassis pieces no longer assemble on their own. Claimed salvage adds pieces to stock, and a chassis piece tile in the Unit Bay's Pieces filter has "Assemble", enabled with a full set in stock: it uses one set and builds the stripped unit, free and immediately, and the Unit Bay shows the new unit under Units. The after-action report shows each kind of piece in the pool as "<name> <in stock and picked>/<a full set>" and no longer lists assembled units. `merc pieces [assemble <chassis-guid>/[<variant>]]` lists the chassis pieces and assembles a unit.
- A starting scenario's stock can't name JSON-modded items. `merc scenarios` lists each pick with its options and weights; `merc new` takes `scenario=<id>`, founds as the New Game window does and reports what the picks drew.
- `dump-state` shows `outfit-session` (the loaded slot, or `none`) in place of `merc-mode`, and the startup self-check lists the save root redirect and the session flow under the feature "Outfit sessions".
- Squadmates on Follow keep a rough formation around the leader instead of bunching up behind it: each holds its own slot on an arc behind the leader's heading, spread one follow distance apart, and keeps it for the mission. Where walls leave no room at a slot, the squadmate keeps station in a column behind the leader. While the leader stands still and no opponent is near, squadmates roam between reachable points near their slots, apart from each other; they close up to their slots when the leader moves off, and engage and hold as before. Tanks and wheeled vehicles roam to points ahead of them. `AiTuning.RoamRadius` (8) sets how far a vehicle roams; the `ally` status line shows each vehicle's slot, roam offset and goal. Enemy-side vehicles follow their goals as before.
- Damage colours follow the condition in steps: green from 85%, yellow from 65%, amber from 40%, orange from 20%, red below, and grey for a destroyed part. One rule (`DamageShades`) colours the chassis pictures and the schematic doll, the hull and section percentages on the HUD, the squad strip, the Unit Bay and the after-action report, the condition badge of unit tiles in the Unit Bay and the squad selection, and the Condition row of the Unit Bay's detail and the squad selection's unit card, which showed low condition in the game's negative colour. A unit at 55% reads amber instead of green.
- In-game text is terse: buttons, headers and row names are title case ("Found Outfit", "Wait Until Next Event", "Open Vehicle Builder"); disabled controls, empty lists and status lines lose their explaining sentences ("Short 3,500 Scrip: bankrupt on Day 31 (month 2)" replaces the bankruptcy warnings, a wreck's state reads "Wreck", unit fates read "returned", "recovered as a wreck" and "lost"); refusals keep only the reason ("Engineering bay busy (2 jobs)."); briefings no longer restate the objectives and terms the contract details list; trait descriptions and the Sight Unseen blurb no longer explain their effects.
- Each human faction has its own theme, builds and bosses; no build is in two factions (D61).
- Faction catalogues: the United Earth Empire's HEV-E S-1 also fills assault slots. The United Earth Empire adds the HT C32 E-1 (tier 3, assault and fire support, from difficulty 4) and the Goblin E-1 (tier 3, assault, from 6). The Coalition's Technical B-1 also scouts, and the Dune raiders add the Badger S-1 "Scrapheap" (tier 1, line, threat 10). HIVE units of tiers 1 to 3 come in two difficulties below the game's `MinThreatLevel`, at least 1: HIVE Haven fields fire support from difficulty 3 and the Peacekeeper from 5, HIVE Industrial the Lifter-RK from 1, and its Anchor group also fills line slots. The tier-4 bosses keep their difficulties.
- From difficulty 4 a garrison's guards may be a vanguard, next to patrols and pickets: a tier-3 assault, line or fire-support unit with a light escort, within the same budget. Garrisons hold tier-3 units more often and of more kinds (a Militia start at difficulty 5 in 56% of draws instead of 35%, of five entries instead of two) and field up to two units fewer. A squad pattern takes a `minDifficulty`, the lowest difficulty a spawn picks it at.
- A defence contract's waves send their heavy unit from difficulty 4 instead of 3.
- Traits are defined in `traits/`, one file per target (`target`: `unit`, `weapon` or `module`): `traits.json` is `traits/units.json`, and `weapons.json` and `modules.json` are empty. Every file in the folder is read, a trait id is used once across them, and an effect kind the file's target doesn't take is an error. The error of a duplicate id names both files, and that of an unknown effect kind lists the kinds of the file's target. A chassis variant takes unit traits only, and item traits have no `description`.

### Fixed
- Stuck AI tanks and wheeled vehicles that were reversing back off forward instead of into the obstacle.
- Leaving a mission no longer fails its destroy objectives with an error in the log.
- Squadmates and force vehicles are placed on walkable ground within the map, not beyond its border.
- AI vehicles' launchers set their shells off at their own target's distance and their guided missiles steer to it, instead of following the player's pointer.
- Weapon and module stats scaled by an item variant's effects (reload time, fire rate delays, spread, recoil, module strength and weight) are rounded to five significant digits, so the game's stat panels read "0.88" instead of "0.8800001". Magazine and damage are unchanged.
- Defence sites, the squad's drop beside them, site turrets and artillery, guard posts and drop pods stay on the map. Near a map's edge they could land on the walkable ground beyond it, past the border.
- Failed objectives lose their markers.
- Checkpoint strike's region is the Canyons, as on the strategic map.
- The vehicle builder's top speed includes the unit's speed traits, as the spawned unit and the hover cards' Top Speed have it; the weight modifier beside it stays the change the loadout's weight makes.
- Garrisons contest their contract's objectives: the garrison recipe's first start spawn guards posts at the objectives and its second patrols between them, instead of both holding the sectors' defend points, which on large maps could lie far from the objectives.
- Distances to HIVE units are measured where the unit is, not where its core object stayed (`EnemyUnit.Position`): `merc-mission kill` picks the nearest units and `merc-mission enemies` lists them where they are.
- The Militia fields the Uhlan A-3 "Sandpiper" and the L1A1 R-3 "Drumroll" again: both are offered only to starting scenarios, so the market doesn't price them and contract boards left them out of the Militia's catalogue. Their catalogue entries set their threat (39 and 66). A shipped-content test fails a faction entry whose variant the market doesn't sell and that sets no threat.
- Defence contracts can be held. In a contract with a required protect objective the squad drops beside the sites instead of at the map's spawn point, and the contract's force spawns at spawn points 175 units or more from the standing sites (a defending squad also with its sector's defend points), so the attackers no longer start next to the depots. Drop pods that content sends near a place still land near it.
- Briefings agree with plural faction names: "Holdout settlements want a score settled", "Dune raiders send a squad". A faction file's `"plural": true` marks a name that reads as a plural (the Hauler convoys, the Holdout settlements and the Dune raiders), and a briefing line writes a verb or pronoun agreeing with a faction as a form, `{target:has|have}` or `{employer:its|their}`. A shipped-content test fails a line that follows a plural faction name with a singular verb.
- `force status` shows the distance of hunting and assaulting vehicle forces from the player's unit or the nearest protect site instead of NaN.
- The two-armed CR-RK-34 Scavenger of Scavenger hunt leaves salvage: a loot table like the other Scavengers' (Scout Cannon, MRL10, Falcon pieces).
- The escape menu no longer shows a second version line half hidden behind Continue.
- The fighting distance of enemy vehicles counts the damage of their cluster weapons' sub-munitions, and `foe status` shows it.
- "Kill squad" and "Reinforced" on a contract's row are no longer cut off at the row's right edge.
- The sites of a protect objective and the spots of a work objective no longer stand on one another near a map's edge.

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

[Unreleased]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.13.0...HEAD
[0.13.0]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.12.3...v0.13.0
[0.12.3]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.12.2...v0.12.3
[0.12.2]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.12.1...v0.12.2
[0.12.1]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.12.0...v0.12.1
[0.12.0]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.11.0...v0.12.0
[0.11.0]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.10.0...v0.11.0
[0.10.0]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.9.0...v0.10.0
[0.9.0]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.8.1...v0.9.0
[0.8.1]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.8.0...v0.8.1
[0.8.0]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.7.0...v0.8.0
[0.7.0]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.6.2...v0.7.0
[0.6.2]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.6.1...v0.6.2
[0.6.1]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.6.0...v0.6.1
[0.6.0]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.5.2...v0.6.0
[0.5.2]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.5.1...v0.5.2
[0.5.1]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.5.0...v0.5.1
[0.5.0]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.4.2...v0.5.0
[0.4.2]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.4.1...v0.4.2
[0.4.1]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.4.0...v0.4.1
[0.4.0]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/MaxWasUnavailable/MercHavoc/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/MaxWasUnavailable/MercHavoc/releases/tag/v0.1.0
