# Map generation

Overview of how *Lost in Limbo* maps are generated and what a generated map holds. The reasons behind each decision are in `MAP-NOTES.md` (D1–D10); what makes a map fun is in `MAP-FUN.md`; raw ideas live in `MAP-SCRATCHPAD.md`. The per-type data reference is the Map section of `../../GENERATOR.md`.

The work is split into **undertakings**, each in its own folder `../undertakings/NN/`: the file `UNDERTAKING_NN.md` holds goals, phases, status and history, and the folder also holds the undertaking's resources (pictures in `img/`, pages in `pages/`). The overview and design notes (`MAP*.md`) live here, in `main/`.

## Goal

Generate believable places you could imagine finding yourself in (a flat, an apartment block, a castle), and then, as `Degeneration` rises, twist them into surreal, warped and disturbing ones:

- **Natural decay:** cracks, dust, mould, bricked-up windows.
- **Subtle wrongness:** stairs that stop at the second storey, a flat two storeys high, a missing wall between a flat and the public corridor.
- **Surreal:** furniture on the ceiling, a storey one cell high to crawl through, an infinitely tall room, melted layouts, rooms from another theme cut into a home.

Mixed themes must look deliberate, never like a bug: no colliding or glitching geometry.

## Approach

1. **Fractal builders build the base reality.** A builder receives an area, divides it into child areas, tags them, plans the passages between them, and hands each child to the next builder, possibly one of another theme. Example: a home builder turns a large box into an apartment block, then storeys and stairwells, then flats and corridors, then rooms, and finally geometry and furniture. Every builder must cope with any size, from a 1×1 bathroom to an endless one.
2. **Morphers twist it.** They reshape existing geometry for degeneration, and build the bigger transitions between themes. The small ones are realization's: a wall shows each side in its own theme, and a seam or a threshold covers the line where two looks meet.
3. **Realization** turns geometry into logical asset keys and variants (`home.wall.plaster.straight`). Which asset fits comes from the theme catalog (`UNDERTAKING_04.md`). The consumer's asset translator only maps keys to real assets, so the same seed gives the same level in every engine (D7). Assets follow the authoring conventions: 1 m module, pivot at the minimum corner, Z up, +Y forward (D8).

**Step consistency.** The generator works in steps, and the data must be valid after every one. For builders a step is "expand one area", so an area not expanded yet (`Planned`) is valid output too: it can be shown as a placeholder box. A builder may also work on one area over several steps; the partly built area (`Building`, with its `Stage`) is valid output as well.

## Three layers

| Layer | What | Data | Worked on by |
|---|---|---|---|
| Structure | area tree, tags, planned passages | `LilMapArea`, `LilPassage` | builders |
| Geometry | cells, faces, openings, features, entities, with meaning ("interior wall, plaster") rather than mesh names | `LilSpace` grids, `LilOpening`, `LilFeature`, `LilPortal`, `LilEntity`, the boundary-type and finish tables | builders, morphers, validation |
| Realization | kit pieces to place, each tied to the element it came from | `LilPiece` | realization pass |

## The map data

All of it hangs off `LilMap`, inside `LilWorld` next to the graph.

- **Spaces and portals (D3).** A map holds one or more spaces, each a grid with its own coordinate frame. Portals join a face rectangle of one space to one of another, or the same, space, so non-Euclidean places (bigger on the inside, a corridor looping into itself) fit the data. A portal acts only from its own side.
- **The grid (D1).** Cells are 1 m cubes: empty air, a solid mass (thick castle walls, rock), or part of a feature. Walls, slabs and railings are thin boundaries on the **faces** between cells, centred on the grid plane, each with a finish per side. Thickness and behaviour (blocks movement, blocks sight, mountable) come from the boundary type. Grids are chunked, so a space grows without knowing its size in advance.
- **Openings and features (D2).** Doors, windows, arches, holes, vents and hatches are rectangles of faces carrying their own locks, secrecy and one-way direction. Stairs, ramps, ladders and ropes are features covering a box of cells. An opening lets you through a boundary; a feature lets you climb.
- **The area tree (D4).** One recursive area type instead of fixed building/room layers: building → storey → flat → room. Bounding boxes may overlap, but every cell has at most one owning **leaf**, and the owner grid is the source of truth for an area's shape (L-shaped flats, cell-by-cell morphing). Unowned cells are free void that any builder may claim; deliberate gaps are owned by a `Reserved` leaf. Themes (theme, subtheme, zone) inherit down the tree. From undertaking 05 on, an area also lists the POIs it has to place, and a building its facades: its straight outer walls with their pattern of bays for windows and balconies.
- **Passages, the contract with the graph (D5).** The graph is the flow of the playthrough, not a plan of rooms. Its nodes map freely onto areas: a node may be part of an area, one area, or several, at any level. Each area lists the nodes its subtree realizes. A builder plans passages between child areas, each linked to a graph edge; lower builders realize them as openings, features or portals.
- **Entities and pieces.** Entities (markers, props, spawns, POIs, reservations) are placed freely in world space with full rotation. Each has an anchor cell that gives it its area, and can hang on a face of that cell. Each entity has a type (D10) holding its box and the slots it claims (a body claims the volume of its cells and the faces it touches, a flat item the surface of the face it is mounted on; slots follow the mount, so furniture on walls and ceilings works the same). Two entities may not claim the same slot, so a lamp may stand on a carpet but not on a chair; an entity also may not cross a wall or slab, cover an opening, or reach into solid or unowned cells. The editor refuses such entities and the validator reports them. A reservation (D11) claims slots but is never spawned or realized, so it keeps space clear (a door clearance, a path) for every later placement. Pieces are the realization output.
- **Data format (D9).** `int` ids in creation order. Removed objects stay as tombstones, so ids never shift. Strings are interned into one table. Everything is plain data, deterministic, and fits the binary world format: about 48 bytes per cell with its faces.

Traceability, checked by the map validator once UNDERTAKING_06 lands:

- graph node → areas;
- edge → passages → openings;
- condition → lock on an opening;
- POI → entity;
- `RelSize` → owned floor area, as a rough ratio.

## Working with a map

- **Writing:** `LevelMapEditor` (`Api/Editor/`) is the single writer, used by both the generator and the editor app.
  - Every call is checked against the map rules and throws on a violation.
  - Bounds stay tight after every write.
  - Removing an object clears every reference to it.
  - Map steps plan first and write afterwards. Cancellation is checked only before a step's first write, so a cancelled run never leaves a half-written step.
- **Realizing:** whenever generation stops, realization redoes the pieces of chunks changed since the last realization (`LilMap.RealizedRevision`). Every editor write stamps the chunks it changes with `LilMap.Revision`, so a consumer redraws only `LilSpace.ChunksChangedSince` the revision it last drew. Realization also notes which sides of walls, slabs and fillers are completely covered (`LilPiece.HiddenSides`), so that consumers need not draw them, puts strips on the rims that show, a seam piece where two looks meet along a floor, ceiling or wall, and a threshold under doors. An edit can uncover a side in a neighbouring chunk; that chunk is then stamped too.
- **Reading:** the records and the space read methods are public. `LevelMapQueries` (`Api/`) adds the portal index and transforms, theme resolution, and the movement and sight behaviour of a face.
- **Validating:** `LevelMapValidation.Validate` (`Api/`) runs its checks in gated stages: fundamentals, references, geometry and objects, and with a theme catalog in the world a last one that compares the map with it (areas' themes, entity types, opening assets, finishes, piece keys). It reports issues that point at objects, cells and faces, one code per check, capped per code, in a deterministic order. The generator runs it at the end of a run when `CnfMap.ValidatorOpts.Enabled` is set.
- **Saving:** the map is a section of the world binary format (`LevelGenWorldSerializer`). Loading rejects corrupt data but does not validate, so broken maps can still be loaded for debugging.
