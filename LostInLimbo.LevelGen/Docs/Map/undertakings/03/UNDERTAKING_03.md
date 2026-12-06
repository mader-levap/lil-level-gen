# UNDERTAKING_03: Editor app for the placeholder room

The Stride editor (sibling repository `lil-level-editor`) spawns the placeholder room of `UNDERTAKING_02.md` from its realization pieces: the room is visible and lit, and stepping through generation shows its areas, then its geometry, then its furniture. This completes the first end-to-end path from config to 3D.

Design background: `MAP-NOTES.md` (D1..D11). The library side (builder, realization, chunk revisions) is `UNDERTAKING_02.md`.

## Status

- Designed 2026-12-02 as Part D of `UNDERTAKING_02.md`; moved here 2026-12-04. Do not execute without an explicit command.
- E0 to E4 done 2026-12-04. E5 next.
- Stop after every phase.

## Goals

- **The Stride editor spawns the room** from the pieces: the room is visible and lit.
- **Regeneration redraws only what changed:** the chunks stamped after the last drawn revision.
- **Areas are shown as overlays,** drawn from the map (the library makes no pieces for areas).

## Non-goals

- Features and portals in the editor.
- Editing the map in the editor.

## Architecture

- **`Services/LevelReal/`: `ILevelRealService` / `LevelRealService`** ("level realization").
  - It receives a `LilWorld` (from `LevelGenService.World()` whenever a run publishes one) and owns one root entity, `Level`, in the scene.
  - `Rebuild(world)` clears and respawns; `Clear()` removes everything. Nothing leaks on regeneration.
- **Engine-free, headless-tested layer** (`Services/LevelReal/Conversion/`):
  - `LevelCoordinates`: library Z-up → Stride Y-up, position `(x, y, z)` → `(x, z, −y)`, plus the matching quaternion conversion;
  - `PieceGrouping`: groups pieces by space and by the chunk of their position (`LilSpace.ChunkKeyOf`; the library's `ChunkAddressing` is internal);
  - `DebugAssetCatalog`: key → mesh kind + material; an unknown key → magenta error box. It also holds the light settings as named constants (range, intensity and colour per lamp type, ambient level): the library gives none.
- **Thin Stride shell:**
  - `PieceSpawner` builds entities from the conversion results;
  - one parent entity per space, then one per chunk, so chunks can later be redrawn alone and the unaligned room visibly spans several chunks.
- **Meshes** come from Stride's built-in procedural primitives (`CubeProceduralModel` and similar). No new NuGet; the Stride Community Toolkit would need permission.
- **Library package:** the editor uses 0.0.19, packed after the library phases of `UNDERTAKING_02.md`. Ask before bumping its version. Re-packing under the same version needs the cached copy in `~/.nuget/packages/lostinlimbo.levelgen/<version>` deleted, or the editor keeps the old one.
- **Position:** build everything from and around 0,0,0 Stride map coordinates. Camera is already set up so it looks at it from distance, so room hovering in void will be visible.

## Editor phases

Stop after each phase.

- **E0. Research:** *(done 2026-12-04; results in `lil-level-editor/Docs/STRIDE-RENDERING.md`, checked live with the temporary spike `Spike/RenderingSpike.cs`)*
  - Outcome:
    - materials: built-in Stride features built in code, no custom shader; one cached `Material` per colour; colours set at runtime via `MaterialKeys.DiffuseValue` / `EmissiveValue` / `EmissiveIntensity`, converted to linear space; overlay lines are "unlit" as black diffuse plus emissive;
    - meshes: one shared unit cube (`CubeProceduralModel`), sized by transform scale, per-entity material override; the arrow is a cylinder plus a cone;
    - lights: `LightPoint`, `LightSpot` (shines along local −Z), `LightAmbient`; shadows off;
    - lines: `LineList` mesh for thin wires (1 px), 12 thin boxes for thick wires;
    - text: projected Gum labels (always on top) for debug tags; world-space `Stride.UI` labels (hidden by walls) in render group 31, drawn by the compositor's `UiStage` pass after post-processing. `Stride.UI` 4.4.3 added to the editor with approval.
- **E1. Skeleton:** *(done 2026-12-04)*
  - Outcome:
    - `Services/LevelReal/`: `ILevelRealService` / `LevelRealService` (registered at startup, owns the `Level` root entity, `Clear()` removes everything under it, GPU buffers released on shutdown), driven by `LevelRealScript` on the scene entity `LevelRealization`;
    - `Conversion/LevelCoordinates`: position (x, y, z) → (x, z, −y), quaternion (x, y, z, w) → (x, z, −y, w), local scale (x, y, z) → (x, z, y), cell centre; 17 headless tests;
    - `Shell/`: shared unit cube, line-mesh builder (`LevelMeshes.CreateLines`), code-built material cache (`LevelMaterials`, kinds Standard and Unlit);
    - confirmed visually: a cube at cell (1, 2, 3) against library axis bars and 5 × 5 reference grids. This coordinate test (`SpawnCoordinateTest`) is temporary and goes away in E2;
    - the E0 spike was removed (its code is in editor commit `453e0ad`).
- **E2. Face pieces:** *(done 2026-12-04)*
  - A unit box scaled to (1, thickness, 1) in the panel frame (see "Reading pieces"), for walls and slabs.
  - Per-side finish colours from the source face (two half-thickness boxes).
  - The camera frames the room on the first build.
  - Outcome:
    - `LevelRealScript` watches the generation status and run inputs (cheap; `World()` deep-copies) and calls `Rebuild(world)` on every published world: a full clear and rebuild until E6;
    - hierarchy `Level` → `Space {id}` → `Chunk (x, y, z)` → piece entity → halves `A` and `B`; chunks from `Conversion/PieceGrouping` (the cell holding the piece position, floored), reusable for E6;
    - `Conversion/FacePieceReader` (face, thickness, finish keys; broken pieces reported, not guessed), `Conversion/FaceBoxLayout` (side B found from the rotated local Y, since the panel rotation flips it on X and Z faces), `Conversion/DebugAssetCatalog` (face keys and finish colours; grey for none, magenta for unknown);
    - `Conversion/CameraFraming`: fixed 3/4 view (yaw 45°, pitch −35°) fitting the bounding sphere, once per app session;
    - other piece keys are skipped and counted in one log line per build;
    - `SpawnCoordinateTest` removed; 28 new headless tests; confirmed in the app;
    - follow-up: `Conversion/FaceJoins` closes the notches at outside corners (wall/wall, wall/slab, room vertices). The outside half of one of the two faces reaches past the edge by the other's half thickness; the lower axis fills, unless the other face is cut by an opening (no face piece). 9 headless tests; confirmed in the app (seed 65 for windows at corners).
- **E3. Openings:** *(done 2026-12-04)*
  - A static door frame (no leaf, no behaviour).
  - A window (frame plus translucent glass).
  - Faces under openings already have no piece.
  - Outcome:
    - `Conversion/OpeningPieceReader` (opening id, kind, rect size, depth from the cut boundary, inset; broken pieces reported) and `Conversion/OpeningLayout`: the frame is the opening's inset bands, 2 cm proud of both wall surfaces, never overlapping the walls; glass over the clear area;
    - the bottom band is returned on its own: a door's threshold (lighter brown), a window's sill (grey);
    - glass: new `Glass` material kind (alpha-blended, Transparent stage), no shadows;
    - `Conversion/PanelFrame` shares the local-box conversion of faces and openings;
    - generator side: window inset reduced (now 0.05 m), doors get a threshold inset (`PlaceholderRoom.DoorThreshold`);
    - headless tests for reader, layout and catalog; confirmed in the app.
- **E4. Entities:** *(done 2026-12-04)*
  - Boxes from the D10 type box, coloured per key (see "Pieces by key" below).
  - Lamps get a light component: point lights for all lamps (wall lamps first had a spot light; see the follow-up).
  - Dark ambient light, so the lamps matter.
  - The spawn gets a marker (capsule plus arrow).
  - Outcome:
    - `Conversion/EntityPieceReader` (entity id, type key, type box from `map.EntityTypes`; broken pieces reported) and `Conversion/EntityLayout`: body from the type box in the entity's local frame, facing tab (30% of the +Y face, 3 cm deep, 40% brightness; none on carpet and spawn), lamp light placement;
    - lights without shadows: point lights for standing (near the top) and ceiling lamps (under the box), wall lamps just in front of their +Y face (a spot light along +Y was too narrow to see, so it was replaced); constants in `DebugAssetCatalog`; dark `LightAmbient` (0.1) under the `Level` root; scene skybox and directional lights dimmed in Game Studio;
    - `Conversion/SpawnMarkerLayout`: unit capsule filling the box, arrow (cylinder plus cone) along the facing; `Conversion/Orientation` for direction-to-direction rotations, opposite directions included;
    - unknown keys drawn as magenta boxes (`Conversion/UnknownPieceLayout`); lamp bodies use a lit `Emissive` material; shared unit capsule, cylinder and cone meshes;
    - `PanelFrame` renamed `LocalFrame` (used by entities too); headless tests for reader, layouts and catalog; confirmed in the app.
- **E5. Debug overlay:**
  - Debug overlay option in UI: small toggle button with icon. If pressed, will show additional meshes described below.
  - The overlay switches on by itself when a Step run starts: the first steps build only areas, which have no pieces, so without it the scene stays empty.
  - Area bounds wireframes, one per live area from `LilMapArea.Bounds`, labelled by its tags (`map.Strings[tag]`: `outside`, `inside`, `outside.rest`). Thicker, emissive lines. Must be procedurally drawn, as areas will have various size.
  - Chunk boundaries: `LilSpace.ChunkBox(key)` of every chunk the space has touched (`space.ChunksChangedSince(-1)`). Thin black wires.
  - Reserved entities (`debug.ent.reserve.clearance.door`, `debug.ent.reserve.clearance.wardrobe`; they may overlap), read from `map.Entities` since they have no pieces, marked in way that distinguish them from normal entities. Probably translucent box with pink tint.
- **E6. Regeneration:**
  - Update the scene on every published world (Start, Step, Resume); clear on Clear.
  - **New run:** remember the drawn world's `RunId` too. Rebuild fully when the new world's `RunId` differs from it or is 0, or its `RealizedRevision` went down; otherwise redraw as below. A new run counts revisions from the start again and reuses space ids, so revisions alone can't tell runs apart.
  - While `World()` returns `null` (every Step and Resume passes through Running), keep the scene as it is; clear it only after Clear, or when a new run has started and has no world yet.
  - Only the chunks changed since the last drawn world:
    - group pieces by space and by `LilSpace.ChunkKeyOf` of the cell their position lies in (each coordinate rounded down): the library stamps exactly that chunk whenever it adds or deletes a piece;
    - remember the drawn world's `RealizedRevision` (the revision its pieces match);
    - per live space, redraw the groups in `space.ChunksChangedSince(remembered)`; a chunk listed with no pieces left loses its group;
    - drop the whole entity of a removed space (a loop over live spaces never reaches it).
  - This is complete: a piece the realizer redoes because a neighbouring chunk changed (a wardrobe pushed off a wall that got thicker in the next chunk) is deleted and re-added, which stamps its own chunk. The library test `ConsumerRedrawingChangedChunks_MatchesAllPieces` holds this.
  - No leaked entities.
  - Headless tests on the conversion layer.

## Debug meshes and materials

### Used materials.

Materials needed (used only for debug assets):
- Standard material with parameters `color`.
- Emissive material with parameters `color` and `intensity`.
- Translucent material for glass with `tint` parameter.

All materials must be affected by light, except the overlay lines: they are unlit (emissive) so they stay visible in the dark room.

Actual variants:
- flat colours for the finishes `debug.fin.wallpaper`, `debug.fin.ceiling`, `debug.fin.floor.wood`, `debug.fin.roof`, `debug.fin.facade`;
- grey for finish 0;
- translucent glass;
- magenta error;
- one colour per entity key (table below);
- emissive for lamps;
- overlay lines (unlit).

### Used meshes

For now, we use Stride's built-in procedural primitives as stand-in for actual models:
- Cube (often resized)
- Capsule
- Arrow

Actual meshes:

- *unit box*: Walls, slabs, error box.
- *type box*: Kind of unit box: almost all `debug.ent` pieces. Includes additional box - facing tab.
- *door frame*: Three thin boxes, static, no leaf.
- *window*: Frame plus glass pane.
- *spawn marker*: Capsule plus arrow.
- *wireframe box*: Overlays.

### Reading pieces

What a `LilPiece` carries, and what the editor has to look up in the map:

- **Key:** `map.Strings[piece.AssetKey]`.
- **Panel frame (faces and openings):** the pivot is the rect's **minimum corner**; local X = U, local Z = V, local Y = the face normal, with the thickness centred on Y = 0. A unit box centred on its origin must be offset by (0.5, 0, 0.5) before scaling. Local +Y points along +axis only on Y faces; on X and Z faces the panel rotation turns it to −axis, so the editor finds side B from the rotated local Y, not from its sign.
- **Face pieces** (`debug.geo.wall`, `debug.geo.slab`): one per face, scale 1. `piece.Source.Rect` is the 1 × 1 rect of the face (`Position` is its cell, `Axis` its axis). The editor reads the face with `space.GetFace`, then:
  - thickness: `map.BoundaryTypes[face.BoundaryType].Thickness`;
  - finishes: `face.FinishA` (side A, facing minus) and `face.FinishB` (side B, facing plus), keys via `map.Finishes` and `map.Strings`; 0 = none (grey).
- **Opening pieces** (`debug.geo.door`, `debug.geo.window` and its parts `.left`, `.middle`, `.right`): scale (width, 1, height) in the panel frame. `piece.Source.Id` is the opening id; the frame depth is the thickness of the wall the opening cuts (`map.Openings` → `Rect` → a face of the rect → its boundary type). The frame is the opening's `Inset` bands (jambs at min/max U over the full height, sill and lintel at min/max V between them); a zero margin gives no member. The bottom band of a door is its threshold, coloured lighter than the frame. The glass covers the clear area. A part of a wide window has no jamb on its joined side (left: at max U; right: at min U; middle: neither), and its glass reaches that edge, so the parts in a row read as one window.
- **Notch filler pieces** (`debug.geo.filler`, `debug.geo.filler3`): a box closing the gap where panels meet at a room corner, a wall–slab edge or an opening at a corner or over a floor edge. No rotation; the pivot is the box's **minimum corner** and the scale is its size in metres (a unit box from (0, 0, 0) to (1, 1, 1), scaled). `piece.Source` is `Cells` (only for staleness; nothing to read). Colours come from `piece.Finishes`: `X` for both sides perpendicular to X, `Y` and `Z` likewise; keys via `map.Finishes` and `map.Strings`, 0 = none (grey), the same mapping as face finishes. Implementation:
  - `debug.geo.filler`: all three finishes are equal (the common case: every filler next to a floor or roof); a plain cube, the existing single-material `SpawnBox`;
  - `debug.geo.filler3`: the finishes differ (a corner of two walls with different outside finishes); one shared unit-box model, built once, with three meshes (the two quads perpendicular to X, to Y, to Z; `MaterialIndex` 0, 1, 2); each filler overrides `Materials[0..2]` with its three finish colours, as `SpawnMesh` overrides slot 0, so the shared model stays untouched. The colour boundaries then lie exactly on the box edges; splitting the filler into single-colour boxes cannot do that (one colour would spill a strip onto the other side).
- **Entity pieces:** position already moved off the boundaries the entity rests on; use it as given. Scale 1; the box comes from the entity type (below).

### Pieces by key

Every key the placeholder room produces, and what the editor draws for it. For now we use **debug boxes** (with tab) of various size and color.

An entity piece carries the entity type's key, the entity's position (moved off the boundaries it rests on, see `UNDERTAKING_02.md` Part C) and its rotation, at scale 1. Its box is the type's local box (`BoxMin`..`BoxMax` in `map.EntityTypes`, found by key), relative to the piece position, which is the entity's pivot.

| Key | Source | Mesh | Material | Extra |
|---|---|---|---|---|
| `debug.geo.wall` | face | unit box scaled to (1, thickness, 1) | finish of each side | – |
| `debug.geo.slab` | face | unit box scaled to (1, thickness, 1) | finish of each side | – |
| `debug.geo.door` | opening | door frame plus threshold (bottom inset band) | dark wood brown; threshold lighter | static, no leaf |
| `debug.geo.window` | opening | window frame plus glass pane | light grey frame, translucent glass with blue tint | – |
| `debug.geo.filler` | cells | unit box from its pivot (min corner), scaled to the filler | one material: `Finishes.X` (all three equal) | – |
| `debug.ent.spawn.start` | entity | spawn marker (capsule plus arrow), 0.6 × 0.6 × 1.8 m | bright green | arrow along local +Y |
| `debug.ent.lamp.standing` | entity | type box, 0.4 × 0.4 × 1.7 m | warm yellow, emissive | point light near the top |
| `debug.ent.lamp.ceiling` | entity | type box, 0.5 × 0.5 × 0.4 m, hanging from its pivot | warm yellow, emissive | point light at the box bottom |
| `debug.ent.lamp.wall` | entity | type box, 0.3 × 0.2 × 0.3 m | warm yellow, emissive | point light 0.1 m in front of the +Y face |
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
- **Not drawn:** reservations (`debug.ent.reserve.clearance.door`, `debug.ent.reserve.clearance.wardrobe`) have no pieces; the library never realizes them. Faces cut by an opening have no face piece either.
- **Sizes come from the map, not the table:** the editor reads each type's box from `map.EntityTypes`, so a changed size in the library needs no editor change. Only the key → mesh and colour mapping lives in `DebugAssetCatalog`.

## Done when

- `dotnet build` and `dotnet test` pass in both repositories.
- The editor shows the lit room from Start and Step runs, framed by the camera, rebuilds on regeneration, and leaks nothing.
- Stepping shows the areas (overlay), then the geometry, then the furniture.
- The overlay shows area bounds with their tags, chunk boundaries and reservations.
- A regeneration redraws only the changed chunks; headless tests cover grouping and the redraw choice.
- An unknown key shows a magenta box.
- A new run (new or same seed) always fully replaces the old room; a Step never makes the scene flicker.

## Open questions

- None currently.

## History

- 2026-12-02: designed as Part D of `UNDERTAKING_02.md`.
- 2026-12-04: moved into its own undertaking; the later undertakings were renumbered (+1).
- 2026-12-04: "Pieces by key" added: every piece key of the placeholder room (geometry, openings, spawn, lamps, furniture, wall items) with its mesh, material and extras; facing tabs on entity boxes; reservations are not drawn.
- 2026-12-04: facing tab sized (30% of the +Y face, 3 cm deep, item colour at 40% brightness) and drawn in `pages/facing-tab.html`.
- 2026-12-04: more information about materials and meshes to use.
- 2026-12-04: review against the library: public chunk helpers instead of the internal `ChunkAddressing`; overlay sources (area bounds and tags, `ChunkBox`, reservations from `map.Entities`), overlay on during Step runs; "Reading pieces" (panel frame, thickness, finishes, opening depth); light constants; unlit overlay lines; camera framing; package 0.0.18; Done when extended; partial-redraw and new-run questions opened.
- 2026-12-04: stale-piece question closed: piece writes stamp the chunk of their position, so redrawing `ChunksChangedSince(RealizedRevision)` by position chunk is complete (new library test); E6 states the redraw rules.
- 2026-12-04: new-run question closed: the library puts a run id on the world (`LilWorld.RunId`, one per run from scratch in a session, kept by Resume, not serialized); E6 rebuilds fully on a new run and keeps the scene while `World()` is `null`. Package version is now 0.0.19.
- 2026-12-04: E0 done: research in `lil-level-editor/Docs/STRIDE-RENDERING.md` (materials, sized meshes, lights, lines, 3D text); `Stride.UI` added to the editor; its graphics compositor draws render group 31 after post-processing (`UiStage`).
- 2026-12-04: E1 done: `LevelRealService` with `LevelRealScript`, `LevelCoordinates` (Z-up → Y-up) with headless tests, shared meshes and material cache; Z-up mapping confirmed visually with a test cube, axis bars and reference grids.
- 2026-12-04: E2 done: walls and slabs as two half-thickness boxes with per-side finish colours, full rebuild on every published world, camera framed on the first build; coordinate test removed; "Reading pieces" notes the panel rotation's local-Y sign on X and Z faces.
- 2026-12-04: E2 follow-up: outside corners closed by extending one face's outside half past the edge (`FaceJoins`); a face cut by an opening never fills a corner (fixed open corners next to windows, seed 65).
- 2026-12-04: E3 done: door and window frames from the opening's inset bands, translucent glass, the door's bottom band drawn as a lighter threshold; generator gives doors a threshold inset and windows a thinner frame.
- 2026-12-04: E4 done: entity boxes from the map's type boxes with facing tabs, lamps with point lights, dark ambient light, spawn marker (capsule plus arrow), magenta boxes for unknown keys.
- 2026-12-04: E4 follow-up: wall lamps use a point light in front of the lamp instead of a spot light, which was too narrow to see (Stride's spot angles are full cone angles).
