# 06 — Custom and procedural maps

**Exploratory (D11), turned maps in D59, hand-made maps in D84** · feeds mission variety ([05](05-contracts.md))

Marks: *[game]* tried in the running game, *[code]* read from the decompiled code only.

## How a map is built
Structure of the 25 map scenes as `dump-map` (DevTools) writes it *[game]*:

- **Terrain is free-placed objects.** Every map has a `Layout` root: map borders, ground textures with stamp sprites and path shapes, and `RockShapes` and compounds beside them. Rocks are `SpriteShapeController` splines with a `PolygonCollider2D` and a `LightCollider2D`; roads are sprite shapes without colliders; props (`O_*`) are sprites with colliders and health.
- **Tilemaps are the buildings and walls, one small set each,** rotated at any angle: a floor, a `WallsTilemap` and a `WindowsTilemap`, 70 to 1,406 tilemaps a map; five in six window maps are switched off. Cells are 0.25 units for walls and windows (cells of 1 in a grid scaled by 0.25; Megacity's `AOGrid`s too) and 2 units for floors (scale 1), read on six maps; the grids stand mostly at quarter turns, on Sandy Road mostly not. A map has 5 to 28 tile assets, all plain `Tile`s. Walls and windows each carry a `CompositeCollider2D`, a `DestructibleTilemap` (`Start` sets the composite to manual generation, `FixedUpdate` rebuilds it after damage) and a `LightCollider2D`; the `LightTilemapCollider2D`s some of them have are disabled on every map.
- **A\*:** three `GridGraph`s of 700×700 units (nodes of 1, 2 and 4), whatever the map's bounds, scanned in `AstarPath.OnEnable` (`scanOnStartup`, no cached graph). The tutorial scene has five smaller ones. Game code never touches `AstarPath`; destruction updates it through `GraphUpdateScene.Apply` (`DestructibleGraphUpdater`). A full rescan takes 0.3 s on Sandy Road and 0.4 to 1.6 s on Dune Gateway. Mill has the most `GraphUpdateScene`s (1,822), then Dune Gateway (1,532), Grid (1,511) and Small Town (1,200).
- **AI:** one `AICommand` with `AICommandSector`s (spawn, defend and beacon points, a `PlayerTrigger` polygon) and `WaveSpawnArea`s. `AICommandSector.Awake` collects the points from its children; `AICommand.Start` fills the sectors.
- **Camera:** `CinemachineConfiner2D` on a polygon from (0, 0) to the map's size, from 350×250 and 550×200 up to 700×700 (the tutorial's is 250×200 from (100, 50)).
- **Tac map:** `TacMapHandler.SetMapImage` shows `MapData.MapPreview`, one pixel per unit, origin at the bottom left. The image is an asset: `MinimapGenerator` and `CameraMinimapGenerator` are editor tools (context menu; the latter switches itself off in play mode). `MissionInformationPanel` and `MissionPanelHandler` show the same image in the menus, so a changed one shows there too while it is set *[code]*. The radar works from markers alone.
- **Not in use:** `ShadowMeshGenerator` is in no map. `DestructibleTilemapAO` is in the two Megacity maps only. `RandomObjectSpawner` has no runtime code *[code]*.
- **Prefabs aren't loadable on their own:** buildings and props are instances baked into each scene, so a map can place only what its scene holds, or what is copied from another scene (below).

## What can be rebuilt
Everything is done on `SceneManager.sceneLoaded`, after the scene's `Awake` and `OnEnable` and before its first `Start`. Times are ranges over the maps built on Sandy Road (350×350 and 600×450), Frozen Wastes (400×400) and Forest Factory (402×500) *[game]*:

| Part | How | Result | Time |
|---|---|---|---|
| Clearing the shell | switch off the layout's groups; keep borders, ground texture, managers | works; objective targets standing in the layout have to be moved out first, as `AssassinationTarget` counts an inactive target as destroyed | 4–65 ms |
| Rocks | copy one, set its spline, `BakeMesh().Complete()`, `BakeCollider()` | drawn, solid, cast light shadows | 3–20 ms for 5–73 |
| Buildings, walls, props | `Instantiate` the scene's own object at a place and angle | drawn, solid, lit, destructible; damage updates the A* graph | 25–150 ms for 11–83, 2–3 ms for 3 |
| New buildings from tiles | copy a building, clear its tilemaps, `SetTiles` with the game's tiles by name, `ProcessTilemapChanges` | same as above; a copied grid reports its cell size only once it was switched on | 87–147 ms for two buildings |
| A* | `AstarPath.Scan()`; `GridGraph.SetDimensions` for other sizes | all three grids; units path | 200–480 ms |
| Sectors | reuse and copy `AICommandSector`s, set their points and polygon, `AICommand._sectors` | forces spawn and hold them | 11–27 ms, with spawns and targets |
| Player spawn, exits | `MissionPlayerSpawner._spawnPoints`, `_exitPoints` | works | |
| Objective structures | move `ObjectiveTarget.Target` | markers, tac map, radar and counters follow | |
| Light occluders | `LightCollider2D.Initialize` | works | 1 ms |
| Tac map image | draw the walkable nodes into a texture, set `MapData.MapPreview` | works, visibly cruder than the game's own image; the asset's own image has to be put back | 12–20 ms |
| Bounds | confiner polygon, grid dimensions, `MapBorder` objects | 350×350 to 600×450 and 402×700 to 402×500 work | |
| **Whole map** | | | **340–745 ms**, on top of the scene's load |

- Renderers that haven't been drawn report no bounds, so pieces are measured by tilemap cells, sprites and spline points.
- A moved or copied composite collider needs `GenerateGeometry` before the scan.
- Frame times on a generated map have the game's own median (6.9 ms); one sample of a built map had a longer tail (p95 13.9 ms and at most 83 ms, against 6.9 and 10.5 on the map as made).
- **Pieces from another map's scene** *[game]*: an additive load with its roots switched off at once, copies kept under an inactive object that survives scene loads, then unload: 2.9 s and about 100 MB for nine city buildings from Small Town, which then stood on Sandy Road. No exception in the log. Copying a whole `Buildings` group kept about 540 MB.

**Seeds** *[game]*: the same seed gives the same A* graph hash on repeated loads and across game restarts. What the game draws itself isn't seeded: `MissionPlayerSpawner`, `MissionObjective.SelectTargets` (in `Awake`, before the map is built) and the sectors use `UnityEngine.Random`.

**Saves** *[code]*: missions aren't saved while they run, and an accepted contract is kept in `Contracts.json`, so a save needs the map's version or the layout's name; a generated map needs its seed and the generator's version, and a changed generator changes the maps of accepted contracts.

## What contracts need from a map
- A `MissionHandler` whose `_missionData` is the selected mission (`MissionHandler.Start`), with its `MissionPlayerSpawner`, extraction and tac map markers: the shell scene brings them, so a map is played as one of its shell's missions.
- `MissionData.MapData.MissionScene` names a scene of the build. Objective targets refer to scene objects; those can be moved.
- Sector spawn points 175 units or more from the player's unit (`SectorSpawnPoint._minPlayerDistance`), and D53's 175 units from the sites. On a generated 350×350 map the road depot defence took its sites, dropped the squad 37 units from them and fielded its start 180 to 199 units away *[game]*. Maps under about 350 units a side leave little room for this.
- Objective spots (D55), reach, recover and protect places come from the sectors' defend points and the targets, so they follow the layout.
- Game mode objectives (destroy, survive, reach, recover, protect) need nothing of the map's own. The escort objective's `EscortController._escortPoints` and `CaptureTarget`'s drone exits are scene objects that have to be laid out with the map *[code]*.

## Approaches

| Approach | Result | Gives | Effort | Risk |
|---|---|---|---|---|
| **Turned** by 180° | In the game mode on every map the contracts use ([05](05-contracts.md), Turned maps; results below): 0.04–0.8 s, the same walkable nodes, the game's own tac map image turned *[game]* | a second ground for each map that keeps the hand-made layout and its lettering | S | Low: names of compass directions have to be kept out |
| **Mirrored**, or turned and mirrored | Sandy Road in both: 21–24 ms and a rescan of 0.3 s, the same walkable share; on the mirrored one 290 tiles were destroyed and the A* graph followed. Mill, a dense town, mirrored: 205 ms and a rescan of 1.0 s, 96.5 % of the medium grid reachable, as on the map as made *[game]* | two more grounds a map | S | Low, but lettering (bay labels, floor numbers) and one-sided sprites are reversed |
| **Light randomisation** | Seeded spawn, exits, sector points and objective structures on clear, reachable ground: 400–450 ms *[game]*. Removing and turning buildings leaves their ground marks | a new fight on known ground; structures land in the open and lose the meaning of their place | S | Low to medium; placement needs rules (near a compound, along a road) |
| **Custom maps as data** | Hand-made layouts from JSON, and from a hand-written file in Tiled's format with object layers (polygons for rocks, named points for pieces, points for spawns, exits and targets) *[game]*; the Tiled editor itself was not used | In the game mode, from JSON (below): one good map a layout; the mission types its shell's missions allow | 0.5–1 day a map, 1 day with a plan and checks of its own | Medium: pieces are tied to the shell scene's; no preview outside the game |
| **Painted buildings** | Rows of characters painted with the game's wall and floor tiles: a fort the AI fought in *[game]* | buildings the game doesn't have; in the game mode with the layouts | S | Low |
| **Generated maps** | Rocks, ridges, compounds, cover, sectors and sizes from a seed on desert, snow and forest shells *[game]*. Plays, but sparse and alike: 9 of 17 objective structures placed on Frozen Wastes and 9 of 39 on Forest Factory, buildings across the map edge on a 600×450 map | unlimited seeds, about one kind of map a biome until more rules are written | L to make them good | High: quality |
| **Stitched compounds** | Swapping Dune Compound's four compounds: three overlaps, 17 rocks removed, reachable *[game]* | little: compounds are 120–250 units across and fit few places | M–L | High: seams, ground marks, sector shapes |
| **Asset bundle scenes** | Not tried: needs a Unity editor of the game's version (6000.0.59). The bundles couldn't refer to the game's sprites and prefabs, which would have to be bound at runtime or shipped, and the latter isn't allowed *[code]* | free-form maps with own art | XL | High |

Samples of 300 points a map (small grid): mean sight 64.6 and free radius 14.3 units on Sandy Road, 72–78 and 13–14 on generated maps, 75 and 15.6 on the layout in Tiled's format. Path length over straight line doesn't tell maps apart: a trip on open ground already averages about 1.27 on that four-neighbour grid, Sandy Road and its versions 1.33–1.46, the mirrored Mill 1.30, generated maps 1.29–1.31. Where reachability was measured (Sandy Road as made and changed, Frozen Wastes generated, Dune Compound with its compounds swapped) at least 99.3 % of each grid's walkable ground is reachable; on the Mill it is 96.5 % of the medium and 97.4 % of the large grid mirrored, 96.5 % and 97.8 % as made. It wasn't measured on Forest Factory.

Turned maps, in the game mode: on the 22 map scenes the contracts use, the small grid has the same walkable nodes as the map as made and the other grids the same but for at most 17, every spawn, exit, sector, objective, collection and escort point is at its turned place, and no unit on the move was stuck over 10 s. Turning takes 38 ms (Sandy Road) to 0.43 s (Mill) and 0.83 s (Grid), the graph updates the scene has queued as it loads included. All four escort missions were followed to their end, and two assassination targets that stand on the map stood and moved there. Frame times are those of the map as made: Mill means 9.6 and 9.6 ms as made, 9.8 and 9.5 turned, Grid 8.5 both (median 6.9 throughout).

Units were watched for 12 to 25 s a map, so "nothing stuck" is a short sample: every unit with somewhere to go moved 2 units or more, except two Augers at a painted fort's gap during a fight, which may have been holding to fire. A squadmate reported itself stuck once on a generated map and went on, and the count on the generated map's defence found no path agents.

Not tested: a full contract played to the end by hand on a changed map, assassination targets that stand on a mirrored map, long missions with many buildings destroyed, and play on a modest machine.

## Hand-made maps in the game mode (D84)
A layout is a JSON file in `Content/maps/`, described with a guide in `_format.md` there; `Content/map-shells.json` lists the pieces, lines and tiles the layouts use of each shell scene, with the size of the solid parts. A contract template names a layout in place of a map (`layout`), takes the map's name from it, and its contracts store the layout's id (`Contract.Layout`).

- **Core** (`MercHavoc.Core.Maps`): `MapLayoutFile` reads the layouts, checks them against the shells (`MapShellFile`) and unfolds their compounds. A layout with a problem is left out and logged; `ContractFile` then leaves out the templates that name it, and those whose mission objectives have no targets in the layout or whose places name a sector it lacks. Enemies enter 30 or more from the map's edge, since their groups appear up to about 20 from their spawn point and the grids end at the edge.
- **Building** (`BuiltMap`, `MapBuilder`, `ShellPieces`, feature "Hand-made maps"): on the first `sceneLoaded` of the contract's mission scene, before any `Start`.
  - `ShellPieces` finds the scene's pieces by the names layouts use: buildings by the outermost object named as one, props (`O_*`), ground stamps and decals by sprite, lines by name or by profile and colour.
  - Everything the layout names is looked up, and the mission's targets counted against its places, before anything changes. What is missing is logged, the layout is refused for the session (`MapLayouts.Refuse`), its templates aren't offered, and the mission is played on the shell's own map. A build that fails halfway fails the mission, as missing objectives do.
  - `ShellPieces` takes the houses inside a block of buildings (`Buildings_12`, `AngledBuildings`) one by one, after those that stand by themselves, so a name stands for the same object with and without the blocks.
  - **Water** (`WaterSurface`) is a solid outline without a light occluder on the game's layer 11, `IgnoreProjectile` (`MapLayers.Water`). *[game]* That layer collides with both sides' units (6 and 9) and with neither side's projectiles (7 and 10), and no `LayerMask` of the game's shots, explosions, detectors and brains has it. The three grids get it on their collision mask, which closes them there, keeps them closed when destruction updates them, and has the squadmates' steering go round it. The mod's checks for ground to stand on count it (`GroundSpots`, `AiVehicles.FreeSpotNear`, a convoy escort's station, `DropPodHandlerPatch` for the game's own pods), its checks for sight don't. An enemy put on the water stays there, so the format keeps entries 20 away. The game's support drones are units that path on the grids: they fire across water and fly round it.
  - **The look of water.** *[game]* The game lights a map by one picture of its light (`LightMainBuffer2D`), a quarter of the screen's size and brighter than white near a lamp, which it multiplies over everything below `Effects`/20000. Its ground has 8 pixels a unit. The water is drawn with shaders the game has loaded: three patterns of waves (`WaveField`, made once a session) drift against each other and are multiplied on the screen, then multiplied by the light picture twice. With the game's own pass the glints follow the light to the third power, so they show round lamps, headlights and fire and hardly at night's own light. The colour of the water is added after them, unaffected by the waves. The shore (`WaterShore`) is painted in tiles of 64 units along the edge: silt that thins out into the depth, the edge's shadow, a damp strip of ground. In a view full of water the frame time was the same with and without it (median 7.1 ms).
  - The shell's layout groups are switched off but for borders, lighting and ground texture. The kept ground groups also hold a city's streets (tilemaps and sprite shapes), which go with `clearGround`. Objective targets, objective objects and mission objects that stand in them are moved out first.
  - Painted buildings are measured after their copy is switched on: a grid that was never active reports a cell size of 1, and a tilemap that is switched off has no grid. Sprite shapes get bounds of their own (`SetLocalAABB`): one that hasn't been drawn keeps its template's and is culled by them.
  - Sectors, their points and areas, player spawn, extraction and the escort's way are the shell's own objects, moved. A target that is a unit is moved by its `Unit` root; a collection (`DroneCollectTarget`) as a whole, with its drones' way to an entry near it (they fly along the grids). Wave areas and escort paths of the shell are emptied, so that a force's `waveArea` falls back to the sectors and a column takes one of the layout's convoys, which the contract's id picks.
  - The grids are sized to the map and scanned once. What the mission switches off until its objectives start is switched on around the scan with its components off, so the ground under objective structures isn't free; units aren't obstacles and stay off.
- **Nothing leaks:** everything built is in the scene and goes with it. `MapData`, its preview and the other assets aren't touched: the tac map's and the contract details' image components are given the layout's picture (`MapPicture`, drawn from the layout by Core at a pixel a unit, once a session), which also sizes the tac map's window and the shape of the image in the details.
- **Units from other scenes** (`PieceImports`, on `SceneImport` as imported units are, D85): a layout's `imports` are copied from their scene behind the loading screen of its first mission, and kept for the session, one copy a unit. Holloway's Pylons take 2 to 3 s and about 90 MB. A unit that can't be imported has the layout refused. Its four guns are shown by copies of the Pylon's sprites with a collider, so nothing of them works or can be destroyed; where a contract has a gun of its own (D83), that one stands instead.
- **Wrecks** (`UnitWrecks`): a layout's `wrecks` are copies of the sprites of a chassis's prefab at the unit's own size, with parts left out, turned or moved. The game itself leaves nothing of a destroyed vehicle but a walker's feet (`OnPlayerDeathEvent` switches the body off), so there is no wreck of its own to use. Each sprite is burnt a pixel at a time (`Soot` in Core: soot patches, scorched paint, holes, chipped edges) and kept for the session, so a wreck keeps the unit's pixels and isn't one flat tint. The unit's lamps and glowing parts are left out. Parts 1.2 units or more across have a collider in the shape of their sprite, which shots, sight, light and the grids meet; legs and wheels have none. The chassis, their sizes for the picture and the names of their parts are in `map-shells.json` (`units`), against which a layout is checked with the line of the mistake.
- **Turned** (D59): a built map is turned like any other. `TurnedMap` runs after the build, turns the built terrain and the places with the scene's roots, and the tac map's and the board's picture with them.
- **Debug commands:** `layout pieces`, `layout reach`, `layout shot`.

Each layout serves the missions of its shell: *Weighbridge* (Sandy Road, 440×360) installations, defence, convoy and recovery; *Cold Fork* (Ice Circle, 520×400) convoy, defence, recovery, collection and assassination; *Holloway* (PMO OS-4, 524×458) escort, defence, recovery and assassination; *Tollgate* (Dune Compound, 624×352) has places for strikes, installations, defence, recovery, assassination and convoys, and is made for frontline contracts ([17](17-strategic-map.md)); it has no contracts yet.

**Measured** *[game]*, with two or three copies of the game running at once:

| Map | Build | Places reached on every grid | Mean frame, its shell's | 95th percentile, its shell's |
|---|---|---|---|---|
| Weighbridge | 0.53–0.64 s | 39 of 39 | 8.8–9.3 ms, 7.7 | 20.8 ms, 13.9 |
| Cold Fork | 0.64–0.87 s | 67 of 67 | 11.7 ms, 11.2 | 27.8 ms, 27.8 |
| Holloway | 0.86–1.02 s | 40 of 40 | 9.4 ms, 9.3 | 20.8 ms, 27.8 |
| Tollgate | 1.08–1.66 s; 1.14–2.56 s the first time in a session | 75 of 75 | 7.5 ms, 7.0 | 12.6 ms, 13.5 |

- Tollgate burns the sprites of its twelve wrecks on its first build of a session. In the session of its 1.08 s build, Holloway took 1.25 s.
- Of Holloway's 0.9 s, a third is the scan, a quarter the copies of its 645 pieces and a tenth the painted floors. Turning adds 0.02 to 0.1 s.
- Frames are measured with the enemies taken off the map. The median is the screen's refresh (6.9 ms) throughout, and the tails are whole refreshes missed under the load. Sandy Road is the lightest of the shells and Weighbridge has about twice its props and walls: 2,449 particle systems of destructible props and walls against 1,184 to 1,550, most of them idle, whose renderers cost 0.2 to 0.8 ms of its frame. Neither light occluders, destructible tilemaps, physics nor pathfinding change the tail when switched off.
- The three shells' own missions have the same graphs, node for node, the same pictures and the same object count and memory in the menu before and after missions on the built maps.

Which hand-made maps come next is in [17](17-strategic-map.md) (Sectors). Mirrored maps and seeded places are open and not taken up. Generated maps, stitched compounds and asset bundles are not pursued (bundles for now). No extracted game assets are shipped or committed.
