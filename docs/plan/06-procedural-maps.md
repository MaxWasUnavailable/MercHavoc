# 06 — Procedural / randomised maps (research spike)

**Size:** spike S–M, full feature L · **Phase:** any time after P1 · **Exploratory (D11)**

## Question
How hard is it to build or randomise mission maps at runtime?

## Findings so far
- Maps are 2D **Unity Tilemaps** with runtime destruction: `DestructibleTilemap` (+ `DestructibleTilemapAO`, `Destroyer`, `UnitCollisionDamageHandler`) calls `Tilemap.SetTile(s)` while playing, so the tilemaps are modifiable at runtime by design.
- A **minimap is generated at runtime** (`MinimapGenerator`), as are shadow meshes (`ShadowMeshGenerator`). Both suggest no baked map-specific data for those.
- Pathfinding: **AstarPathfindingProject**. Game code never calls `AstarPath.Scan()`, so graphs are probably scanned on load (an `AstarPath` setting) or prebaked. A runtime rescan is a supported A* API either way.
- AI layout is scene MonoBehaviours: `AICommand` → `AICommandSector` (`SectorSpawnPoint`, `SectorDefensePoint`, `SectorBeaconPoint`, connected sectors, `SectorCollider`) plus wave spawn areas. All of these can be instantiated from code.
- Lighting: FunkyCode Light2D with tilemap occlusion (`LightTilemapCollider`, `LightTilemapOcclusion2D`). Occluders need regenerating after tile changes.
- Scene managers (HUD, camera, `MissionHandler`, `MissionPlayerSpawner`, extraction) live in each map scene.

## Approaches
1. **Shell scene:** load an existing map, clear terrain tilemaps and sectors, generate a new tile layout from the game's own `TileBase` assets (`Resources.FindObjectsOfTypeAll<TileBase>()`, per biome), place sectors, spawns, objectives and extraction, rescan A*, regenerate the minimap, shadows and light occluders. This reuses all the managers.
2. **Chunk remix:** cut rectangular chunks from existing maps (tile data + props + sector points) and stitch them together. More hand-made feel, but chunk seams are harder.
3. **Light randomisation:** keep the maps, randomise spawn sectors, objective placement, extraction points and destructible clutter. Cheapest, and works with contracts right away.

## Spike plan
1. `dump-map` command: tilemap layers, tile asset names per layer, collider setup (Tilemap/Composite), A* graph type and settings, sector components, light occluders.
2. In a shell scene, replace the terrain with a generated arena (noise-based walls + clutter), rescan A*, spawn a sector, and check enemies path and the player can fight.
3. Report back with effort estimates for approaches 1–3.
