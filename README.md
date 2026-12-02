## Highlights
- **Procedural terrain** using multi-octave simplex noise (fractal Brownian motion) combined with a closed-form island falloff, mapped onto 3 water depths and 3 ground elevations.
- **Graph algorithms in a real pipeline**: Kruskal's MST with a path-compressed disjoint set decides *which* settlements to connect; weighted 8-directional A\* decides *how* the roads run across the terrain.
- **Constraint-based placement**: settlements respect minimum spacing, map-edge buffers and local buildable-area density; buildings are packed into each settlement with weighted random sizing and footprint collision checks.
- **Frame-budgeted generation**: all heavy work is chunked (50×50 cell blocks, per-column scans, per-path yields) and driven by a single coroutine orchestrator that reports progress to the loading UI.
- **Custom tooling**: an extended `RuleTile` with extra neighbour rules, a custom HLSL water shader, an in-game debug overlay with culling, and editor gizmos for settlement bounds.
- **Polished RTS-style camera**: zoom-to-cursor with inertia, zoom-scaled panning, edge scrolling, mouse drag and bounds clamping.
---
## Generation Pipeline
`GameManager` owns startup and chains each stage as a coroutine, so stages run strictly in order but never block a frame.
```mermaid
flowchart TD
    A[GameManager.Start] --> B[SettlementManager.Initialize<br/>inject dependencies]
    B --> C[GridData.Initialize<br/>build TileBase → TileData lookup]
    C --> D[GridScript.GenerateTerrainAsync]
    D --> D1[Noise map<br/>fBm simplex − island falloff]
    D1 --> D2[Grid cells<br/>CellScript height values]
    D2 --> D3[Tile placement<br/>water / ground / debug tilemaps]
    D3 --> E[GridData.GenerateBuildableTilesAsync<br/>scan tilemap for buildable tiles]
    E --> F[SettlementManager.GenerateSettlementsAsync]
    F --> F1[Place settlements<br/>spacing + density constraints]
    F1 --> F2[SpawnBuilding<br/>capital + weighted building packing]
    F2 --> G[GenerateHighwaysAsync<br/>Kruskal MST + A* + extra crossroads]
    G --> H[GenerateSettlementRoadsAsync<br/>perimeter roads + connectors]
    H --> I[LoadingScreen.Hide → world ready]
```
Each stage pushes a state and progress value to the `LoadingScreen` singleton (`CreatingTerrain → PlacingTerrain → CreatingBuildableAreas → GeneratingSettlements → CreatingRoads → Complete`), which smooths the progress bar and fades out on completion.
---
## Technical Deep Dive
### 1. Terrain: fractal noise + island falloff
`GridScript.NoiseFunction` samples `Unity.Mathematics.noise.snoise` over `noiseOctaves` octaves. Each octave halves the sampling scale (doubling frequency) and halves its contribution, which is standard fBm:
\[
h(x, y) = \sum_{i=0}^{n-1} \frac{\text{snoise}\big(p \cdot 2^{i}\big)}{2^{i}} - F(x, y)
\]
The falloff term \(F\) pushes the map edges into the ocean so every world is a contained island. It is computed analytically rather than sampled from a texture:
\[
F(x, y) = \frac{1}{\text{islandSize}} \left( \frac{1}{u\,v\,(1-u)(1-v)} - 16 \right), \quad u = \tfrac{x}{N},\ v = \tfrac{y}{N}
\]
Because \(u\,v\,(1-u)(1-v)\) peaks at \(1/16\) in the centre, \(F = 0\) there and rises toward infinity at the borders. `islandSize` controls how fast the land drops off.
Height values are then classified against configurable thresholds (`waterLevels`, `groundLevels`) and written to separate water and ground tilemaps with explicit sorting orders. The seed is randomised when left at `0` and offsets the noise origin, so the generator is seed-driven.
### 2. Data-driven tile semantics
Rendering tiles and gameplay rules are decoupled through `TileData` ScriptableObjects (`isWater`, `isWalkable`, `isBuildable`, tile type). `GridData` builds a `Dictionary<TileBase, TileData>` once at startup, then scans the compressed tilemap bounds with a single `GetTilesBlock` call to produce the list of buildable cells. Designers can add terrain types without touching code.
`AdvancedRuleTile` extends Unity's generic `RuleTile<T>` with three extra neighbour rules: `Any`, `Specified` and `Nothing`. It also adds an `alwaysConnect` mode so different tile families (for example grass and cliff) blend seamlessly instead of drawing hard borders. A small custom editor (`AdvancedRuleTileEditor`) renders the new rule icons in the Inspector.
### 3. Settlement placement
`SettlementManager.GenerateSettlementsAsync` places up to `settlementsToGenerate` settlements:
1. **Fisher–Yates shuffle** of the buildable tiles, which gives unbiased random candidate order.
2. **Validity check** for each candidate: outside the edge buffer, at least `minSettlementDistance` from every existing settlement, and at least 16 buildable tiles inside a circular neighbourhood (early exit once the threshold is met).
3. **Size classification** (1–3) from local buildable density, then a minimum-area check (`size² × 2` tiles) before committing.
4. **Exclusion zone**: after placement, every candidate within the spacing radius is removed from the pool, so later iterations stay cheap.
5. Bounded by per-settlement and global attempt caps, so the loop always terminates on sparse maps.
Each settlement also gets generated metadata: a procedural name built from prefix, connector and suffix with vowel-collision handling, a type (`Hamlet → City`), population and wealth derived from footprint, a defence level based on type and age, and one of nine D&D-style alignments.
### 4. Building packing
`SpawnBuilding` turns a settlement into concrete buildings:
- The **capital** is sized to the settlement and centred on its footprint. The settlement radius scales with capital size and drives both tile collection and the `CircleCollider2D` used for click interaction.
- Additional buildings use a **weighted random size distribution** that favours small buildings, with weight \((\text{capitalSize} - i + 1) \times 3\).
- Every candidate footprint is validated for being inside the radius, buildable and outside the capital. Used tiles are removed from the pool.
- **Adaptive weights**: if a size repeatedly fails to fit, its weight decays toward zero so the spawner stops wasting attempts on it.
- `BuildingManager` acts as a registry that maps each building to its grid position, size and parent settlement. The road generator relies on it later.
### 5. Highway network: Kruskal's MST + A\*
The highway system solves two separate problems:
**Which settlements to connect.** A complete graph is built over all settlements with Euclidean edge weights and sorted. Kruskal's algorithm then picks the cheapest edges that don't form cycles, using a **disjoint-set with path compression** (`FindSet`). This guarantees every settlement is reachable with near-minimal total road length.
**How the road physically runs.** Each chosen edge is routed with **A\*** over the tile grid:
- 8-directional movement for natural-looking diagonals.
- Manhattan-distance heuristic.
- A +50 cost penalty on non-buildable tiles, so roads follow land and only cross water when there is no reasonable alternative.
On top of the MST, a few **strategic extra edges** are added (up to `min(3, n/4)`), but only when the path would form a crossroad near an existing highway. Pure trees look artificial; this adds loops where they look intentional.
When a highway is placed, adjacent water tiles are converted to cliff tiles, so roads get visually coherent embankments instead of floating over water.
### 6. Intra-settlement roads on a sub-grid
Settlement streets live on a separate `Grid` and `Tilemap` that is **9× finer** than the terrain grid (`RoadGridScale = 9`), which allows thin streets between buildings. For each settlement:
1. Rasterise every building footprint into the road grid as occupied cells.
2. Draw the **capital's perimeter** first as the settlement's main ring road.
3. Draw the perimeter of every other building.
4. For each building, find the closest pair of points between its perimeter and the capital ring, and connect them with a **Manhattan step line** that routes around occupied cells.
### 7. Frame-budgeted async generation
The pipeline avoids long frame stalls without threads:
- Grid passes (noise, cells, tile placement) work in **50×50 chunks** and yield after each chunk.
- The buildable-tile scan yields every 10 columns; road and highway placement yield after each path or every ~50 placements.
- Readiness is polled with **timeouts** (for example `AreBuildableTilesReady()` with a 5-second cap), so a misconfigured scene degrades gracefully instead of hanging.
- Tilemaps are refreshed and `CompressBounds()` is called once at the end instead of per tile.
### 8. Camera controller
`PixelPerfectCameraController` provides strategy-game camera controls:
- **Zoom-to-cursor**: the camera is repositioned so the world point under the mouse stays fixed while zooming.
- **Zoom inertia**: scroll input decays exponentially (`zoomInertia = 0.85`) and is smoothed with `SmoothDamp`.
- **Zoom-scaled movement**: keyboard, edge-scroll and drag speeds scale with orthographic size, so panning feels the same at every zoom level.
- **Bounds clamping**: limits are computed from the viewport's half-extents and aspect ratio, so the camera never shows past the map edge.
### 9. Interaction and UI
- `InteractionManager` uses `Physics2D.RaycastNonAlloc` with a pre-allocated hit buffer (no per-click GC allocations). It filters hits down to the settlement radius collider and opens the `SettlementDisplayUI` panel, and clicking empty space closes it.
- `LoadingScreen` is a lazily resolved singleton with an enum-driven state machine, a smoothed progress bar, a `CanvasGroup` fade and animated status text.
### 10. Rendering and debug tooling
- **`WaterTileShader`** (HLSL, transparent queue): layers three gradient-noise samples at different scales and time offsets to animate ripples in world space, so the pattern flows continuously across tile seams. Tile edges are softly blended with `smoothstep`. A Shader Graph variant (`RippleGraph`) is included for URP.
- **`GridDebugUI`** (press `Space` to toggle): overlays per-tile height values plus FPS, visible-tile, settlement, building and camera stats. It culls by distance and screen bounds, caches screen positions, and only recalculates when the camera moves or on a fixed interval.
- **Editor gizmos** draw each settlement's radius and its buildable area during Play mode.
---
## Project Structure
```
Assets/
├── Scripts/
│   ├── Core/          GameManager (pipeline orchestration), InteractionManager (input → UI)
│   ├── Grid/          GridScript (terrain generation), GridData (tile metadata), TileData, CellScript
│   ├── Settlements/   SettlementManager (placement, MST, A*, roads), Settlement (domain model)
│   ├── Buildings/     SpawnBuilding (packing), BuildingManager (registry), RandomiseBuilding
│   ├── UI/            LoadingScreen, SettlementDisplayUI
│   ├── Debug/         GridDebugUI
│   ├── AdvancedRuleTile.cs (+ custom editor)
│   └── PixelPerfectCameraController.cs
├── Shaders/           WaterTileShader.shader, RippleGraph.shadergraph
├── Tiles/             RuleTile / AdvancedRuleTile assets
├── Prefabs/           Settlement and building prefabs (1×1, 2×2, 3×3)
├── Pipelines/         URP pipeline and renderer assets
└── Scenes/            SampleScene.unity
```
Code is organised into `Core`, `Settlements` and `Buildings` namespaces. Managers receive their dependencies explicitly, either through `Initialize(...)` methods or serialized references, rather than looking each other up globally. This makes the initialisation order explicit and visible in one place (`GameManager`).
---
## Getting Started
**Requirements:** Unity Hub with Unity **6000.0.32f1**, and Git, because one package is resolved from a Git URL.
```bash
git clone https://github.com/blightyboy/prototype-city-simulation.git
```
1. Open the folder in Unity Hub and let packages resolve.
2. Open `Assets/Scenes/SampleScene.unity`.
3. Press **Play**. A new world is generated on every run unless `GridScript.seed` is set to a fixed value.
### Controls
| Input | Action |
|---|---|
| `W A S D` / arrow keys | Pan camera |
| `Shift` | Sprint pan (3×) |
| Mouse wheel | Zoom toward cursor |
| Right / middle mouse drag | Drag-pan |
| Mouse at screen edge | Edge scroll |
| Left click on a settlement | Open settlement info panel |
| `Space` | Toggle debug overlay |
### Tuning the generator
Most parameters are exposed in the Inspector:
- **`GridScript`**: `textureSize`, `noiseScale`, `noiseOctaves`, `seed`, `islandSize`, `waterLevels`, `groundLevels`
- **`SettlementManager`**: `settlementsToGenerate`, `minSettlementDistance`, highway, cliff and road tiles
- **`SpawnBuilding`** (settlement prefab): building prefab pools per size, `baseMaxBuildings`, `buildingsPerSizeIncrease`, `radiusMultiplier`
---
## Engineering Notes & Roadmap
This is a prototype, so some trade-offs favoured iteration speed. These are the improvements I'd prioritise next:
- **A\* open set → binary heap / priority queue.** The current implementation selects the minimum node with a linear scan. Moving to a heap (`PriorityQueue<TElement, TPriority>`) reduces each step from \(O(n)\) to \(O(\log n)\). Converting `BuildableTiles` from `List` to `HashSet` would make the cost lookups \(O(1)\).
- **Fully deterministic seeds.** Terrain is seed-driven, but settlement and building placement still use the global `UnityEngine.Random` state. A dedicated seeded `System.Random` per subsystem would make entire worlds reproducible and shareable.
- **Off-main-thread generation.** The noise and graph stages are pure computation and are good candidates for the C# Job System + Burst, writing results to `NativeArray`s before a single main-thread tile upload.
- **Save/load.** Persisting the seed and generation parameters, rather than the whole world state, would be enough to restore a world.
- **Decoupling and tests.** Extracting the pure algorithms (noise, MST, A\*, placement) out of `MonoBehaviour`s would allow Edit Mode unit tests with the Unity Test Framework and make the systems engine-agnostic.
- **Input System migration.** Move from the legacy `Input` API to the new Input System for rebindable controls and gamepad support.
A more detailed breakdown of the architecture, coupling points and porting considerations is in [`ARCHITECTURE_ANALYSIS.md`](ARCHITECTURE_ANALYSIS.md).
