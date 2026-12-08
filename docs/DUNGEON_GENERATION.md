# OSR Dungeon — Semantic Dungeon Generation

## 1. Design objective

Generate believable underground architecture that supports real-time OSR exploration, resource management, spatial deduction, trap investigation and retreat. The dungeon should resemble a place built for a purpose rather than a collection of encounters connected by corridors.

## 2. Confirmed design requirements

- Prefer room-rich layouts over long networks of empty corridors.
- Rooms may connect directly through shared walls and doors.
- Corridors remain valid where their architectural or gameplay function justifies them. Do not enforce a fixed corridor percentage.
- Rooms must have meaningful functions and functional relationships to other spaces.
- Room geometry must not be restricted to rectangles.
- Architecture should provide information that players can learn and use.
- The game uses continuous real-time simulation. Navigation, detours and retreat have resource costs.
- Traps must follow understandable rules; procedural variation must not invalidate learned rules.
- Develop the system in small, independently testable iterations.

## 3. Proposed generation architecture

Use a graph-first, tile-based hybrid: lightweight graph grammar, room growth, configurable shape masks and conditional corridor routing. This is a proposed implementation, not a mandated architecture. Inspect the existing Unity project before choosing integration points.

### 3.1 Functional clusters

Generate related groups of rooms rather than independent random rooms. Each cluster represents an original architectural purpose.

| Cluster | Example rooms | Spatial logic |
|---|---|---|
| Military | Guardroom, barracks, armory, training hall | Controlled access; equipment near personnel |
| Religious | Chapel, vestry, reliquary, crypt | Public worship separated from restricted spaces |
| Residential | Kitchen, pantry, dining hall, bedrooms | Food preparation and storage nearby |
| Prison | Guardroom, cells, service passage | Independent cell access and controlled entrance |
| Industrial | Forge, workshop, fuel storage, warehouse | Material flow and access to supplies |
| Natural | Cavern, pool, fissure, tunnel | Organic geometry and geological connections |

These are example content definitions, not a required setting or final room roster.

### 3.2 Functional graph

Generate nodes representing rooms and edges representing intended traversable connections. Distinguish required direct adjacency, required connectivity (possibly indirect), preferred proximity and optional links. Do not confuse geometric adjacency with an actual doorway.

Example grammar: a residential cluster contains a kitchen, pantry and dining hall; kitchen and pantry require a direct connection, while the dining hall should be nearby. A prison cluster may introduce a shared cell corridor instead of routing through individual cells.

Prefer multiple routes, loops and optional branches where appropriate. Avoid forcing every room into a loop: vaults and cells can reasonably be dead ends. A required destination must remain reachable under the intended initial access conditions.

### 3.3 Spatial placement and room growth

Represent a room as a connected tile mask with candidate boundary door sockets. Support rectangular, L-shaped, T-shaped, chamfered/octagonal and irregular masks. Select shapes using room function, available space and architectural profile. Rotations and reflections are allowed when valid.

1. Place an anchor room.
2. Select an unplaced room with a connection to a placed room.
3. Enumerate compatible shapes, orientations and socket alignments.
4. Reject overlaps, invalid wall clearances and unusable door positions.
5. Score candidates by required adjacency, direct connections, compactness, preferred proximity and shape suitability.
6. Place the best valid candidate with seeded variation among similarly scored alternatives.
7. Backtrack within a bounded budget when placement fails; restart deterministically if necessary.

Prefer shared-wall doors. Preserve a clear wall/floor convention compatible with the project's tilemap and collision system. A doorway must connect traversable interior tiles on both sides. A room mask must be internally connected.

### 3.4 Corridors

Create a corridor only when required by a functional pattern or when a graph edge cannot be realized by a suitable direct doorway. Examples: cell access, defensive chokepoints, service access, inter-cluster links, secret passages and natural tunnels.

Use A* on a routing grid with costs for length, turns and undesirable excavation. Treat occupied rooms as blocked except at approved sockets; do not silently carve through unrelated rooms. Corridor width and wall clearance must be validated. Reuse an existing passage only when the resulting graph remains semantically valid.

### 3.5 Additional connections

After required connections are realized, evaluate candidate shared-wall doors and short passage links for useful loops and shortcuts. Prefer links that create meaningful alternate routes, reduce retreat distance or connect otherwise isolated clusters. Respect restricted areas and functional constraints. Update the actual connectivity graph after each change.

## 4. Proposed data model

Keep semantic data separate from geometry and Unity rendering. Names below are illustrative.

- `RoomTypeDefinition`: identifier, cluster compatibility, size range, shape weights, required and preferred relationships, candidate features.
- `ClusterDefinition`: room composition rules, adjacency constraints, architectural profile.
- `RoomInstance`: stable ID, type, cluster ID, tile mask, door sockets, world/grid origin.
- `Connection`: endpoint IDs, connection type, sockets, corridor path if applicable, access state.
- `DungeonLayout`: seed, generation version, rooms, connections, occupancy grid, entrance.
- `GenerationReport`: retries, failures, metrics and validation results.

Use data-driven configuration. ScriptableObjects are an option if compatible with the existing project. Keep the generation core independent of scene objects where practical; render the resulting layout through an adapter to the existing Unity systems.

## 5. Gameplay integration (later stages)

Room function should influence furniture, resources, clues and possible hazards. A kitchen may suggest nearby food storage; an armory may suggest tools or weapons. These are affordances, not guaranteed rewards. Do not add resource replenishment, crafting or other gameplay systems solely because a room type suggests them.

Irregular shapes should affect line of sight, light coverage, concealment, navigation and escape. Avoid shapes that add visual noise without meaningful spatial variation.

Trap placement should respect architecture and support readable clues, understandable mechanisms and valid solutions. The generator should eventually validate that necessary clues and interaction positions are accessible. Trap generation is outside the initial layout prototype.

## 6. Validation

### Hard constraints

- No unintended overlap between room interiors or invalid corridor intersections.
- All room masks are internally connected.
- Every required graph edge has a corresponding valid physical connection.
- Every doorway connects valid walkable cells.
- Required rooms are reachable from the entrance, subject to explicit access rules.
- Required functional relationships are satisfied.
- No unintended bypass of restricted areas.
- Generation terminates within a bounded retry budget and reports failure explicitly.
- Identical seed, configuration and generator version produce identical layout data.

### Diagnostic metrics (not fixed targets)

- Room count and usable room area.
- Corridor count, length and area ratio.
- Direct-door connection ratio.
- Shape distribution and room size distribution.
- Graph cycle rank (`E - V + C`, for an undirected graph with C connected components).
- Dead ends, articulation points and alternate routes.
- Shortest entrance-to-room distances and retreat distances.
- Functional relationship satisfaction and generation retry rate.

Use these metrics to compare layouts and identify undesirable patterns. Do not optimize a metric in isolation or enforce arbitrary universal quotas.

## 7. Iterative implementation plan

### Iteration 1 — Room growth

Implement seeded placement of a small number of rooms with direct doors and multiple mask shapes. Provide a debug view showing room boundaries, IDs, sockets and actual links. No procedural traps, inhabitants or decoration.

Acceptance: repeatable layouts; no overlaps; connected interiors; valid doors; non-rectangular shapes can be placed; bounded failure handling.

### Iteration 2 — Functional clusters

Introduce room types, cluster rules and required/preferred relationships. Start with two or three example clusters. Show room functions in the debug view.

Acceptance: required relationships hold; clusters are recognizable; generation can recover from incompatible placements without silently violating hard constraints.

### Iteration 3 — Corridors and alternate routes

Add conditional A* routing, explicit passage types and optional loop connections.

Acceptance: both direct-door and corridor-based layouts are possible; corridors serve identifiable purposes; no unintended connections; at least one test configuration produces meaningful alternate routes.

### Iteration 4 — Playable exploration

Integrate layout output with existing movement, collision and lighting. Test layouts with actual player speed and resource consumption when those systems exist.

Acceptance: players can navigate and retreat; architecture affects decisions; rooms are distinguishable; corridors and irregular geometry do not introduce collision or visibility defects.

## 8. Testing strategy

Create automated layout validation and seed regression tests. Include deliberately difficult cases: narrow shared boundaries, incompatible shapes, crowded clusters, disconnected candidates, failed corridor routing and restricted-room bypasses. Run a batch of seeds and report failures rather than hiding them. A provisional batch of 100 seeds is suitable for early testing; adjust based on performance and failure patterns.

Playtest questions:
- Can players infer what nearby rooms might contain from their architectural function?
- Do players recognize and remember routes without relying entirely on a map?
- Do alternate routes create meaningful trade-offs in time, light and exposure?
- Do irregular rooms change how players explore?
- Are corridors purposeful rather than repetitive filler?

## 9. Deferred scope

Full shape grammar, general-purpose constraint solver, organic cave simulation, multi-level megadungeon generation, historical transformations, faction occupation, procedural furnishing, trap composition, secret-door logic and persistent dungeon state. These are future options, not approved implementation tasks.

## 10. Instructions for Codex

Inspect the existing Unity project, its version, packages, tile scale, rendering, collision and current gameplay architecture. Identify integration constraints and report them before implementation. Do not create a replacement Unity project. Propose a minimal implementation plan for Iteration 1 and its tests; do not implement later iterations without approval. Keep code, comments and documentation in English. Preserve existing project conventions and avoid unrelated refactors.

Open decisions: grid resolution, wall thickness, room size ranges, exact shape library, dungeon dimensions, performance budget, seed lifecycle and persistence. Resolve only what is needed for the current iteration; document assumptions and keep parameters configurable.
