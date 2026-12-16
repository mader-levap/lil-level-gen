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
    - `ProcOpts` (`CnfProcOpt`): Options of the graph processors. One section per processor; sections left out keep defaults matching the hardcoded values used before options became configurable. Ignored by builders that run no processors (`OneNode`).
  - `CnfMap`: Map configuration. Holds `ValidatorOpts` (`CnfValidMapOpt`: `Enabled`, `MaxIssuesPerCode`) and `DebugOpts` (`CnfMapDebug`: `ForcedBuilder`, the name of a registered map builder to use as root builder, or `null` to let the generator choose); builder settings come with the builders.
  - `CnfDebug`: Debug configuration data.

## Structure of resulting map data

- `LilWorld`: All data.
  - Contains `LilGraph`. This is the abstract representation of the level. The graph is generated first based on the config, then `LilMap` is built by map builders, step by step (see Map builders below; the placeholder builder does not read the graph yet).
  - Contains `LilMap`. This is the concrete representation of the map that can be used for generating meshes and objects in the game.
  - Contains `LilStats`. Various statistics about the current state of the world, like the count of areas, how many steps were made, etc.
  - `RunId`: the run that produced it. Each `LevelGenSession.Start` (a run from scratch) takes the session's next id (1, 2, 3, …); `Resume` keeps it; `Clear` does not reset the count. 0 = not from a session (built by hand, loaded). Unique within one session only. The generator never reads it, and it is the one field not serialized (it describes the run, not the content), so the same seed still gives the same bytes.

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

Validation results (`LilResult`) carry a list of `LilIssue`s instead of a single reason. Each issue has a severity (`EnIssueSeverity.Error` or `Warning`), a stable `EnIssueCode` (match on it, not on the message), a human-readable message and the subjects involved (`LilIssueSubject`: graph nodes, edges and POIs by `Guid`; map objects and table entries by `int` id, grid locations by space plus cell box or face rect). A result fails only when it holds an error; warnings never fail a run. `GenerationStatus.ValidationIssues` holds every issue of the run so far: errors only with `ValidationError`, warnings in any status after a validator ran (also `Finished` and `Paused`, and kept across resume). The `CnfDebug.WarnGraphValidation` debug hook adds a warning to a successful graph validation.

`GraphValidator` runs its checks in gated stages: fundamentals (null or empty graph), indexes (empty or duplicate ids, missing Start or Exit POI), structure (Goal in a secret node, edge identity and references, conditions, `MaxEdges`), reachability (softlocked gates, one-way traps, goals and keys stranded by one-way passages, unreachable exits, starts that cannot reach an exit, unreachable nodes). Every check of a stage reports all problems it finds, in list order of nodes, POIs and edges, so the issue list is deterministic. An error in a stage skips the later stages, which rely on what it verified. Inside the reachability stage all checks run, so one root cause (e.g. an isolated exit) may appear as several issues.

Debug early stop: `CnfDebug.EndAtPhase` ends the run right after the named phase finishes, as if paused at the start of the next phase (`EnGenResult.Paused`, world published). With `EnPhase.Graph` the world holds the complete graph in phase `Map` with no map steps, so graph-only tests skip map generation. The stop fires once, so resuming continues normally; a validation failure still wins, and `Finalization`/`Completed` have no effect.

`Simple` and `Linear` finish with the same processors pass in the fixed order - secrets, objectives, relative size, grouping - each parameterized by its section of `CnfGraph.ProcOpts`. A builder may opt into one more processor, run right after objectives: the obstacle placer (`ProcObstaclePlacer`, section `ObstaclePlacer`). Only `Simple` does; `Linear` has its own chain-based obstacle pass.

Objectives (`ProcNodeObjectives`, section `NodeObjectives`): places `GoalAmount` goals (never in secret nodes) and then `OptGoalAmount` optional goals, at most one per node. Hosts are picked by weight, so nodes already holding POIs are avoided but not excluded: `WeightNoPoi` for a node without POIs, `WeightOtherPoi` for a node with other POIs (e.g. a `Solution`), `WeightStartExitPoi` for a node with `Start` or `Exit` (defaults 4 / 2 / 1).

Obstacle placer: spends `Complexity` on obstacles - one obstacle is one new `Solution` POI plus the same condition on one or more passages. It repeatedly picks a node the player must reach (first the exit, later also nodes holding earlier solutions), finds sets of passages separating it from the start (minimum cuts at several positions, preferring chokepoints and bottlenecks), picks one by weighted roll where the cheapest is most likely (`CutCostHalving`), locks them, and puts the solution into a node reachable without it, so no softlock is possible. Stacking several conditions on one passage is kept rare: beyond a small allowance, the conditions past the first may not exceed a quarter of the locked passages (`MaxStackLoad`, `FreeStackedConditions`); when only stacking is left, the remaining `Complexity` is not used. Limits: at most 3 conditions per passage and 4 ordinary passages per obstacle (one main obstacle may lock up to 8 when no narrower cut exists, `MaxEdgesPerObstacleFallback`, so the exit is never left open for want of a narrow cut); one-way passages are never locked by the main pass; solutions never go into secret nodes; a secret passage that would bypass an obstacle is locked with it, unless a rare deliberate bypass leaves it open (`ChanceSecretBypass`; `ChanceBypass` does the same, far more rarely, for one ordinary passage of a multi-passage obstacle). A smaller part of `Complexity` goes to a side pass: it locks dead ends ("pockets", joined to the rest through one node pair) that hold a secret node, a goal or an optional goal, one obstacle per pocket, with the solution outside all such pockets. Of a one-way secret loop only the entry is locked. When start and exit share a node, the goal nodes take the role of the exit (optional goals if every goal is in the start node); only without them does the side pass run alone. Does nothing for `Complexity` 0 and for graphs without exactly one start node and one exit node. Design, rules and open phases: `Docs/OBSTACLES.md`.

### Map

Overview, design reasons and the roadmap: `Docs/Map/main/MAP.md`. Full rules: `Docs/Map/undertakings/01/UNDERTAKING_01.md`.

Conventions: cells are 1 m cubes; Z is up; cell `(x, y, z)` covers `[x, x+1) × [y, y+1) × [z, z+1)` metres in the frame of its space. Map objects have `int` ids assigned in creation order from 1 (`Id == index + 1`, 0 means "none"); removed objects stay in their list as tombstones (`Removed`), so ids are never reused. Keys, tags, themes and builder names are interned: an `int` index into `LilMap.Strings` (0 = empty string). Rotations are `Quaternion`s.

- `LilMap`: the whole map.
  - `Strings`: the string table.
  - `BoundaryTypes`, `Finishes` and `EntityTypes`: lookup tables, indexed by `ushort` from the grid and the entities; entry 0 means "none". Each entry is identified by its interned `Key`; adding the same key with different fields throws.
  - `Spaces`, `Areas`, `Openings`, `Features`, `Passages`, `Portals`, `Entities`: map objects, by id.
  - `Pieces`: realization entries, by list index.
  - `RealizedRevision`: the revision of the last realization (−1 = never). Pieces are stale in the chunks stamped after it.
  - `Revision`: raised once by every map step that does work (and by `LevelMapEditor.BeginRevision` for hand edits); editor writes stamp the chunks they change with it (see `LilSpace` chunk revisions).
- `LilSpace`: an independent grid with its own coordinate frame. Portals join spaces, which allows non-Euclidean places (a room bigger on the inside). Maps have one space so far.
  - Geometry grid, chunked (16×16×4, created on first write):
    - a `LilCell` per cell: `Fill` (`Empty`, `Solid`, `Feature`), `Shape` (only `Full` so far), `Material` (solid cells only) and `Feature` (id of the feature occupying it);
    - a `LilFace` per face: a cell stores only its −X, −Y and −Z faces, so every face is stored once. It holds the boundary type, a finish for each side (`FinishA` towards minus, `FinishB` towards plus) and the opening cut into it.
  - Owner grid: the leaf area owning each cell (0 = unowned, free void that any builder may claim).
  - `Bounds`: the tight box of the cells in use (not empty, or owned); `null` when there are none.
  - Read with `GetCell`, `GetFace`, `GetOwner`, `ForEachCell`, `ForEachOwner`, or a `SpaceAccessor` for tight loops.
  - Chunk revisions: each chunk touched by an editor write keeps the map `Revision` of its last change (cells and owners by cell, faces by their cell on side B, openings, features and portals by their faces and cells, entities by footprint, pieces by the cell of their position; area-only writes, tables and passages stamp nothing). A consumer remembers the `RealizedRevision` and `LilWorld.RunId` of the world it last drew and redraws `ChunksChangedSince(revision)`, grouping pieces by the chunk of their position; it rebuilds fully when the run id differs or is 0, or the realized revision went down (a new run counts revisions from the start again and reuses space ids); `TryGetChunkRevision` reads one stamp, `ChunkKeyOf(cell)` and `ChunkBox(key)` give the chunk addressing (floor division by 16×16×4). Stamps are serialized and copied.
- `LilBoundaryType`: what stands on a face. `Kind` is the mesh family (`Wall`, `Slab`, `Railing`); `Flags` say what it does (`BlocksMovement`, `BlocksSight`, `Mountable`). Rules read only the flags, so a glass wall is a wall that doesn't block sight. `Thickness` is in metres and the boundary is centred on the grid plane.
- `LilFinish`: a surface finish (paint, tiles) on one side of a face. Hidden sides use 0; on a visible side 0 means the theme's default.
- `LilMapArea`: a node of the area tree, which replaces fixed building/room layers. Building → storey → flat → room are parent and child areas; "room" is only a tag.
  - Tree: `ParentId`, `ChildIds`, `Depth`. A child may lie in another space.
  - `State`: `Planned` (a leaf waiting for its builder), `Building` (a leaf its builder works on over several steps), `Expanded` (has children) or `Finalized` (a finished leaf). `Stage` is the builder-defined progress of a `Building` area (from 1; 0 otherwise): builders are stateless, so the map remembers how far they got. `LevelMapEditor.AdvanceArea` starts or advances a `Building` area; each stage is seeded from the area's seed and the stage. One area may take at most 1000 steps (`AMapBuilder.MaxAreaSteps`); a builder that hits the cap fails the run. `Role` `Reserved` marks deliberately empty space that nobody else may claim.
  - The cells it owns form its real shape; only leaves own cells. `Bounds` is the tight box of the cells it and its same-space descendants own.
  - `Theme`, `Subtheme`, `Zone`: 0 inherits from the parent; `LevelMapQueries.ResolveTheme` gives the effective values. `Tags`, `Builder`, `Priority` and `Seed` don't inherit.
  - `GraphNodeIds`: the graph nodes its subtree realizes. A finalized leaf has at most one; an expanded area lists its children's union.
- `LilOpening`: a rectangle of faces on one plane cut into one movement-blocking boundary type (`Doorway`, `Window`, `Arch`, `Hole`, `Vent`, `Hatch`). `Inset` gives the clear area in metres. It carries its own copy of `Locks` (graph `LilCondition`s), `Secret` and the one-way direction `PassableFrom`.
- `LilFeature`: stairs, ramps, ladders and ropes, covering a box of cells (with a direction for stairs and ramps, a mount for ladders and ropes). Faces inside the box are empty. Stairs also carry a `Shape` (`Straight`, `UTurn` or `Spiral`; other kinds `None`); the validator checks a staircase's box against the rise between the floors at its ends (`MapFeatureRiseUnfit`). An inner box (`InnerMin`, `InnerMax`, metres from the box's minimum corner, world axes; null in the spec means the whole box) says how far a feature may clip into walls: stairs are drawn shifted across their direction off thick walls, refused when even the inner box can't fit (`MapFeatureTooNarrow`) or when the drawn box overlaps another feature's (`MapFeatureHitsFeature`) or an entity's (`MapEntityHitsFeature`). Only the placeholder creates features yet: stairs or a ladder onto its roof.
- `LilPassage`: a connection between two areas (`AreaA` → `AreaB`) planned by a builder and realized later by openings, features or portals. It links to a graph edge and copies its direction and secrecy. No builder creates passages yet.
- `LilPortal`: joins a face rectangle of one space to a face rectangle of the same or another space, with a quarter turn. It acts only from its own side. No builder creates portals yet.
- `LilEntity`: anything not snapped to the grid (`Marker`, `Prop`, `Spawn`, `Poi`, `Reserve`). It has a `Type` (index into `EntityTypes`, never 0), a world-space `Position` (its attachment point) and full `Rotation`, an `Anchor` cell (owned and not solid; the entity's area is that cell's owner) and an optional `Mount`, the face of the anchor cell it hangs on. `Support` is the id of the entity it stands on (0 = on the grid): a carried entity rests with one of its type's rest faces down on one of the support's surfaces, has no mount, is anchored in a footprint cell of the support, and goes when the support is removed. A support may itself be carried (chains of any depth); it offers the surfaces of the face it rests on. A `Poi` entity realizes the graph POI named by `PoiId`. A `Reserve` entity keeps space clear: it claims slots like any entity, so nothing else can take them, but it is never spawned or realized (its type key names the purpose, `reserve.<purpose>`; a type claiming nothing is warned about).
- `LilEntityType`: one kind of entity, shared by every instance of its semantic `Key`: a local box (`BoxMin`, `BoxMax`, metres, relative to the pivot; Z up, +Y forward) and `Occupancy`, the collision slots it claims (`Surface`: the mounted face; `Body`: the volume of its cells plus the faces it touches, except the mounted one). Slots decide reservations and lookup; entities conflict with each other by their drawn boxes (the box shifted off thick walls, which may spill into the next cell), and a spill may not enter a reservation's box. `InnerMin`/`InnerMax` give an inner box inside the box (null in the spec: the box itself), how far the drawn piece may clip into walls and slabs. A mounted grid entity needs 80% of its face toward the mount over supported faces (`MapEntityMountContactLow`). `Surfaces` are boxes in the local frame where other entities may stand (`LilEntitySurface`: on its side toward its `Face`, default `Bottom`, the face the type rests on while the surface holds things; a box flat along that face's axis is open above, a deeper one a compartment), only on `Body` types. `RestFaces` lists the faces of the box the type may rest on when carried (`None` = never carried; `LilEntityTypeSpec` defaults to `Bottom`).
- **Entity collision** (derived, never stored). `EntityFootprint` (`Api/Map/`) gives an entity's world box, its footprint (the box of cells it covers) and its claimed slots (`LilSlotRef`: a cell's volume or one of its six face surfaces). Two live entities may not claim the same slot, so a lamp stands on a carpet but not on a chair; the footprint must lie in owned, non-solid cells and cover the anchor, must not cross a movement-blocking face (openings included) and must not claim a face cut by an opening.
- `LilPiece`: a realization entry: an asset key and variant with a transform, plus the geometry element it came from. Realization runs whenever generation stops in the map phase (not as a step) and redoes only the pieces of sources touching a stale chunk, appending new pieces; the placeholder realizer makes one debug piece per face with a boundary (except faces cut by an opening), per opening (except holes, which are the missing face), per staircase or ladder and per entity (except reservations), with entities moved off the boundaries they rest on by half the boundary's thickness (a carried entity moves with its root).

Faces next to solid cells: a face inside a solid mass is empty. A face on its surface either carries an opaque boundary, which hides the solid, or none, in which case the solid's `Material` or the open side's finish shows. Only a portal end's opening may sit against a solid. See `Docs/Map/undertakings/01/img/solid-surface.svg`; floor heights with centred slabs: `Docs/Map/undertakings/01/img/floor-height.svg`.

**Writing, reading, validating and saving a map:**

- Writes go through `LevelMapEditor` (`Api/Editor/`, namespace `Api.Editor`), the only writer, used by the generator and the editor app alike. It interns strings, deduplicates table entries, assigns ids, keeps every bound tight, checks every call against the map rules (throwing on a violation) and removes objects together with every reference to them. Constructing it on a loaded map checks the references it needs and rebuilds its indexes, including the entity occupancy and object link indexes. `AddEntity` refuses colliding entities (reservations never collide with each other); `AddLink` links two openings, features or entities; `RemoveOpening`, `RemoveFeature` and `RemoveEntity` remove everything joined to the object by `Bound` links (following chains, across lists, all or nothing) and return the removed objects; `FindEntityConflicts` and `FindFeatureConflicts` list the reasons `AddEntity` and `AddFeature` would refuse as issues without throwing, so builders can try a spot; `FindSurfaceHeadroom` gives the room above a support's surface, so builders pick items that fit. `AddPiece` validates a piece as the validator does, `RemovePieces` deletes the matching ones, `ClearPieces` deletes them all and `MarkRealized` records `LilMap.RealizedRevision` and begins a new revision.
- `LevelMapQueries` (`Api/`) holds read-only helpers: string lookup, the portal index and transforms, theme resolution, and the movement and sight flags of a face. `EntityFootprint` computes entity collision geometry.
- `LevelMapValidation.Validate` (`Api/`) checks a map in gated stages: fundamentals, references, then geometry and object checks. A stage with an error skips the later ones. Entity collision is checked with the editor's rules, for entities whose anchor, position, rotation and type are sound. Issues name map objects, table entries, cell boxes and face rects (`LilIssueSubject`); there is one `EnIssueCode` per check (200–399 structural, 400–499 reserved for map ↔ graph checks), capped at `CnfValidMapOpt.MaxIssuesPerCode` per code and reported in canonical order. During generation it runs in the finalization phase when `CnfMap.ValidatorOpts.Enabled` is set; a failure ends the run with `EnGenResult.ValidationError`, like a rejected graph.
- The map is saved as a section of the world binary format. Loading is hardened (a corrupt stream throws `InvalidDataException`), not validated, so a broken map can still be loaded for debugging.

### Map builders

`MapGenerator` runs the map phase one step at a time through map builders (`AMapBuilder`, internal), looked up by name in `MapBuilderRegistry`. The full builder framework (fractal builders recursing over the area tree, planned passages) is UNDERTAKING_05; UNDERTAKING_02 added the minimal one below. See `Docs/Map/main/MAP.md`.

- **One step:** if the map has no live space, the root builder (`CnfMapDebug.ForcedBuilder`, otherwise the default, `placeholder`) builds the root; otherwise the first live pending area (`Planned` or `Building`, by depth, then id) goes to the builder named in its `Builder` field; otherwise the step does nothing. Every step that does work first raises `LilMap.Revision`.
- **Builders** are stateless. A builder works on one area per step: it expands it into children, finalizes it, or finishes one stage of it. An area built over several steps is `Building` with a serialized `Stage`, so pause, resume, copies and saved worlds continue where it left off. A step fails (`BuildFailed`, ending the run) when the builder leaves the area planned, building at the same stage, or building after `AMapBuilder.MaxAreaSteps` (1000) steps.
- **Seeds:** the root step uses the world seed; an area step uses the area's seed at stage 0, otherwise a seed derived from it and the stage. `MapBuildContext` gives the builder the map, the config, the stats, a `LevelMapEditor` and a `SeededRandom`.
- **Completion and progress** are the root builder's: by default the map is complete when a live space and root area exist and no live area is pending; progress is processed / live areas.
- **Builders now:** `placeholder` builds one hardcoded room hovering in void in 4 steps: the root, `outside` (split into `inside` and `outside.rest`), the room's geometry (shell with one 0.5 m wall, door, sometimes stairs or a ladder with a hole onto the roof, windows, door and climb clearance reservations, and walking-path reservations joining the doors and the climb), then its entities (spawn on the free cell nearest the centre, lights, props including groups of up to 3 small pictures on one wall face, furniture nudged off the thick wall into the next cell, then books and vases on table and bookcase surfaces, slightly twisted and sometimes overhanging, and piles on lying books). `test` (only when forced) writes nothing and only counts steps, for timing tests.
- **Realization** is not a step: whenever generation stops in the map phase (finished, a `Step`/`Area` run done, a pause), the generator realizes the map. Only the pieces of sources touching chunks stamped after `LilMap.RealizedRevision` are redone; new pieces are appended. So a stepped run shows the room's geometry first, then its furniture, and every published world has up-to-date pieces. A consumer redraws `LilSpace.ChunksChangedSince` the `RealizedRevision` it last drew, within one run (`LilWorld.RunId`; see Chunk revisions).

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

- `LevelGenerator` republishes a `Running` status at every phase transition and after every map step. The map fraction comes from `MapGenerator.EstimateProgress()`, the root builder's estimate (by default the mean over live areas: expanded or finalized 1, planned 0, building `Stage / AreaSteps` of the area's builder, never 1; the test builder: steps done / configured steps). The generator never publishes a lower value than before.
- Completion never decreases within a run. A resumed run continues from the paused value (also in `GenerationStatusStore.TryBeginResume`); a fresh run starts at 0.
- `Finished` reports exactly 1.0; `Paused`, `ValidationError`, `Cancelled` and `Error` keep the value reached.

`GenerationStatus.Elapsed` is the processing time measured by `LevelGenerator` with a `Stopwatch`. It runs from the start of `Execute` to just before the terminal publish, so the world copy is not counted. It accumulates across resumes, does not count time spent paused, and is zero for `None` and launch failures. It is diagnostic only: it never influences generation and is not part of `LilWorld`, so determinism is unaffected. The first runs in a fresh process include JIT warm-up (about 10-20 ms).
