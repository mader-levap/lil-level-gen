# Map generation: discussion notes

Reference record of design discussions about map generation. Decisions here feed `MAP.md` and the undertakings. The overview is `MAP.md`; the Map section of `GENERATOR.md` was rewritten to match these decisions (UNDERTAKING_01, phase 13).

## Decisions

### D1. 1 m grid, walls on faces

- The map is a grid of **1x1x1 m cells**. The old 2x2x2 m cell and the "non-uniform repeating cells" idea from `GENERATOR.md` are dropped.
- A **cell** is 1 m³ of *space*: empty (air), solid, or occupied by a shaped feature (stairs, ramp...).
- A **face** is the boundary between two neighbouring cells. Walls, floor/ceiling slabs, railings and openings live on faces.
- Thickness is a property of the boundary type (e.g. interior partition ~0.12 m, exterior wall ~0.3 m, slab ~0.25 m). The mesh is centred on the grid line; the logical grid stays clean. A 1 m corridor ends up ~0.88 m clear, which is realistic. Entity positions stay on the grid plane; realization offsets them by half the thickness of the boundary they stand on or hang on (a body by every boundary it touches). A body's box as drawn, offset included, must not reach into a movement-blocking boundary (D10), so what passes the grid rules also fits once drawn.
- **Solid cells** remain for genuinely thick masses: castle walls, pillars, rock, chimney stacks. So: thin partitions on faces, thick masses as solid cells.
- **Faces next to solid cells:** a face inside a mass (solid ↔ solid) is empty. A face on a mass's surface either carries a boundary, which hides the solid's surface, or none, and then the surface comes from the cell's `Material` or from cladding (the face's finish on the open side). Never an opening into a solid, except a portal end's opening (a portal door set into rock). Only opaque boundaries sit against solids, so a solid surface is never seen through a boundary. See `../undertakings/01/img/solid-surface.svg`.
- **Boundary behaviour is in flags, not kinds.** A boundary type has a `Kind` (wall, slab, railing: the mesh family) and flags for what it blocks: movement, sight, and whether things can be mounted on it. Rules read only the flags, so a glass wall is a see-through `Wall`, a curtain a passable one, a grating a see-through floor. A railing's height comes from the grid (boundary on the bottom row of a storey, open faces above).
- **Canonical cells and finishes.** Each cell fill uses only its own field (`Material` only on solid cells), so equal content is equal bits. Finish 0 on a hidden side is required; on a visible surface it means the theme's default finish.
- **Slabs are centred too.** One rule for all boundary kinds. The cost is accepted: floor height is `z + Thickness / 2` (bare solid: `z`), so different slab types make steps (filled by realization like wall jogs, or avoided by using one slab type, also on rock), and features (stairs, ramps, elevators) must take their end heights from the slab at each end. Flush-top slabs (floor always at integer `z`) were considered and rejected for uniformity. See `../undertakings/01/img/floor-height.svg`.
- **Each face is stored once.** A cell owns its -X, -Y and -Z faces; its +X/+Y/+Z faces belong to the neighbours. This removes the class of bugs where two copies of a shared wall disagree.
- **A face has two sides:** one structural type plus a finish for side A (towards minus) and side B (towards plus). A bathroom/bedroom wall is tiled on one side, wallpapered on the other. Theme boundaries show up exactly here, so morphers know where transition pieces are needed.
- Accepted trade-off: walls snap to whole metres (no 2.5 m rooms). A per-wall-run offset can be added later as an extension, not a rewrite.

### D2. Things that don't fit the grid

- **Openings** (doors, windows, arches, holes, vents) are separate objects: a rectangle of faces on one plane plus a kind, e.g. 1x2 door, 3x2 arch. Not per-face flags. A door is also a gameplay object that can carry a graph condition. Each kind has fixed behaviour: windows pass sight but not movement; doorways, arches, holes, hatches and vents pass both. All faces of one opening share one boundary type. A wide window may be several neighbouring windows joined by object links (D12) rather than one wide opening, so a builder can choose between one wide window and several small ones.
- **Stairs and ramps** are **features** covering a box of cells with a direction. A real storey (3 m rise) needs ~5 m run, so rise per cell is fractional; cells inside are marked as occupied by the feature, and the walkable surface height can be derived for validation and navmesh hints. Stairs carry a shape (`EnFeatureShape`: `Straight`, `UTurn`, `Spiral`; other kinds `None`): a box that doesn't suit its shape is refused (`MapFeatureShapeInvalid`), and the validator checks the box against the rise between the floors at its ends (`MapFeatureRiseUnfit`, 0.18 m risers, 0.28 m treads). A feature also has an outer box (`OuterMin`, `OuterMax`, relative to the box's minimum corner, world axes; the spec's null means the whole box; `MapFeatureOuterInvalid`), the space its piece takes: only the width of stairs and ramps is free, and a wall ladder touches its wall. Builders size stairs to the walls beside them with `FeatureSizing`; the validator reports a flight that shows less than `MinWalkWidth` (`MapFeatureWidthTooSmall`). Its inner box (`InnerMin`, `InnerMax`, within the outer one; null means the same as it; `MapFeatureInnerInvalid`) is how far it may clip: stairs are drawn shifted across their direction off thick walls by `DrawnFit` (D10), as are wall ladders narrower or thinner than their box, clipping into them no further than the inner box allows, else `MapFeatureTooNarrow`; a drawn box overlapping another feature's is `MapFeatureHitsFeature`. `AddFeature` refuses all three, and a feature drawn into a live entity or spilling into a live reservation's box (`MapEntityHitsFeature`), with `InvalidOperationException`; walls written later are left to the validator. `LevelMapEditor.FindFeatureConflicts(spec)` lists the same reasons as issues without throwing, so builders can try a spot (`AddFeature` is built on it): `MapFeatureBoxNotFilled`, `MapFeatureInnerFaceNotEmpty` and `MapFeatureMountUnsupported` (one each, first problem), then `MapFeatureTooNarrow` (which ends the list), then one `MapFeatureHitsFeature` per feature and one `MapEntityHitsFeature` per entity or reservation, each in id order.
- **Furniture, props, entities** are not grid-snapped: world-space `Vector3` position plus **full rotation** (furniture on ceilings needs it), with an anchor cell for ownership and an optional mount naming the face of that cell it hangs on (wall, floor, ceiling). Mounted entities need a boundary or solid behind the face, and their position (the attachment point) lies on that face's grid plane (boundary thickness added by realization). An entity's area is its anchor cell's owner, never a stored copy.
- **Openings work in any orientation:** trapdoors and holes are openings in a floor/ceiling slab (`Hatch`, `Hole`). The clear area is an inset in metres from the rectangle's edges, not wall-only sill/height. A boundary perpendicular to the opening at one of its edges covers half its thickness of the rectangle; the inset there should reach past it (builders add their frame width to it), else the validator warns `MapOpeningInsetCovered`. Holes (no frame) and a doorway's bottom (its threshold) aren't checked. An opening too small to use is an error, `MapOpeningTooSmall`: its clear size (the rect less, at each edge, the larger of the inset and the trim) must reach `CnfValidMapOpt`'s minimums: `MinWindowGlass` (0.1 m each way) for a window; `MinWalkWidth` × `MinWalkHeight` (0.6 × 1.7 m) for a doorway or arch two or more rows high; `MinCrawlSize` (0.5 m each way) for a one-row doorway or arch (a crawlspace), a hatch, a vent or a hole. Openings joined by `Joined` links are measured as one wider opening (a wide window, a double door): insets at a joint don't count, and a perpendicular boundary at a joint splits them (`OpeningClearance`).
- **A feature owns its whole box:** faces inside it are empty, so a stairwell needs no hole object. Railings, walls and openings that need a lid, lock or secret go on the box's boundary faces, e.g. an attic hatch on the top face of the ladder's column.
- **Climbing aids are features, not openings:** ladders and ropes occupy a column of cells and name what they hang on with the same face mount as entities (wall face for a ladder, ceiling for a rope). An opening lets you *through* a boundary; a feature lets you *climb*. A ladder into an attic is a hatch (opening) plus a ladder (feature).
- **Drops are one-way:** a floor opening without a climbing aid can only be dropped through. Passages carry a direction (reusing `EnPassageDirection`), which maps naturally to one-way graph edges.
- **What can be one-way:** doors and vents (the opening's `PassableFrom` names the side that opens it), portals (their own direction) and drops (gravity). Open ground, stairs and climbs are always bidirectional. A realized passage is made of the elements its kind names (doorway, vent, stairs, ladder, floor hole, portal).
- **Diagonal / curved walls:** postponed. Cells get a shape value (`Full` only for now) so they can be added later.

### D3. Spaces and portals are first-class

Several degeneration ideas break Euclidean geometry: room bigger on the inside, "infinitely tall" room, corridor looping into itself. A single global grid can't hold these, so:

- `LilMap` contains one or more **spaces**, each with its own grid and coordinate frame.
- **Portals** link a face rectangle in one space to a face rectangle in another (or the same) space.
- A portal acts only when its face is crossed from its own side; from behind, normal geometry applies. Its faces are open or exactly one opening whose kind passes movement (not a window; allowed even with solid behind), and that opening carries locks, secrecy and one-way direction. Faces store no portal id: a portal index (in the map editor, or `GetPortalIndex` for readers) finds portals from the grid.
- Each portal end names the side of its face the player stands on; with a quarter turn this gives a rigid transform (no scaling or mirroring), so the ends may face any direction (north wall → east wall, wall → floor).
- An area's children may lie in another space; bounds containment between areas applies only within one space.
- At first there is exactly one space and no portals. The concept exists from day one because retrofitting it later would be painful.

### D4. sXarea tree replaces Area/Room/Cell

- One recursive area type instead of fixed `LilArea` → `LilRoom` layers; builder depth varies. "Room" is just a tag on a leaf.
- **Nesting** is the normal case: building → storey → flat → room are parent/child areas.
- **Overlapping** means siblings intersecting; mostly a degeneration effect (melted layouts, torture room cut into a flat).
- **Ownership rule:** bounding boxes may overlap freely, but **every cell has at most one owning leaf area**. An area's real shape is the set of cells it owns. A per-cell owner grid makes "which area/theme is this?" O(1).
- **Ownership is stored, not computed.** The per-cell owner is the source of truth for area shapes, so areas can be non-box (L-shaped flats) and morphers can reshape them cell by cell. "Child overrides parent, siblings by priority" is only the default rule builders use to fill it initially; an area's bounds are just its bounding box.
- **Unowned = free void.** A cell with no owner is outside the playable map: no theme, no graph node, never reachable. It is free: any builder may claim it, so areas can grow outwards (into never-claimed space or into gaps left by other expansions). Must be owned: entity anchor cells, at least one side of every wall/slab face (so it has a theme), and every reachable cell. Walkable outdoor space (street, courtyard) is a real area.
- **Reserved void.** Space left empty on purpose (duct, light well, rock that must stay) is owned by a leaf with role `Reserved`, so other builders can't take it. Never reachable.
- **Bounds are always tight.** Every ownership write goes through the map editor (`LevelMapEditor`, the public single writer of a map, used by the generator and the editor app), which keeps the bounds of the leaf, its ancestors in the same space, and the space equal to the box of the cells they actually hold, growing and shrinking (per-layer cell counts make shrinking cheap; they live in the editor, never in the map). An area or space with no cells has no bounds. When several builders compete for free space, the fixed expansion order keeps the result deterministic.
- **Owner grid is separate from geometry.** Ownership exists before geometry (a planned area owns its volume while nothing is built), and most geometry consumers don't need it. Both grids share one generic chunked-grid implementation.
- **Themes inherit by prefix.** (`Theme`, `Subtheme`, `Zone`) on an area: 0 = inherit from the parent. A room usually sets only its zone; a theme switch (castle room in a home flat) sets the theme, which resets subtheme and zone, because they only mean something within their theme. Re-theming a subtree is one write; effective values come from one resolving helper. Tags, builder, role, priority and seed don't inherit.
- The tree is kept in the final output: the editor needs it for debugging, morphers need it, the game can use it for ambience zones, lighting, local degeneration, monster territories and names ("Flat 3B").

### D5. Planned passages are the contract with the graph

- A higher-level builder declares **planned passages** between child areas: the two areas, rough location (face region or "anywhere on the shared boundary"), kind (door, open, stairs, crawl vent), required/optional, linked `LilEdge.Id`.
- Lower-level builders realize them as concrete openings, features or portals and record which.
- **Openings keep their own copy of locks, secrecy and one-way direction** (`LilCondition`s, reused from the graph; a `Secret` flag, also on the passage as the builders' contract; `PassableFrom`). The game reads them from the door directly, map-only locks are possible, and one edge split into several doors can spread its conditions across them. The validator checks the copies against the graph.
- **Other edge properties are checks, not fields:** a `Chokepoint` edge has exactly one passage (openings only in series), and a one-way passage runs from the edge's `From` node (`AreaA`) to its `To` node (`AreaB`).
- **Nodes are interpreted freely.** A node can be part of an area, one area, or several areas at any level. Each area lists the nodes its subtree realizes; a finalized leaf holds at most one (tiny nodes get their own leaf), an expanded area holds the union of its children's. A planned area's list is the contract for its builder and may name several nodes even while it is still a leaf; the one-node limit applies once it is finalized.
- **Every reachable cell belongs to a node.** Transit space (corridors, stairwells) is part of some node; a node-less corridor would connect nodes the graph doesn't. So an edge is always a crossing between the cells of its two nodes: one passage serves at most one edge, one edge may have several passages. Passages may join areas at any level.
- Traceability: graph node → areas, graph edge → passages → openings, `LilCondition` → lock on the opening, POI → entity, `RelSize` → owned volume. The map validator checks all of it, plus reachability on the actual cell/face grid.

### D6. Three layers

1. **Structure:** area tree, tags, planned passages. Builders work here.
2. **Geometry:** cells, faces, openings, features, with *meaning* (e.g. "interior wall, plaster finish"), not mesh names. Morphers and validation work here.
3. **Realization:** list of kit pieces to place: asset key, variant, transform, parameters, and the geometry element it came from. Generated from geometry.

### D7. The library picks asset keys

- The library outputs **logical asset keys** (e.g. `home.wall.plaster.straight`) and chooses variants. The consumer's AssetTranslator only maps keys to real assets.
- Reasons: variant choices stay deterministic and identical across Stride, Godot and Unity; transition pieces between themes need knowledge only the generator has.
- Asset knowledge comes from separate loadable theme data (`ThmThemes`/`ThmTheme`, JSON). For each asset the library needs: key and variants, which geometry element it fills (face, opening rectangle, feature box, free prop), footprint and pivot, placement rules (tiling, corner/end pieces, min/max span, mirroring). Entity boxes and collision slots are per key, in one global entity table of the catalog, copied into the map (D10).
- The full theme catalog and the realization pass are a **later undertaking**. UNDERTAKING_01 only defines the shape of a realization entry and the asset authoring conventions.
- **Notch fillers.** Panels are centred on their planes and cover exactly their faces, so where two meet at an edge (a room corner, a wall on a floor, an opening at a corner or over a floor edge) the outer quarter of the edge is left empty, and so is the corner of three. Opening faces count as panels (their frames are as deep as their walls), except holes, which draw nothing and count as missing faces. The library emits a separate box piece per gap (`NotchFillers`, any realizer may use it): per edge, the uncovered part of each quadrant of the core (half the thickest face on each plane); per vertex, what the edge fillers and panels leave of each octant. Edge fillers are cut back where a panel crosses them or a lower-axis edge's filler (X before Y before Z) reaches in, so fillers never overlap panels or each other, and slab fillers own the corners. Along a missing block of a platform, or a gap of up to 4 blocks mostly enclosed by slab, a wall's free top or foot is filled as beside the slab, so the rim stays level (`MissingBlocks`; the gap itself stays open). Along up to 3 missing blocks of a wall, the free rims and thresholds of slabs and the ends of walls are likewise filled out to the wall's outer side, round an open corner too, where no post is added (`MissingWallBlocks`). Colour: a filler carries a finish per axis (`LilPiece.Finishes`: X colours both sides perpendicular to X, and so on). Next to a floor or roof every side takes the slab's finish on the filler's side (the floor's bottom, the roof's top), so walls never look taller; elsewhere each side continues the face whose surface it extends. The placeholder realizer keys a filler `debug.geo.filler` when its three finishes are equal (a plain cube) and `debug.geo.filler3` when they differ.

  ![Notch fillers: the notch panels leave, the edge rule (one rectangle per core quadrant), the fillers of a room corner, and cutting back](img/notch-fillers.svg) Its source is `Cells`: the cells owning every face it was computed from, so incremental realization redoes it when any of them changes.

### D8. Asset authoring conventions (contract with art)

- 1 m module.
- Pivot at the cell or face corner (minimum corner).
- Z up, +Y forward.
- Decide early, even before the catalog exists, so assets are built to fit.

### D9. Data format details

- **Ids:** map objects use `int` ids in creation order (compact enough to store in the grid). Graph objects keep their `Guid`s.
- **Removal by tombstone:** ids are never reused and objects are never deleted from their lists. A removed object stays in place with a `Removed` flag, so ids stay dense (`Id == index + 1`) and no reference needs renumbering. Removal helpers clear every live reference first. Removed children keep their position in the parent's child list, so sibling seeds never shift; a re-expanded subtree gets fresh seeds. No compaction for now.
- **Strings interned from the start:** keys, tags, theme and builder names are indices into one string table in `LilMap`. The table is plain data; the string → id dictionary lives only in the map editor (rebuilt from the table whenever an editor is constructed), so equality, copying and threads never meet hidden state.
- **Rotations:** `Quaternion`.
- **Format version:** not bumped on data changes for now. Saved-data compatibility matters only from Early Access on.

### D10. Entity types and collision

Entities need a size and a rule for what may overlap: a 2×2 carpet and a 1×1×2 standing lamp may share a cell, but a second carpet or another solid piece may not. Size and collision belong to the entity's key: every instance of a key has the same box and the same slots. Built in the first phases of UNDERTAKING_02.

**Where the data lives.**

- **Source of truth: one global entity table in the theme catalog (07), keyed by entity key**, not one table per theme. The key is the semantic identity across themes (the same asset may appear in several themes); themes only map keys to assets per theme, subtheme or zone. Every asset that realizes a key must fit that key's box (a contract with art, like D8).
- **Copy in the map: the lookup table `LilMap.EntityTypes`**, built like `BoundaryTypes`: entry 0 is "none", entries are deduplicated by key, and the key is an entry's identity (adding the same key with different data throws). The map stays self-contained: the validator, the editor app (drawing entity boxes), serialization and consumers work without the catalog. Builders add entries from the catalog; until 07 exists, builders add hardcoded types (the placeholder builder's `debug.ent.*`).
- **`LilEntity.Key: int` becomes `Type: ushort`**, an index into `EntityTypes`, the same way faces point at a boundary type. `Kind` and `PoiId` stay on the entity: they belong to the instance.

**`LilEntityType`** (record in `Data/Result/Map/`; spec `LilEntityTypeSpec`, added by `LevelMapEditor.AddEntityType` like `AddBoundaryType`):

| Field | Meaning |
|---|---|
| `Id: ushort` | index in `EntityTypes` |
| `Key: int` | interned semantic key, e.g. `"ent.lamp.standing"`; the entry's identity |
| `BoxMin`, `BoxMax: Vector3` | local box in metres, relative to the pivot (the attachment point, see UNDERTAKING_01 § Entities) |
| `Occupancy: EnOccupancy` | slots the entity claims |
| `InnerMin`, `InnerMax: Vector3` | inner box, local frame, inside the box: how far it may clip into walls and slabs when drawn (`UNDERTAKING_03a.md`, C1); the spec's null means the box itself, so nothing clips unless a type opts in |

- Local frame as in D8: Z up, +Y forward. The box is stored explicitly, so the pivot convention stays with art. The usual pivots are bottom-centre for floor items, back-centre for wall items (the box grows towards +Y) and top-centre for ceiling items.
- Markers have an empty box and no occupancy. A player spawn has a `Body` box about the player's size, so it is never placed inside furniture.

**Footprint (derived, never stored).** `EntityFootprint.WorldBox(entity, type)` rotates the local box by `Rotation`, moves it to `Position` and takes the world axis-aligned box. `EntityFootprint.Cells(entity, type)` shrinks it by `PositionEpsilon` on each axis (a box touching a grid plane does not leak into the next cell) and returns the box of cells it touches as a `LilBox` (iterated in (Z, Y, X) order). An axis narrower than twice the epsilon (a flat carpet or painting, a point marker) collapses to its midpoint; on a grid plane that covers the anchor's cell when the anchor is one of the two neighbours, otherwise the cell above the plane. So a carpet on the ceiling plane covers the cell below it. A rotation off the quarter turns claims a little more than needed; this is accepted. The anchor cell must be one of the footprint cells, which catches wrongly rotated wall items.

**Slots.** Each cell has seven slots: its volume, and the surface of each of its six faces on the cell's side (a face side, so the floor of one cell and the ceiling of the cell below are different slots). Slots are relative to the mount, never to fixed faces, so furniture on walls and ceilings (degeneration) follows the same rules as furniture on the floor. `EnOccupancy : byte` is a flags enum:

| Flag | Slots claimed | Examples |
|---|---|---|
| `Surface` | the surface of the mounted face, in every footprint cell that has that face | carpet, rug, decal, stain, painting, clock |
| `Body` | the volume of every footprint cell, plus the surfaces it touches (below) | lamp, chair, wardrobe, crate, ceiling lamp, player spawn |

- `Surface` needs a mount: a carpet on the floor claims floor surfaces, the same carpet on the ceiling claims ceiling surfaces, a painting laid on the floor claims floor surfaces.
- **Contact rule:** a `Body` item claims the surface of every outer face of its footprint that its world box comes within `MapTolerances.WallContactDistance` (0.1 m) of, except faces in its mount's direction. Faces between two footprint cells are never claimed. So:
  - a lamp stands on a carpet, and a wardrobe hung on the ceiling covers a ceiling stain (the mounted face is exempt);
  - a wardrobe against a wall claims that wall, standing on the floor or hanging from the ceiling, so a painting behind it conflicts;
  - a wardrobe hung from the ceiling that reaches the floor claims the floor, so no carpet goes under it;
  - free-floating furniture (no mount) claims every face it touches;
  - paintings on opposite walls of a 1 m corridor do not conflict.
- Anything with real depth claims `Body`, also when mounted on a wall or ceiling: a ceiling lamp hanging 0.4 m is `Surface` + `Body`, so furniture hung from the ceiling cannot pass through it. `Surface` alone is for flat items.
- Footprint cells come from the rotated box, so `Body` works in any orientation; support is checked at the `Mount` face, as before.
- **Slot key:** `LilSlotRef(SpaceId, Cell, Slot)`, with `Slot` an `EnMount`. `EnMount.None` is the cell's volume; the six face values are that cell's face surfaces, on the cell's side (the same convention as mounts). No separate slot enum.
- **An entity claims a set of slots**, usually several even with one flag (a 2×2 carpet claims four floor surfaces; a 1×1×2 wardrobe two volumes plus the wall surfaces it touches). `Surface | Body` only makes the set larger. `EntityFootprint.Slots(entity, type)` returns it in a deterministic order (cells in (Z, Y, X), then slot value).
- **Claims depend only on the entity and its type:** box, position, rotation, mount and flags. Never on map contents: the contact rule compares the box with the cell's face planes, whether or not a boundary is there. So the same set can be recomputed at any time (removal needs nothing stored per entity), and a later geometry write never changes what an entity claims.

**Conflict rules.**

- **Entity vs reservation:** a reservation conflicts with any non-reservation entity claiming one of its slots; reservations never conflict with each other (D11). Since C2 (internal `ReservationRules`) also with a spill: for each spill cell of a non-reservation entity's drawn box (outside its own footprint, a carried entity with its root's shift) that the reservation's footprint covers, the drawn box clipped to that cell may not overlap the reservation's world box by more than `PositionEpsilon` on every axis; a flat (`Surface`-only) reservation is hit by an in-plane overlap within `WallContactDistance` of its plane. Inside the entity's own cells only slots count (a carpet in a door clearance cell stays allowed). Reservations aren't shifted, so their inset is the tolerance: the placeholder's 0.15 m insets let a thin wall's spill pass and refuse the thick wall's.
- **Entity vs entity, drawn boxes** (`UNDERTAKING_03a.md`, C1; internal `DrawnOverlapRules`): two non-reservation entities with `Body` or `Surface` conflict when their drawn boxes (below) overlap. Two flat `Surface`-only items on the same plane are tested as rectangles in it; a flat `Surface`-only item and a body mounted on the same plane are allowed (a lamp on a carpet, a chair over a stain, a flat picture behind a wall cabinet); any other pair by the separating-axis test, each grid body's box first grown toward every walled side whose wall surface it comes within `WallContactDistance` of, to that distance into the wall (not toward its own mount), so nothing hides behind a wardrobe near a wall. Touching is allowed. Entities on one root keep their stacking test. An entity whose fit is infeasible takes no part. So two small items may share a cell (a chair and a lamp), and a turned entity no longer conflicts per cell.
- **Entity vs feature:** an entity whose root's footprint meets a feature's box may stand there (a lamp on a staircase); any other entity, carried ones included, is refused when its drawn box overlaps the feature's (`MapEntityHitsFeature`).
- **Entity vs geometry:**
  - every footprint cell lies in the space, is owned and is not solid (feature cells are allowed, as for anchors: a lamp on a staircase);
  - no movement-blocking face lies strictly between two footprint cells: a bed does not cross a wall, a lamp does not pierce a slab, a carpet does not run under a wall;
  - a claimed face surface is not cut by an opening: no wardrobe in front of a window, no painting over a door, no carpet over a hatch.
  - an item with `Surface` has a mount.
- **Trade-off:** a flat item under a `Body` on the same mounted face is allowed even when it has some thickness (a 5 cm painting under a chair hung on the wall may overlap it slightly). If this shows, the exemption can be limited to surface items thinner than a set limit.
- **Trade-off:** a spill claims no slot, so it may narrow a reserved cell, but only up to the reservation's box: a builder that wants no spill at all reserves the full cell. Turned entities are judged by their axis-aligned box.

**Enforcement.**

- **Occupancy index** in the editor, never in the map (like the string dictionary): internal `SlotOccupancy`, shared with the validator. Per slot, the ids of its live non-reservation holders and of its live reservation holders (any number of each). It decides reservation conflicts and finds the candidates for the box test: the non-reservation holders of every slot of the claimant's drawn cells grown by one cell (a shift is under half a cell, so that reaches every box it can overlap), plus everything carried on a candidate root. Rebuilt on construction from live entities in id order; entities whose footprint cannot be computed (NaN position, bad type box) are skipped. `AddEntity` throws if a reservation conflicts, a drawn box overlaps (or a geometry rule fails), then records the slots; `RemoveEntity` recomputes the set and removes only that entity's holds, so other reservations of a slot keep it.
- `LevelMapEditor.FindEntityConflicts(spec)` returns the reasons `AddEntity` would refuse a spec with valid input as `LilIssue`s with the validator's codes, without throwing, so builders can try a spot (exceptions are not control flow). Order: `MapEntityAnchorInvalid`, `MapEntityMountUnsupported`, `MapEntityPoiDuplicate`, for a carried entity `MapEntitySupportInvalid` (which ends the list) and `MapEntityNotOnSurface`, then the placement codes (one each, first problem: `MapEntityFootprintInvalid`, `MapEntityCrossesBoundary`, `MapEntityHitsBoundary` only without a crossing, `MapEntityBlocksOpening`, `MapEntityMountContactLow`), then one `MapEntityOverlap` per conflicting entity in ascending id order (a reservation by slot, with the first shared cell, else by a spill into its box, with the first such spill cell in (Z, Y, X) order; anything else by drawn box, with the cell holding the centre of the overlap), then one `MapEntityStackOverlap` per overlapping entity on the same root, then one `MapEntityHitsFeature` per feature in id order (for a reservation: a feature whose drawn box spills out of its box into the reservation's, by the same test; a reservation over the feature's own cells, such as the stairs' clearance, is never hit). The proposed entity has no id, so it is not a subject. `AddEntity` throws `InvalidOperationException` with the joined messages. Invalid input still throws `ArgumentException`. Features have the same pair: `FindFeatureConflicts` and `AddFeature` (see the features bullet in the geometry section).
- **Footprint and drawn box** (`UNDERTAKING_03a.md`, phases B1 and C1): the footprint (logical box and cells) decides anchors, slots and crossing; the **drawn box** is where the piece goes. Internal `DrawnFit`, shared by the editor, the validator and the realizer, places a grid `Body` (not a `Reserve`) per free axis between limits read from the footprint's sides: a walled side's hard limit is its plane and its soft limit the wall surface; an unusable neighbour (solid, unowned, out of limits) limits both to the plane; otherwise both are a cell further (the soft one at that plane's wall surface). The outer box moves the minimal distance within the soft limits; when it can't, it is centred and clamped so the outer box stays within the hard limits and the inner box within the soft ones; failing that, the fit is infeasible. The mount axis is fixed flush on the mount and only checked. A non-body moves only off its mount; a carried entity takes its root's shift. Rules on the drawn box:
  - `MapEntityHitsBoundary`: an infeasible fit (subject: the limiting side's face) or, as a final check over the drawn cells grown by one cell, the outer box crossing a movement-blocking plane or the inner box reaching into a boundary volume (half the thickness on each side of the plane). So a book overhanging a table's wall-side edge, or a body as wide as a corridor, is refused;
  - **spill cells** (drawn cells outside the footprint) must be in limits, owned and not solid (`MapEntityFootprintInvalid`), may not come within `WallContactDistance` of an opening (`MapEntityBlocksOpening`), and count for mount contact. A spill claims no slot.
- **Mount contact** (`UNDERTAKING_03a.md`, G1): for a grid entity with a mount, the face of its drawn box turned most toward the mount is projected onto the mount plane, and at least 80% of it (`StackingRules.MinContactFraction`, as for stacking) must lie over faces of the mounted layer of its drawn cells that have support (`MapRules.HasSupport`) and no opening. Otherwise `MapEntityMountContactLow` (subjects: the entity, the first unsupported face it touches, in (Z, Y, X) order). Not checked after `MapEntityMountUnsupported`, a footprint problem or `MapEntityBlocksOpening`, so one cause gives one issue. No flatness check: hovering is `MapEntityMountOffPlane`. Entities at the default positions (centred on their face) pass.
- **Headroom:** `LevelMapEditor.FindSurfaceHeadroom(supportId, surfaceIndex)` gives builders the room above a surface in metres: a compartment's height; for an open surface, the distance along the support's up axis from the surface as drawn to the first movement-blocking face (its near side) or void, solid or out-of-limits cell, the smallest over the cell columns under it; 0 for a tilted support. Entities are ignored.
- Crossing is judged on the boundary type's `BlocksMovement` flag alone: an opening never lets an entity span a face, so doorways stay clear. The placement rules live in one internal helper shared by the editor and the validator.
- Geometry writes after placement (a wall through a bed, a solid fill under it) are not refused, as for anchors; the validator catches them.
- Validator, table stages (integrity and geometry): the usual table checks (`MapEntryNull`, `MapIdNotDense`, `MapTableTooLarge`, `MapTableKeyInvalid`, `MapTableKeyDuplicate`, `MapStringIdOutOfRange`; an entity type past the table is `MapTableIndexOutOfRange`), `MapEntityTypeOccupancyInvalid` (undefined bits, or anything on entry 0) and `MapEntityTypeBoxInvalid` (entry 0 not a zero box; otherwise a corner non-finite or outside the coordinate limits, min > max on an axis, or a `Body` without positive extent on every axis; a `Surface`-only box may be flat, a marker's may be a point; the inner box finite, min ≤ max, inside the box). Objects stage: type 0 is `MapEntityTypeMissing`. Collision is checked for every live entity whose anchor, position, rotation and type are sound (entities failing those are reported only for that): `MapEntityFootprintInvalid`, `MapEntityCrossesBoundary`, `MapEntityHitsBoundary`, `MapEntityBlocksOpening` and `MapEntityMountContactLow` through the same internal `EntityPlacementRules` as the editor (one each, first problem), `MapEntityOverlap` by building the slot map in one pass over live entities in id order, each pair once at the later id (subjects: the entity, the other, the cell), and `MapEntityHitsFeature`.

**Stacking** (`UNDERTAKING_03a.md`, phases S1 and S3). An entity may stand on another: `LilEntity.Support` names its support (0 = on the grid), which has a lower id and may itself be carried, so chains have any depth and can't loop. Types carry `Surfaces` (boxes where things stand, each offered while the type rests on its `Face`; flat along that face's axis = open above) and `RestFaces` (faces a carried item may rest on). A support rests on one face (internal `SupportFrame`): a root mounted on a floor or a ceiling on the face turned toward it (none when tilted), any other root on `Bottom`, a carried support on the rest face its pose turns down; so up is the same all along a chain. A carried entity rests with a rest face down on a surface of the face its support rests on, tested in the support's rest frame: on a surface open above at least 80% of its face in contact must lie on it (overhang and any yaw allowed), in a compartment its box lies wholly inside; it stays under every compartment its supports stand in (`MapEntityNotOnSurface`); the support rules (no `Reserve` at either end, no mount, anchor in the support's footprint, which replaces "the footprint covers the anchor"; the position then lies in the closed box of the entity's own footprint instead of its anchor cell, since its pivot may rise past the support's cells) are `MapEntitySupportInvalid`; a bad surface or rest-face bit on a type is `MapEntityTypeStackingInvalid`; a missing or removed support is a reference error. Its root is the entity on the grid at the bottom of its chain. It claims no slot in the root's footprint cells and shares its other slots with the entities on the same root, which are tested against each other exactly, except against their own supports below (`MapEntityStackOverlap`, touching allowed). The claims depend on the root, so `EntityFootprint.Slots` has an overload that takes it. Removing a support removes everything above it. A carried entity with an unfit support claims nothing. `FindSurfaceHeadroom` works on carried supports too: 0 for a surface of a face the support doesn't rest on, and no more than the room left under the compartments below.

**Out of scope (open):**

- door clearance (keeping the cell in front of a doorway free) is a reservation entity (D11), placed by the builder; real blocking is caught by reachability (04);
- full box tests against reservations: inside an entity's own cells they stay per slot (C2 added only spills).

**Rejected:** allowed mounts per type, since degeneration puts furniture on ceilings on purpose.

### D11. Reservation entities (keep-clear space)

Space that must stay empty (a door clearance, a path between doors, free space before a window or stair, a wall kept bare) is an entity of kind `EnEntityKind.Reserve`. It claims slots like any entity (D10), so `AddEntity`, `FindEntityConflicts` and the validator keep everything else out of it, for every builder and for hand edits alike, with no rule of its own. It is never spawned or realized: the editor app and the game skip it (the editor may draw it in a debug view), realization makes no piece for it.

- **What it keeps clear** comes from its type: `Body` for volume (free floor space: a box filling the cells inset 0.15 m on every side, more than `WallContactDistance`, so it claims the cell volumes and no faces, and a painting or carpet next to it stays allowed); `Surface` with a mount for a bare face; both for "nothing at all".
- **Purpose** is the type key, by convention `reserve.<purpose>` (`reserve.clearance.door`, `reserve.clearance.wardrobe`, `reserve.clearance.bookcase`, `reserve.path.len<L>.z<H>`, `reserve.wall.bare`). The key only labels; the kind decides the behaviour. A type has one box, so a purpose whose boxes vary in size has one type per size (a path run L cells long and H cells high).
- **Shapes:** a reservation is a box. A path is a chain of reservations, one per straight run of cells. How to route a path is the builder's rule; the reservation is only the mechanism. The shared rule is `PathKeeper` (`UNDERTAKING_03a.md`, walking paths): a tree of shortest routes, fewest turns on ties, over walkable cells.
- **Overlap:** reservations never conflict with each other, and don't box-test each other. Against drawn boxes (D10) they refuse a spill of an entity or a feature into their box beyond their inset (C2), so `AddFeature` refuses a feature drawn into a live reservation, and `PathKeeper` routes paths around spilled cells. Overlapping reservations add up: each keeps its own type and purpose, and every other entity must avoid all of them. A reservation still fails where a non-reservation entity already holds one of its slots (it could not keep that space clear).
- **Reservations that belong to an item** (the space in front of a wardrobe) are placed with it: the builder checks the reservation first, then the item, and adds both only when both fit, then binds them with an object link (D12), so removing either removes both.
- **Check:** a `Reserve` entity whose type claims nothing gets the warning `MapEntityReserveClaimsNothing`.

**Rejected:**
- merging overlapping reservations into one new reservation entity: an entity is one box and the union of two boxes usually is not one (the bounding box would claim cells neither reserved); every combination would need its own type; the purpose of each part would be lost; and removing one owner (a wardrobe) could not undo the merge;
- a special key prefix (`_empty`): untyped (a typo makes a visible prop), it takes a character from the key namespace that themes and assets share, and every consumer would parse strings;
- a `Reserved` area: areas own cells exclusively (the room would lose them), `Reserved` means never playable, and an area cannot reserve a single face;
- a flag on `LilEntityType`: works, but adds a field; the kind already exists per entity and is what consumers switch on.

### D12. Object links

Some map objects belong together. `LilMap.ObjectLinks` is an object list like the others (id = index + 1, tombstones): each `LilObjectLink` joins two different live objects and has a kind (`EnObjectLinkKind`, one byte). An end is a `LilMapObjectRef`: the list (`EnMapObjectKind`: opening, feature or entity) plus the id. Any two linkable objects may be linked, even far apart and of different lists (geometry to an entity); what a link means, and which ends make sense, depends on its kind.

- **Ends in order:** `A` and `B` are stored in order (by convention the owner first), so a later directed kind (a switch controlling a lamp) needs no format change. A symmetric kind ignores the order.
- **`Bound`:** the objects exist only together. `RemoveOpening`, `RemoveFeature` and `RemoveEntity` remove the object and everything connected to it through `Bound` links, following chains and crossing lists, then every link touching a removed object. Every member is checked first: if one cannot go (an opening holding a portal end), nothing changes. They return the removed objects, sorted by list, then id, so the editor app can update its view. The wardrobe and its clearance (D11) are bound.
- **`Joined`:** two openings of one kind, in the same space and plane, on the same rows, touching along the wall, are parts of one wider opening. For example, builder can make a wide window as 1×1 windows joined in a row; the realizer picks each part's piece from its joined sides (small, left, middle, right). `Joined` does not cascade: removing one part removes the link only, and the neighbour is realized anew (a lone part becomes a small window).
- **Unlinking:** `RemoveLink` removes the link only; both objects stay.
- **Stamps:** adding or removing a link stamps the chunks of both live ends, since realizing an object may depend on its links (a joined window on its neighbours).
- **Rules:** `AddLink` refuses an undefined kind or `None`, a self link, a missing or removed end, an end of a list that cannot be linked, ends that the kind does not accept (`Joined` openings that do not form one), and a second live link of the same kind joining the same objects (in either order for a symmetric kind). The validator reports the same: `MapEnumUndefined`, `MapReferenceMissing`/`MapReferenceRemoved`, `MapObjectLinkInvalid`. Removed links are not checked.

**Rejected:**
- a group id on the object: smaller, but only one undirected kind of link per object, so later purposes (a switch for three lamps, a key for a chest) would need another mechanism;
- a one-level cascade: the result would depend on which member of a chain is removed;
- one wide window opening with the parts chosen at realization: simpler data, but the choice of one wide window or several small ones would be lost, and removing a part would need the opening split;
- separate link lists per object list: the same rules and code three times, and no link from geometry to an entity.

## Practical constraints

- **Size:** 300x150x18 is ~810k cells and ~2.4M faces. No object per cell: flat arrays of small structs, `ushort` indices into tables of types and finishes. Table entries are identified by their key (unique per table, at most 65 536 entries); adding an identical entry returns the existing index. Enums in map data are `byte`: cell 8 bytes, face 12, owner 4, so ~48 bytes per cell with its faces (~39 MB for a dense 300x150x18 map; ~47 MB with chunk padding).
- **Chunks** of 16×16×4 (first 16³): maps are wide and low, so flat chunks waste little height (padding ≤ 3 cells, the face-only roof layer stays small) and every per-chunk array stays below the Large Object Heap threshold. In a finite, mostly filled map their main value is growth without knowing the extent, uniform addressing independent of history, and per-chunk bookkeeping later (editor redraws, copy-on-write, parallel work); free empty volume is a bonus. Lookup by dictionary, every enumeration in (Z, Y, X) order; serialization skips all-default chunks so the format is canonical. A single dense box per space and variable-size regions were rejected (no growth without copying; regions need layout management that depends on history).
- **Step consistency:** `GENERATOR.md` requires valid data after every step. With fractal builders a step is naturally "expand one area", so an unexpanded area must be valid output too (e.g. drawn as a placeholder box). Areas carry a state for this.
- **Map steps plan, then write:** cancellation is checked only before a step's first write, so it never interrupts a write and the map never needs a reset.
- **Public map validation:** `LevelMapValidation` (the editor app validates after edits and loads); stages gate later checks; `Enabled` only switches the run during generation.
- **Map issues point at cells and faces** (space + box or face rect), not only at objects; one code per check, capped per code, reported in a deterministic order.
- **Loading is hardened, not validated:** a corrupt file fails with `InvalidDataException` (allocations bounded by the bytes present, ids assigned by position, canonical chunks); `LevelMapEditor` checks the references it indexes with when built on a loaded map; full validation stays separate so broken maps can be kept for debugging.
- **Coordinates:** cell `(x, y, z)` covers `[x, x+1) × [y, y+1) × [z, z+1)` metres in its space. The floor slab of a cell is its -Z face. Z is up.

## Undecided

- **Editor API for editing existing maps.** UNDERTAKING_01 gives `LevelMapEditor` only what generation needs: creation (`Add*` with all fields), removal, ownership and geometry writes, area state transitions (`FinalizeArea`, `ResetArea`, `AddArea` expanding its parent) and passage links at creation (`passageId`, `MarkPassageRealized`). The editor app will need more, to be designed in a later undertaking:
  - changing fields of existing objects: area theme, tags, `Priority`, `Role`, `Builder`, `GraphNodeIds`; opening `Locks`, `Secret`, `PassableFrom`, `Inset`, `Kind`; entity transform, `Mount`, `Key`; passage fields;
  - re-linking: moving openings, features and portals between passages, unlinking without removing, retargeting a passage's areas;
  - moving or resizing openings, features and portals;
  - whether map records stay mutable through internal setters only, or become immutable with replace-style updates;
  - generic setters versus one method per edit, undo support, and change notifications for redraws.

## Undertakings

DONE:

- **01: data structures.** `LilMap`, spaces, area tree, cells/faces/openings/features, passages, entities, realization entry shape, serialization, geometry validation.
- **02: placeholder builder.** Starts with entity types and collision (D10). One hardcoded room, realized very simply into `debug.*` pieces.
- **03: editor app.** The Stride editor spawns the placeholder room from its pieces (debug meshes, lights, area overlays) and redraws only changed chunks as generation steps.

TODO:

- **03a: map work before 04.** Stacking first: entities standing on other entities' surfaces; then bodies clear of boundary thickness, stair shapes and walking paths.
- **04: theme catalog and realization.** `Thm*` data and the pass turning geometry into asset keys.
   - Final-step check: every playable leaf resolves to a non-zero theme, and every resolved (theme, subtheme, zone) exists in the catalog.
   - The catalog provides default finishes per boundary type and for solid masses (used where a visible finish is 0).
   - Open: a face between two owned areas with different themes needs a rule for whose structure (boundary type) wins and where transition pieces go; shared with the morphers (09+).
- **05: builder framework.** `AMapBuilder` recursion, builder selection per area, planned passages, step-by-step expansion with valid output after each step. Also features (like stairs), elevator shafts (sealed or empty; working elevators later), multiple storeys.
- **06: map validator.** Reachability on the real grid (crossing portals through the portal index); map ↔ graph consistency (nodes ↔ areas, edges ↔ passages, conditions ↔ locks, POIs ↔ entities). Rules that follow from free node interpretation (D5):
   - no live area is still `Planned` or `Building` after the last step;
   - every reachable cell belongs to a node: reachable leaves have exactly one, reserved and void cells none;
   - a node's cells are connected without passing through another node;
   - map crossings between nodes exist only where the graph has an edge;
   - secret edges are realized through secret openings only, and secret passages match their edges;
   - a chokepoint edge has exactly one passage, its openings in series;
   - a one-way passage runs from the edge's `From` node to its `To` node;
   - a POI entity exists for each POI that needs one and is anchored in an area realizing its node;
   - an edge with conditions is realized only by openings carrying the locks; an `Open` passage (no boundary) can't hold a lock;
   - movement and sight across a face come from its boundary type's flags plus openings that pass them (a window passes sight only).
- **07+: morphers and degeneration.** Natural → subtle unnatural → surreal; theme mixing and transition pieces; portals between spaces. Example of a mild effect: doors and windows to nowhere, built as a 1-cell niche behind the opening with a bare solid surface or wall at its back (openings never sit directly against a solid).
