# Generator

This is a preliminary design. It can and will change.

The generator will create the world. This is a finite world, though the generator is designed in a way that allows adding stuff to an already existing world that was properly finished or paused.

The smallest unit of work is a step. If you finish a step, the state of data must be consistent and correct (meaning the editor/game can generate level geometry and objects just fine). The only exception: all steps except the last one can have the map not being consistent with the graph and the map might not be beatable.

## Data

The generator needs two datasets to work:
- Theming data: provides knowledge about level theming. It is essentially information about available game assets so the graph and map generator can use them properly. Later the editor/game will have an AssetTranslator that will translate generated data (including style) into actual assets put in the 3D world with correct rotation, orientation, etc.
- Configuration data: provides config for generating a level with specific properties.

## Structure of theme

The generator engine has some concepts related to themes:
- **Theme**: Content within an area with a particular consistent look and feel, both visually and architecturally. For example, `home` theme focuses on what you can see in your own home.
  Note that it is allowed for the same asset to appear in multiple themes.
- **Subtheme**: Different versions of the same theme. For example, `home` can be studio apartment, flat in a block housing estate or entire mansion.
- **Zone**: You can think of zones as biomes of the same theme. For example, `home` can have differently decorated rooms like Bathroom, Living Room, etc.
- **Style**: Chosen theme-related settings.

Theme data must be (de)serializable to/from JSON.

- `ThmThemes`: Root of level themes. Contains map of themes: the key is the identifier of a theme, the value is a `ThmTheme`.
  - `ThmTheme`: Single theme.

## Structure of config

Configuration must be (de)serializable to/from JSON.

- `CnfLevelGeneration`: Root of level configuration.
  - `CnfGeneral`: General configuration data like `Seed` or `Degeneration`.
  - `CnfStyle`: Style configuration. Currently placeholder.
  - `CnfGraph`: Graph configuration. Builders interpret these settings.
    - `Builder`: Which graph builder to use (`OneNode`, `Simple` or `Linear`; `OneNode` is the default). More builders will come.
    - `Size`: Size of the graph. Usually the number of nodes. Soft cap - the builder is allowed to add more nodes if a small number of nodes makes it impossible to make the graph while fulfilling other settings. The hard cap is 100 (`CnfGraph.MaxSize`).
    - `Connectivity`: General connectivity of the graph. It is not the number of relationships between nodes, at least not directly.
    - `Complexity`: General complexity of the graph. Usually the number of obstacles.
    - `ProcOpts` (`CnfProcOpts`): Options of the graph processors. One section per processor; sections left out keep defaults matching the hardcoded values used before options became configurable. Ignored by builders that run no processors (`OneNode`).
  - `CnfMap`: Map configuration. Currently placeholder.
  - `CnfDebug`: Debug configuration data.

## Structure of resulting map data

- `LilWorld`: All data.
  - Contains `LilGraph`. This is the abstract representation of the level. The graph is generated first based on the config, then `LilMap` is created based on the config and the graph.
  - Contains `LilMap`. This is the concrete representation of the map that can be used for generating meshes and objects in the game.
  - Contains `LilStats`. Various statistics about the current state of the world, like the count of areas, how many steps were made, etc.

The world is saved and loaded as binary data (it gets large once it carries a map) by `LevelGenWorldSerializer` in `Api/Serializers`: a `"LILW"` signature and format version, then length-prefixed sections (world, stats, graph, map), little-endian. It works on a caller-provided `Stream`; opening files and optional compression stay with the caller. A file loads only with the same format version. Until Early Access there is no saved-data compatibility: `WorldBinaryFormat.FormatVersion` stays at 1 and a change to the saved data only updates the pinned-bytes test. From Early Access on, every such change bumps the version.

### Graph

- `LilGraph`: Contains all nodes and relationships between them.
  - Contains one or more `LilNode`s.
  - Contains one or more `LilEdge`s.

- `LilNode`: Single place in the level.
  - Has unique `Id` (GUID).
  - Contains zero or more `LilPoi`s. The player has access to everything within the given place.
  - Has `RelSize`. If node A has value 1 and node B 2, the latter node is *roughly* twice as big, volume-wise. It is a soft requirement.
    For example, if node A is processed by MapGenerator into two 2x2x1 rooms, node B should have around 16 cells, give or take. It does not matter if node B represents one big 4x4x1 room or seven 1x2x1 small rooms or even 1x1x17 chimney (though you would need some serious degeneration rate to get such a deranged result). The volume of taken space matters.
  - Has `MaxEdges`: hard cap on relationships touching the node (both directions, parallel passages count individually). Negative means no limit.
  - Has `Reach`: per-start reachability metadata, filled by the metadata pass after the build. Maps the `Id` of every `Start` POI in the graph to the list of solution `Id`s whose conditioned passages every route from that start to this node must use (keys the player is guaranteed to hold on arrival; a key that some route avoids is not listed) - empty list means no single solution is unavoidable (a solution may still be needed; see `OpenReach`), a missing key means unreachable from that start, never null. Lists are sorted ascending, so the result never depends on edge order.
  - Has `OpenReach`: the `Id`s of the `Start` POIs from which this node can be reached using only passages without conditions, i.e. without any solution. Sorted ascending, empty when every route needs some solution or the node is unreachable, never null. Every start listed here also has an empty `Reach` list, but not the other way round.
  - For runtime decisions based on what the player currently holds, use `LevelGraphReach.GetReachableNodes(graph, startPoiId, heldPois)` instead of precomputed metadata: it returns the nodes reachable from that start crossing only passages whose conditions are all held (solutions lying around are not picked up; secret passages and nodes count). It is exact for any held set, including nodes reachable through alternative key sets, and costs O(nodes + edges) per call. With nothing held it equals `OpenReach`. An overload `GetReachableNodes(graph, startNode, heldPois)` walks from any node instead of a start POI (matched by node `Id`).
- `LilPoi`: Point of interest inside a node.
  - Has unique `Id` (GUID), unique across entire graph so conditions can reference a specific POI.
  - Has type: `Start`, `Exit`, `Goal` or `Solution`.
  - Example of `Solution`: key/button/lever used to open a door.
- `LilEdge`: Passage between two places (nodes).
  - Has unique `Id` (GUID).
  - References source and destination node by `Id`.
  - Can be bidirectional (most common) or one-way.
  - Contains zero or more `LilCondition`s. Empty means open (always traversable) passage.
- `LilCondition`: Single requirement that must be met before the passage can be used.
  - References a specific solution POI (not just its node) by `Id`, because one place can contain multiple solutions each opening a different place.
  - All conditions on an edge must be met (e.g. door requiring both red and blue keys).

### Graph builders

`GraphGenerator` creates the `AGraphBuilder` implementation selected by `CnfGraph.Builder` (via `GraphBuilderFactory`), hands it the run's inputs with `Setup(config, prepData, graph)`, and calls the parameterless `Build()` to fill `LilGraph` in place. This is considered a single step.

- `GraphBuilderOneNode`: Single node containing both start and exit POI, no edges, conditions or obstacles. Player can beeline to the exit immediately. Ignores size, connectivity and complexity - always produces the same shape. Useful for tests, debug and special scenarios.
- `GraphBuilderSimple`: One or more nodes in a random shape; obstacles come from the obstacle-placer processor (see below). Size sets the node count. First it builds a minimal connected skeleton (a tree) from one randomly rolled scenario: a plain chain, a star, or a chain with the remaining nodes hanging off any of its nodes - all three come from the same algorithm, parameterized by the length of a linear prefix; remaining nodes attach to a central node, and when that central node reaches its skeleton cap of 7 relationships per node, a new eligible node takes over, so no node ever exceeds the cap. Then it adds extra random relationships on top until `Connectivity` is spent or no eligible node pair remains under the limit of 4 relationships per node (nodes already above 4 from the skeleton get none). Start and exit land in two random nodes, which may be the same node. `Complexity` is the largest number of obstacles, placed by the obstacle placer; 0 leaves every passage open. Never fails - unsatisfiable settings are stretched silently.
- `GraphBuilderLinear`: Chain of nodes - first holds start, last holds exit, in-between nodes link to the previous and next node; node count follows `Size`. Then it adds extra random relationships on top until `Connectivity` is spent or no eligible node pair remains: a random source (never the last node) links to a random later node at most `MaxSkipDistance` (2) nodes away, adjacent targets most likely and likelihood falling with distance; at most 4 extra relationships per node counted per direction (in and out separately, `MaxExtraDegree` is 2 each), never past the node's total `MaxEdges` hard cap of 5 (including skeleton), and at most one extra relationship per node pair, so an adjacent pair can carry two parallel passages while a skipping pair carries one. When extra relationships would use up the free slots the requested secret nodes need (one per secret), a single roll with `ChanceReserveSecretSlots` (default 50 %) decides whether the pass stops there to keep hosts for secrets, or extras take priority; graphs that never run short draw no roll. Start and exit always land in the first and last node respectively. Then the obstacle pass spends `Complexity`: each iteration picks a random node (never the first) that still has capacity - the node right after the start only when no other node is left, because its key would always lie in the start node next to its door - creates a new solution POI and adds one `RequiresSolution` condition pointing at it to every relationship going into that node - so all in-passages of a node always carry the same conditions and saturate together at `MaxConditionPerRel` (3) conditions per relationship. The solution lands at or before the node's chain predecessor, most likely right in front of the guarded passage and less likely up to `MaxConditionDistance` (3) nodes away, which keeps the graph beatable. Once every relationship is saturated the excess `Complexity` is discarded. Soft constraints throughout - never fails, unsatisfiable settings are stretched silently.

All builders share the `AGraphBuilder` abstract base class, which stores the setup inputs in protected fields (`Config`, `PrepData`, `Graph`). Every builder must be deterministic for the same configuration (IDs derived from the seed, never random GUIDs) and must produce a solvable graph (no softlock).

Graph build can fail (a false return or an exception), though builders should make it as unlikely as possible. A failed build fails the whole run: the world is discarded and never published, and the run cannot be resumed, so a partially mutated graph is never re-run - builders need no rollback.

After a successful build and before validation, the metadata pass (`GraphMetadata`) fills `LilNode.Reach` for every node - see the `Reach` bullet above. The pass never verifies the graph: a null or empty graph is a no-op and dangling edge or condition references are skipped, so metadata generation cannot fail a run.

Validation failure is special: when the built graph is rejected by the validator (when `CnfValidGraphOpt.Enabled`, or via the `CnfDebug.FailGraphValidation` debug hook), the run ends with `EnGenResult.ValidationError` instead of `EnGenResult.Error`. The issues are reported in `GenerationStatus.ValidationIssues` (no exception), and - unlike an error - the fully built world is published alongside the status, so the editor can show the rejected graph and debug the failed checks. The result is terminal: only a fresh `Start` can run again.

Validation results (`LilResult`) carry a list of `LilIssue`s instead of a single reason. Each issue has a severity (`EnIssueSeverity.Error` or `Warning`), a stable `EnIssueCode` (match on it, not on the message), a human-readable message and the subjects involved (`LilIssueSubject`: graph nodes, edges and POIs by `Guid`; map objects will use int ids). A result fails only when it holds an error; warnings never fail a run. `GenerationStatus.ValidationIssues` holds every issue of the run so far: errors only with `ValidationError`, warnings in any status after a validator ran (also `Finished` and `Paused`, and kept across resume). The `CnfDebug.WarnGraphValidation` debug hook adds a warning to a successful graph validation.

`GraphValidator` runs its checks in gated stages: fundamentals (null or empty graph), indexes (empty or duplicate ids, missing Start or Exit POI), structure (Goal in a secret node, edge identity and references, conditions, `MaxEdges`), reachability (softlocked gates, one-way traps and stranded goals, unreachable exits, starts that cannot reach an exit, unreachable nodes). Every check of a stage reports all problems it finds, in list order of nodes, POIs and edges, so the issue list is deterministic. An error in a stage skips the later stages, which rely on what it verified. Inside the reachability stage all checks run, so one root cause (e.g. an isolated exit) may appear as several issues.

Debug early stop: `CnfDebug.EndAtPhase` ends the run right after the named phase finishes, as if paused at the start of the next phase (`EnGenResult.Paused`, world published). With `EnPhase.Graph` the world holds the complete graph in phase `Map` with no map steps, so graph-only tests skip map generation. The stop fires once, so resuming continues normally; a validation failure still wins, and `Finalization`/`Completed` have no effect.

`Simple` and `Linear` finish with the same processors pass in the fixed order - secrets, objectives, relative size, grouping - each parameterized by its section of `CnfGraph.ProcOpts`. A builder may opt into one more processor, run right after objectives: the obstacle placer (`ProcObstaclePlacer`, section `ObstaclePlacer`). Only `Simple` does; `Linear` has its own chain-based obstacle pass.

Objectives (`ProcNodeObjectives`, section `NodeObjectives`): places `GoalAmount` goals (never in secret nodes) and then `OptGoalAmount` optional goals, at most one per node. Hosts are picked by weight, so nodes already holding POIs are avoided but not excluded: `WeightNoPoi` for a node without POIs, `WeightOtherPoi` for a node with other POIs (e.g. a `Solution`), `WeightStartExitPoi` for a node with `Start` or `Exit` (defaults 4 / 2 / 1).

Obstacle placer: spends `Complexity` on obstacles - one obstacle is one new `Solution` POI plus the same condition on one or more passages. It repeatedly picks a node the player must reach (first the exit, later also nodes holding earlier solutions), finds sets of passages separating it from the start (minimum cuts at several positions, preferring chokepoints and bottlenecks), picks one by weighted roll where the cheapest is most likely (`CutCostHalving`), locks them, and puts the solution into a node reachable without it, so no softlock is possible. Stacking several conditions on one passage is kept rare: beyond a small allowance, the conditions past the first may not exceed a quarter of the locked passages (`MaxStackLoad`, `FreeStackedConditions`); when only stacking is left, the remaining `Complexity` is not used. Limits: at most 3 conditions per passage and 4 ordinary passages per obstacle (one main obstacle may lock up to 8 when no narrower cut exists, `MaxEdgesPerObstacleFallback`, so the exit is never left open for want of a narrow cut); one-way passages are never locked by the main pass; solutions never go into secret nodes; a secret passage that would bypass an obstacle is locked with it, unless a rare deliberate bypass leaves it open (`ChanceSecretBypass`; `ChanceBypass` does the same, far more rarely, for one ordinary passage of a multi-passage obstacle). A smaller part of `Complexity` goes to a side pass: it locks dead ends ("pockets", joined to the rest through one node pair) that hold a secret node, a goal or an optional goal, one obstacle per pocket, with the solution outside all such pockets. Of a one-way secret loop only the entry is locked. When start and exit share a node, the goal nodes take the role of the exit (optional goals if every goal is in the start node); only without them does the side pass run alone. Does nothing for `Complexity` 0 and for graphs without exactly one start node and one exit node. Design, rules and open phases: `Docs/OBSTACLES.md`.

### Map

- `LilMap`: Entire level.
  - Contains one or more `LilArea`s.
  - Contains data about entities, markers and other objects in the `LilEntity` list.

- `LilArea`: Large (usually) volume of space that has common characteristics. You can think of it as a chunk, if the chunk was not a perfect cube.
  - Has `LilAreaSettings` data, including an individual seed. That allows very differently sized, styled and themed areas in a single map.
  - Contains one or more `LilRoom`s.
  - All rooms in an area share many properties of the area.
  - While it has dimensions, not all of its cells must be filled. That means areas can have different shapes, not just filled cubes. You can fit a different area in the unused space of another area; it is allowed (unless the configuration forbid it).
- `LilRoom`: Single enclosed space.
  - Has `LilRoomSettings` data.
  - Contains one or more `LilCell`s.
  - While it has dimensions, not all of its cells must be present. That means rooms can have different shapes, not just filled cubes. You can fit a different room in the unused space of another room; it is allowed (unless the configuration forbid it).
- `LilCell`: Basic unit of map: 2x2x2 meters.
  - Contains fill type and four `LilWall`s. Note one or more walls can be absent if it would be invisible or should not be present in the first place (empty cell).
- `LilWall`: Describes a wall.
  - Contains wall type, name of mesh that should be used, additional decoration (if any), texture etc.

- `LilEntity`: Common class for all entities.
  - Every entity has X, Y and Z coordinates, placing it in a given cell.

Tests and the map validator will have to ensure that walls on each side of the main cell agree with each other, the fill type of the cell agrees with the type of the wall, neighboring filled cells do not have a wall on the side they share etc.

**Very important concept**: While cells are on a 3d grid, not all cells are the same, though each set of cells repeats on the grid.
This allows thin walls, thin floor/ceiling between storeys and other effects.

### Map builders

`MapGenerator` creates the `AMapBuilder` implementation selected by `CnfMap.Builder` (via `MapBuilderFactory`), hands it the run's inputs with `Setup(config, prepData, graph)`, and calls the parameterless `Build()` to fill `LilMap` in place. The map is built step by step.

Each builder handles a single theme.

TODO

## Cancellation

Runs are cancellable through `LevelGenerationSession.Cancel()` or an optional token passed to `Start`/`Resume`. Convention for generator passes:

- Every pass takes a `CancellationToken` parameter (never a stored field) and calls `ThrowIfCancellationRequested()` at pass boundaries.
- Inside a pass, cancellation happens at a step boundary. Note some passes are fast enough that they are considered a single step.
- A single-step pass whose cost can grow large checks the token inside as well: at its sub-pass boundaries and inside its super-linear loops, never per item of a linear loop. The graph phase does so: `GraphGenerator` between build, metadata and validation; builders between their passes and processors; `GraphMetadata` before every flood; `GraphValidator` between checks, per fixpoint iteration of the traversal check and per one-way passage of the beatability check.
- A pass cancelled midway must not leave partial data that a resumed run would reuse: `GraphGenerator` resets the graph to an empty one before rethrowing, because a run paused by precedence over cancellation publishes its world and resumes the graph phase.
- Map steps check the token only before their first write through `LevelMapEditor`; once writing, they finish the step, so a cancelled map phase never leaves a half-written step and needs no reset. Editor calls themselves are atomic and take no token.
- Cancellation must never change the output of a run that is not cancelled: it only truncates it. The cancelled run reports `EnGenResult.Cancelled` and its partial data is discarded.

## Progress

`GenerationStatus.Completion` (0.0-1.0) is computed by `GenerationProgress`: each phase owns a fixed weight (prepass 0.01, graph 0.04, map 0.90, finalization 0.05), and progress within a phase fills its share. Graph generation measured at only a few milliseconds even at maximum difficulty, so it gets a small share; the weights must be re-tuned once the real map generator exists.

- `LevelGenerator` republishes a `Running` status at every phase transition and after every map step. The map fraction comes from `MapGenerator.EstimateProgress()` (placeholder: steps done / configured steps; the real map generator must estimate it without knowing its step count, and the estimate must never decrease).
- Completion never decreases within a run. A resumed run continues from the paused value (also in `GenerationStatusStore.TryBeginResume`); a fresh run starts at 0.
- `Finished` reports exactly 1.0; `Paused`, `ValidationError`, `Cancelled` and `Error` keep the value reached.

`GenerationStatus.Elapsed` is the processing time measured by `LevelGenerator` with a `Stopwatch`. It runs from the start of `Execute` to just before the terminal publish, so the world copy is not counted. It accumulates across resumes, does not count time spent paused, and is zero for `None` and launch failures. It is diagnostic only: it never influences generation and is not part of `LilWorld`, so determinism is unaffected. The first runs in a fresh process include JIT warm-up (about 10-20 ms).
