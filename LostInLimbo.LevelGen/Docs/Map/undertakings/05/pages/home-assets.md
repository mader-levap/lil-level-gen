# Home assets: inventory and tags

A reference for `UNDERTAKING_05.md`: the assets, materials and boundary types that the home theme needs, in `_assets.json` terms (`UNDERTAKING_04.md`, Data model). Rooms and their contents are in `home-program.md`.

Keys follow the dotted convention (the generator never parses them): `home.<category>.<thing>[.<style>]`. What other themes can use too begins with `shared.` instead of `home.` *(materials and the lock marker renamed 2027-01-01, user's decision)*, and the graph markers with `debug.`.

**Files** *(2027-01-01, user's decision)*: the inventory is split into four files in `Catalog/Home/`, which are joined as if they were one (04, Data model, `ThmAssets`). Moving an entry between them changes nothing. What goes into the common file gets a key with `shared.`; its tags stay, also `o.home`, by which the theme picks its materials and assets.
- `_assets.json`: `catalogVersion`, `id`, `description`.
- `_assets-helpers.json`: `meta`, `boundaryTypes`, `colorSets`, `textureSets`, `wearSets`.
- `_assets-common.json`: what many themes can use. For now the markers (`debug.poi.*`, `shared.marker.lock`) with their materials, and the basic materials: glass, mirror, chrome and fittings, ceramic, enamel, painted iron, white plastic, water, paper, cardboard, and metal and keyhole of handles.
- `_assets-home.json`: everything else.

Marks in the tables:
- **S:** the asset has surfaces (tops, shelf compartments), so things can stand on it (stacking, `UNDERTAKING_03a.md`);
- **C:** it has a `Clearance`;
- **M:** it is mounted on a wall (`Wall`) or the ceiling (`Ceiling`); otherwise on the floor.

## Tags

Every tag has its namespace, one letter and a dot (04, Glossary, Tags; feedback F11), so no tag means two things. `storage` used to be both what a thing is and where it belongs; now it is `t.storage` and `f.storage`.

- **`t.` what it is:** `t.furniture`, `t.fixture` (built in, plumbed or wired: sinks, toilets, kitchen units, boilers), `t.appliance`, `t.seat`, `t.table`, `t.bed`, `t.storage`, `t.lamp`, `t.decor`, `t.clutter`, `t.tabletop` (small enough to stand on furniture), `t.door`, `t.door.leaf`, `t.window`, `t.window.leaf` *(casements, 2026-12-28)*, `t.small` (a small thing that no other tag of the triangle budget covers).
  - **Roles** *(2026-12-26)*: a sub-builder never names an asset, it asks for a role by tag, and the broad tags above can't tell a sink from a toilet. So every thing that a sub-builder asks for has a tag of its own beside them: `t.toilet`, `t.sink`, `t.tub`, `t.shower`, `t.bidet`, `t.soap`, `t.cup`, `t.detergent`, `t.showergel`, `t.shampoo`, `t.shavingfoam`, `t.washingmachine`, `t.stove`, `t.fridge`, `t.counter`, `t.wallunit`, `t.hood`, `t.kitchenette` (sink and hotplate in one piece), `t.bed`, `t.nightstand`, `t.wardrobe`, `t.dresser`, `t.sofa`, `t.tv`, `t.tvstand`, `t.shelf`, `t.desk`, `t.chair`, `t.mirror`, `t.radiator`, `t.radiator.bath`, `t.towelrail`, `t.plant`, `t.vase`, `t.picture`, `t.clock`, `t.rug`, `t.doormat`, and for lamps `t.lamp.ceiling`, `t.lamp.spot`, `t.lamp.wall`, `t.lamp.floor`, `t.lamp.table`. The list grows with the builders; a test checks that each role asked for has an asset.
  - **Openings and dressing** *(P1.2)*: `t.door.interior`, `t.door.bathroom`, `t.window.narrow`, `t.window.large`, `t.window.small`, `t.window.high` *(2026-12-27)*, `t.curtains`, `t.blinds` (also the roller blind); `t.door.low` for the doors of low walls *(P4.1)*.
  - **Triangle budget** *(2026-12-28)*: `triangleBudget` in the `meta` of the catalog gives a number to some of these tags. So every asset with a model needs one of them, or a number of its own (`triangles` in its `meta`); a test checks that. A new kind of thing gets a fitting broad tag, such as `t.furniture`, or a new line in `triangleBudget`.
  - **Materials** *(P1.2)*: which surface a finish is for: `t.wall`, `t.floor`, `t.ceiling`, `t.facade`, `t.roof`, `t.underside`, `t.mass`, `t.railing`. Without them, a builder that asks for a wall finish could get a floor. Beside it what it is: `t.paint`, `t.wallpaper`, `t.tile`, `t.dado`, `t.wood`, `t.panelling`, `t.brick`, `t.concrete`, `t.lino`, `t.carpet`, `t.terrazzo`, `t.planks`, `t.plaster`, `t.render`, `t.earth`, `t.metal`. Materials that only models use have none of these.
- **`c.` character:** `c.cheap`, `c.luxury`, `c.modern`, `c.soviet`, `c.old`, `c.rustic`, `c.unfinished` (left bare where others lay a floor covering; only `era = soviet` admits it).
- **`f.` where it belongs:** the same strings as area function tags: `f.hall`, `f.living`, `f.kitchen`, `f.dining`, `f.bedroom`, `f.study`, `f.bathroom`, `f.toilet`, `f.storage`, `f.utility`, `f.boiler`, `f.cellar`, `f.garage`, `f.attic`, `f.balcony`, `f.corridor`, `f.lobby`, `f.landing`, `f.conservatory`. An asset may carry several. The area tag `f.shaft` (an empty elevator shaft) has no assets of its own: it only says that the shaft is circulation.
- **`m.` modifier:** the same strings as area modifier tags, for things that suit one variety of a room: `m.child` (toys, a child's bed), `m.public` (a block's corridor and lobby), `m.salon`, `m.library`, `m.wine`, `m.master`, `m.guest`, `m.servants`, `m.shared`, `m.gallery`, `m.kitchenette`, `m.studio` (a living room that is also the bedroom), `m.bedsit` (beside `m.studio`: with sink and hotplate too), `m.wardrobe`, `m.bikes`, `m.rubbish`, `m.meters`, `m.workshop`, `m.washing` (the one room of a unit that gets the washing machine).
- **`w.` condition:** `w.clean`, `w.worn`, `w.broken`. No material, asset or variant has one since 2026-12-29: everything is described clean, and the editor adds wear, as much as the level's `Wear` says. Kept for assets whose shape is broken; the preferences in `home.json` and `_degeneration.json` have no effect until there are some.
- **`o.` origin:** `o.home` on every home asset, for the theme's broad include.
- **`g.` game conventions:**
  - `g.poi.start`, `g.poi.exit`, `g.poi.goal`, `g.poi.optional`, `g.poi.solution`;
  - `g.marker.lock` on the lock dressing, the temporary marker of a locked opening (not a lock family, so not `g.lock.*`);
  - deferred with lock families (05 open question 5): `g.solves.<family>` on a solution asset, `g.lock.<family>` on a door that this family opens, `g.lock.multi` on a door with several locks (`multi` is reserved, never a family name);
  - `g.secret` on disguised openings;
  - `g.oneway` on doors that open from one side only;
  - `g.sealed` on closed dressing. Closed doors need no tag: they are ordinary doors that nobody can pass (`EnOpeningPass.None`).

## Boundary types

| Key | Kind | Flags | Thickness | Use |
|---|---|---|---|---|
| `wall.partition` | Wall | movement, sight, mountable | 0.12 | rooms within a unit |
| `wall.party` | Wall | movement, sight, mountable | 0.2 | between units, corridor walls, cores |
| `wall.exterior` | Wall | movement, sight, mountable | 0.3 | facades |
| `wall.mesh` | Wall | movement | 0.05 | cellar cages |
| `wall.glass` | Wall | movement | 0.1 | outer walls of a conservatory, shower screens built as walls (later) |
| `wall.bars` | Wall | movement | 0.05 | grilles in stairwells *(2026-12-26)* |
| `slab.floor` | Slab | movement, sight, mountable | 0.25 | floors between storeys, ground floor |
| `slab.roof` | Slab | movement, sight, mountable | 0.3 | roofs |
| `railing.metal` | Railing | movement | 0.05 | balconies, stairs, stairwell holes |

## Structure pieces

*(Added 2026-12-26.)* 04 draws walls, slabs and their joints from the theme's defaults too, so home needs an asset for each kind of piece; without one it is drawn as `debug.missing`. All of them take their materials from the faces they cover, so this short list serves every finish.

| Key | Kind | Stretch | Default for | Notes |
|---|---|---|---|---|
| `home.geo.wall` | Panel | Y | `Panels`, kind `Wall`, two-sided | one model for all three wall thicknesses |
| `home.geo.slab` | Panel | Y | `Panels`, kind `Slab`, two-sided | |
| `home.geo.mesh` | Panel | Y | `Panels`, type `wall.mesh`, two-sided | see-through; wire mesh in a frame |
| `home.geo.bars` | Panel | Y | `Panels`, type `wall.bars`, two-sided | see-through; iron bars up to the ceiling |
| `home.geo.glass` | Panel | Y | `Panels`, type `wall.glass`, two-sided | see-through |
| `home.geo.railing` | Panel | Y | `Panels`, kind `Railing`, two-sided | see-through; other looks for a mansion or a house are further assets, by subtheme or knob |
| `home.geo.half` | HalfPanel | none | `Half` of walls and slabs | where the two sides look different |
| `home.geo.fill` | HalfPanel | X, Z | `Fill` of every panel set | the wall around openings, and visible edges |
| `home.geo.mass` | HalfPanel | none | `Mass` | bare solid cells |
| `home.geo.filler` | Filler | X, Y, Z | `Filler` | notches where walls and slabs meet |
| `home.geo.seam.floor` | Seam | none | `Seams.Floor` | a flat strip of brushed metal (`home.mat.seam.metal`), 4 cm wide and 4 mm high, where two floors meet |
| `home.geo.seam.wall` | Seam | none | `Seams.Wall` | |
| `home.geo.seam.ceiling` | Seam | none | `Seams.Ceiling` | |
| `home.geo.seam.threshold` | Seam | X, Y, Z | – | wood, for doors that name it as their `Threshold`; none does yet; model `doors/home/threshold` |
| `home.geo.seam.threshold.stone` | Seam | X, Y, Z | – | named by entrance, front and balcony doors as their `Threshold` |

Tiles, lino and paint need no strip among themselves within one zone (`Seams.Seamless` in the theme's defaults: `t.tile`, `t.lino`, `t.paint`). Where two zones meet without a door, there always is one.

*(2026-12-30)* The theme names no threshold, so doors have none unless their asset names one: the floors meet under the door, with a strip where they differ.

Walls with relief (panelling, stucco) are half panels of their own and come later.

## Materials

*(P1.2)* Surface finishes are named `home.fin.<surface>.<thing>`, e.g. `home.fin.wall.paint.white`, and materials of models `home.mat.<thing>`, or `shared.mat.<thing>` when other themes can use them too. Which rooms may have a finish is said by the theme's includes: tiles only in wet rooms and kitchens, wallpaper, wood and carpet in the rooms of a flat, dado and terrazzo in public rooms, concrete and brick in cellars, boiler rooms and attics. Not in the catalog yet, because a block can't use them: silk, marble, stucco, stone cladding, wrought iron, wooden railings and wooden beams.

`pattern` can only be what the editor app knows. It has nothing for brick, carpet and terrazzo, so they are drawn plain in their colour for now. *(2026-12-30)* Tiles, lino, textured plaster and paint have patterns made for them; the sizes in their descriptions are those of the images. The blue mosaic, the soviet and the checkered tiles and the patterned lino have colours of their own there, and `color` is only their average.

Material `Params` that the editor app reads: `color`, `pattern`, `patternSize`, `material` (shared material of models), `wear` (how it wears out, for example `wood_paint`, `ceramic`, `metal` or `glass`; left out where none fits), `corruptionFollowsImage` (`true` lets corruption go on around the edges of boards; wood is corrupted side by side without it), and `shape` = `sphere` for the graph markers.

By surface role, with home's default first (`Defaults.Finishes`). Variants of each come from tints and wear.

- **Wall, interior:**
  - paint: white (default), cream, pale green, pale blue;
  - wallpaper: floral, striped, geometric, soviet brown, damask, child (stars, animals), silk (mansion);
  - tiles: white small, white large, blue mosaic, soviet beige;
  - oil-paint dado: green or brown below, white above (block stairwells and corridors);
  - wood panelling (old, mansion);
  - whitewashed brick (cellars);
  - bare concrete.
- **Floor:**
  - laminate (oak, default), parquet (oak, herringbone);
  - lino (brown, grey, patterned);
  - carpet (beige, red);
  - tiles (grey, black and white checker);
  - terrazzo (stairwells, lobbies);
  - concrete, wooden planks (attics), marble (mansion halls);
  - balconies: tiles; with `era = soviet` mostly bare concrete (`home.fin.floor.concrete.balcony`).
- **Ceiling:** white paint (default), textured plaster, wooden beams (old), stucco (mansion).
- **Wall, exterior:** render (grey, default; cream, pastel), brick (red, yellow), prefab panels (soviet), stone cladding (mansion).
- **Roof:** roofing felt (default), gravel.
- **Underside:** bare concrete (default), painted render.
- **Mass:** concrete (default), brick, earth.
- **Railing:** grey metal (default), black wrought iron (mansion), wood (house stairs).
- **Others:** mesh (cellar cages), iron bars (grilles).

## Openings

`Clear` gives width × height in metres, one fixed size per asset (04, question 16). `Frame` is on the sides and top of doors and arches, which have no bottom frame, and on all four sides of the rest. How each stands in its wall is in the second table. `OpeningClearance` (front / back) is in metres. Checked against F9's margins (feedback F10, 2026-12-20):

- **Height:** every opening fits its rect. A 1 × 3 doorway between a `slab.floor` and a `slab.roof` keeps 3 − 0.14 − 0.15 = 2.71 m for clear height plus frame (the tallest door needs 2.2 m); a 1 × 2 window in rows 1–2 keeps 1.85 m under the ceiling slab (it needs at most 1.56 m).
  - **Low doors** *(2026-12-27, issue A42)* are only for walls 1 or 2 cells high. Between floor and ceiling, 1.71 m are left in a room 2 cells high, and the map check wants at least 1.7 m for a door one walks through (`CnfValidMapOpt.MinWalkHeight`). So the 1 × 2 door is 1.7 m clear and has frame boards only at the sides. In a room 1 cell high 0.71 m are left, and the crawl door needs 0.65 m with its frame.
- **Width:** a perpendicular wall at a rect's side takes half its thickness. Walls on both sides of the opening count. *(Reworked 2026-12-26: doors were 0.86–1.0 m wide and mostly didn't fit beside a wall.)*
  - **Doors 1 cell wide are 0.84 m with their frame:** 0.74 m clear and a frame of 0.05 m. The narrow window is 0.84 m too. Where they fit in a 1 m cell:

    | Walls beside the opening | Free (m) | 0.84 fits |
    |---|---|---|
    | none | 1.00 | yes |
    | one partition | 0.94 | yes |
    | one party wall | 0.90 | yes |
    | two partitions | 0.88 | yes |
    | one outer wall | 0.85 | yes |
    | partition and party wall | 0.84 | yes |
    | two party walls | 0.80 | no |
    | partition and outer wall | 0.79 | no |
    | party wall and outer wall | 0.75 | no |
    | two outer walls | 0.70 | no |

    The last four occur only at the end of a room or corridor 1 cell wide. The layout avoids a door there; otherwise the wall gets a hole, counted as a fallback (`UNDERTAKING_05.md`, Cutting openings).
  - Real entrance doors are wider, about 0.8–0.9 m clear. A wider twin can be added later as catalog data alone, used where there is room.
  - **Openings centred in more cells than they need** fit between any two walls: the large window (1.7 m in 2 cells, where at least 1.7 m are free), the high window (1.32 m) and the elevator doors (1.6 m).
  - `home.arch.1x3` (0.9 m) fits beside a partition or party wall; the two wider arches fit even between two party walls (1.8 m in 2 m, 2.7 m in 3 m);
  - `home.vent.grille` (0.56 m) fits anywhere. It was 0.4 × 0.4 until 2026-12-26, but something that is crawled through must be at least 0.5 m wide and high (`CnfValidMapOpt.MinCrawlSize`), which the map check enforces.

  `OpeningCutter` places openings by fit (see `UNDERTAKING_05.md`, Framework), and tests check these statements.
- **Windows have no clearance:** the rule that bodies stay off openings is enough, so a kettle or a goal may stand on a counter below one.

| Key | Kind | Rect | Clear | Frame | Clearance | Notes |
|---|---|---|---|---|---|---|
| `home.door.interior` | Doorway | 1 × 3 | 0.74 × 2.0 | 0.05 | 0.9 / 0.9 | default for `InteriorWall`; mirror twin |
| `home.door.bathroom` | Doorway | 1 × 3 | 0.74 × 2.0 | 0.05 | 0.9 / 0.9 | vent grille, lock knob |
| `home.door.low` | Doorway | 1 × 2 | 0.74 × 1.7 | 0.05 at the sides, 0 on top | 0.9 / 0.9 | `t.door.low`; walls 2 cells high only |
| `home.door.crawl` | Doorway | 1 × 1 | 0.6 × 0.6 | 0.05 | 0.6 / 0.6 | `t.door.low`; walls 1 cell high only |
| `home.door.entrance` | Doorway | 1 × 3 | 0.74 × 2.05 | 0.05 | 0.9 / 0.9 | default for `ExteriorWall` and flat doors; peephole (the number plate is dressing); tags `g.lock.key` |
| `home.door.front.block` | Doorway | 2 × 3 | 1.4 × 2.1 | 0.1 | 1.2 / 1.2 | glazed double door of a block |
| `home.door.double` | Doorway | 2 × 3 | 1.4 × 2.1 | 0.1 | 1.2 / 1.2 | mansion, living to dining |
| `home.door.glazed` | Doorway | 1 × 3 | 0.74 × 2.1 | 0.05 | 0.9 / 0.6 | balcony doors |
| `home.door.garage` | Doorway | 3 × 3 | 2.4 × 2.1 | 0.1 | 1.0 / 1.0 | sectional door |
| `home.door.cage` | Doorway | 1 × 3 | 0.78 × 1.9 | 0.03 | 0.9 / 0.9 | mesh door with a padlock, in `wall.mesh`; `g.lock.key` |
| `home.door.gate` | Doorway | 1 × 3 | 0.78 × 2.0 | 0.03 | 0.9 / 0.9 | gate in a grille of `wall.bars`, at the foot of a flight |
| `home.door.elevator` | Doorway | 2 × 3 | 1.4 × 2.0 | 0.1 | 0.9 / 0 | closed elevator door; nobody can pass it |
| `home.door.boarded` | Doorway | 1 × 3 | 0.74 × 2.0 | 0.05 | 0.9 / 0.9 | `g.lock.crowbar` |
| `home.door.keypad` | Doorway | 1 × 3 | 0.74 × 2.0 | 0.05 | 0.9 / 0.9 | `g.lock.code` |
| `home.door.electric` | Doorway | 1 × 3 | 0.74 × 2.0 | 0.05 | 0.9 / 0.9 | `g.lock.fuse` (dead without power) |
| `home.door.chained` | Doorway | 1 × 3 | 0.74 × 2.0 | 0.05 | 0.9 / 0.9 | `g.lock.multi`: chains and padlocks |
| `home.door.bolted` | Doorway | 1 × 3 | 0.74 × 2.0 | 0.05 | 0.9 / 0.9 | `g.oneway`: bolt on one side, no handle on the other; only for one-way edges that aren't secret |
| `home.arch.1x3` | Arch | 1 × 3 | 0.8 × 2.1 | 0.05 | 0.6 / 0.6 | halls |
| `home.arch.2x3` | Arch | 2 × 3 | 1.7 × 2.2 | 0.05 | 0.6 / 0.6 | living to dining, halls |
| `home.arch.3x3` | Arch | 3 × 3 | 2.6 × 2.3 | 0.05 | 0.6 / 0.6 | living to dining |
| `home.window.1x2` | Window | 1 × 2, or 2 × 2 in a 2-cell bay | 0.7 × 1.4 | 0.07 | 0 / 0 | narrow window; default for `ExteriorWall`; joinable (parts) |
| `home.window.2x2` | Window | 2 × 2 or 3 × 2, by its bay | 1.5 × 1.4 | 0.1 | 0 / 0 | large window: living rooms |
| `home.window.high` | Window | 2 × 1 or 3 × 1, by its bay | 1.2 × 0.35 | 0.06 | 0 / 0 | bathrooms; right under the ceiling *(2026-12-27)* |
| `home.window.small` | Window | 1 × 1, or 2 × 1 in a 2-cell bay | 0.6 × 0.6 | 0.08 | 0 / 0 | where no larger window fits; until 2026-12-27 also in bathrooms |
| `home.window.stair` | Window | 2 × 2 | 0.7 × 1.2 | 0.08 | 0 / 0 | stairwell, at the half landing, across the line between two storeys |
| `home.hatch.attic` | Hatch | 1 × 1 | 0.7 × 0.7 | 0.05 | 0.6 / 0.6 | in `slab.floor`, with a pull-down ladder |
| `home.hatch.floor` | Hatch | 1 × 1 | 0.7 × 0.7 | 0.03 | 0.6 / 0.6 | plain trapdoor, not secret: ladders and drops |
| `home.secret.hatch` | Hatch | 1 × 1 | 0.7 × 0.7 | 0.03 | 0.6 / 0.6 | `g.secret`; under a rug; secret default for `FloorSlab`; used only from above |
| `home.elevator.forced` | Hole | 2 × 3 | 1.4 × 2.0 | 0.1 | 0.9 / 0 | an empty elevator shaft's landing door, jammed half open; no clearance on the shaft side |
| `home.vent.grille` | Vent | 1 × 1 | 0.5 × 0.5 | 0.03 | 0.3 / 0.3 | internal kitchens, instead of a window; nobody can pass it |
| `home.secret.bookcase` | Doorway | 1 × 3 | 0.74 × 2.0 | 0.05 | 0.9 / 0.9 | `g.secret`; default secret door for `InteriorWall` |
| `home.secret.wardrobe` | Doorway | 1 × 3 | 0.74 × 1.9 | 0.05 | 0.9 / 0.9 | `g.secret`; through the back of a wardrobe |
| `home.secret.panel` | Doorway | 1 × 3 | 0.8 × 2.0 | 0 | 0.9 / 0.9 | `g.secret`; flush with the wall |
| `home.secret.panel.low` | Doorway | 1 × 2 | 0.8 × 1.7 | 0 | 0.9 / 0.9 | `g.secret`, `t.door.low`; the same for walls 2 cells high |
| `home.secret.panel.crawl` | Doorway | 1 × 1 | 0.6 × 0.6 | 0 | 0.6 / 0.6 | `g.secret`, `t.door.low`; the same for walls 1 cell high |

**Standing in the wall** *(added 2026-12-26 for 04's question 21; first values, to be tuned with the models)*. An opening is its own model plus components. Nothing may be deeper than the wall's thickness plus twice the `Protrusion` (`FrameProtrusion`), so the thinnest wall counts. "Picked by": *default* means the theme's default for the kind and role; otherwise a builder asks for it by tag (`UNDERTAKING_05.md`, Cutting openings).

| Key | Own model: `Place`, `Depth` | Protrusion | Components | Thinnest wall | Twin | Picked by |
|---|---|---|---|---|---|---|
| `home.door.interior` | Front, 0.02 | 0.02 | back face, lining, leaf 0.04 | 0.12 | yes | default, `InteriorWall` |
| `home.door.bathroom` | Front, 0.02 | 0.02 | back face, lining, leaf 0.04 | 0.12 | yes | zones `bathroom` and `toilet` as their default (rank 2, so they win), otherwise the builder |
| `home.door.low`, `home.door.crawl` | Front, 0.02 | 0.02 | back face, lining, leaf 0.04 | 0.12 | yes | `OpeningCutter`, by the height of the wall |
| `home.door.entrance` | Front, 0.02 | 0.02 | back face, lining, leaf 0.05 | 0.2 | yes | default, `ExteriorWall`; the builder for a flat's entrance |
| `home.door.front.block` | Middle, 0.08 | 0.02 | two leaves 0.05 | 0.3 | no | builder: a block's front door |
| `home.door.double` | Front, 0.02 | 0.02 | back face, lining, two leaves 0.04 | 0.12 | no | builder: salon, dining |
| `home.door.glazed` | Middle, 0.08 | 0.02 | leaf 0.05 | 0.3 | yes | builder: balcony doors |
| `home.door.garage` | Middle, 0.08 | 0.02 | sectional leaf 0.05 | 0.3 | no | builder: garage |
| `home.door.cage` | Middle, 0.05 | 0.01 | leaf 0.03 | 0.05 | yes | builder: cellar cages |
| `home.door.gate` | Middle, 0.05 | 0.01 | leaf 0.03 | 0.05 | yes | builder: a gate at the foot of a flight |
| `home.door.elevator` | Front, 0.02 | 0.02 | back face, lining, two leaves 0.03 | 0.2 | no | builder: storeys that a shaft doesn't serve |
| `home.door.boarded`, `.keypad`, `.electric`, `.chained` | Front, 0.02 | 0.02 | back face, lining, leaf of its own 0.04 | 0.12 | yes | nobody yet (lock families) |
| `home.door.bolted` | Front, 0.02 | 0.02 | back face, lining, leaf of its own 0.04 | 0.12 | yes | builder: one-way edges that aren't secret |
| `home.arch.*` | Front, 0.02 | 0.02 | back face, lining | 0.12 | no | builder: by the width of the slot |
| `home.window.1x2` | Middle, 0.07 | 0.02 | casement 0.055, handle, sill (Through) | 0.3 | no | default, `ExteriorWall` |
| `home.window.1x2.left`, `.middle`, `.right` | Middle, 0.07 | 0.02 | sill (Through); the pane is fixed | 0.3 | no | joined rows |
| `home.window.2x2` | Middle, 0.07 | 0.02 | two casements 0.055, two handles, sill (Through) | 0.3 | no | builder: living rooms |
| `home.window.high`, `home.window.small` | Middle, 0.07 | 0.02 | casement 0.055 that tilts, handle | 0.3 | no | builder: bathrooms; where nothing larger fits |
| `home.window.stair` | Middle, 0.07 | 0.02 | – | 0.3 | no | builder: landings |
| `home.hatch.attic` | Front, 0.02 | 0.02 | back face, lining, leaf 0.03 | 0.25 | no | default, `FloorSlab` |
| `home.hatch.floor` | Front, 0.02 | 0.02 | back face, lining, leaf 0.04 | 0.25 | no | builder: ladders and drops between storeys |
| `home.secret.hatch` | Front, 0.04: the floor and rug on the leaf | 0 | back face, lining, leaf 0.04 | 0.25 | no | secret default, `FloorSlab` |
| `home.elevator.forced` | Front, 0.02 | 0.02 | back face, lining, two leaves 0.03, not moving | 0.2 | no | builder: an empty shaft; a `Hole` has no default |
| `home.vent.grille` | Front, 0.02 | 0.01 | back face, lining | 0.12 | no | builder: vents |
| `home.secret.bookcase` | Front, 0.02 | 0.2 | back face with a visible leaf, lining, leaf 0.3: the bookcase itself | 0.12 | yes | secret default, `InteriorWall` |
| `home.secret.wardrobe` | Front, 0.55: the wardrobe | 0.45 | back face, lining, leaf 0.04: its back panel | 0.12 | no | builder: bedrooms |
| `home.secret.panel`, `.low`, `.crawl` | Front, 0.02 | 0 | back face, lining, leaf 0.04 | 0.12 | yes | builder: where no furniture suits |

- **Components** are `OpeningPart` assets of their own, named after their opening: `.back` (`Back`, as large as the front, 0.02 deep), `.lining` (`Through`, closing both sides and the top, and for hatches and vents all four edges), `.leaf` (with an `Anchor` and a `Hinge`, `Moves`), `.casement` and `.sill`. A sill can't stretch along the wall, so each width is an asset: 0.84, 1.0 (middle of a joined row) and 1.7 m.
- **Handles** *(changed in P1.2)*: `.handle`, a component with the same anchor and hinge as the leaf, `Moves`. In the leaf's model it would make the leaf's box 0.15 m deep, and previews draw that box. Its plates on both faces of the leaf belong to it *(2026-12-29)*: with a keyhole on doors between rooms, with a knob and a slotted disc on bathroom doors.
- **Leaves with frosted glass** *(2026-12-29)*: `.leaf.glass` is an alternative of `.leaf` with weight 0.5, so about 1 door in 3 has it; every door draws for itself. Between rooms it has a large pane above a panel, in bathroom doors a small window of 30 × 40 cm at eye level, and the grille stays. Same box, hinge and colours as the leaf without glass, so everything else about the door is the same.
- **Casements** *(2026-12-28)*: what opens of a window is a `.casement` (tag `t.window.leaf`), hinged like a leaf; `.casement.left` and `.right` for two. Its box is 1.5 cm larger than its share of the clear area on every side and 5.5 cm deep: the inner 2 cm are a lip that lies on the inner face of the frame *(changed 2026-12-29)*. The hinge is at the lip's inner edge, `Offset` (∓0.015, −0.055, −0.015), so it opens without cutting into the frame: by 110° about Z, or by 30° about X where it tilts about its lower edge. It takes its look from the window's by number, so both have equally many variants. The windows of a joined row don't open.
- **Glass** *(2026-12-29)*: the material slot `glass` is on whatever holds the pane: the casement, or the window itself where the pane is fixed. It is part of the model. How transparent it is stands in the `params` of its material (`opacity`), which the library passes on without reading them. Bathroom windows and leaves of inner doors have frosted glass (`shared.mat.glass.frosted`), all other windows have clear one.
- **Handles of windows** aren't tagged as those of doors: they are only on the inside.
- **Sills follow the thickness of the wall** *(2026-12-28)*: `Through` with `stretch: "Y"`, box Y −0.54 to 0 in a wall 1 m thick. So a sill starts inside the frame and ends 1 to 2.5 cm in front of the wall's inner surface, whatever the wall. It closes no side of the reveal.
- **Sides:** a model's front faces +Y, so to somebody looking at the front, −X is on the right. A leaf with its hinge at X = 0 has it on the right as seen from the front, and `.left` of a joined row, at −X, is on the left only as seen from the room.
- **Sharing:** back face and lining are shared by openings with equal `Clear` and `Frame`, so all doors of 0.74 × 2.0 with a 0.05 frame use those of `home.door.interior`. The lining is a model too (`doors/home/lining`), stretched to the thickness of the wall.
- **Hinges of doors** *(2026-12-29)*: level with the front of the frame, `Offset` (0, 0.02, 0), as real ones are; at the wall's surface the leaf would cut into the frame. They open by 90° about Z, twins by −90°. There is often a wall right beside a door, so not further.
- **Two leaves** need two parts, `.leaf.left` (anchor 0, 0) and `.leaf.right` (anchor 1, 0), because the pivot of a leaf is at its hinge.
- **Twins** (`Mirror`) are named with `.mirrored` and have a leaf of their own with its anchor at (1, 0). Openings that look the same mirrored need none.
- **Middle** without a lining shows the wall in the reveal, as deep outer walls do.
- **Joined windows** (`Parts` of `home.window.1x2`): no frame where they meet. `.left` and `.right` are 0.77 × 1.4 clear with one side frame, `.middle` is 1.0 × 1.4 without side frames. The end parts touch the joint, so they are 0.84 m wide with their frame, and an end fits beside a wall exactly where the single window does.
- **What moves** must be a component, since the opening's own model never does. So the bookcase is a leaf that swings, and the wardrobe stays while its back panel opens.
- **Secret openings from behind** *(2026-12-26)*: the disguise is only on the front. From the other side they look like an ordinary door or hatch, with a normal frame and a visible leaf, so nobody is trapped in a room without a visible way out. They never stand in a see-through wall.
- **Secret furniture** stands out of the wall by its protrusion, and since that counts for both sides, bodies on the back side keep that distance too.

## Dressing

Asset kind `Dressing` (`UNDERTAKING_05.md`, Opening dressing). The builder that cuts an opening sets one per side; "usual side" is where builders put it. Every dressing needs its box: how far it reaches out of the wall is stored on the opening and keeps furniture away (05, Opening dressing, Depth).

| Key | Dresses | Usual side | Fit | Notes |
|---|---|---|---|---|
| `home.dress.curtains` | Window, balcony door | back | stretched | open curtains; variants: colours, net curtains, torn (degenerated) |
| `home.dress.curtains.drawn` | Window | back | stretched | `g.sealed`; drawn shut |
| `home.dress.blinds` | Window | back | stretched | venetian blinds: kitchens, studies |
| `home.dress.rollerblind` | Window | back | stretched | fabric roller blind |
| `home.dress.shutter` | Window | front | stretched | external roller shutter, open, box above the window (`soviet`, `modern`) |
| `home.dress.shutter.closed` | Window | front | stretched | `g.sealed`; lowered |
| `home.dress.plate.number` | Doorway | front | at its pivot | flat number plate; the digits come later |
| `home.dress.wreath` | Doorway | front | at its pivot | seasonal |
| `home.dress.tape` | Doorway | either | stretched | police or warning tape across the doorway (degenerated) |

## Features

Assets of kind `Feature` (feedback F5); sizes from `UNDERTAKING_05.md`, Features. The default comes from the theme, by shape or kind; the others are named by the builder through `LilFeature.Asset` *(2026-12-26)*. Stairs stretch along X and Z and ladders along Z, because walls and floors of different thickness change the space they fill.

| Key | Kind, shape | Box | Picked by | Notes |
|---|---|---|---|---|
| `home.stairs.straight.1` | Stairs, Straight | 1 × 5 × 4 | default | houses; open risers (modern) or closed (old) |
| `home.stairs.straight.2` | Stairs, Straight | 2 × 5 × 4 | builder, by width | as above |
| `home.stairs.grand` | Stairs, Straight | 3 × 7 × 5 | `core.hall` | mansion grand hall, up the 4 m ground storey to the gallery; stretches to 4 wide |
| `home.stairs.uturn.3` | Stairs, UTurn | 2 × 4 × 3 | default | block stairwells, service stairs; terrazzo, metal railing |
| `home.stairs.uturn.4` | Stairs, UTurn | 2 × 5 × 4 | `core.stairs`, by storey height | as above, through a 4 m storey |
| `home.stairs.uturn.3.long` | Stairs, UTurn | 2 × 5 × 3 | `core.stairs`, in a stairwell with a 4 m storey | as `.3`, with a deeper half landing, so all flights have the same length |
| `home.stairs.uturn.*.bars` | Stairs, UTurn | as each of the three | `core.stairs`, beside a grille | the gap between the two flights closed by bars up to the ceiling, so nobody climbs around the gate |
| `home.stairs.spiral` | Stairs, Spiral | 2 × 2 × 3 | default | small houses, towers |
| `home.ladder.attic` | Ladder | 1 × 1 × 3 | default | pull-down, under the attic hatch |
| `home.ladder.metal` | Ladder | 1 × 1 × n | the building | an empty elevator shaft's maintenance ladder |
| `home.stairs.bridge` | Stairs, Straight | 2 × 2, rising 1 m | `level`, by kind and box | short stairs in a skybridge between floors that differ by 1 m, 6 risers |
| `home.ramp.bridge` | Ramp | 2 × 6, rising 1 m | `level`, by kind and box | as above, in a bridge long enough for it |

## Entities

### Hall, corridors

| Key | Size (m) | Marks | Notes |
|---|---|---|---|
| `home.hall.coatrack` | 0.5 × 0.4 × 1.8 | | standing, or a hook rail (M: Wall) |
| `home.hall.shoecabinet` | 0.8 × 0.35 × 0.9 | S | |
| `home.hall.mirror` | 0.6 × 0.03 × 1.0 | M: Wall | |
| `home.hall.bench` | 1.0 × 0.4 × 0.45 | S | house |
| `home.hall.umbrellastand` | 0.25 × 0.25 × 0.6 | | |
| `home.hall.intercom` | 0.1 × 0.05 × 0.2 | M: Wall | flats |
| `home.service.fusebox` | 0.4 × 0.1 × 0.5 | M: Wall | decor in halls and corridors; with a fuse missing it marks where the `fuse` family's solution belongs (the fuse itself is a tabletop item) |
| `home.decor.runner` | 1 × 3 × 0 | Surface | corridor rug |

### Living room

| Key | Size (m) | Marks | Notes |
|---|---|---|---|
| `home.living.sofa.2` / `.3` / `.corner` | 1.6–2.6 × 0.9 × 0.85 | C, S (seat) | clearance in front |
| `home.living.armchair` | 0.8 × 0.8 × 0.9 | | |
| `home.living.coffeetable` | 1.0 × 0.6 × 0.45 | S | |
| `home.living.tvstand` | 1.2 × 0.4 × 0.5 | S | |
| `home.living.tv.crt` / `.flat` | 0.6 × 0.45 × 0.5 / 1.1 × 0.1 × 0.65 | tabletop | `old`/`soviet` vs `modern`; flat also wall-mounted (M: Wall) |
| `home.living.wallunit` | 3.0 × 0.5 × 2.2 | C, S (shelves) | soviet wall unit (meblościanka) |
| `home.living.bookshelf` | 0.8 × 0.3 × 2.0 | C, S | |
| `home.living.displaycabinet` | 1.0 × 0.45 × 1.9 | C, S | |
| `home.living.fireplace` | 1.5 × 0.5 × 1.2 | S (mantel) | house, mansion; carries a light |
| `home.living.piano` | 1.5 × 0.6 × 1.3 | C, S | mansion, old |
| `home.decor.rug.*` | 2 × 3 × 0 | Surface | |
| `home.lamp.floor` | 0.4 × 0.4 × 1.7 | | |

### Kitchen

| Key | Size (m) | Marks | Notes |
|---|---|---|---|
| `home.kitchen.base` / `.base.corner` | 0.6 × 0.6 × 0.9 | C, S | counter run; units stand side by side, 0.6 m apart, not one per cell |
| `home.kitchen.sink` | 0.6 × 0.6 × 0.9 | C, S | prefers a window above |
| `home.kitchen.stove` | 0.6 × 0.6 × 0.9 | C, S | not at a run's end against a wall |
| `home.kitchen.fridge` | 0.6 × 0.65 × 1.8 | C | at a run's end |
| `home.kitchen.dishwasher` | 0.6 × 0.6 × 0.85 | C, S | |
| `home.kitchen.wallunit` | 0.6 × 0.35 × 0.7 | M: Wall, S (inside, later) | above base units |
| `home.kitchen.hood` | 0.6 × 0.5 × 0.4 | M: Wall | above the stove |
| `home.kitchen.kitchenette` | 1.2–1.8 × 0.6 × 0.9 | C, S | one piece: sink, two rings, fridge under; for bedsits, which have no kitchenette of their own |
| `home.kitchen.table` + `home.kitchen.chair` | 0.9 × 0.7 × 0.75 / 0.45 × 0.5 × 0.9 | S / – | `DiningSet` |
| `home.kitchen.bin` | 0.35 × 0.35 × 0.6 | | |
| tabletop: kettle, toaster, microwave, bread box, plates, cups, pots, fruit bowl | small | tabletop | `Clutter` |

### Dining room

Table (1.6–2.4 × 0.9–1.0), chairs, sideboard (S), display cabinet (S, C), chandelier (M: Ceiling, light).

### Bedroom

| Key | Size (m) | Marks | Notes |
|---|---|---|---|
| `home.bed.single` / `.double` / `.king` / `.iron` / `.crib` | 0.9 × 2.0 – 1.8 × 2.1 | C (sides) | head against a wall |
| `home.bedroom.nightstand` | 0.45 × 0.4 × 0.55 | S | lamp and alarm clock on top |
| `home.bedroom.wardrobe` | 1.0 × 0.6 × 2.0 | C | doors swing out |
| `home.bedroom.dresser` | 1.0 × 0.45 × 0.85 | C, S | mirror above (M: Wall) |
| `home.bedroom.dressingtable` | 1.0 × 0.45 × 0.75 | S | master |
| `home.child.desk` / `.toybox` / `.shelf` | | S | `child` |
| `home.decor.poster.*` | | M: Wall | `child`, teenage |

### Study, library

Desk (S, C), office chair, bookshelves (S, C), filing cabinet (S), reading chair, globe (mansion), desk lamp (tabletop), typewriter or computer (tabletop, by era).

### Bathroom, WC

*(Built in P2.1, 2026-12-27, apart from the rows marked with a later step.)* Toilets with a visible cistern have the tag `t.cistern`, which `era = modern` excludes: only old and soviet homes have them *(2026-12-27, user)*. The same goes for the freestanding bathtub with its tag `t.tub.freestanding` *(2026-12-30, user)*, and for the iron sink with `t.sink.iron` *(2027-01-01, user)*. Bidets (`t.bidet`) are only in rich homes: `wealth = poor` and `middle` exclude them *(2027-01-01, user)*. Included only in the zones `bathroom` and `toilet`; the washing machine also in `kitchen`, `utility` and `laundry`.

| Key | Size (m) | Marks | Notes |
|---|---|---|---|
| `home.bath.toilet` | 0.4 × 0.7 × 0.8 | C | against a wall; clearance in front; `t.cistern`; keeps the space of a sitting person clear *(2026-12-27)*; its lid opens *(2026-12-31, user)* |
| `home.bath.toilet.highcistern` | 0.4 × 0.7 × 1.9 | C | `old`, `t.cistern`; its lid opens |
| `home.bath.toilet.highcistern.back` | 0.4 × 0.7 × 1.9 | C | the version with a wall behind it, on which the cistern hangs; the other one has two posts for it *(2026-12-31, user)* |
| `home.bath.toilet.enclosed` | 0.4 × 0.7 × 1.2 | C, S | `modern`; the cistern is hidden in a box 0.15 m deep, covered also on top, where things can stand, with the finish of the wall it touches, or blue mosaic where it stands free *(2027-01-01, user)*; space for a person as above *(2026-12-27)*; its lid opens |
| `home.bath.toilet.lid`, `.lid.wood` | 0.37 × 0.47 × 0.03 | - | the lids, `EntityPart`: moving parts that turn about X at the hinges; plastic for `toilet` and `.enclosed`, wood for the high cistern *(2026-12-31, user)* |
| `home.bath.sink` | 0.6 × 0.45 × 0.97, rim at 0.85 | C, S | on a pedestal; things can stand on the flat places beside the basin; the height of every sink and bidet includes its taps *(2027-01-01)*; mirror above (M: Wall); keeps 0.4 m in front clear for a person, 1 to 1.8 m high, as all sinks *(2026-12-27)* |
| `home.bath.sink.cabinet` | 0.6 × 0.45 × 0.97, rim at 0.85 | C, S | `modern`; a rectangular basin on a white cabinet, whose doors open *(2027-01-01, user)* |
| `home.bath.sink.cabinet.back` | 0.6 × 0.45 × 0.97, rim at 0.85 | C, S | the version with a wall behind it: the cabinet has no back, and its drain goes into the wall instead of the floor *(2027-01-01, user)* |
| `home.bath.sink.cabinet.door.left`, `.door.right` | 0.295 × 0.04 × 0.73 | - | its doors, `EntityPart`: moving parts that turn 85° about Z, so that a wall beside the sink isn't in the way *(2027-01-01, user)* |
| `home.bath.sink.iron` | 0.6 × 0.45 × 0.95, rim at 0.85 | C, S | `old` and `soviet`, `t.sink.iron`, where it is the most likely one; heavy ceramic with a raised edge at the back, on a frame of cast iron *(2027-01-01, user)* |
| `home.bath.sink.iron.back` | 0.6 × 0.45 × 0.95, rim at 0.85 | C, S | the version with a wall behind it, into which its drain goes instead of the floor *(2027-01-01, user)* |
| `home.bath.handbasin` | 0.36 × 0.3 × 0.9, rim at 0.8 | C | one tap with cold water; WC; so narrow because toilet and basin must fit side by side into 0.79 m |
| `home.bath.tub` | 0.75 × 1.7 × 0.55 | C | 0.35 m above kept clear; needs 2 cells of length; its rim is too narrow for a surface |
| `home.bath.tub.back`, `.back.left`, `.back.right`, `.back.left.right` | 0.75 × 1.7 × 0.55 | C | the versions with a wall behind the tub and at its ends (left is -X, where the tap is), without an apron there; the one without walls has one on all four sides *(2026-12-31, user)* |
| `home.bath.tub.freestanding` | 0.8 × 1.7 × 0.6 | C | `old`, `t.tub.freestanding`; cast iron on four feet, without an apron; space above as for the other tub; for homes *(2026-12-30, user)* and later the mansion (P10.1) |
| `home.bath.shower.tray` + `.screen` / `.curtain` | 0.8 × 0.8 | C, S | `ShowerSet`; the tray holds the screen or curtain, and has four narrow surfaces on its rim for small things, of which those at walls stay free; `ShowerThings` stands shower gel or soap, and shampoo, there *(2027-01-02, user)*; `.screen` has glass on all sides and the rail of `.curtain` goes all around, so both fit anywhere *(2026-12-30, user)* |
| `home.bath.shower.screen.back`, `.left`, `.right` and their combinations, the same of `.curtain` | 0.8 × 0.8 | C | the versions for a tray with walls there (left is -X), open at those sides; `ShowerSet` draws a screen or a curtain, and it gets the version for the walls that it really touches *(2026-12-30, user)*. `versionOf` and `needsWalls` say so *(2026-12-31; before, tags did)*. They collide by their glass or cloth and the shower head (`mapCollisions`); clear boxes inside keep other things out of the shower, except for 25 cm over the rim at walls *(2027-01-02, user)* |
| `home.bath.shower.cabin` | 0.9 × 0.9 × 2.0 | C | modern; closed all around, so it fits anywhere. Two small shelves for bottles in the corners at the back, 1.15 m high, as compartments of 26 cm, so that no point of interest gets there; `ShowerThings` stands shower gel and shampoo on them *(2027-01-02, user)* |
| `home.bath.shower.cabin.back`, `.left`, `.right` and their combinations | 0.9 × 0.9 × 2.0 | C | the versions for a cabin with walls there, with opaque panes instead of clear ones *(2027-01-02, user)*. At a side whose wall has a door or a window, the pane stays clear |
| `home.bath.washingmachine` | 0.6 × 0.6 × 0.85 | C, S | in the room with `m.washing` |
| `home.bath.towelrail` | 0.5 × 0.1 × 0.8 | M: Wall, Surface | doubles as a radiator |
| `home.bath.radiator` | 0.45 × 0.08 × 1.5 | M: Wall, Surface | `t.radiator.bath`, modern; sometimes, mostly instead of the towel rail; 0.3 m from the wall kept clear, so nothing stands right before it *(2026-12-27)* |
| `home.bath.mirror` | 0.4 × 0.01 × 0.6 | M: Wall, Surface | over a sink; 0.3 m from the wall kept clear, so nothing hangs over it |
| `home.bath.mirror.narrow` | 0.3 × 0.01 × 0.5 | M: Wall, Surface | where the other one doesn't fit; kept clear as above |
| `home.bath.mirror.large` | 1.8 × 0.04 × 1.8 | M: Wall, Surface | `t.mirror.large`, `c.luxury`; on a free wall, never over a sink *(2026-12-27)* |
| `home.bath.wallcabinet` | 0.4 × 0.15 × 0.5 | M: Wall | |
| `home.bath.wallshelf` | 0.5 × 0.18 × 0.2 | M: Wall | |
| `home.bath.wallshelf.narrow` | 0.4 × 0.18 × 0.2 | M: Wall | also fits over a toilet next to the mirror of a hand basin *(2026-12-27)* |
| `home.bath.paperholder` | 0.14 × 0.12 × 0.08 | M: Wall, Surface | near the toilet; holds a `t.paperroll.hung`: a half-used roll with a chance of 0.83 (`RoomTuning.PaperOnHolderChance`), an empty tube with one of 0.02 (`PaperTubeChance`), otherwise nothing *(2027-01-01, user)* |
| `home.bath.paperroll.hung` | 0.1 × 0.1 × 0.11 | Body, only held | `t.paperroll.hung`, `t.paperroll.used`: a half-used roll on the bar of a paper holder; its pivot is the middle of its tube *(2027-01-01, user)* |
| `home.bath.paperroll.tube` | 0.1 × 0.04 × 0.04 | Body, only held | `t.paperroll.hung`, `t.paperroll.tube`: the bare cardboard tube of a used up roll; its pivot is as above *(2027-01-01, user)* |
| `home.bath.paperroll` | 0.11 × 0.11 × 0.1 | Body, rests on its bottom | `t.paperroll`: a full roll that stands on the box of the modern toilet, with a chance of 0.5 (`RoomTuning.PaperRollChance`), but not under a cabinet or shelf, where it is too high *(2027-01-01, user)* |
| `home.bath.laundrybasket` | 0.4 × 0.3 × 0.55 | | 0.35 m above kept clear, to open the lid |
| `home.bath.mat`, `.mat.round` | 0.7 × 0.44, 0.5 × 0.5 × 0.01 | Surface | `t.mat.bath`: in front of a bath or shower *(2026-12-27)* |
| `home.bath.mat.toilet`, `.mat.toilet.narrow` | 0.5 × 0.5, 0.4 × 0.5 × 0.01 | Surface | `t.mat.toilet`, `t.mat.toilet.cutout`: around the foot of a toilet; its pivot lies under the toilet's front edge *(2026-12-27)*. The same at a bidet, here and below *(2027-01-01, user)* |
| `home.bath.mat.toilet.whole`, `.whole.narrow` | 0.5 × 0.5, 0.4 × 0.5 × 0.01 | Surface | `t.mat.toilet`, `t.mat.toilet.whole`: without a cutout, at toilets with the tag `t.toilet.hung`, which have no foot; its pivot as above *(2027-01-01, user)*. All mats have the material `home.mat.terry`, whose color comes from the color set `bathmat`, one per room |
| `home.bath.bidet` | 0.36 × 0.6 × 0.5 | C | `t.bidet`; on a foot, at a toilet that has one; rich homes only, in bathrooms larger than usual (`RoomTuning.BidetChance`, up to 0.6), at most one per room, beside the toilet when there is room *(2027-01-01, user)* |
| `home.bath.bidet.hung` | 0.4 × 0.7 × 0.6 | C, S | `modern`, `t.bidet.hung`; the same at a toilet with the tag `t.toilet.hung`: on a box like that of this toilet, but lower, with the finish of the wall behind it *(2027-01-01, user)* |
| `home.bath.soap` | 0.05 × 0.08 × 0.02 | Body, rests on its bottom | `t.soap`, `t.small`: a bar that lies on a sink *(2027-01-02, user)* |
| `home.bath.soap.bottle` | 0.06 × 0.06 × 0.17 | Body, rests on its bottom | `t.soap`, `t.small`, `c.modern`: liquid soap with a pump, on sinks of modern homes, where three of four soaps are bottles. Both kinds take their color from the color set `soap`, each thing its own; the bottle has a label of the texture set `label.soap` *(2027-01-02, user)* |
| `home.bath.cup` | 0.07 × 0.07 × 0.1 | Body, rests on its bottom | `t.cup`, `t.small`: an empty cup on the sink of a bathroom; its color comes from the color set `cup` *(2027-01-02, user)* |
| `home.bath.detergent` | 0.11 × 0.07 × 0.26 | Body, rests on its bottom | `t.detergent`, `t.small`: only in the cabinet of `home.bath.sink.cabinet`. Color set `detergent` and texture set `label.detergent`, each thing its own *(2027-01-02, user)* |
| `home.bath.shavingfoam` | 0.05 × 0.05 × 0.17 | Body, rests on its bottom | `t.shavingfoam`, `t.small`, `c.modern`: a can on the sink of a modern bathroom. Color set `shavingfoam` and texture set `print.shavingfoam`, each thing its own. Printed all around instead of having a label: the picture lies over the color, which is seen where it is transparent (`printed` in the material, only read by the editor's asset tool) *(2027-01-02, user)* |
| `home.bath.showergel` | 0.08 × 0.04 × 0.21 | Body, rests on its bottom | `t.showergel`, `t.small`, `c.modern`: on the rim of shower trays and the shelves of cabins in modern homes; others have soap there. Color set `showergel` and texture set `label.showergel` in an image for bathrooms, each thing its own *(2027-01-02, user)* |
| `home.bath.shampoo` | 0.07 × 0.05 × 0.23 | Body, rests on its bottom | `t.shampoo`, `t.small`, `c.modern`: beside the gel on the rim of shower trays and the shelves of cabins. Color set `shampoo` and texture set `label.shampoo` in the image for bathrooms, each thing its own *(2027-01-02, user)* |
| tabletop: toothbrushes, other bottles, towels | small | tabletop | P2.3 |

### Storage, utility, boiler, cellar, garage, attic

- Shelving units (S), 0.8 m and 0.6 m wide (the narrow one for rooms 1 cell wide beside an outer wall), boxes and crates (S), jars (tabletop).
- Utility: dryer, drying rack, ironing board, vacuum cleaner.
- Boiler and furnace (C, fixture), water heater (M: Wall), pipes (M: Wall, decor), gas and water meters (M: Wall), coal pile (soviet, old).
- Workbench (S, C), tool wall (M: Wall), tyres, bike, lawnmower, a car under a tarp (a box for now).
- Old furniture under sheets, chests (S), a dress form, a rocking horse, a water tank, rafters (M: Ceiling, decor).
- Wine racks (S), barrels.

### Balcony

- Plastic chairs, a small table (S), plants in pots, a drying rack, a satellite dish (M: Wall), junk.

### Public spaces

- Mailboxes (M: Wall), notice board (M: Wall), intercom panel (M: Wall), fire extinguisher (M: Wall), rubbish-chute hatch (M: Wall).
- Doormat (Surface), nameplate beside the door (M: Wall); the number plate is dressing.
- Bins, bikes and prams for the common rooms.
- Doors of sealed flats and closed elevator doors are openings, not props *(2026-12-26)*.
- A pram, a bike, a plant on the landing.

### Conservatory

- Plants in large pots, wicker chairs, a small table (S), a fountain (rare).

### Decor and clutter (every room)

- **Decor:** pictures and paintings (M: Wall), photos (tabletop), clocks (M: Wall), mirrors (M: Wall), plants (floor and tabletop), vases (tabletop), rugs (Surface), curtains (opening dressing), crucifix or icon (M: Wall, `old`).
- **Clutter:** books, magazines, newspapers, bottles, cans, cups, shoes, clothes, toys, cardboard boxes, a laundry basket. All small and `t.tabletop`; `VariantScope: Piece`.
- **Radiators:** panel (modern), ribbed cast iron (soviet, old). Wall-mounted, one under each window, so they don't claim the window's faces. *(Built in P2.1, 2026-12-27: `home.radiator.panel` 0.8 × 0.1 × 0.6, `home.radiator.ribbed` 0.7 × 0.16 × 0.6. Both are marked Surface: they claim the wall's face, not the floor in front.)*

## Lights

| Key | Light | Notes |
|---|---|---|
| `home.lamp.ceiling.pendant` / `.flush` / `.chandelier` / `.fluorescent` | point, ~1–2 | one per started 16 m² of a room, one every 4 cells in corridors; chandelier in mansion rooms, fluorescent tube in cellars and garages. *(`.flush` and `.pendant` built in P2.1; the pendant is `t.lamp.hanging` and included only in `living`, `bedroom`, `kitchen`, `dining` and `study`)* |
| `home.lamp.ceiling.halogen` | spot, 100°, ~0.35 | `t.lamp.spot`, modern; 9 cm wide; bathrooms and toilets, one per started 1.5 m² instead of an ordinary ceiling lamp, not in huge ones (05, P2.1a) *(2026-12-27)* |
| `home.lamp.floor` | point, ~0.8 | living rooms |
| `home.lamp.table` / `.desk` / `.bedside` | point or spot, ~0.4–0.6 | tabletop |
| `home.lamp.wall` | point, ~0.6 | sconces in halls, mansion corridors, and where no ceiling lamp can hang *(built in P2.1)* |
| `home.lamp.stair` | point, ~1 | landings, timer switch (later: light states) |

**Models** *(2026-12-29)*: `.flush`, `.halogen`, `.pendant` and `.wall` have one each.

- The pendant is a cone of cloth with a visible bulb, which is a slot of its own (`bulb`). Its shade has cloth of its own, `home.mat.lampshade.beige`, and `.patterned` with flowers for `c.soviet`, because the cloth of curtains doesn't glow. *(2026-12-30)* The cloth is slightly transparent (`opacity` 0.95), so the bulb shows through. The upper and lower 1.5 cm are the same cloth, but opaque: a slot of its own (`hem`) with `home.mat.lampshade.beige.hem` and `.patterned.hem`. Cable and wires (`cable`) have `home.mat.lamp.wire`, whose `castsShadow` lets them cast shadows; cap and holder (`holder`) cast none. `lightThrough` and `lightBlur` of the cloth, its edges and the bulb say how the light gets out: from them the editor makes a picture through which the lamp shines, with the flowers of the cloth and a soft dark spot from the holder. It takes the place of the lamp's light profile.
- **Light profiles** *(2026-12-29)*: the pendant and the halogen have a `profile` in their light, how bright it is at each angle from `direction`. The pendant shines fully through its open bottom (up to 63°, where the shade ends) and nearly so through its top (from 145°), with a quarter through the cloth in between. The halogen is brightest in the middle and fades to nothing at the edge of its cone. When a model changes, so must these numbers. The wall lamp is a spot light that shines up with a cone of 290°, so it is dark below, where its holder is in the way. That is darker than the real shadow of a glass ball, which is so soft that it can't be seen (60 % of the light is left straight down). The flush ceiling lamp shines evenly.
- What glows says so in the `params` of its material: `glow`, 0 to 1. Chrome has `metal` there. The library only carries them, the editor and its asset tool use them.

## POI assets and lock families

### For now: debug spheres

Decided 2026-12-14 with 05's open question 5 deferred: every graph element is a debug sphere, easy to tell from boxes and furniture. The editor app draws each as a sphere inscribed in its box (the box's smallest extent as diameter), because its material has the param `shape` = `sphere`; it doesn't know the keys *(2026-12-26)*. All six are assets of home's own `_assets.json`: a world has one catalog, and the debug catalog has no `debug.poi.*`.

| Key | Kind | Box (m) | Tags | Colour | Notes |
|---|---|---|---|---|---|
| `debug.poi.start` | Poi | 0.6 × 0.6 × 1.8 | `g.poi.start` | green | the player's box; the sphere floats at chest height |
| `debug.poi.exit` | Poi | 0.6 × 0.6 × 0.6 | `g.poi.exit` | white | on the floor |
| `debug.poi.goal` | Poi | 0.3 × 0.3 × 0.3 | `g.poi.goal` | gold | on a surface when one can be reached |
| `debug.poi.optional` | Poi | 0.3 × 0.3 × 0.3 | `g.poi.optional` | violet | an optional goal; otherwise like a goal |
| `debug.poi.solution` | Poi | 0.3 × 0.3 × 0.3 | `g.poi.solution` | cyan | on a surface or the floor |
| `shared.marker.lock` | Dressing | 0.3 × 0.3 × 0.3 | `g.marker.lock` | red | fits doorways, hatches, holes and vents (an arch can't be locked); at its pivot, over the opening, on both sides, completely in front of the wall; never on a secret opening |

*(P1.2)* The small markers don't have `t.tabletop`, or a builder looking for clutter could put a goal on every table. They set `RestFaces` = `Bottom` themselves, so they can stand on furniture all the same. None of the six has `o.home`: only the includes of their own tags admit them.

The lock marker was `debug.dress.lock` until 2026-12-26. In the debug catalog that key is now a small padlock for doors and hatches only, so home's sphere got a key of its own.

### Later: lock families and real POI assets

Deferred with 05's open question 5. Until then a locked door is an ordinary door, and the lock-only doors in Openings (boarded, keypad, electric, chained) and the `g.lock.<family>` tags are unused.

Each solution POI draws a lock family (see 05, Graph contract). A family needs both a solution asset and a matching lock opening in the theme.

| Family | Solution assets (`g.poi.solution`, `g.solves.<family>`) | Lock openings (`g.lock.<family>`) |
|---|---|---|
| `key` | keys on a ring (tabletop), a key on a hook (M: Wall), a key under a doormat (Surface) | entrance door, interior door with keyhole, cellar cage padlock |
| `code` | a note, a calendar page (M: Wall), a photo with numbers on the back (tabletop) | keypad door, combination padlock |
| `fuse` | a fuse (tabletop), a fuse box with a missing fuse (M: Wall, the place it goes) | electric door; a working elevator's doors (later) |
| `crowbar` | a crowbar leaning against a wall | boarded-up door |

Other POI assets:
- **`g.poi.start`:** a logical marker with the player's box (no model).
- **`g.poi.exit`:** the exit object (05 open question 5), e.g. `home.exit.door`: a door that shouldn't be there, light leaking underneath (M: Wall).
- **`g.poi.goal`:** a family photo album, a music box, a teddy bear, a locket, a letter (tabletop, so on furniture when possible).

## Assets by step

*(Replaces "A first playable set", 2026-12-26.)* There is no fixed first set: it was a copy by hand of what the builders need, so every change to a builder made it wrong again. Each step adds the assets that its own builders ask for, and its test finds what is missing (`UNDERTAKING_05.md`, Phases). The table only helps with planning; when it and a builder disagree, the builder is right.

| Step | Adds |
|---|---|
| P1.2 *(built)* | structure pieces, materials, graph markers, interior and bathroom doors, three windows with curtains and blinds |
| P2.1 *(built)* | towel rails, radiators (also the one for bathrooms), lamps, contents of bathroom and WC, the bathroom's window under the ceiling |
| P2.3 | contents of kitchen and bedroom, decor and clutter |
| P2.4 | contents of living room and hall, doormats, the one-piece kitchenette of a bedsit |
| P3 | contents of the other rooms of a block, also of the lobby and public corridors |
| P4.1 | entrance and balcony doors with the stone threshold, the two low doors, two arches (`1x3`, `2x3`), vent grille, contents of the balcony |
| P4.3 | bolted doors, three secret doors, low disguises 1 × 2 and 1 × 1 |
| P5.1 | closed dressing, number plates |
| P5.2 | cage door with `wall.mesh`, cage contents |
| P6.1 | a block's stairs, also with a closed gap, the stairwell's grille, gate and window, things of the landing |
| P6.2 | ladder, floor hatch and secret hatch, elevator doors |
| P7.1 | a block's front door |
| P9 | straight and spiral stairs, attic hatch and ladder, garage door and contents |
| P10.1 | contents of the mansion's rooms |
| P10.2 | the grand staircase, the U-turns for 4 m storeys |
| P10.3 | double doors, the wide arch, glass walls, short stairs and a ramp for skybridges |
