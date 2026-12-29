# 17 — Strategic map: travel, sectors, encounters and the front

**Size:** L · **Phase:** P2 · feeds [05](05-contracts.md) (board), [07](07-reputation.md), [09](09-market.md), [11](11-ui.md) (Contract board), [16](16-base.md) (the walker)

Marks: *[game]* tried in the running game, *[code]* read from the decompiled code, *[sim]* from the simulations below. Everything else is design.

## Goal
The Strategic Map is the map of a mercenary company: where the outfit is, who pays, and whether the trip is worth it. The outfit's walker (D101) stands on it and travels to its jobs, four factions hold sectors and fight over some of them, the world reports what happens, small events come up on the way, and at a front the outfit fights beside an employer's own troops.

Not part of it: fuel, territory of the outfit's own, a story with named characters, moving the walker without a contract.

## Game facts
- **Outlines** *[game]*: the outlines are `UILineRenderer`s (UnityUIExtensions) under the object `LineRenderers`, next to the crosshair (`SelectedLocationLineRenderers`), in the groups `Outskirts`, `Desert`, `NorthPole` and `EndGame`. Each has its corners in `Points`, plain lists in one common space: the crosshair's, whose bottom-left corner is the origin of `MapData.MapLocation`, with x as it is and y 450 lower. Coasts are 1.5 or 2 thick, borders between provinces 0.75. All use the material `WorldMapOutlineMaterial-Subtle`.
- **They can be filled** *[game]*: joined where a line's end stops within 7 units of another, the lines enclose 39 areas besides the open sea. A `MaskableGraphic` per area with the polygon as its mesh, first among the children of `LineRenderers`, draws under the lines, with the menu's glow and grain on it. Stripes are the same mesh with a repeating texture. 36 areas took 16 ms to make, once.
- **Regions** *[game]*: the map has region notes (`LocationNote`), all active; seven have missions. The sectors beyond those seven have names of the mod's own.
- **Maps:** the map uses maps the base game plays and the mod's own hand-made ones.
- **An accepted contract without a running mission counts as abandoned** *[code]*: `OutfitContracts.Reconcile` settles it as `Withdrawn`. Travel puts days between the two, so that rule changes (Save, below).
- **Days** pass in `Company.Advance(days, upkeep)`, which resolves jobs, installations, upkeep and restocks in order. A contract's `days` pass after its mission, in `ContractBook.ApplyLastTo`.

## Sectors
Twelve: the seven regions the game plays, and five outer ones with names of the mod's own. A sector covers all the provinces the game draws in its area. The two bays and the lake between the green and the yellow coast stay dark.

| Sector | Holder at the start | Maps |
|---|---|---|
| Militia HQ | Militia, home | Arena |
| Canyons | Militia | Small Town, Canyon Checkpoint, Forest Canyon |
| Outskirts | Militia | PMO OS-4, Outskirt Path |
| **Foundry Belt** | Militia, attacked by HIVE | Forest Factory, Mill; Sawpit |
| Open Dunes | Militia, attacked by the Coalition | Sandy Road, Dune Gateway, Dune Compound, Depot, Lost Field, DEMO Compound |
| Fortress Pass | Coalition | Barbican, Crossing, Respite, Zwinger |
| Southern District | UEE | Grid Gates, Grid blocks |
| Frozen Wastes | HIVE | Frozen Wastes, Ice Circle |
| **Far Shore** | HIVE | Holloway, Slipway |
| **Copper Flats** | Coalition, home | Weighbridge, Overburden |
| **Grand Harbour** | UEE, home | Ropewalk |
| **White Shelf** | HIVE, home | Cold Fork, Overwinter |

The five in bold are the outer sectors. Three get the hand-made maps that exist, which move there, and the Foundry Belt two maps from the Outskirts; each gets one new hand-made map (below), and about four templates a map. A sector without a template to offer is still shown, held and fought over; it opens when the first template names a map in it, without a rule of its own.

### Hand-made maps
Six new ones, all in the same version, two of them made for frontline contracts. Each is built from the pieces of a map the base game plays and drawn to scale before it is built. In this order:

| # | Map | Sector | Shell | What it is |
|---|---|---|---|---|
| 1 | Tollgate, the desert front line | Open Dunes, on the way to Fortress Pass | Dune Compound | an assembly area, 200 units of open ground with wrecks and craters as cover, a compound with two gates and a breach in its wall as the second way in |
| 2 | Sawpit, the forest front line | Foundry Belt | Forest Factory | an assembly area, felled ground with two lines of trenches, a works yard behind a wall with two gates, a rail cut as the second way in |
| 3 | Ropewalk, the walled quarter | Grand Harbour | Grid blocks | wide avenues, squares, a walled centre |
| 4 | Overwinter, the ice station | White Shelf | Frozen Wastes | a closed base of four halls and three yards round a landing field, two gates and a break in the wall, open water along one side |
| 5 | Overburden, the open mine | Copper Flats | Depot | two benches and a floor inside three rings of rock, three ramps, five slides, a works, a magazine and a truck park on the rim |
| 6 | Slipway, the coast town | Far Shore | Small Town | streets that end at the water, one bridge |

All six are built: Tollgate and Sawpit have eight contracts each, two of them frontline ones, Ropewalk has seven, two of them from difficulty 1 and one from 2, Overwinter has five and Overburden and Slipway have four each, in each of the three one from difficulty 1 and one from 2.

### Content
`Content/world.json`: sectors, legs and the rules of the war.

```jsonc
{
  "schemaVersion": 1,
  "start": "canyons",
  "war": { "moves": [25, 15, 20, 15, 25], "lean": 5, "fronts": { "min": 2, "max": 3 }, "opening": 6, "rest": 4, "limit": 5, "win": 1 },
  "sectors": [
    { "id": "open-dunes", "name": "Open Dunes", "biome": "desert", "holder": "militia", "contest": { "by": "coalition", "front": 5 },
      "areas": [ [328, 228], [319, 102] ], "label": [351, 142], "stand": [455, 35],
      "places": [ { "map": "Dune Compound", "at": [454, 150] }, { "map": "Lost Field", "at": [232, 58] } ] },
    { "id": "copper-flats", "name": "Copper Flats", "biome": "desert", "holder": "coalition", "home": true,
      "areas": [ [1100, 178], [928, 45], [1105, 30], [1239, 70], [1240, 195] ], "label": [1109, 169], "stand": [1110, 75],
      "places": [ { "layout": "weighbridge", "at": [950, 60] } ] }
  ],
  "legs": [ { "between": ["canyons", "open-dunes"], "days": 1, "way": [ [262, 262], [300, 255], [330, 190], [420, 120] ] } ]
}
```

- **`areas`** names a point inside each area; the outline is read from the map's lines as it loads (`MapAreas` in Core, tested on made-up lines). So the fills follow the game's outlines exactly and no asset data is in the repository. A point in no area leaves that area dark, with a line in the log.
- **`war`** has the numbers of the rules below (`WarRules` in Core). `holder` and `contest` of a sector are the state on the founding day.
- **`holder`** is a side that holds sectors: what factions have as `holds` in their files. The two HIVE factions share `hive`, the others have a side of their own (`Holder` in Core).
- **`stand`** is where the walker stands in the sector, and where its legs begin and end. A leg's `way` has the points between the two stands. `World.Way` joins the legs to one line that ends at the stand or at a map's place, with a mark where each day ends; `Way.At` gives the point after any part of a day. A leg with `"water": true` leads over water: the walker is on the water between its two ends (`Way.IsOnWater`), and at each end it is on the shore. Its `way` begins and ends on the coasts, and the days at sea end evenly between those two points, so the walker is drawn on the water wherever in the sector its trip began or ends.
- **`places`** puts each map where its pin stands, by its name in contracts (`map`) or the id of a hand-made one (`layout`). The game's own `MapLocation`s lie within 45 units of each other in the Open Dunes, and a pin with employer, difficulty and pay is about 150 wide.
- **A template's region is its map's sector** (`World.SectorOf`). Briefings, comms and twists test the sector's name as `region`, and `{region}` is that name. A posted contract keeps the name it was posted with; its sector is looked up by its map.
- Checks: no map in two places, every sector is reached by legs, one home for each holder, contests only between hostile holders and never of a home, nobody over the war's limit on the founding day. A problem in the file means no contracts; a template whose map has no place is left out, as is the place of a layout there isn't.
- **Debug:** `merc world` lists the sectors with the days to them, `merc world way <sector>` shows the way there, and `merc world move <sector>` puts the outfit in one without days passing. `dump-state` shows `outfit-sector`.

### Colours
A held sector is filled with its holder's colour, dark; the outline keeps its own. A contested one has stripes in a brighter version of both colours with a dark gap between them, which keeps Militia blue and Coalition magenta apart *[game]*.

| | Fill | Stripe |
|---|---|---|
| Militia | `#1B3F8C` | `#2A62D8` |
| HIVE | `#7A1A1A` | `#C02828` |
| Coalition | `#8A2A84` | `#E048C0` |
| UEE | `#5A6478` | `#8E9BB4` |

Fills are 60% opaque, stripes 70%, 11 units wide with a gap of 3. The colours belong to the faction files (`colour`, `stripe`), as does the emblem (`emblem`, 11 rows of 11 pixels), which stands on the stripe colour. A faction that `holds` sectors needs all three; one that holds none has an emblem alone, which stands on grey.

### On the map
- **Fills** (`SectorFills`, a feature of its own): the lines of the four outline groups are read as the map is first shown, and `MapAreas` is kept for the session. Each sector is one `AreaFill` under the lines, drawn anew only when its state changes. The open sea, the largest area, is never filled, and an area belongs to one sector. Without the lines, or without the feature, the map works unfilled; each area that isn't found is a warning in the log.
- **Labels** (`SectorLabel`): name and emblem at `label`; a contested sector has both emblems and the front in ten segments below its name. They take the place of the game's region notes, whose container is switched off, so no note the game hides can be seen or clicked.
- **Key** (`SectorKey`, top left): the holders with the sectors they hold unchallenged, and the contested ones (`SectorTally`).
- **State:** the view draws `OutfitWorld.States`, a `SectorState` (holder and contest) for each sector id, and rests the crosshair on the stand of `OutfitWorld.Sector`. The states are the war's (`OutfitWar`), or the content's (`World.Founding`) when there is no war.
- **Offers** (`OfferPin`, `OfferList`): a pin for each at its place and a row beside the map; the selected one's row opens and the way there shows with the day each part ends. [11](11-ui.md), Contract board, has the screen.

## Travel
- **Distance is in days between sectors**: the shortest way over the legs, 0 within a sector. A leg over land is one day, one over water two, but for the bridge from the Far Shore to the Grand Harbour.

  | Days | HQ | Can. | Out. | Dun. | Fou. | For. | Sou. | Far | Cop. | Fro. | Gra. | Whi. |
  |---|---|---|---|---|---|---|---|---|---|---|---|---|
  | Canyons | 1 | 0 | 1 | 1 | 2 | 2 | 3 | 3 | 4 | 3 | 4 | 5 |
  | Outskirts | 2 | 1 | 0 | 1 | 1 | 2 | 2 | 2 | 3 | 2 | 3 | 4 |
  | Grand Harbour | 5 | 4 | 3 | 4 | 2 | 4 | 3 | 1 | 2 | 4 | 0 | 2 |

- **A new outfit starts in the Canyons.** Ten of the 14 templates from difficulty 1 are played there, and a start in the Outskirts or at Militia HQ is worth the same *[sim]*.
- **A contract's days are its work alone**: each template's `days` is one lower than with the way there in it, at least 1 (1 to 5, 2.5 on average). The board's row shows the total ("6 days"); opened, it shows travel, work, the day it is done and the pay per day.
- **Order of things:** Details, Accept, the trip, the squad selection, the mission, the work days. The squad is chosen on arrival, so a unit that is ready by then can go, and **repairs run on the way**. That is what makes distance a choice: with a worn squad a far job costs nothing extra, with a fresh one it costs days.
- **The trip** (`Journey` in Core) begins as the contract is accepted, and the outfit's calendar tells how far it has got: every day after the first is a day on the way, whatever let it pass, so Wait on the Timeline travels as well. The sector the outfit is in is the last one it reached (`Whereabouts`), and its market is the one open.
- **On the map** days pass one at a time (`OutfitContracts.TravelDay`), and the walker (`WalkerMark`) moves along the way in half a second a day. It stops where `Journey.StopAfter` says: on arrival, for a repair or refit that is done while another unit has damage and isn't in work, and when the outfit is bankrupt. It halts while the map is covered and when the tab is left. "Go On" continues. Before accepting and before going on, an upkeep on the way that the funds don't cover is asked about as Wait asks (`Company.BankruptingUpkeep`).
- **On arrival** the contract waits as long as the outfit wants to; Wait passes days there as anywhere. Deploy opens the squad selection. Giving up (`ContractBook.GiveUp`), on the way or there, is a failed contract whose work days don't pass, and the walker stays in the sector it is in.
- **The accepted contract** stands first in the list in any order, with "Under Way" or "Arrived" in place of its type, and stays pinned. The board's other offers stay as posted until it is over, and none of them can be accepted.
- **After the contract** the walker stays at the sector it was fought in, and the next board is drawn from there.
- **Pay doesn't change with distance** by itself (below, Simulated). A contested sector pays more, and that is the reason to go somewhere.

## Board
- **Seven offers**: three within a day, three at 2 or 3 days, one farther (`board.rings` in `contracts.json`). A ring without a template that keeps to the limits of D63 passes its places on to the next one, and the last ring to the one before, so the limits hold over the whole board and it is never short. From ceiling 4 the easy slot is the last of the first ring. `ContractGenerator.GenerateBoard` takes the days to a template; the draw is in [07](07-reputation.md), Board.
- **Who posts:** an employer's weight is times 3 in a sector it holds, times 2 in one it attacks. **Against whom:** a target's weight is times 3 where it holds or attacks the sector. Neither leaves anybody out, so Haulers and Holdouts post everywhere and the raiders, who hold nothing, turn up anywhere. The weights are `board.weights` in `contracts.json` (`BoardWeights`) and count for the sector of each template: an employer is drawn by its mean weight over the templates it could post, then its template by the weight in that template's sector, then the target.
- **Frontline contracts** take a place of their ring: one for each contested sector within 5 days, at most two, the nearest first (`board.frontline` in `contracts.json`). They leave the easy slot alone, are always between the two sides of the front, and are posted nowhere else.
- **Nothing expires by distance:** a far offer only takes longer, and the row says so. The board is renewed after a contract, and once it is 7 days old while none is accepted, so it never shows a front from last month. A renewal by waiting costs a week's upkeep. A posted offer stays as posted when a front moves, as with standing (D58).
- **Comms** (follow-up): an effect `offers` on the array's levels, one more offer at 2 or 3 days each.
- **Thin places** *(shipped templates without the frontline ones, within a day / at 2 or 3 days / farther, at ceiling 2)*: Canyons 31 / 15 / 12, Outskirts 37 / 18 / 3, Open Dunes 29 / 23 / 6, Copper Flats 6 / 32 / 20, Frozen Wastes 2 / 43 / 13, Grand Harbour 6 / 20 / 32, White Shelf 3 / 8 / 47. An outfit with little notoriety that ends up in the north finds few jobs nearby, so the outer sectors' templates need two each from difficulty 1 or 2. A map is on the board once, so the first ring also needs three maps:

  | Offers short of the plan *(200 boards a ceiling, standing 0)* | Ceiling | Within a day / 2 or 3 days / farther | Reason |
  |---|---|---|---|
  | White Shelf | 2; from 3 | 2 / 2 / 3 on 86% of the boards, else 2 / 3 / 2; 2 / 4 / 1 | two maps within a day (Cold Fork, Overwinter) |
  | Frozen Wastes | all | 2 / 4 / 1 | two maps within a day |
  | Copper Flats | 2 | 2 / 4 / 1 | two maps within a day up to difficulty 2 (Weighbridge, Overburden) |
  | Outskirts, Foundry Belt | 2 | no farther one on 12 and 13% of the boards, one more nearer | few templates of difficulty 1 or 2 farther away |

  From ceiling 4 the easy slot, of difficulty 1, is never in the first ring of the Frozen Wastes, where no template within a day starts at 1.

  **Work at home** *(share of boards with an offer of difficulty 1 or 2 in the outfit's own sector; 1,500 boards, standing 0)*:

  | Notoriety | Militia HQ | Canyons | Outskirts | Foundry Belt | Open Dunes | Fortress Pass | Southern District | Frozen Wastes | Far Shore | Copper Flats | Grand Harbour | White Shelf |
  |---|---|---|---|---|---|---|---|---|---|---|---|---|
  | 0 | 79 | 72 | 8 | 100 | 100 | 10 | 0 | 100 | 55 | 100 | 100 | 100 |
  | 27 | 26 | 44 | 5 | 73 | 46 | 4 | 0 | 100 | 13 | 100 | 56 | 100 |
  | 86 | 10 | 20 | 2 | 31 | 19 | 2 | 0 | 21 | 5 | 39 | 22 | 42 |

## The war
`War` in Core: a holder for each sector and, where it is contested, an attacker and the front, 1 to 9 of 10 segments in the holder's hands. It moves once a week (day 8, 15 and so on), caught up on whenever days have passed, like the market's restock, from a sequence seeded by the founding seed and the week.

1. **Fronts move** by -2 to 2 segments (weights 25, 15, 20, 15, 25). The side with fewer sectors has the better odds: 5 points of weight for each sector between them.
2. **At 0 the attacker holds the sector, at 10 the attack is over.** Either way nobody attacks it for four weeks.
3. **A new front opens** while there are fewer than two, and at even odds while there are two: a sector next to one of an enemy's, picked more often the larger its holder and the smaller the attacker. It starts at 6.
4. **Limits:** four homes never change hands (Militia HQ, Grand Harbour, Copper Flats, White Shelf), and nobody holds or attacks for more than five sectors. So all four stay in the war and no one can win it.

**What the outfit does** counts at once, once a contract:

| Contract in a contested sector | Won | Failed |
|---|---|---|
| Frontline | 1 segment for the employer | – |
| Another one, for or against one of the two sides | 1 for the side it helped | – |

A contract helps the employer's side when that is one of the two, else the one that fights its target (`War.MoveOf`); one for and against neither, such as the Haulers' against raiders, moves nothing. It counts by the war as it stands when the contract ends. The contract's window has what a win moves under If Completed ("Front +1 Militia"). `War.Shift` moves a front apart from contracts, for encounters and testing.

Fronts are between factions hostile to each other: the Militia and the UEE fight HIVE and the Coalition, not each other, and HIVE and the Coalition fight as well. HIVE is one holder; the strain fielded is the one the map has.

**What happened** comes back as data (`WarEvent`: a front opened, a sector taken or held, a contract completed in a contested sector, with its day, sector and both sides, or a week without a change) from `War.PassTo`, `War.Push` and `ContractBook.CountIn`; the log has a line for each.

**Debug:** `merc war` lists the week and who holds and attacks each sector. `merc war push <sector> <holder> <segments>` moves a front, `merc war set <sector> <holder> [<attacker> <front>]` sets a sector, and `merc war weeks <n>` lets weeks pass without the calendar, which the war then waits for. `dump-state` shows `outfit-war`.

**What a holder changes:** who posts and against whom (Board), the market ([Market by sector](#market-by-sector)), and what encounters say. **What a contested sector changes:** 10% more pay and bonuses on its contracts (`pay.contestedFactor` in `contracts.json`, set as the contract is posted), 25% on frontline ones (`pay.frontlineFactor`).

## Market by sector
The market ([09](09-market.md), By sector) sells what the sector the outfit stands in has (D121). The rules are `sectors` in `market.json` and `market` of a sector in `world.json`.

- **Basics** are the same everywhere, at the same price, since a walker far from home has to be able to rebuild.
- **Offers** are drawn for the sector and the restock: the seed takes in the sector. They stay the same until the next restock, so leaving and coming back doesn't reroll them, and what was bought there stays gone. What the holder's catalogue fields or carries weighs 3 times as much, and each sector has slots and weights of its own, such as chassis pieces and heavy weapons in the Foundry Belt. A HIVE sector has only those.
- **Faction stock** (Militia, UEE, Coalition) shows and sells only in a sector that faction holds, from the same standing everywhere: shown locked from Trusted, sold from Favoured. In a contested sector it is the holder's. It goes with the holder at once when the sector changes hands; the offers stay until the restock. The Factions view says where a faction's stock is sold.
- **Prices:** the holder's gear costs 10% less among the offers; its own stock keeps the discount it has. In a contested sector weapons cost and sell for 15% more, and unit repairs cost 10% more. Selling pays half the price, so no sale anywhere pays more than the cheapest purchase; a file check keeps it so.
- **The map doesn't show any of it.** What a sector sells is seen in its market.

## News
One line per event, newest first, with its day: a front that opens, a sector taken, an attack beaten off, a contract the outfit completed in a contested sector, and one line of colour in a week without any of these (`WarEventKind.Quiet`, about a sector nobody attacks). The panel under the offers shows four (`OutfitWar.NewsLines`, `News.Shown`). 40 are kept with the war, as text, so they never change.

The lines are content (`Content/news.json`, `NewsFile`), written as headlines of at most 60 characters: names without an article, no full stop. They have `{sector}`, `{holder}`, `{attacker}`, `{outfit}` and `{contract}` and the forms of briefings (D64). `when` asks for a `sector`, `biome`, `holder` or `attacker`, and all lines that fit are equal, with or without one.

```jsonc
{ "opened":  [ "{attacker} moved into {sector} overnight" ],
  "taken":   [ "{attacker} took {sector} from {holder}", "{holder} pulled out of {sector}" ],
  "held":    [ "{holder} still {holder:holds|hold} {sector}" ],
  "contract":[ "{contract} job wrapped up in {sector}" ],
  "quiet":   [ { "when": { "holder": "hive" }, "text": "No radio from {sector} for three days" } ] }
```

- **Which line:** drawn from the war's seed, the day, the kind and the sector, so the news is the same after a reload, for weeks caught up late and for a war fought again. The three lines that kind of event had last are left out while others fit, so none comes twice in a row and the four on show differ.
- **Length:** a line that gets longer than 60 with the names filled in isn't picked. Only `{outfit}` brings that about, since an outfit's name can have 40; each kind needs two lines without it and without a `when`.
- **At the start** there is a line for each front of the founding day, dated that day and written with the `opened` lines (`War.FoundingEvents`, told when the war is founded or fought again).
- **Debug:** `merc war news` lists the four on show, `merc war news all` every line kept.

## Encounters
Radiant events: a short text and two or three choices. They come up at random, look at where the outfit is and what it did before, and never tell a story of their own. No person has a name in them, and what is remembered is general: the outfit helped the haulers, or crossed the raiders.

- **When:** on a day of travel (25%), a day waited (4%) or an arrival (10%), at least 3 days after the last. That is two or three a month. Each encounter comes back after 60 days at the earliest.
- **Not before a bankruptcy:** one that can cost days doesn't come up while an upkeep the funds don't cover falls due within the most days it costs (`EncounterContent.HidesBankruptcy`). No choice says that it costs days, so the player couldn't see the end coming.
- **The same after a reload:** the roll, the pick and the outcome come from sequences seeded by the founding seed and the day. One that has come up is saved before it is shown, and shows again until a choice is made.
- **It interrupts:** the days stop at that day, whatever let them pass, and the encounter's window opens over the map or the Timeline. The rest of the trip goes on after it. It never comes up in a mission or in a contract's work days.
- **The window** has the contract window's title line (who, where, travel day), the text and the choices as rows. Nothing beside a choice says what it costs or brings; its wording may hint at a risk. A choice whose condition doesn't hold isn't shown. After the pick the same window shows the outcome's sentence and, below it, what changed, as the debrief lists it, and closes with Continue. The walker stands until the contract's own Go On. The window covers the whole menu, so nothing is bought, repaired or hired while a choice waits ([11](11-ui.md), Native menu tabs).

### Format
Every file in `Content/encounters/` is read, `_format.md` there is the guide for authors, and a problem leaves out that encounter with a line in the log, as with contract templates (D64).

```jsonc
{
  "schemaVersion": 1,
  "flags": { "helped-haulers": "The outfit helped a hauler convoy", "robbed-haulers": "It took what they couldn't carry", "crossed-raiders": "It broke a raider road block" },
  "encounters": [
    {
      "id": "trucks-on-the-road", "title": "Trucks on the road", "with": "haulers",
      "at": "travel", "weight": 3,
      "when": { "biome": ["forest", "desert"], "water": "no", "standing": { "haulers": { "min": -19 } } },
      "text": [
        "Four hauler trucks stand on the road with their hoods up. Raiders came by last night and shot the radiators. The next stop is a day away and nobody wants to walk it with the load left behind.",
        { "when": { "contested": "yes" }, "text": "Four hauler trucks stand on the road with their hoods up. They drove into the shelling over {sector} and got this far on what was left of the radiators." }
      ],
      "choices": [
        { "text": "Tow them to the next stop", "outcomes": [
          { "text": "It takes the whole day. The drivers unload by lamplight and put a crate aside for the workshop.",
            "effects": [ { "kind": "days", "days": 1 }, { "kind": "standing", "faction": "haulers", "change": 4 }, { "kind": "flag", "set": "helped-haulers" } ] } ] },
        { "text": "Leave them water and spare hoses", "outcomes": [
          { "text": "Two of the four are running again before the walker is out of sight.", "effects": [ { "kind": "standing", "faction": "haulers", "change": 1 } ] } ] },
        { "text": "Help yourselves to the load", "outcomes": [
          { "text": "They watch and write down the name on the hull.",
            "effects": [ { "kind": "scrip", "amount": 1500 }, { "kind": "standing", "faction": "haulers", "change": -8 }, { "kind": "flag", "set": "robbed-haulers" } ] } ] }
      ]
    },
    {
      "id": "hauler-yard", "title": "Hauler yard", "with": "haulers",
      "at": ["travel", "arrival"], "weight": 6,
      "when": { "flags": ["helped-haulers"], "notFlags": ["robbed-haulers"], "water": "no" },
      "text": [ "There is a hauler yard at the side of the road, with a crane and a welding shop. Word about the tow got here first, and the gate is already open." ],
      "choices": [
        { "text": "Let their welders at the worst unit", "when": { "damaged": "yes" }, "outcomes": [
          { "text": "They are quick, and the seams are better than ours.", "effects": [ { "kind": "repair", "hull": 0.2 }, { "kind": "flag", "clear": "helped-haulers" } ] } ] },
        { "text": "Ask if anybody needs an escort", "outcomes": [
          { "text": "A dispatcher writes down two names and a time.", "effects": [ { "kind": "offer", "employer": "haulers" }, { "kind": "flag", "clear": "helped-haulers" } ] } ] },
        { "text": "Wave and drive on", "outcomes": [ { "text": "Somebody waves back from the crane." } ] }
      ]
    },
    {
      "id": "raider-toll", "title": "Road block", "with": "raiders",
      "at": "travel", "weight": 3,
      "when": { "biome": "desert", "water": "no" },
      "text": [
        "Two armed cars are parked across the road and a third is up on the rocks. The raiders want 1,500 Scrip to move them.",
        { "when": { "flags": ["crossed-raiders"] }, "text": "Two armed cars are parked across the road. These raiders have heard about the walker that doesn't pay, and there are guns up on the rocks this time." }
      ],
      "choices": [
        { "text": "Pay the 1,500", "when": { "scrip": { "min": 1500 } }, "outcomes": [
          { "text": "They count it twice and move the cars.", "effects": [ { "kind": "scrip", "amount": -1500 }, { "kind": "flag", "clear": "crossed-raiders" } ] } ] },
        { "text": "Drive through them", "outcomes": [
          { "weight": 3, "text": "The cars fold up under the front legs. Nobody on the rocks fires.",
            "effects": [ { "kind": "standing", "faction": "raiders", "change": -3 }, { "kind": "flag", "set": "crossed-raiders" } ] },
          { "weight": 2, "text": "There were rockets up on the rocks. Two of them hit the unit bay before the walker was through.",
            "effects": [ { "kind": "damage", "hull": 0.15 }, { "kind": "standing", "faction": "raiders", "change": -3 }, { "kind": "flag", "set": "crossed-raiders" } ] } ] },
        { "text": "Take the long way round", "outcomes": [ { "text": "It adds a day, most of it through loose sand.", "effects": [ { "kind": "days", "days": 1 } ] } ] }
      ]
    }
  ]
}
```

The three above are in `Content/encounters/road.json`, whose wording counts. `EncounterFile` reads the folder, and `EncounterContent` rolls, shows and answers an encounter by an `EncounterSituation`. `OutfitEncounters` joins them to the outfit: `ActiveOutfit.Pass` rolls after each day, and while one waits no day passes and the accepted contract stays as it is. They come up only with `OutfitEncounters.RollsInPlay`, which the window switches on as the game starts (`EncounterScreen`), and only on days the player lets pass: `merc company wait`, `merc company next` and `merc contract day` pass theirs without any. `merc encounter` lists, forces and answers them, whatever the switch says.

- **Conditions** are those of briefing lines (`FactCondition`) with the facts given from outside: `sector`, `biome`, `holder`, `contested`, `home`, `water` (on a leg over water, where the sector is still the one it left), and for the contract under way `employer`, `target`, `type` and `difficulty`; `damaged` (a unit below full hull); the ranges `day`, `scrip`, `ceiling` and `standing` by faction; `flags` and `notFlags`. A condition on the contract doesn't hold without one.
- **Placeholders** are those of briefings that have a value, and `{sector}`.
- **Effects** are a fixed catalog, as with the base (D101): `days` (1 or 2 more on the trip, or passed at once), `scrip` (never below 0), `standing`, `repair` and `damage` (hull of the worst or of a random fit unit, never below 40%), `stock` (an item or a chassis piece), `offer` (one more on the board, within a day; on the next board while a contract is accepted, since settling it clears this one), `front` (one segment here, with a line in the news), `flag`. Each but a flag has a one-line text for the player made in Core.
- **Flags** are declared with a sentence, kept with the day they were set, and an undeclared one is an error, so none is set that nothing can read. A flag can have `days` after which it lapses.
- **Checks:** at least one choice without a condition, texts of at most 45 words (choices 40 letters), a chance of every outcome, known ids. The writing rules are those of `contracts/_format.md`, and three more: nobody has a name, a choice says what the outfit does and not what it gets, and an outcome is one or two sentences.
- **Balance:** over all choices and outcomes an encounter is worth about nothing, and at most about 2,000 Scrip or two days either way.
- **Size of the first set:** 27, eight of them read a flag: `road.json` and `country.json` (on the road), `water.json` (crossings), `front.json` (contested sectors) and `stops.json` (on board and at stops). In every sector at least three can come up at each of the three moments without a flag, and at least five on the water after leaving it. The crossings come up only there, and what needs land never does. With a rest of 60 days an outfit sees few of them twice in its first half year.

## Frontline contracts
In a contested sector the outfit helps one side's own troops against the other. The type `frontline` is a ninth mission type. Its pin and its row have both sides' emblems and a band of stripes in their colours (`HolderLook.Stripes`), and the row the chip "Allied Support" beside the difficulty, in place of the type. "Reinforced" stays at the end of the line in amber, so the two aren't taken for each other. The open row and the contract window give the number of allies.

**The attack** (Compound Push, difficulty 3 to 8, recipe `front-attack`):
1. **Assembly.** The squad lands beside three or four allied vehicles, about 200 from the gate. They set off after 20 seconds or when the player's unit does.
2. **The gate** (stage 1): stay at the gate for 5 seconds without an enemy near it (`reach` with `clear`). A hunting party comes every 75 seconds, two to four times, and wears down allies that wait there alone.
3. **The yard** (stage 2): hold the yard for 60 seconds without an enemy in it. The allies drive in. A counterattack comes 20 seconds after the gate fell, from difficulty 5 with a heavy unit.
4. The allies stay and the outfit leaves by the extraction.

**The defence** (Compound Garrison, difficulty 2 to 8, recipe `front-defence`): two of three stacks of shells inside the gate have to last 240 seconds. The squad lands beside them and the allies stand at the gate, about 25 from the nearest, where the ways from three sides meet. There are no turrets. Squads come from the wave area and, after 75 and 130 seconds, from the sectors.

The stacks stand clear of the yard's fuel tanks (`O_Industrial_Storage_Fuel_Medium`), as made and turned. A tank has 100 health, takes damage from both sides' shots and explodes for 150 within 10 to layers 0, 6 and 9, which sets off the tanks beside it *[game]*. A built site is hit on a box of 12 by 12 (the whole sprite of its crate), so a tank reaches one whose centre is up to about 18 away. Six tanks beside a stack took 734 of its 900 health within a second.

A bonus objective is to keep at least half of the allies. Their loss fails nothing else.

**Who fights:** the employer is one of the two sides, a human one, and the target the other. HIVE hires nobody, so against HIVE the job is always for its opponent.

**Allies** (`AllyGroup`, `Content/contracts`: `"allies": { "share": 0.5, "count": [2, 4], "way": ["assembly", "gate", "yard"] }`, the names being points of the template, D102; in Core `AllyTerms`, and `ContractAllies` with the variants drawn for a contract):
- They are variants from the employer's own catalogue, bought by the recipe rules (`ForceGenerator`) for the template's `share` of the difficulty's budget (0.35 on Dune Compound), and spawned as enemy vehicles are (`VariantVehicles.Spawn`), on `UnitSide.Player`.
- **They push on their own** (`AllyPush` in Core): their leader is an object that goes from point to point along the pathfinding grid. It moves while half of them are within 25 of it and none is fighting, or once a fight has lasted 40 seconds. It leaves the first point after 20 seconds or once the player's unit has gone 15, and any other only once the stage of the next has begun and the player's unit is within 90. So they wait at the gate for the outfit.
- **Orders:** `Engage` while it drives, `Follow` while it stands, so they fire at what they see and don't chase it past a point. They engage only what they see (60), and go back to the leader when a fight draws them more than 45 from it (`AlliedBehaviour`).
- They deal the share of damage their faction's vehicles deal as enemies (D52, `AiVehicle.ScaleDamage`), so they aren't better than what they fight, and the enemy's budget is 60% larger than the difficulty's (`budgetFactor` of the recipe).
- **The enemy's force size (D40) counts as well**, for HIVE as for anyone, so that a frontline contract keeps D52's relation between HIVE and human enemies. The threat HIVE fields, start and reinforcements together, as a multiple of what the Militia, the UEE and the Coalition field on average (300 forces each, difficulty 3 to 8): 1.41 to 1.60 for Industrial and 1.54 to 1.77 for Haven in `front-attack` and `front-defence`, 1.36 to 1.82 and 1.61 to 1.97 in `garrison`, `picketed`, `dug-in`, `counterattack`, `waves`, `hunters`, `marks`, `cut-off` and `assassination`.
- They are no squadmates: no order row, no repair, no loss for the outfit. They have a mark on the tac map and the radar and are left out of squad orders. A notice names one that is lost.
- With more units on the map than any contract today, the living cap (`LivingCap`) counts allies too, and a frontline contract has to pass the profile (D90).

**Tried** *[game]* at a force size of 1 and the game's damage for HIVE's weapons: on Dune Compound, Militia against HIVE Industrial, the player's unit idle, assembly (306, 46), gate (318, 226), yard (318, 300). In all ten runs the allies stood at the gate after 80 to 240 seconds and none drove into the yard. What was left of the enemy's start then:

| Allies | Enemy | Difficulty 2 | 5 | 8 |
|---|---|---|---|---|
| `share` 0.5, `count` [2, 4] | budget x1.3, all guarding the gate and the yard | | 0 of 9 | |
| 0.35, [3, 4] | the same | | 0 of 10 | |
| 0.35, [3, 4] | x1.6, a third guarding, the rest defending sectors | 3 of 7, 4 of 7 | 2 of 8, 0 of 10 | 2 of 8, 1 of 18 |
| 0.25, [2, 4] | the same | | 1 of 8 | 2 of 12 |

So the damage factor alone isn't enough: a start placed at the objectives comes out to meet the allies and loses. One spread over the sectors keeps some of the yard's units there, and what comes with the second stage has to make up the rest. At a share of 0.25 there were only two allies.

With the shipped content and an idle player's unit *[game]*, the allies don't reach the gate: in the attack at difficulty 5 all three were lost on the way within 75 seconds, against HIVE Industrial (17 units, 5 of them destroyed) as against the Coalition (4 units, 1 destroyed).

With a squad that fights *[game]*, against HIVE Industrial: the attack at difficulty 5 (a Conqueror HBT, a Lancer and a Badger, with pilots) had the gate after about 55 seconds and was won after 129, with the allies in the yard and none lost.

**Maps** (points as made; the attacks are played like Compound Push and the defences like Compound Garrison, with their recipes, pay and days):

| Contract | Map, sector | Asks for | Allies |
|---|---|---|---|
| Free Passage | Tollgate, Open Dunes | the front gate (268, 204), then the yard (369, 166); the gully and the breach are the squad's second way in | from (60, 174) by the road |
| Drinking Water | Tollgate | three stacks round (369, 166) in the yard | at (374, 200), on the road between the two gates |
| Opposite Trench | Sawpit, Foundry Belt | the second trench (172, 236), then the works yard (246, 356) behind the gate | from (222, 62) |
| Pump Duty | Sawpit | three pumps round (196, 270), before the front gate | at (182, 250), behind the second trench |
| Old Key | PMO OS-4, Outskirts | the outer gate (462, 314), then the yard (326, 290) | from (640, 108) |
| Good Reception | Canyon Checkpoint, Canyons | three radio sets round (318, 98), outside the wall | at (334, 84), on the road before the gate, through which the enemy comes |
| Between the Walls | Zwinger, Fortress Pass; from 4 | the gate in the wall facing the drop, then the open corner of the yard beside it | from the drop: the three starts of `FP_Haven` are within 45 of it |
| Up the Lane | Holloway, Far Shore | the yard's gate, then the middle of the yard | from the foot of the lane |
| Daily Bread | Grid Gates, Southern District; from 4 | three stacks in a square about 180 inside the gates; in the gate itself they would block the way | on the street between the stacks and the gates |
| Winter Coats | Frozen Wastes | one pile of 1,800 health in the walled camp, off the way between its two gates | at one of the gates |

- **Guards stand 15 to 35 from what they defend**, where they see the ways to it: they fire only at what comes within 60. Farther back in the yard of Dune Compound they fired two shots in 240 seconds, at its gate 28 to 348 a run *[game]*.
- Canyon Checkpoint has no attack: its gate is a road 12 wide between fuel tanks. The tanks are 29 from the nearest radio set, and the squad can use them against what comes through the gate.
- An attack needs a mission whose starts lie together, as its assembly is one point. A defence doesn't: the squad lands beside the site.
- With several stacks the first stands on the site and the others 20 from it, to the right and above it if there is room. That doesn't turn with the map, so a site needs room to its left and below as well.
- HIVE Industrial is no target on Zwinger and Grid Gates, whose own faction is HIVE Haven. There a front against HIVE is one against Haven.
- So every sector that can be contested has a frontline contract, as made and turned.

## Save
| Document | Holds |
|---|---|
| `World.json` (new) | what is the outfit's (without the document it stands in the Canyons): the sector it stands in or set out from, the trip (contract, its map, the day it began), flags with their days, encounters met with their days, the one waiting for a choice |
| `War.json` (new) | what is the world's: seed, week, holders, contests and fronts, rest times, news, and the id of the last contract counted |
| `Contracts.json` | as today, the day the board was posted, and `Launched` on the accepted contract |

- **The war stands apart:** `War` knows no outfit; its name is only in the text of the news. The war is given the day and what a contract moved (`War.Push(today, move, contractId)`), so its state could come from elsewhere (a shared war) without a change to the outfit's documents.
- **An accepted contract is abandoned only when it was launched.** `Launched` is saved before the mission's scene loads; `Reconcile` settles a launched contract without a mission as today and leaves an accepted one alone.
- **Order of writing:** the contract's settlement first, as today, then the war with the contract's id, then the outfit. A settled contract keeps what it moved and its day (`ContractRecord.Front`), so after a crash in between the war counts what it lacks, once (`ContractBook.CountIn`).
- **The contracts decide on the trip** (`Whereabouts.Following`): after every change of theirs, and whenever they are used, a contract accepted without a trip is set out for, and the trip to a settled one ends in the sector the outfit was in on the day of the settlement. So a crash between `Contracts.json` and `World.json` repairs itself, and a day on the road writes only what any day does.
- **An encounter counts once in each document.** The choice works out the outcome and every change (`EncounterChange`) and is written to `World.json` first, with its flags, the trip's delay and what it does to a front. Then `Contracts.json` takes standing and offers, `War.json` the front and `Company.json` funds, hulls, stock and days that pass. Each keeps the key of the last encounter it has, the id and the day, so what a crash left out is applied afterwards and nothing twice. A war fought again counts the fronts of encounters on their days as well.
- **One that comes up** is written to `World.json` before the company's day is. If the game closes in between, the day hasn't passed, `OutfitWorld` takes it out of the document as it reads it (`EncounterState.WaitingOn`), and the same day rolls it again.
- **None keeps an outfit stuck** (`EncounterContent.WaitingFor`): one the content doesn't have any more counts as none and is overwritten as the next day passes, and an outfit that has ended has none waiting.
- **A `World.json` that can't be used** is copied to `World.json.unusable` before the outfit starts from the Canyons; one that can't be opened is left alone.
- **A lost war is fought again:** without `War.json`, or with one whose content can't be used, the war starts on the founding day and counts the settled contracts on their days, which gives the same war and news. Only what the debug commands changed is gone.
- **A `War.json` that can't be opened is left alone** and tried again the next time the war is needed. There is no war until then, and a contract settled meanwhile moves no front.
- **Broken content:** without a readable `world.json` there are no contracts, as without `contracts.json`; without encounters or news there are none.

## Simulated
*(The simulation of the base's prices ([16](16-base.md), The first two months) with places, trips and boards as above: 3,000 seeds a row, squad of 2 and one berth, no section repaired, no pilots and 8,000 a month for the outfit itself. The outfit picks the best pay per day, counting the days its repairs take anyway, and goes on repairing on the way. The Foundry Belt and the Open Dunes are contested throughout. Encounters come on 25% of the travel days and cost a day, cost 1,000 or bring 1,200. Means.)*

**Scraping By, from the Canyons:**

| | Contracts in month 1 / 1 and 2 | Days of month 1: travel / work / waited | Pay in 60 days | Funds on day 31 after the upkeep | Bankrupt in month 1 / by the end of 2 | Can pay the second berth in month 1 / 2 |
|---|---|---|---|---|---|---|
| No travel, 5 offers | 2.8 / 5.3 | 0 / 7.5 / 22.5 | 51,600 | 14,900 | 8 / 14% | 6 / 34% |
| Travel, work as before | 2.7 / 5.1 | 6.5 / 7.6 / 15.9 | – | 15,700 | 9 / 14% | 7 / 37% |
| Travel, work a day shorter | 3.0 / 5.6 | 7.0 / 5.5 / 17.5 | 57,300 | 16,900 | 8 / 12% | 14 / 45% |
| **and contested sectors at +10%** | 3.0 / 5.6 | 6.5 / 5.5 / 17.4 | 59,600 | 18,200 | 7 / 11% | 16 / 50% |
| at +20% | 3.0 / 5.6 | 6.1 / 5.4 / 18.0 | 62,900 | 20,000 | 7 / 10% | 20 / 55% |

**Sight Unseen** has the same shape: 13% bankrupt by the end of month 2 instead of 16%, 58,300 pay instead of 50,900, and 43% that can pay the second berth instead of 28%.

- **Travel costs a new outfit almost nothing**, because it waits 22 of its first 30 days for its one berth and now spends six of them on the road. If repairs stood still on the way it would lose half a contract in the first month.
- **About half the jobs are at most a day away, 44% are 2 or 3 and 9% farther**, 1.9 days a trip. The outfit sees 3.7 sectors in its first two months.
- **Pay for distance is left out.** With 5% a day a quarter of the jobs are at most a day away, with 10% one in seven: the farthest one is then nearly always the best.
- **The start is a little kinder**, by about 15% of pay. Most of it comes from the shorter work and the wider choice.
- **An established outfit** (ceiling 6, four berths) does 7.6 contracts in 60 days instead of 6.8 and earns 119,500 instead of 103,100. It travels 1.5 days a trip, 56% of its jobs are at most a day away, and it takes nearly none at 4 days or more: with fewer repairs to wait for, distance costs it what it should.

**With the war itself** *(the same simulation on `GenerateBoard` with the shipped templates, their places and `War`, whose fronts move and take what the outfit wins; Scraping By)*:

| | Contracts in month 1 / 1 and 2 | Days of month 1: travel / work / waited | Pay in 60 days | Funds on day 31 after the upkeep | Bankrupt in month 1 / by the end of 2 | Can pay the second berth in month 1 / 2 | Contracts in contested sectors |
|---|---|---|---|---|---|---|---|
| No war | 3.0 / 5.6 | 7.1 / 5.4 / 16.9 | 58,100 | 17,300 | 7 / 12% | 14 / 46% | – |
| The war, pay as elsewhere | 3.0 / 5.6 | 7.7 / 5.3 / 16.4 | 57,200 | 16,700 | 8 / 13% | 14 / 44% | 37% |
| **and contested sectors at +10%** | 3.0 / 5.7 | 7.0 / 5.3 / 17.1 | 59,800 | 18,100 | 7 / 11% | 16 / 49% | 50% |
| at +20% | 3.0 / 5.6 | 6.3 / 5.3 / 17.8 | 62,600 | 19,900 | 7 / 10% | 20 / 55% | 61% |

The numbers are those of the table above: 10% brings an outfit about 1,700 more in two months than no war, and half its contracts into contested sectors, where they move 1.7 segments. An established outfit earns 122,100 in 60 days instead of 118,800.

**With the market by sector** *(the same simulation, contested sectors at +10% pay; the outfit repairs where its contract was, sells its salvage there and buys nothing)*:

| Repairs in a contested sector | Repairs / salvage in month 1 | Funds on day 31 after the upkeep | Bankrupt in month 1 / by the end of 2 | Can pay the second berth in month 1 / 2 |
|---|---|---|---|---|
| As elsewhere, salvage too | 21,100 / 6,900 | 18,100 | 7 / 11% | 16 / 49% |
| +5% | 21,600 / 7,100 | 17,900 | 7 / 11% | 16 / 48% |
| **+10%** | 22,100 / 7,100 | 17,400 | 8 / 12% | 15 / 47% |
| +15% | 22,600 / 7,200 | 17,100 | 8 / 13% | 15 / 46% |

Weapons that sell for 15% more bring a new outfit about 200 a month, repairs at 10% more cost it 1,000. So its contracts in contested sectors leave it about half of the extra 10% pay; repairs at 15% more would take most of it.

**The fronts** *(`War` over 3,000 seeds of two years; the outfit moves a segment for its side on every front that side has, every week)*:

| | Sectors changing hands: first two months / a month later on | Sectors held after a year: Militia / HIVE / Coalition / UEE | Most ever held |
|---|---|---|---|
| Nobody helps | 1.4 / 0.6 | 3.1 / 2.9 / 3.1 / 2.9 | 5 |
| The outfit pushes for the Militia | 0.3 / 0.2 | 4.9 / 2.2 / 2.5 / 2.4 | 5 |
| for the Coalition | 2.0 / 0.4 | 2.5 / 2.4 / 4.8 / 2.3 | 5 |
| for the UEE | 1.9 / 0.5 | 2.8 / 2.5 / 2.3 / 4.4 | 5 |

There are two or three fronts at any time, and never none for longer than four weeks. An outfit that helped one side on every front would bring it to the limit within a year and keep it there; nobody ever falls below its home. With one segment every ten days on a single front, about what an outfit can do, its side holds 3.9 sectors after a year instead of 3.

## Where pilots and orders meet the map
- **Pilots** ([10](10-squad-ai-and-pilots.md)): the squad selection on arrival is where they are assigned. Hiring could follow the sector, as the market does. An encounter could have an effect kind for a pilot; it still names nobody.
- **Squad orders** ([10](10-squad-ai-and-pilots.md)): allies aren't addressed by the wheel. Their push could use Take Position in place of the leader that moves ahead, and Guard could take an allied group as its target.

## Steps
Each is a change of its own.

| # | Step | Needs | Size |
|---|---|---|---|
| 1 | **World content and Core model:** `world.json`, `WorldFile`, sectors, legs, ways and distances; a template's region from its map; `World.json` with the outfit's place | – | M |
| 2 | **Areas and fills:** `MapAreas` in Core, the filled graphics, labels with emblems, the key | 1 | M |
| 3 | **Board by distance:** rings, seven offers, renewal after 7 days, work days a day shorter | 1 | M |
| 4 | **Offer list and pins:** the list on the right with sorting, the opened row, pins with employer, difficulty and pay, the way there | 1, 3 | L |
| 5 | **Travel:** accept, trip, arrival, squad selection there, `Launched`, giving up, the walker on the map | 1, 4 | L |
| 6 | **The war:** `War`, `War.json`, the weekly step, contracts that move fronts, holder's weights on the board, contested pay | 1, 3 | M |
| 7 | **News** | 6 | S |
| 8 | **Encounters:** format, checks, conditions, effects, rolls, save, a debug command | 1, 5 | L |
| 9 | **The encounter window**, with the three encounters above | 8 | M |
| 10 | **Writing the first 20 to 25 encounters** | 8 | M |
| 11 | **Outer sectors:** the hand-made maps that exist in their new places, with contracts there | 1 | M |
| 12 | **Frontline contracts:** allies that push, the type and its recipe, Dune Compound as the first | 6 | L |
| 13 | **Frontline contracts on the other maps** | 12 | M |
| 14 | **The two front line maps** with their contracts | 12 | M each |
| 15 | **The four other hand-made maps** with their contracts | 1 | M each |
| 16 | **Market by sector:** offers, faction stock and prices | 6 | M |

1 comes first. After it 2, 3, 11 and 15 run side by side; 12 can start with a debug command that attaches allies before 6 is done. The version is complete with all of them.

## Verification
Core: areas from made-up lines (a line ending short, an area at the frame, an island); distances and ways; the board's rings where one is empty; the same board, war week, encounter and outcome after a reload; fronts at 0 and 10, homes and the limit of five over many seeds; a week caught up late; a contract counted once; flags, conditions and every effect at its bounds; the shipped files parse and every contestable sector has a frontline map. In game: the fills at 1920x1080 and 2560x1440, a trip with a repair that ends on the way, closing the game on the road and with an encounter open, a mission ended by closing the game (abandoned), a frontline contract at difficulties 2, 5 and 8 with the player's unit idle and fighting, and its profile.
