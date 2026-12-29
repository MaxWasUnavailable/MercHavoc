# Map layouts

Every `*.json` file in this folder is a hand-made map: the pieces it places in the scene of one of the game's maps, its shell, and the places contracts use. A template plays on it with `"layout": "<id>"` in place of `map` (`../contracts/_format.md`).

A layout with a problem is left out, with the templates on it, and the BepInEx log names the file and the problem, with the line for a piece, a wreck, a lamp or a stretch of water. The same goes for one that names something its shell turns out to lack as it is built: the log names it, that mission is played on the shell's own map, and contracts on the layout aren't offered until the game is restarted.

Coordinates are world units from the bottom left corner of the map, `[x, y]`; rotations are degrees counterclockwise. `id`s of parts are free text, shown in problems. Fields marked * are required.

## The map

| Field | |
|---|---|
| `id`* `name`* | content id, and the name on the board, in briefings and labels |
| `shell`* | the map scene it is built in; `../map-shells.json` lists what a layout can use of it. The scene's look, light, weather and missions come with it |
| `width`* `height`* | 300 to 700. Terrain can reach 20 beyond the edge; all of it is black from 10 on |
| `ground`* `road`* | colours (`#RRGGBB`) of the picture on the tac map and the board. Floors, walls, pieces, rocks and water have fixed colours |
| `clearGround` | `true` takes away what the shell has painted on its ground, such as a city's streets. Its ground texture stays |

## Terrain

| Field | |
|---|---|
| `rocks` | `points` of the outline, `round` from 0 (straight) to 1. Rocks that close the map off reach about 10 beyond its edge |
| `water` | `points` of the outline, straight from one to the next. No unit gets onto it, hover units included; shots and sight cross it. It covers lines and floors, so a bridge or a pier is a gap in the outline or between two shapes. Shapes that touch show an edge between them: draw one shape. No place may be on it, and enemies enter 20 or more from it, since one that appears on water stays there |
| `lines` | `name` of a line of the shell, `points`, `width` (1), `closed` for a painted outline, `road` for a road on the picture. List what lies on top later: rails after their sleepers. An open line bends through its points: draw a kerb as straight lines of two points each. A city shell's sidewalks, squares and hazard stripes are `closed` lines too, named by their profile (`SpriteShapeProfile_MegaCity_...`), and lie over its paving |
| `pieces` | `name` of a piece of the shell, `x` `y` of its centre, `rotation`, `scale` |
| `buildings` | a copy of the piece `template`, painted anew around `x` `y`: `legend` (`"#": "wall:<tile>"`, kinds `wall`, `window`, `floor`), `rows` of its characters and spaces from the top, `cell` units a character (1; steps of 0.25, and 2 for a floor's tiles), `under` for the floor tile under walls and windows. A floor without rows takes `size` `[width, height]` and one legend entry. A template of the city shells hides its copy more than 200 from the camera, by its corner, so lay their long floors in stretches of 80 or less. With the template `GroundTilemap`, floors pave a city shell's own ground instead, each over those before it and at any size: first the whole map, 10 beyond its edges, then the roads. Its tiles are 2 wide, so keep their edges on even numbers. The shell's `roadTiles` show as roads on the picture |
| `wrecks` | a destroyed `unit`, a chassis by its name in `../map-shells.json`, at its own size: `x` `y`, `rotation` (at 0 it faces right), `burn` from 0 to 1 (1), `tint` to multiply its colours with (`#FFFFFF`), the parts it lacks (`without`) and those out of place (`moved`: `part`, `x` ahead and `y` to the left of its place on the unit, `rotation`). A part takes the parts on it along. Hulls and turrets are solid, small parts aren't. A scorch mark or a glow under it is a piece of its own; a lamp under a hull gives its light and its bulb isn't drawn |
| `lamps` | the game's lamp in the ground at `x` `y`, on any shell: `size`, how far its light reaches (10, up to 20; the game's own are 10 and 5), and `colour` of the light (`#FF7A00`, the amber of the game's own). Units, shots and sight cross it, and nothing puts it out. Walls and wrecks throw shadows in its light. No lamp may be on water; one on the bank lights the waves in front of it |
| `compounds` | `pieces`, `lines` and `buildings` around `x` `y` in units of their own, turned together by `rotation` |

## Places

| Field | |
|---|---|
| `spawns`* `exits`* | where the player's unit starts and the extraction is; one is picked |
| `sectors`* | `name`, `area`, `spawn` (where enemies enter, 30 or more from the map's edge), `defend` (what they hold, and where contracts place things), `connected`, `priority` (2). Templates and forces name them as `sector:<name>` |
| `convoys` | which a convoy template needs: ways a column can take, each from its start to its end; a contract picks one |
| `escort` | the way of the mission's Tortoise, from its start to its last point |
| `targets` | places for the targets of a mission's own objective, by its asset name, one for each target (`[]` for an objective without any, such as an elimination). A template can use only the mission objectives listed here, and an escort only with an `escort` way |
| `imports` `guns` | units copied from other scenes, by name and scene, and where they stand, out of order. An import adds 2 to 3 s to the loading screen of the layout's first mission |

Every spawn needs a sector spawn 175 or more away, which is how near to the player's unit enemies enter.

## Writing one

1. **Pick the shell.** In a mission on it, `layout pieces` (debug channel) lists its pieces with the size of their solid parts, its lines and its tiles. Add what the layout uses to `../map-shells.json`; a piece that stands low or isn't solid has `[]`, and a gate has the width of its opening as a third number, which the picture leaves open. `layout unit <chassis>` gives the entry of a chassis for wrecks; list only chassis the game mode already shows.
2. **Draw the plan to scale** before placing anything: areas and what each is for, lanes, cover, start, extraction, sectors, objective places. Things worth measuring: no long straight views (the game's maps average 50 to 90 units), two ways or more into every place, 30 free units where a fight is meant to be, 175 units between defence sites and the enemies' entries.
3. **Write the rocks and roads first**, then the compounds, then the dressing. Rocks alone make most of the map.
4. **Build it**: give it a place in a sector (`../world.json`), put a template on it, `merc contract template 0 <id>`, accept and deploy. `layout reach` checks that every place can be reached on the small, medium and large units' grids; `layout shot <name>` saves a picture of the whole map.
5. **Play each mission type** it serves. Contracts turn the map by 180 degrees on half their runs, so texts name no compass directions.
