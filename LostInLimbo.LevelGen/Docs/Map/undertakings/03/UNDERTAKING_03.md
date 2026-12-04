# UNDERTAKING_03: Editor app for the placeholder room

The Stride editor (sibling repository `lil-level-editor`) spawns the placeholder room of `UNDERTAKING_02.md` from its realization pieces: the room is visible and lit, and stepping through generation shows its areas, then its geometry, then its furniture. This completes the first end-to-end path from config to 3D.

Design background: `MAP-NOTES.md` (D1..D11). The library side (builder, realization, chunk revisions) is `UNDERTAKING_02.md`.

## Status

- Designed 2026-12-02 as Part D of `UNDERTAKING_02.md`; moved here 2026-12-04. Not started. Do not execute without an explicit command.
- Stop after every phase.

## Goals

- **The Stride editor spawns the room** from the pieces: the room is visible and lit.
- **Regeneration redraws only what changed:** the chunks stamped after the last drawn revision.
- **Areas are shown as overlays,** drawn from the map (the library makes no pieces for areas).

## Non-goals

- Features and portals in the editor.
- Editing the map in the editor.
- Changes to the library, other than re-packing it.

## Architecture

- **`Services/LevelReal/`: `ILevelRealService` / `LevelRealService`** ("level realization").
  - It receives a `LilWorld` (from `LevelGenService.World()` whenever a run publishes one) and owns one root entity, `Level`, in the scene.
  - `Rebuild(world)` clears and respawns; `Clear()` removes everything. Nothing leaks on regeneration.
- **Engine-free, headless-tested layer** (`Services/LevelReal/Conversion/`):
  - `LevelCoordinates`: library Z-up → Stride Y-up, position `(x, y, z)` → `(x, z, −y)`, plus the matching quaternion conversion;
  - `PieceGrouping`: groups pieces by space and chunk (`ChunkAddressing`);
  - `DebugAssetCatalog`: key → mesh kind + material; an unknown key → magenta error box.
- **Thin Stride shell:**
  - `PieceSpawner` builds entities from the conversion results;
  - one parent entity per space, then one per chunk, so chunks can later be redrawn alone and the unaligned room visibly spans several chunks.
- **Meshes** come from Stride's built-in procedural primitives (`CubeProceduralModel` and similar). No new NuGet; the Stride Community Toolkit would need permission.
- **Library package:** re-packed after the library phases of `UNDERTAKING_02.md`. Ask before bumping its version.

## Editor phases

Stop after each.

1. **E1. Skeleton:**
   - the service, and coordinate conversion with tests;
   - spawn one cube at a library coordinate, e.g. cell (1, 2, 3), and confirm visually that Z-up maps correctly.
2. **E2. Face pieces:**
   - a unit box scaled to (1, thickness, 1) with the panel convention, for walls and slabs;
   - per-side finish colours from the source face (two half-thickness boxes).
3. **E3. Openings:** a static door frame (no leaf, no behaviour) and a window (frame plus translucent glass). Faces under openings already have no piece.
4. **E4. Entities:**
   - boxes from the D10 type box, coloured per key (see "Pieces by key" below);
   - lamps get a light component: point light for standing and ceiling lamps, spot light for wall lamps;
   - dark ambient light, so the lamps matter;
   - the spawn gets a marker (capsule plus arrow).
5. **E5. Overlays (toggle):** area bounds wireframes (`outside`, `inside`, `outside.rest`) and chunk boundaries, drawn from `map.Areas` (the library makes no pieces for areas).
6. **E6. Regeneration:**
   - rebuild on every published world (Start, Step, Resume); clear on Clear;
   - only the chunks changed since the last drawn world: remember its `Revision`, redraw `ChunksChangedSince` it per space (pieces are bucketed by the chunk of their position);
   - no leaked entities;
   - headless tests on the conversion layer.

## Debug meshes and materials

### Pieces by key

Every key the placeholder room produces, and what the editor draws for it. An entity piece carries the entity type's key, the entity's position (moved off the boundaries it rests on, see `UNDERTAKING_02.md` Part C) and its rotation, at scale 1. Its box is the type's local box (`BoxMin`..`BoxMax` in `map.EntityTypes`, found by key), relative to the piece position, which is the entity's pivot.

| Key | Source | Mesh | Material | Extra |
|---|---|---|---|---|
| `debug.geo.wall` | face | unit box scaled to (1, thickness, 1) | finish of each side | – |
| `debug.geo.slab` | face | unit box scaled to (1, thickness, 1) | finish of each side | – |
| `debug.geo.door` | opening | door frame | dark wood brown | static, no leaf |
| `debug.geo.window` | opening | window frame plus glass pane | light grey frame, translucent glass | – |
| `debug.ent.spawn.start` | entity | spawn marker (capsule plus arrow), 0.6 × 0.6 × 1.8 m | bright green | arrow along local +Y |
| `debug.ent.lamp.standing` | entity | type box, 0.4 × 0.4 × 1.7 m | warm yellow, emissive | point light near the top |
| `debug.ent.lamp.ceiling` | entity | type box, 0.5 × 0.5 × 0.4 m, hanging from its pivot | warm yellow, emissive | point light at the box bottom |
| `debug.ent.lamp.wall` | entity | type box, 0.3 × 0.2 × 0.3 m | warm yellow, emissive | spot light along local +Y |
| `debug.ent.chair` | entity | type box, 0.5 × 0.5 × 0.9 m | orange | – |
| `debug.ent.table` | entity | type box, 1.6 × 0.8 × 0.75 m | brown | – |
| `debug.ent.wardrobe` | entity | type box, 1.0 × 0.6 × 2.0 m | dark brown | – |
| `debug.ent.carpet` | entity | type box, 2.0 × 2.0 × 0.01 m | deep red | – |
| `debug.ent.painting` | entity | type box, 0.8 × 0.05 × 0.6 m | blue | – |
| `debug.ent.wallclock` | entity | type box, 0.3 × 0.05 × 0.3 m | white | – |
| any other key | – | unit box | magenta error | – |

Notes:

- **Furniture and wall items share one mesh:** the unit box scaled to the type box. Its colour is the only way to tell them apart, so the colours above must stay distinct.
- **Facing:** every entity box except the carpet gets a small darker tab on its local +Y face, so rotation is visible: wall items and the wardrobe face into the room, floor items show their random quarter turn. Size: 30% of the face's width and height, 3 cm deep, centred on the face at mid-height; colour: the item's colour at about 40% brightness. See `pages/facing-tab.html` (open it in a browser): the chair with its tab, and a room in plan with every tab's direction. The page is generated: edit `pages/src/render-tab.js` and run `node LostInLimbo.LevelGen/Docs/Map/undertakings/03/pages/src/render-tab.js` from the repository root.
- **Not drawn:** reservations (`debug.ent.reserve.clearance.door`) have no pieces; the library never realizes them. Faces cut by an opening have no face piece either.
- **Sizes come from the map, not the table:** the editor reads each type's box from `map.EntityTypes`, so a changed size in the library needs no editor change. Only the key → mesh and colour mapping lives in `DebugAssetCatalog`.

### Meshes and materials

Meshes:

- unit box: walls, slabs, entity boxes, facing tabs, error box;
- door frame: three thin boxes, static, no leaf;
- window: frame plus glass pane;
- spawn marker: capsule plus arrow;
- wireframe box: overlays.

Materials:

- flat colours for `wallpaper`, `ceiling`, `floor.wood`, `roof`, `facade`;
- grey for finish 0;
- translucent glass;
- magenta error;
- one colour per entity key (table above);
- emissive for lamps;
- overlay lines.

## Done when

- `dotnet build` and `dotnet test` pass in both repositories.
- The editor shows the lit room from Start and Step runs, rebuilds on regeneration, and leaks nothing.

## Open questions

- None currently.

## History

- 2026-12-02: designed as Part D of `UNDERTAKING_02.md`.
- 2026-12-04: moved into its own undertaking; the later undertakings were renumbered (+1).
- 2026-12-04: "Pieces by key" added: every piece key of the placeholder room (geometry, openings, spawn, lamps, furniture, wall items) with its mesh, material and extras; facing tabs on entity boxes; reservations are not drawn.
- 2026-12-04: facing tab sized (30% of the +Y face, 3 cm deep, item colour at 40% brightness) and drawn in `pages/facing-tab.html`.
