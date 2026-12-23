# UNDERTAKING_03b: Advanced placeholder realizer

The editor app (sibling repository `lil-level-editor`) draws every wall, slab and notch filler as resized cubes. Most sides of those cubes are buried in other geometry. This undertaking adds a second placeholder realizer that builds geometry the way production realizers will: walls, slabs and fillers are flat rectangles, placed only where they can be seen, and they are textured. Door and window frames, furniture and features stay resized boxes.

Design background:
- `UNDERTAKING_03.md`: the editor's realization service, "Reading pieces" and "Pieces by key";
- `UNDERTAKING_03a.md`: notch fillers, opening trims and strip fillers (O1–O8, C5);
- `UNDERTAKING_04.md`, Realization with the catalog: panels, wall fill, opening frames;
- `lil-level-editor/Docs/Stride/STRIDE-RENDERING.md`: what is already known about materials and meshes in Stride.

## Status

- Designed 2026-12-22. Do not execute without an explicit command.
- P1 (Stride spike) done 2026-12-22: shader, PNG textures and instancing work, so the drawing design stays. The spike was removed in P3 and is in the editor's git history (commit `a5da215`).
- P2 (hidden sides, library) done 2026-12-22, in package 0.0.41.
- P3 (editor plumbing) done 2026-12-23.
- P4 (advanced realizer, flat colours) done 2026-12-23.
- P5 (textures) done 2026-12-23.
- P6 (switch and docs) done 2026-12-23. The app draws with the advanced realizer; a button in the view toolbar switches to the old one.
- **Finished 2026-12-23.** The feedback for 04 is waiting there as open questions 22–24.

## Goals

- **No needless geometry:** a wall, slab or filler side that is completely buried isn't drawn.
- **Same construction as production:** a panel is one flat 1 × 1 rectangle per side, plus strips where its thickness shows.
- **Few draw calls:** all rectangles of one finish in one chunk are drawn together.
- **Textured walls, floors, ceilings, roofs and facades,** continuous across panels and fillers, never stretched.
- **Visibility is data:** the library works it out once and stores it on each piece, so every consumer can use it, also an engine that only reads exported data.
- **Comparison:** the old realizer stays, and a switch in the view toolbar swaps the two.

## Non-goals

- Real meshes for frames, doors, furniture, stairs and ladders. They stay boxes.
- Normal maps and other surface detail (they need tangents on the rectangle).
- The theme catalog and its realizer (04).
- Merging a chunk's geometry into one mesh.
- Panels larger than 1 × 1. 04 defers them to a later undertaking (multi-cell panels), where they pay off through looks, such as a 3 m panel with wainscoting.
- Drawing solid cells. As today, a solid mass shows only through the panels on its faces.

## Decisions

Made by the user on 2026-12-22.

| Question | Decision | Consequence |
|---|---|---|
| How are rectangles drawn? | One shared rectangle with GPU instancing, a group per chunk and finish | Needs a custom shader for texture coordinates; a group is culled as a whole |
| Where does the visibility rule live? | In the library, now, as **data**: a byte of hidden sides on `LilPiece` (first chosen as a public helper, changed the same day) | The piece format changes, a package version bump, and the library decides what a door or window frame covers |
| How exact is it? | Whole or nothing: a side is drawn complete unless it is completely covered | Some partly buried sides are drawn; exact cutting stays possible with strip pieces |
| What happens to the old realizer? | Both stay; a view-toolbar switch, advanced by default, saved with the UI state | The service must be able to change realizers at run time |
| Where do textures come from? | Generated seamless grey patterns, tinted in code | Today's finish colours stay the single source of colour; custom `#rrggbb` finishes are textured too |

## Findings

### In our code

- **Cost of a panel today:** 3 entities, 2 draw calls and 24 triangles (two half-thickness cubes, one per finish). Away from edges only its two large sides can be seen: 2 rectangles, 4 triangles.
- **Cost of a filler today:** 12 triangles, though it sits in a corner and usually shows only two or three sides.
- **Hidden sides can cost shading, not only vertices.** The compositor's opaque stage sorts by state change, not front to back, so a buried side facing the camera may be shaded first and covered afterwards.
- **Flat rectangles as separate entities would not be enough.** They cut triangles, but each would still be its own draw call. Hence the instancing.
- **`ILevelRealizer` works piece by piece.** It has no hook for the end of a chunk, and grouping by finish needs one.
- **A partial redraw covers only stamped chunks** (`RedrawPlanner`). So whatever a piece's look depends on must be in the piece itself: if the editor worked out visibility from the neighbours, it would have to redraw up to 27 chunks for each changed one.
- **The project has no textured material.** `LevelMaterials` builds all materials in code from a kind and a colour; the only texture asset in use is the skybox.
- **The project has no custom shader** either.
- **The compositor is ready for instancing:** its mesh feature already lists `InstancingRenderFeature`. No asset edit is needed for that.
- **Raw image files are already in use:** Gum's icons are PNGs copied next to the program by the project file and loaded without Stride's asset system.
- **The level sits at the world origin.** Neither the root, the space nor the chunk entities are moved, so world position equals level position after the axis change of `LevelCoordinates`.

### In Stride's code

Read in the 4.4.4 packages where possible, otherwise in the public `master` source. P1 then checked in the app what the design relies on (next section).

- **Instancing** takes a `ModelComponent` and an `InstancingComponent` on one entity, the latter with an `InstancingUserArray` holding one matrix per instance.
  - Stride creates and frees the GPU buffers itself: 128 bytes per instance (the matrix and its inverse). **But it creates them anew in every frame**, about 0.5 ms per group, so the realizer uses buffers of its own (found in P4, see Interface).
  - Each matrix is inverted. A flat rectangle must therefore keep scale 1 along its normal; scale 0 would break the normals.
  - The group's bounding box is built from the instances' positions plus the *unscaled and unrotated* mesh size. So the flat shared rectangle needs the bounds of a unit cube, and a rectangle larger than 1 × 1 could still vanish at the screen edge.
- **Stock textured materials** (`ComputeTextureColor`) use the mesh's own texture coordinates. All instances share them, so a 0.2 m strip would show the whole texture, squeezed.
- **A custom `ComputeColor` shader** can compute the coordinates from world position and normal instead. Materials built in code can use one through `ComputeShaderClassColor`, with the texture as a parameter, and `ComputeBinaryColor` multiplies the result by a tint.
- **Shader files** (`.sdsl`) anywhere in the project are picked up by the 4.4.4 build targets. The manual says they belong under `Assets/`.
- **Raw PNGs** can be loaded with `Texture.Load`, but without mipmaps, so patterns would shimmer on distant walls. `Texture.New2D` accepts ready-made data for every mipmap level, so code can supply them. Texture assets (`.sdtex`) get mipmaps and GPU compression from the asset build.
- **`Content.Load`** finds only assets that are referenced by a scene or marked as root assets (already noted in `STRIDE-RENDERING.md`).

### Checked in P1

Details, code and pitfalls are in `STRIDE-RENDERING.md`, section 8.

| Question | Result |
|---|---|
| Custom shader in a material built in code | Works, from an empty and from an existing cache. The texture size changes at run time without a new shader |
| Orientation and continuity | Upright and unmirrored in all six directions; runs on across strips, also 400 m from the origin |
| Tint | White × tint equals today's flat material exactly |
| Lighting | Equals today's cubes, at most 2/255 apart |
| Shadows | As with cubes while both sides of a wall are drawn. **Inner sides alone let light in along the corners** |
| Screen edge | Nothing vanishes with the bounds of a unit cube. With flat bounds, a rectangle was missing in 28 of 84 views |
| Pixels shining through | None where edges meet one to one. About one pixel per full-HD view where a long edge meets several short ones |
| PNG with our own mipmaps | Colours right; the far wall is about 3 % darker than the average colour (12 % without mipmaps) and nearly free of flicker |
| Memory | Flat over 300 rebuilds; textures are freed when disposed |
| Draw calls | 1000 cubes: 5000, 1000 rectangles in one group: 5 |

What follows for later phases. **The placeholder gets no mitigations for either effect** (user decision):

- **Light leaks:** a panel on a solid mass has its far side hidden, so only its room side is drawn, like the inner-sides-only room above. The panels on the mass's other faces should still block light from outside. P4 looked at a room beside a solid mass, with a lamp behind, above and beside the mass: no light got in, as with the old realizer.
- **Pixels shining through** are accepted. They count against merging rectangles and exact cutting, since both create more such edges. Moving edges to a grid of exact numbers doesn't help.

## Hidden sides (library)

### Data

`LilPiece` gains `HiddenSides`, a flags enum stored as one byte. It has one bit per side of the piece's box, along the piece's **local** axes like `LilPieceFinishes`: min X, max X, min Y, max Y, min Z, max Z.

- **A set bit means the side is completely covered and need not be drawn.** 0 means "draw everything", so a piece added by hand, or by a realizer that doesn't compute this, never shows holes.
- **Panels:** min and max Y are the two large sides, the other four are the thin rims. Local +Y points to the minus side (side A) on X and Z planes, but to the plus side (side B) on Y planes, since it follows the panel's rotation. A rim consists of two strips, one per side of the wall, each in its side's finish. They share one bit, which is set only if both are covered.
- **Fillers:** exactly their six sides.
- **Openings, features and entities:** always 0. The consumer draws them its own way.
- It is a hint. A consumer that ignores it, such as the old realizer, draws too much but nothing wrong.

`LevelMapEditor` gains the field in `AddPiece` and a method to change it on an existing piece. That method, `SetPieceHiddenSides`, stamps the piece's chunk only if the value really changes.

![The boxes of a room's corner pulled apart, with all sides and with only those that aren't hidden](img/hidden-sides.png)

### What covers

- **A panel:** its box, over the whole thickness, if its boundary type blocks sight. **A see-through one (glass wall, railing, grating) covers nothing**, but its own sides can be hidden. Free wall ends, the edges of holes, roof edges and steps between two thicknesses need no special case: they are rims that aren't completely covered.
- **A filler** (notch or strip): its box, always. It doesn't know whether the panels around it are see-through, and it is drawn solid today as well.
- **A solid cell:** whatever lies against it or inside it. The large side of a panel facing a solid mass is therefore hidden. A side that only shares a plane with the cell's own side stays, since nobody draws solid cells.
- **The frame and sill of a door or window:** the bands between the piece's edge and the clear area, as deep as the wall is thick. They follow from the opening's `Inset` and its trims, which is also what the editor draws the frame from. A side joined to a neighbouring window has no band. The part of a frame that sticks out of the wall isn't counted.
- **Glass, entities and features** cover nothing. Glass is see-through, and furniture hiding a wall is not worth the updates.
- **A piece not aligned with the axes** covers nothing and hides nothing. No panel or filler is rotated that way today.

This makes the frame a contract: **a consumer's frame has to fill those bands through the wall's thickness**, or the hidden rims behind it show as gaps. `GENERATOR.md` has to say so.

### Rule: whole or nothing

**A side is drawn complete, unless it is completely covered. Nothing is cut.**

- A spot on a side is covered if the spot just outside it lies in another box.
- Drawing too much is harmless: the buried part of a side lies inside other geometry. Only drawing too little leaves holes, and this rule can't, since any visible spot keeps its whole side.
- It also matches production, where a panel is a finished 1 × 1 mesh that nobody can cut.
- Several boxes together can cover a side, so testing it against one box at a time isn't enough.
- A long filler has one bit per side for its whole length.
- Lengths up to 1 mm (`MapTolerances.PositionEpsilon`, as for the fillers) count as nothing, so rounding neither hides nor shows a side. Far from the origin, positions aren't exact enough for less.

**Sides on one plane.** If sides lie on the same plane, face the same way and overlap, each shared spot has one owner, and the spot counts as covered for all others. The owner is chosen:

1. a frame first;
2. then the larger side, so that a small side lying in a large one disappears;
3. then by the box's min corner, max corner and finishes;
4. then by the lower piece index, which only identical boxes with identical finishes reach.

These are compared exactly, without tolerance, so two sides never hide each other. Piece order must not decide earlier than that. A stepped run and a full run give the same pieces in a different order, and must also give the same hidden sides.

If two sides overlap only partly, both are drawn. With the same finish that can't be seen, since the texture follows the world position. With different finishes the overlap would flicker. In the placeholder room this never happens (P2, 1000 seeds). **Other maps can have it:** where a canopy slab and a wall both end freely on one plane, their ends overlap by 0.1 × 0.1 m. Today's cubes overlap there as well. Builders with such shapes (05) would need a filler rule or strip pieces.

### Computing it

- An internal helper in `Internal/Generator/Map/Realizers/`, beside `NotchFillers`, gets boxes and returns hidden sides. It knows no asset keys, so 04's realizer can use it as well.
- `MapRealizerPlaceholder.Realize` calls it as its last step, before `MarkRealized`, when all pieces exist.
- **Updates reach further than the changed chunks.** A new wall can hide a rim across the chunk border. So the step collects the edited chunks and all chunks that a removed or added box reaches, then looks again at every piece whose box, grown by one cell, reaches one of them. The chunk of a piece's position isn't enough: chunks are only 4 m high, so a strip beside a high window reaches several. It writes only the bytes that changed.
- The consumer notices none of this: a neighbour whose byte changed has its chunk stamped, and all others stay as they are.
- The approach is that of `BoxPainter` in the Pictures tool: divide space along the box edges and see which squares of a side stay open. Here it can stop at the first open square. Boxes are looked up by cell, so the time grows with the number of boxes, not its square.

### Fallback: exact cutting with strip pieces

If whole or nothing causes trouble, the realizer can cut single sides **without changing the format**. A cut rectangle is a filler piece with five of its six sides hidden. For a side to be cut, the realizer:

1. sets the side's bit on the original piece;
2. adds one strip piece per visible rectangle: a thin box inside the original one, with the same finish and the same source. For a panel's rim, the two halves give separate strips, since their finishes differ.

Consumers already draw fillers with hidden sides, so nothing changes for them.

- **Reasons to use it:** partly overlapping sides with different finishes that flicker, or buried area that shows up in P4's measurements.
- **Only where needed:** just the sides that cause trouble are cut. Harmless partly buried ones stay whole, and a panel's large sides always do.
- **Price:** each strip is a full piece for one rectangle, which is fine for a few and wasteful for thousands. There are also more places where pixels could shine through between differently cut neighbours.
- **The main extra work is updating:** when a neighbour changes, strips have to be added or removed although their own source didn't change. So a source whose cuts change is redone as a whole, wherever it lies.
- A list of rectangles on each piece was rejected: nearly always empty, of variable length, and a second way of drawing for every consumer.

## Drawing (editor)

### Realizer

`AdvPlaceholderRealizer` in `Services/LevelReal/Realizers/AdvPlaceholder/`:

- faces and fillers: checked with the existing `FacePieceReader` and `FillerPieceReader`, so broken pieces are reported as now. Each side that isn't hidden becomes a rectangle;
- a panel's visible rim becomes two strips, one per side of the wall, each in its side's finish. If one finish is 0 (none) and the other isn't, both take the other, so a wall end never shows an unfinished strip;
- a side longer than 1 m (a long filler) is cut at whole metres, since instancing needs parts of at most 1 m. The cuts then meet the joints of the 1 × 1 panels beside them;
- a panel or filler that isn't aligned with the world's axes goes to the old realizer as a box, since rectangles only face along axes. The library makes none, but a hand-made map can have one;
- everything else goes to a `PlaceholderRealizer` it holds: openings, entities, features, lights.

### Interface

`ILevelRealizer` has one call at the end of each chunk, `FinishChunk`, also for chunks in which nothing could be drawn. There the advanced realizer spawns one instanced group per finish from the rectangles it collected; the old one does nothing. `RealizerContext.SpawnRectangles` spawns an instanced group and grows `Bounds`, so camera framing keeps working.

`LevelMeshes.UnitRectangle` is the shared rectangle: 1 × 1, one-sided, facing its normal, with the bounding box of a unit cube (see Findings). An instance's matrix holds position, a rotation to one of six directions, and scale (width, height, 1 along the normal). `LevelRectangle` makes it from centre, normal, width and height. It refuses sizes over 1 m (plus 1 mm for rounding), so a longer side can't slip through undivided.

`RectangleInstances` holds the matrices of a group in two GPU buffers that are written once. Stride doesn't free those, so `LevelRealService` does (`LevelEntities.ReleaseInstances`) wherever it removes a chunk, a space or everything.

Creating the buffers costs about 0.6 ms per group, once per redraw. For large levels see Full redraw of large levels.

### Option: merging rectangles

Rooms are often 3 m high, so three wall rectangles could be drawn as one of 1 × 3 m. Not planned, since instancing already removed the main cost: draw calls and shaded pixels stay the same, and only corners (12 → 4) and instance data (384 → 128 bytes) shrink.

If P4 shows that the number of rectangles is a problem, the editor can merge them when it spawns a chunk's groups:

- only rectangles of one chunk that have the same finish, lie in the same plane, face the same way and together form a full rectangle;
- world-position textures look the same, and neither the map data nor the redraw changes;
- rectangles then exceed 1 m, so the shared rectangle needs larger bounds, or groups near the screen edge could vanish (see Findings);
- one long edge meets several short ones more often, where single pixels shine through (see Checked in P1).

### Partial redraw

Nothing changes. `RedrawPlanner` keeps redrawing the stamped chunks only, since the library stamps every chunk in which a piece or its hidden sides changed.

### Full redraw of large levels

A full redraw builds the whole level within one frame, so the editor freezes meanwhile. It happens on the first draw of a new run, when a map is loaded, and when the map goes back to an earlier state. Everything else redraws only the changed chunks, whatever the size of the level.

In P4's room it took 19 ms. About 2 ms went into reading pieces and creating entities, the rest into the buffers of the groups (one group per finish and chunk). **Expected to become a problem, since real levels will be far larger.** Estimates, assuming the time grows with the number of groups and a chunk has about 4 finishes, as in that room:

| Chunks | Groups | Full redraw |
|---|---|---|
| 8 (P4's room) | 32 | 19 ms (measured) |
| 100 | about 400 | about 0.25 s |
| 1000 | about 4000 | about 2.5 s |

More finishes per chunk make it slower. Two possible fixes, neither planned yet:

1. **Shared buffers.** One pair per chunk means about 4 times fewer buffers. One pair for the whole redraw would remove nearly all of their cost, but makes it harder to redraw or free single chunks. Whether Stride's instancing can draw from a part of a buffer is untested, so this starts with a short test.
2. **Spreading the redraw over several frames.** The level appears chunk by chunk and the editor stays responsive. The total time stays the same, but this also helps with all other costs that grow with the level.

Measure with a larger level first, then try shared buffers before spreading.

### What will look different

- The rectangles are one-sided. With the camera inside a wall you look out through it instead of seeing the insides of cubes.
- Piece entities for walls, slabs and fillers disappear from the scene tree; there is one entity per chunk and finish.

## Textures (editor)

### Coordinates

The shader takes the world position and picks the axis the normal points along. In library axes (Z up), for position `p` and normal `n`:

| Surface | u (to the right) | v (down the image) |
|---|---|---|
| Wall | `dot(p, Z × n)` | `−z` |
| Floor, seen from above | `x` | `−y` |
| Ceiling, seen from below | `x` | `+y` |

Both are divided by the texture's size in metres. Images then stand upright and unmirrored on all walls, floors have north at the top, and a pattern runs on across panels, strips and fillers. This is also what 04 asks of consumers for wall fill.

**Around a corner the pattern can jump sideways. This is expected, not a bug.** The two sides face different directions, so their `u` comes from different axes. Horizontal lines such as brick courses still meet, since `v` is the height on every wall; vertical ones such as stripes may not. It happens at room corners and where a wall's large side meets its rim, where a strip about 0.1 m wide hardly shows it. Between a wall and a floor or ceiling nothing lines up either, but their finishes usually differ anyway.

The shader works on Stride positions `(x, z, −y)`: for walls `dot(P, Y × N)` and `−P.y`, for floors `P.x` and `P.z`, for ceilings `P.x` and `−P.z`.

### Material

Texture × tint, one material per texture, tint and texture size, made and cached by `LevelMaterials.GetTextured`. This is a method of its own instead of a new material kind, since `Get(kind, colour)` can carry neither texture nor size. The tint is `DebugAssetCatalog.FinishColor`, so colours stay defined in one place. The texture size is a shader parameter: as a template argument, every value would compile another shader.

Frames, glass, furniture, features and panels not aligned with the axes stay in flat colours.

### Patterns

| Finish | Pattern | File | Texture size | Average brightness |
|---|---|---|---|---|
| `debug.fin.wallpaper` | vertical stripes | `Wallpaper.png` | 1 m | 87 % |
| `debug.fin.ceiling` | fine plaster grain | `Ceiling.png` | 2 m | 90 % |
| `debug.fin.floor.wood` | planks with staggered joints | `FloorWood.png` | 2 m | 84 % |
| `debug.fin.roof` | overlapping tiles | `Roof.png` | 1 m | 83 % |
| `debug.fin.facade` | bricks | `Facade.png` | 1 m | 84 % |
| `debug.fin.fundament` | large concrete blocks | `Fundament.png` | 2 m | 86 % |
| none, `debug.fin.custom.*`, unknown | plain, faint grid | `Plain.png` | 1 m | 95 % |

![The seven patterns, each repeated 2 × 2 and tinted, above a strip of the plain tint](img/patterns.png)

- The table is `FinishPatterns` in the editor (`Services/LevelReal/Realizers/AdvPlaceholder/`). Changing a size there needs nothing else.
- Seamless and greyscale. The greys stay light, since the tint only darkens and finishes must remain recognizable by colour. The script refuses a pattern whose average is below 80 % of white.
- Sizes divide the 16 m chunk evenly; this isn't needed for continuity, but it makes seams easy to spot.
- Generated by `pages/src/render-patterns.js` (run with node from the library repository's root; needs no packages). It writes the PNGs to `Resources/Game/AdvPlaceholder/Geometry/` in the sibling editor project, or to a folder given as argument, and the overview picture to `img/patterns.png`. Running it again gives the same pictures.

### Loading

The PNGs are loaded directly, without Stride texture assets:

- the project file copies them next to the program, to `LevelContent/AdvPlaceholder/Geometry/`, as it does for Gum's icons;
- in `Services/LevelReal/Shell/`, `PatternImages` reads a PNG, `MipmapChain` makes the mipmaps, and `PatternTextures` creates the sRGB textures and owns them;
- **mipmaps:** each level averages 2 × 2 pixels of the one before, down to 1 × 1. It averages linear values, not the stored sRGB ones, or distant walls would come out slightly too dark. This part works on plain arrays and is tested without a graphics device;
- each texture is loaded once, on first use. We own it, so it is disposed at shutdown (through `LevelMaterials`) like the buffers of `LevelMeshes`, not on every rebuild;
- images are square with a power of two as size (512 × 512). Uncompressed with mipmaps, all seven take about 10 MB of graphics memory.

Compared with texture assets this needs no import step in Game Studio, no root assets, and no asset build that could be stale. A changed PNG shows after a restart.

**Fallback**, not needed after P1: the PNGs become texture assets under `Assets/`, marked as root assets and loaded with `Content.Load`. Importing them would be a step for the user, since the editor's rules prefer Game Studio over editing asset files by hand.

**Not for production:** the game will have many large textures and needs compression, so it should use its engine's texture assets.

A missing, damaged or unsuitable PNG doesn't break drawing: the finish falls back to its flat colour, and the log has one warning per file, not one per redraw.

## Openings

- **Now:** the frame, sill and glass stay resized boxes of whatever size the opening's insets give.
- **In production** a door or window frame is a mesh made for one clear size and is never scaled in width or height. 04 already says so: each opening asset has one fixed `Clear` size and a `Frame` around it, and another size is another asset (04, question 16).
- **What is left between frame and rect** is wall fill, in strips of any size. Rectangles handle that without a mesh per size, and world-position textures don't stretch on them. The placeholder already gets these strips as filler pieces from `OpeningFillers`.
- So the advanced realizer needs nothing special for openings. The library accounts for what the frame covers (see What covers).

## Phases

Stop after each phase. Tests mirror the source folders and use hand-made maps. Every phase ends with `dotnet build` and `dotnet test` in each repository it touched, and mutation checks for new logic. Looking at the running app needs permission before taking over mouse or keyboard.

- **P1. Stride spike** (editor). **Done 2026-12-22**, see Checked in P1:
  - a temporary `Spike/` folder, plus `Assets/Spike/`. It does nothing unless the environment variable `LIL_SPIKE` is set, and stays until P3, so the user can look at it and commit it;
  - the world-position shader, one material built in code from it, one instanced group;
  - `TEX_Arrows` and `TEX_UV_Grid_Coord` from `Resources/Graphics/Textures/Test/`, loaded directly as PNGs with our own mipmaps.
  - To check in the app:
    - the shader compiles on 4.4.4, both from a clean build and from an existing asset cache;
    - the arrows stand upright and unmirrored on all four walls, the floor and the ceiling, and run on across rectangles of different sizes;
    - the tint gives the same colour as today's flat material on a white texture;
    - lighting matches a cube beside it, on all six directions; shadows, if a light casts them, have no gaps from one-sided rectangles;
    - no rectangle vanishes at the screen edge;
    - no pixels shine through where one long edge meets several shorter ones;
    - memory stays flat over a few hundred rebuilds;
    - changing the texture size compiles no new shader;
    - the PNGs show the right colours, a distant wall neither shimmers nor turns darker, and the textures are freed at shutdown.
  - Docs: a new section on textures, custom shaders and instancing in `STRIDE-RENDERING.md`.
  - **If instancing or the shader doesn't work, stop and ask.** P2 is unaffected, but the drawing design would have to change.
- **P2. Hidden sides** (library). **Done 2026-12-22**, numbers in History:
  - the enum and the field on `LilPiece` and `LilPieceSpec`, the editor method, the helper, the last step of realization;
  - serializer (undefined bits are rejected on load), map validator (undefined bits; hidden sides on a piece whose source is a feature or entity), `WorldCopy`, and `MapCompare` in the tests.
  - Tests of the helper, on boxes:
    - a lone box hides nothing; a side buried by one box is hidden, and so is one buried only by several boxes together; a partly buried one isn't;
    - overlapping sides on one plane: a small one inside a large one is hidden, of equal ones one stays, and the order of the input doesn't matter; partly overlapping ones both stay;
    - random boxes on a coarse grid agree with a brute-force check of every small square: each visible square belongs to a side that isn't hidden, and each side that isn't hidden has one;
    - negative coordinates work; the same input gives the same output.
  - Tests of realization, on hand-made maps:
    - two panels in line hide the rim between them; with different thicknesses only the thicker one's rim stays;
    - corners (L, T, cross) with their fillers, at a wall–wall edge and a wall–slab edge;
    - free wall ends, the four sides of a hole, a roof edge;
    - the bits follow the piece's local axes on X, Y and Z faces;
    - a door, a window, a joined window and one with no margin on some sides: a rim of the surrounding wall is hidden only where the frame covers all of it;
    - a panel against a solid cell hides that side; between two solid cells it hides both;
    - after each of a series of edits, partial realization equals a full one, hidden sides included, also across chunk borders and with a wide opening. An edit that changes no neighbour's byte stamps no neighbour chunk;
    - a consumer redrawing only changed chunks ends with the right hidden sides (extends `ConsumerRedrawingChangedChunks_MatchesAllPieces`);
    - round trip through the serializer; a piece added without the field hides nothing.
  - Pictures: a picture of one room corner, whole cubes beside only the sides that aren't hidden. Copy it into `img/` here.
  - Measured over a range of seeds of the placeholder room, written into History: triangles before and after, how much of the drawn area is buried, generation time before and after (seed sweep), and the **number of partly overlapping sides with different finishes**. If there are any, stop and ask whether to fix the fillers or to cut those sides with strip pieces.
  - Docs: `GENERATOR.md` (`LilPiece.HiddenSides`, and what a consumer's frame has to cover), `MAP.md` (Realizing).
  - Version bump and pack. The command for this phase includes both.
- **P3. Editor plumbing.** **Done 2026-12-23:**
  - the spike is removed last, not first: its checks run once on the new code before that. P5 takes the shader and the mipmap code from git;
  - the new package version, the new call on `ILevelRealizer`, the shared rectangle, the instanced spawn method.
  - Tests:
    - the old realizer spawns exactly what it did before;
    - matrices for all six directions put the rectangle's corners and normal in the right place;
    - group bounds enclose all rectangles.
- **P4. Advanced realizer, flat colours.** **Done 2026-12-23**, numbers in History:
  - `AdvPlaceholderRealizer` with today's colours, chosen in code for now. Rectangles collected for a chunk must not reach the next one, also after an exception.
  - Tests:
    - each bit removes the right rectangle, on X, Y and Z panels and on fillers; a visible rim gives two strips with the right finishes; a long side is divided;
    - rectangles per finish of a small room match a hand count;
    - `OpeningLayout`'s frame fills the bands the library counts as covered, for doors, windows and joined windows;
    - openings, entities and features come out as from the old realizer;
    - broken and unknown pieces are reported as before;
    - after each of a series of random edits, the partially redrawn level equals a full rebuild (modelled on the library's `ConsumerRedrawingChangedChunks_MatchesAllPieces`).
  - In the app: the camera frames a level as with the old realizer (only then are the bounds from `FinishChunk` known to count). The same seeds with both realizers, looking for holes, flicker, and wrong colours. Light leaking into rooms beside solid masses is only noted (see Checked in P1). Draw calls, triangles and frame time of both go into History.
- **P5. Textures.** **Done 2026-12-23**, numbers in History:
  - the generator script and its PNGs, copying them in the project file, the texture loader, the shader in its final place, the textured materials, the table from finish to pattern and size.
  - Tests: every finish the placeholder room uses has a pattern; custom and unknown finishes get the plain one; the same finish gives the same material; a missing or unreadable PNG falls back to the flat colour; mipmaps of a plain image keep its colour, a black and white checkerboard averages to the right grey, and the number of levels is right.
  - In the app: orientation, seams between panels, strips, fillers and chunks lying in one plane (a sideways jump around a corner is expected, see Coordinates); finishes still tell apart.
- **P6. Switch and docs.** **Done 2026-12-23**, details in History:
  - `LevelRealService` can change its realizer: it clears the level, then draws the current world again without moving the camera;
  - a toggle in `GumViewToolbar` with its own icon and tooltip; a field in `DatUiSettings`, on by default, so older settings files get the advanced realizer.
  - Tests: switching there and back gives the same level as before and leaves no entity or light behind; switching with no level drawn does nothing until the next one; the setting survives a round trip and a file without it.
  - Docs: 03 ("Reading pieces", "Pieces by key"), 04 (Feedback below), the editor's `README.md` and `AGENTS.md`.

P2 doesn't depend on P1 and may go first. P3 needs P2's package; P4 also needs P1's result.

## Done when

All points hold since 2026-12-23. The numbers are in History.

- `dotnet build` and `dotnet test` pass in both repositories.
- The advanced realizer is the default and shows the placeholder room without holes, flicker or stretched textures, from Start and Step runs alike.
- It draws no wall, slab or filler side that lies completely inside other geometry (apart from one half of a rim whose other half shows).
- It needs clearly fewer draw calls and triangles than the old one, with the numbers in History.
- The toolbar switch swaps both realizers, and the choice survives a restart.
- Regenerating leaks nothing, and a partial redraw always equals a full one.

## Feedback for 04

B1, B2 and B3 are open questions 22, 23 and 24 in `UNDERTAKING_04.md`.

- **B1. Panel rims have no rule.** A two-sided panel "covers the whole thickness" and a half panel its side, but nothing says who draws the thickness where it shows: free wall ends, hole edges, roof edges, steps between two thicknesses. A fixed panel mesh can't, because the same panel has a hidden rim in one place and a visible one in another. Proposal: panel meshes are flat, and rims are drawn like wall fill, with the side's fill panel sized to the rim.
- **B2. The helper can be reused.** `MapRealizerCatalog` can compute hidden sides the same way from its panels, half panels, fillers and fill panels. It has to say what its frames cover: the outline (`Inset` and `Frame`), not the whole band, since 04 fills the rest with wall fill.
- **B3. Relief panels don't fit their box.** A panel with depth (castle stone) sticks out of its box, so what it covers must be the solid part behind the relief.

## Open questions

1. **Texture sizes.** The sizes in the Patterns table were guesses. **Answered in P5:** kept as proposed. Stripes, planks, tiles, bricks and blocks have believable sizes next to doors, windows and the character.
2. **Realization cost.** The check runs on every realization, also if no consumer uses it. **Answered in P2:** mean generation time grows by 6 %, so there is no config switch.
3. **Culling.** A group is drawn completely if any part of its chunk is on screen. Chunks are 16 × 16 × 4 m, so this should be fine. **Answered in P4:** yes. Looking up from just above the roof, the old realizer draws nothing and the new one still needs 137–205 draw calls, but all groups together cost only about 0.2 ms per frame. Larger levels haven't been measured.
4. **Number of rectangles.** If P4 finds it too high, neighbouring rectangles can be merged when drawing (see Option: merging rectangles). **Answered in P4:** 263–509 rectangles per room, in 32 groups. The number of groups costs time, not that of rectangles, so nothing is merged.
5. **Full redraw of large levels.** Estimated at 0.25 s for 100 chunks and 2.5 s for 1000 (see Full redraw of large levels). To be measured once there is a larger level; then choose a fix.

## History

- 2026-12-22: designed (user request: a placeholder realizer that builds geometry as production will, with textures). The user chose instancing, the visibility rule in the library, keeping the old realizer behind a switch, and tinted grey patterns. Only code and documentation were read; nothing was run.
- 2026-12-22: the visibility rule simplified to whole or nothing (user decision, after asking why a rule is needed at all): a side is drawn complete unless it is completely covered. Exact cutting stays as the fallback, and P2 counts the overlaps that would call for it.
- 2026-12-22: visibility became data (user's idea and decision): a byte of hidden sides on `LilPiece`, computed by realization, instead of a public helper called by the consumer. Reasons: the editor would have had to redraw up to 27 chunks per changed one, and engines fed by exported data can't call a helper. Neighbour redraw and box lookup left the editor's part. Exact cutting, if ever needed, uses extra strip pieces with five hidden sides, so the format stays.
- 2026-12-22: panels stay 1 × 1 (user decision, after asking whether 1 × 3 m pieces would be faster); merging rectangles in the editor noted as an option.
- 2026-12-22: textures are loaded directly from PNGs with mipmaps made in code (user decision, after asking whether assets are needed); Stride texture assets became the fallback.
- 2026-12-22: Openings corrected: production frames have fixed sizes and don't stretch (user decision; 04's question 16 changed with it).
- 2026-12-22: P1 done. Everything the design relies on works. New: the shared rectangle needs the bounds of a unit cube; walls drawn only on their inner side let light in along corners. The spike stays until P3 instead of being removed at the end of P1, so its code isn't lost before a commit.
- 2026-12-22: no mitigations in the placeholder for single pixels shining through or for light leaks (user decision, after seeing both in a demo). Production meshes hide such joints with thickness, overlaps and trims.
- 2026-12-22: P2 done. Changed against the design after reading the code: see-through panels cover nothing; solid cells never win a shared plane; the tolerance is 1 mm; updates go by the chunks a box reaches.
  - **Triangles**, walls, slabs and fillers of the placeholder room, mean over 1000 seeds: 4016 → 837 per map, by count from the data (a panel's large side 2, a rim 4, a filler's side 2). P4 measures what is really drawn.
  - **Still buried:** 4.6 % of the drawn area (60 seeds, sampled), the price of whole or nothing.
  - **Partly overlapping sides with different finishes:** none. The counter does find the canopy case described under Rule.
  - **Time:** generation 2.77 → 2.93 ms on average (+6 %; median 2.54 → 2.75 ms), over 2000 runs. Realization alone 0.47 → 0.67 ms for the whole room, 0.40 → 0.62 ms after changing one face.
- 2026-12-23: P3 done. Before its removal, the spike ran its checks on the new rectangle, mesh and groups: same results as in P1, and byte-identical images for the same rectangles drawn by the spike's own code. Dividing rectangles at 1 m opens no gaps and only moves the rounding of single pixels in shadow stripes. Graphics memory stays flat over 300 rebuilds. The old realizer draws as before: for three seeds, full and step by step, the piece counts in the log and the framed camera are unchanged.
- 2026-12-23: P4 done. Both realizers drew the same rooms and were compared in the app, in a debug build, over up to six seeds.
  - **Images:** 58 views per seed, from outside and inside. Without sun shadows, only single pixels differ, at most 33 of 2 million in a view. Most are places where a hidden side shone through before. With sun shadows, their soft edges also move slightly, as they do between two pictures of the old realizer. No holes, no wrong colours.
  - **Flicker** while the camera moves in tiny steps: 3 and 0 pixels in two views from outside, against 294 and 366 with the old realizer.
  - **Pixels shining through** also occur where edges meet one to one, unlike in P1: 33 along one ceiling joint seen from 11 cm above the roof, at the same places in both realizers. Stays accepted.
  - **Found and fixed:** at first a frame took about 19 ms instead of 3, since Stride creates the buffers of `InstancingUserArray` anew in every frame. P1 had only counted draw calls. With our own buffers the groups cost about 0.2 ms.

  | | Old | New |
  |---|---|---|
  | Draw calls, three seeds, two views from outside | 1140–1894 | 248–370 |
  | Triangles in the same views | 21,870–30,958 | 11,798–17,690 |
  | Entities with a mesh | 235–473 | 64–98 |
  | Frame time (seed p3-c; the scene without a level takes 0.9 ms) | 2.8–3.5 ms | 1.9–2.0 ms |
  | Full redraw (seed p3-c) | 1.8 ms | 19 ms |

  - The full redraw is slower because it creates the buffers of all 32 groups; redrawing one chunk creates only its own, about four.
  - Triangles include the openings, furniture and features, and every shadow pass, so they aren't comparable with P2's count.
  - Graphics memory stays flat over 200 redraws. Piece counts and framed camera are as in P3, up to rounding in the last digit.
- 2026-12-23: P5 done. Patterns on walls, floors, ceilings, roofs, facades and foundations, compared in the app with the flat colours of P4 (PNGs removed), in a debug build.
  - **Orientation**, with `TEX_Arrows` in place of the patterns: upright and unmirrored on walls, floor and ceiling. Patterns run on across panels, strips, fillers and chunks, and brick courses meet around corners.
  - **Step by step or in one go:** the same picture in all 58 views (seed p3-b, without sun shadows).
  - **Missing and damaged PNG:** only that finish is flat, with one warning each, also over 200 redraws.
  - **Cost:** none that can be measured. Draw calls and triangles are as in P4 (one group per finish and chunk). Frame time 1.9–2.1 ms with patterns and 2.2–2.4 ms without, which is only noise. Full redraw 19 ms, graphics memory flat over 200 redraws.
  - **In the distance:** while the camera moves in steps of 13 mm, the patterns change by about 2/255 on average from 25 and 60 m (5/255 from 8 m), so they hardly shimmer.
  - **First start:** with an empty cache all shaders were compiled within 5 s.
  - Creating textures and materials, and the shader itself, are covered by no test, since they need a graphics device.
  - The shader's generated class gives two CS1591 warnings (missing comments). `.editorconfig` has no effect on it, and switching the warning off for the whole project would hide missing comments in our own code.
- 2026-12-23: P6 done, undertaking finished.
  - **Switch:** `ILevelRealService.UseAdvancedRealizer`, a brick wall button in `GumViewToolbar`, and `DatUiSettings.AdvancedRealizer` (on by default, so older settings files get the advanced realizer). It is on or off; a third realizer (04) would need a list instead.
  - The service remembers the world it shows and draws that one again. Generation can't be asked, since it has no world while a Step or a resumed run is going, although the old one is still on screen. The camera stays, and a framing asked for by a run waits for that run's world.
  - **Checked in the app**, without sun shadows, in 58 views per seed: after switching there and back, the picture is the same in all views (two seeds, one with the debug overlay). After a switch between two Steps, the next Step redraws only its changed chunks and ends with the same picture as a full redraw. The old realizer differs by up to 3 pixels, about as much as two direct draws of it do.
  - **Memory:** graphics memory stays flat over 200 switches.
  - The choice survives a restart.
  - The tests of the switch use stand-ins for both realizers, since the real ones need a graphics device. The button itself is covered by no test.
