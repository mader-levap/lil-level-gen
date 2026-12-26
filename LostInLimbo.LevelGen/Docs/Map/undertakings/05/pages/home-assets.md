# Home assets: inventory and tags

A reference for `UNDERTAKING_05.md`: the assets, materials and boundary types that the home theme needs, in `_assets.json` terms (`UNDERTAKING_04.md`, Data model). Rooms and their contents are in `home-program.md`.

Keys follow the dotted convention (the generator never parses them): `home.<category>.<thing>[.<style>]`. Assets shared with other themes later go under `shared.`.

Marks in the tables:
- **S:** the asset has surfaces (tops, shelf compartments), so things can stand on it (stacking, `UNDERTAKING_03a.md`);
- **C:** it has a `Clearance`;
- **M:** it is mounted on a wall (`Wall`) or the ceiling (`Ceiling`); otherwise on the floor.

## Tags

Every tag has its namespace, one letter and a dot (04, Glossary, Tags; feedback F11), so no tag means two things. `storage` used to be both what a thing is and where it belongs; now it is `t.storage` and `f.storage`.

- **`t.` what it is:** `t.furniture`, `t.fixture` (built in, plumbed or wired: sinks, toilets, kitchen units, boilers), `t.appliance`, `t.seat`, `t.table`, `t.bed`, `t.storage`, `t.lamp`, `t.decor`, `t.clutter`, `t.tabletop` (small enough to stand on furniture), `t.door`, `t.window`.
- **`c.` character:** `c.cheap`, `c.luxury`, `c.modern`, `c.soviet`, `c.old`, `c.rustic`.
- **`f.` where it belongs:** the same strings as area function tags: `f.hall`, `f.living`, `f.kitchen`, `f.dining`, `f.bedroom`, `f.study`, `f.bathroom`, `f.toilet`, `f.storage`, `f.utility`, `f.boiler`, `f.cellar`, `f.garage`, `f.attic`, `f.balcony`. An asset may carry several.
- **`m.` modifier:** the same strings as area modifier tags, for things that suit one variety of a room: `m.child` (toys, a child's bed), `m.public` (a block's corridor and lobby), `m.salon`, `m.library`, `m.wine`, `m.master`, `m.guest`, `m.servants`, `m.shared`.
- **`w.` condition:** `w.clean`, `w.worn`, `w.broken` (mostly on variants).
- **`o.` origin:** `o.home` on every home asset, for the theme's broad include.
- **`g.` game conventions:**
  - `g.poi.start`, `g.poi.exit`, `g.poi.goal`, `g.poi.solution`;
  - `g.marker.lock` on the lock dressing, the temporary marker of a locked opening (not a lock family, so not `g.lock.*`);
  - deferred with lock families (05 open question 5): `g.solves.<family>` on a solution asset, `g.lock.<family>` on a door that this family opens, `g.lock.multi` on a door with several locks (`multi` is reserved, never a family name);
  - `g.secret` on disguised openings;
  - `g.oneway` on doors that open from one side only;
  - `g.sealed` on closed-door props (a sealed flat's door, the elevator's landing doors) and on closed dressing.

## Boundary types

| Key | Kind | Flags | Thickness | Use |
|---|---|---|---|---|
| `wall.partition` | Wall | movement, sight, mountable | 0.12 | rooms within a unit |
| `wall.party` | Wall | movement, sight, mountable | 0.2 | between units, corridor walls, cores |
| `wall.exterior` | Wall | movement, sight, mountable | 0.3 | facades |
| `wall.mesh` | Wall | movement | 0.05 | cellar cages |
| `wall.glass` | Wall | movement | 0.1 | conservatory, shower screens built as walls (later) |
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
| `home.geo.glass` | Panel | Y | `Panels`, type `wall.glass`, two-sided | see-through |
| `home.geo.railing` | Panel | Y | `Panels`, kind `Railing`, two-sided | see-through; other looks for a mansion or a house are further assets, by subtheme or knob |
| `home.geo.half` | HalfPanel | none | `Half` of walls and slabs | where the two sides look different |
| `home.geo.fill` | HalfPanel | X, Z | `Fill` of every panel set | the wall around openings, and visible edges |
| `home.geo.mass` | HalfPanel | none | `Mass` | bare solid cells |
| `home.geo.filler` | Filler | X, Y, Z | `Filler` | notches where walls and slabs meet |
| `home.geo.seam.floor` | Seam | none | `Seams.Floor` | a metal or wooden strip where two floors meet |
| `home.geo.seam.wall` | Seam | none | `Seams.Wall` | |
| `home.geo.seam.ceiling` | Seam | none | `Seams.Ceiling` | |
| `home.geo.seam.threshold` | Seam | X, Y, Z | `Seams.Threshold` | wood, under inner doors |
| `home.geo.seam.threshold.stone` | Seam | X, Y, Z | – | named by entrance, front and balcony doors as their `Threshold` |

Walls with relief (panelling, stucco) are half panels of their own and come later.

## Materials

Material `Params` that the editor app reads: `color`, `pattern`, `patternSize`, and `shape` = `sphere` for the graph markers.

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
  - concrete, wooden planks (attics), marble (mansion halls).
- **Ceiling:** white paint (default), textured plaster, wooden beams (old), stucco (mansion).
- **Wall, exterior:** render (grey, default; cream, pastel), brick (red, yellow), prefab panels (soviet), stone cladding (mansion).
- **Roof:** roofing felt (default), gravel.
- **Underside:** bare concrete (default), painted render.
- **Mass:** concrete (default), brick, earth.
- **Railing:** grey metal (default), black wrought iron (mansion), wood (house stairs).
- **Others:** mesh (cellar cages).

## Openings

`Clear` gives width × height in metres, one fixed size per asset (04, question 16). `Frame` is on the sides and top of doors and arches, which have no bottom frame, and on all four sides of the rest. How each stands in its wall is in the second table. `OpeningClearance` (front / back) is in metres. Checked against F9's margins (feedback F10, 2026-12-20):

- **Height:** every opening fits its rect. A 1 × 3 doorway between a `slab.floor` and a `slab.roof` keeps 3 − 0.14 − 0.15 = 2.71 m for clear height plus frame (the tallest door needs 2.2 m); a 1 × 2 window in rows 1–2 keeps 1.85 m under the ceiling slab (it needs at most 1.56 m).
- **Width:** a perpendicular wall at a rect's side takes half its thickness. So in a 1 m rect:
  - `home.door.bathroom` and `home.door.cage` (0.86 m with frames) fit beside a partition (0.94 m left) or a party wall (0.9 m);
  - `home.door.interior`, its lock variants and `home.door.glazed` (0.96 m), `home.door.entrance` (0.99 m) and the secret doors (1.0 m) fit only with no wall at either side;
  - `home.window.1x2` (0.86 m) fits beside a partition or party wall, not beside a 0.3 m exterior wall (0.85 m);
  - `home.arch.1x3` (0.9 m) fits beside a partition or party wall; the two wider arches fit even between two party walls (1.8 m in 2 m, 2.7 m in 3 m);
  - a 1-cell corridor's end is trimmed on both sides: 0.88 m between partitions, 0.8 m between party walls;
  - `home.vent.grille` (0.56 m) fits anywhere. It was 0.4 × 0.4 until 2026-12-26, but something that is crawled through must be at least 0.5 m wide and high (`CnfValidMapOpt.MinCrawlSize`), which the map check enforces.

  The sizes stay real; `OpeningCutter` places openings by fit (see `UNDERTAKING_05.md`, Framework), and H3 tests these statements.

| Key | Kind | Rect | Clear | Frame | Clearance | Notes |
|---|---|---|---|---|---|---|
| `home.door.interior` | Doorway | 1 × 3 | 0.8 × 2.0 | 0.08 | 0.9 / 0.9 | default for `InteriorWall`; mirror twin |
| `home.door.bathroom` | Doorway | 1 × 3 | 0.7 × 2.0 | 0.08 | 0.9 / 0.9 | vent grille, lock knob |
| `home.door.entrance` | Doorway | 1 × 3 | 0.85 × 2.05 | 0.07 | 0.9 / 0.9 | default for `ExteriorWall` and flat doors; peephole (the number plate is dressing); tags `g.lock.key`. Clear width plus frame stays within the 1 m rect |
| `home.door.front.block` | Doorway | 2 × 3 | 1.4 × 2.1 | 0.1 | 1.2 / 1.2 | glazed double door of a block |
| `home.door.double` | Doorway | 2 × 3 | 1.4 × 2.1 | 0.1 | 1.2 / 1.2 | mansion, living to dining |
| `home.door.glazed` | Doorway | 1 × 3 | 0.8 × 2.1 | 0.08 | 0.9 / 0.6 | balcony doors |
| `home.door.garage` | Doorway | 3 × 3 | 2.4 × 2.1 | 0.1 | 1.0 / 1.0 | sectional door |
| `home.door.cage` | Doorway | 1 × 3 | 0.8 × 1.9 | 0.03 | 0.9 / 0.9 | mesh door with a padlock, in `wall.mesh`; `g.lock.key` |
| `home.door.boarded` | Doorway | 1 × 3 | 0.8 × 2.0 | 0.08 | 0.9 / 0.9 | `g.lock.crowbar` |
| `home.door.keypad` | Doorway | 1 × 3 | 0.8 × 2.0 | 0.08 | 0.9 / 0.9 | `g.lock.code` |
| `home.door.electric` | Doorway | 1 × 3 | 0.8 × 2.0 | 0.08 | 0.9 / 0.9 | `g.lock.fuse` (dead without power) |
| `home.door.chained` | Doorway | 1 × 3 | 0.8 × 2.0 | 0.08 | 0.9 / 0.9 | `g.lock.multi`: chains and padlocks |
| `home.door.bolted` | Doorway | 1 × 3 | 0.8 × 2.0 | 0.08 | 0.9 / 0.9 | `g.oneway`: bolt on one side, no handle on the other |
| `home.arch.1x3` | Arch | 1 × 3 | 0.8 × 2.1 | 0.05 | 0.6 / 0.6 | halls |
| `home.arch.2x3` | Arch | 2 × 3 | 1.7 × 2.2 | 0.05 | 0.6 / 0.6 | living to dining, halls |
| `home.arch.3x3` | Arch | 3 × 3 | 2.6 × 2.3 | 0.05 | 0.6 / 0.6 | living to dining |
| `home.window.1x2` | Window | 1 × 2 | 0.7 × 1.4 | 0.08 | 0 / 0.6 | default for `ExteriorWall`; joinable (parts) |
| `home.window.2x2` | Window | 2 × 2 | 1.6 × 1.4 | 0.1 | 0 / 0.6 | living rooms |
| `home.window.small` | Window | 1 × 1 | 0.6 × 0.6 | 0.08 | 0 / 0.3 | bathrooms, cellars |
| `home.window.stair` | Window | 1 × 2 | 0.7 × 1.2 | 0.08 | 0 / 0.3 | stairwell, at the half landing |
| `home.hatch.attic` | Hatch | 1 × 1 | 0.7 × 0.7 | 0.05 | 0.6 / 0.6 | in `slab.floor`, with a pull-down ladder |
| `home.hatch.floor` | Hatch | 1 × 1 | 0.7 × 0.7 | 0.03 | 0.6 / 0.6 | trapdoor; secret under a rug (`g.secret`) |
| `home.elevator.forced` | Hole | 1 × 3 | 0.8 × 2.0 | 0.1 | 0.9 / 0 | an empty elevator shaft's landing door, jammed half open; no clearance on the shaft side |
| `home.vent.grille` | Vent | 1 × 1 | 0.5 × 0.5 | 0.03 | 0.3 / 0.3 | kitchens, bathrooms; a secret crawl in degenerated maps |
| `home.secret.bookcase` | Doorway | 1 × 3 | 0.8 × 2.0 | 0.1 | 0.9 / 0.9 | `g.secret`; default secret door for `InteriorWall` |
| `home.secret.wardrobe` | Doorway | 1 × 3 | 0.7 × 1.9 | 0.15 | 0.9 / 0.9 | `g.secret`; through the back of a wardrobe |
| `home.secret.panel` | Doorway | 1 × 3 | 0.8 × 2.0 | 0 | 0.9 / 0.9 | `g.secret`; flush with the wall |

**Standing in the wall** *(added 2026-12-26 for 04's question 21; first values, to be tuned with the models)*. An opening is its own model plus components. Nothing may be deeper than the wall's thickness plus twice the `Protrusion` (`FrameProtrusion`), so the thinnest wall counts. "Picked by": *default* means the theme's default for the kind and role; otherwise a builder asks for it by tag (`UNDERTAKING_05.md`, Cutting openings).

| Key | Own model: `Place`, `Depth` | Protrusion | Components | Thinnest wall | Twin | Picked by |
|---|---|---|---|---|---|---|
| `home.door.interior` | Front, 0.02 | 0.02 | back face, lining, leaf 0.04 | 0.12 | yes | default, `InteriorWall` |
| `home.door.bathroom` | Front, 0.02 | 0.02 | back face, lining, leaf 0.04 | 0.12 | yes | zones `bathroom` and `toilet` as their default (rank 2, so they win), otherwise the builder |
| `home.door.entrance` | Front, 0.02 | 0.02 | back face, lining, leaf 0.05 | 0.2 | yes | default, `ExteriorWall`; the builder for a flat's entrance |
| `home.door.front.block` | Middle, 0.08 | 0.02 | two leaves 0.05 | 0.3 | no | builder: a block's front door |
| `home.door.double` | Front, 0.02 | 0.02 | back face, lining, two leaves 0.04 | 0.12 | no | builder: salon, dining |
| `home.door.glazed` | Middle, 0.08 | 0.02 | leaf 0.05 | 0.3 | yes | builder: balcony doors |
| `home.door.garage` | Middle, 0.08 | 0.02 | sectional leaf 0.05 | 0.3 | no | builder: garage |
| `home.door.cage` | Middle, 0.05 | 0.01 | leaf 0.03 | 0.05 | yes | builder: cellar cages |
| `home.door.boarded`, `.keypad`, `.electric`, `.chained` | Front, 0.02 | 0.02 | back face, lining, leaf of its own 0.04 | 0.12 | yes | nobody yet (lock families) |
| `home.door.bolted` | Front, 0.02 | 0.02 | back face, lining, leaf of its own 0.04 | 0.12 | yes | builder: one-way edges |
| `home.arch.*` | Front, 0.02 | 0.02 | back face, lining | 0.12 | no | builder: by the width of the slot |
| `home.window.1x2`, its parts | Middle, 0.07 | 0.02 | sill (Back, 0.12) | 0.3 | no | default, `ExteriorWall` |
| `home.window.2x2` | Middle, 0.07 | 0.02 | sill (Back, 0.12) | 0.3 | no | builder: living rooms |
| `home.window.small`, `home.window.stair` | Middle, 0.07 | 0.02 | – | 0.3 | no | builder: bathrooms and cellars; landings |
| `home.hatch.attic` | Front, 0.02 | 0.02 | back face, lining, leaf 0.03 | 0.25 | no | default, `FloorSlab` |
| `home.hatch.floor` | Front, 0.04 | 0 | lining, leaf 0.04 | 0.25 | no | builder: secret edges across a slab, and drops |
| `home.elevator.forced` | Front, 0.02 | 0.02 | back face, lining, two leaves 0.03, not moving | 0.2 | no | builder: an empty shaft; a `Hole` has no default |
| `home.vent.grille` | Front, 0.02 | 0.01 | back face, lining | 0.12 | no | builder: vents |
| `home.secret.bookcase` | Front, 0.02 | 0.2 | back face (the bare wall), lining, leaf 0.3: the bookcase itself | 0.12 | yes | secret default, `InteriorWall` |
| `home.secret.wardrobe` | Front, 0.55: the wardrobe | 0.45 | back face (the bare wall), lining, leaf 0.04: its back panel | 0.12 | no | builder: bedrooms |
| `home.secret.panel` | Front, 0.02 | 0 | back face, lining, leaf 0.04 | 0.12 | yes | builder: where no furniture suits |

- **Components** are `OpeningPart` assets of their own, named after their opening: `.back` (`Back`, as large as the front, 0.02 deep), `.lining` (`Through`, closing both sides and the top, and for hatches and vents all four edges), `.leaf` (with an `Anchor` at its hinge, `Moves`), `.sill`. The handle is part of the leaf's model.
- **Sharing:** back face and lining are shared by openings with equal `Clear` and `Frame`, so all doors of 0.8 × 2.0 with a 0.08 frame use those of `home.door.interior`.
- **Two leaves** need two parts, `.leaf.left` (anchor 0, 0) and `.leaf.right` (anchor 1, 0), because the pivot of a leaf is at its hinge.
- **Twins** (`Mirror`) are named with `.mirrored` and have a leaf of their own with its anchor at (1, 0). Openings that look the same mirrored need none.
- **Middle** without a lining shows the wall in the reveal, as deep outer walls do.
- **Joined windows** (`Parts` of `home.window.1x2`): no frame where they meet. `.left` and `.right` are 0.78 × 1.4 clear with one side frame, `.middle` is 1.0 × 1.4 without side frames. The end parts touch the joint, so they are 0.86 m wide with their frame, and an end fits beside a wall exactly where the single window does.
- **What moves** must be a component, since the opening's own model never does. So the bookcase is a leaf that swings, and the wardrobe stays while its back panel opens.
- **Secret furniture** stands out of the wall by its protrusion, and since that counts for both sides, bodies on the back side keep that distance too.

## Dressing

Asset kind `Dressing` (`UNDERTAKING_05.md`, Opening dressing). The builder that cuts an opening sets one per side; "usual side" is where builders put it. Every dressing needs its box: how far it reaches out of the wall is stored on the opening and keeps furniture away (05, Opening dressing, Depth).

| Key | Dresses | Usual side | Fit | Notes |
|---|---|---|---|---|
| `home.dress.curtains` | Window | back | stretched | open curtains; variants: colours, net curtains, torn (degenerated) |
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
| `home.stairs.straight.1` | Stairs, Straight | 1 × 5 × 4 | default | house halls; open risers (modern) or closed (old) |
| `home.stairs.straight.2` | Stairs, Straight | 2 × 5 × 4 | builder, by width | as above |
| `home.stairs.grand` | Stairs, Straight | 3 × 7 × 5 | `core.hall` | mansion grand hall, up the 4 m ground storey to the gallery; stretches to 4 wide |
| `home.stairs.uturn.3` | Stairs, UTurn | 2 × 4 × 3 | default | block stairwells, service stairs; terrazzo, metal railing |
| `home.stairs.uturn.4` | Stairs, UTurn | 2 × 5 × 4 | `core.stairs`, by storey height | as above, through a 4 m storey |
| `home.stairs.spiral` | Stairs, Spiral | 2 × 2 × 3 | default | small houses, towers |
| `home.ladder.attic` | Ladder | 1 × 1 × 3 | default | pull-down, under the attic hatch |
| `home.ladder.metal` | Ladder | 1 × 1 × n | `core.elevator` | shafts (an empty elevator shaft's maintenance ladder) |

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
| `home.kitchen.base` / `.base.corner` | 0.6 × 0.6 × 0.9 | C, S | counter run, one cell per unit |
| `home.kitchen.sink` | 0.6 × 0.6 × 0.9 | C, S | prefers a window above |
| `home.kitchen.stove` | 0.6 × 0.6 × 0.9 | C, S | not at a run's end against a wall |
| `home.kitchen.fridge` | 0.6 × 0.65 × 1.8 | C | at a run's end |
| `home.kitchen.dishwasher` | 0.6 × 0.6 × 0.85 | C, S | |
| `home.kitchen.wallunit` | 0.6 × 0.35 × 0.7 | M: Wall, S (inside, later) | above base units |
| `home.kitchen.hood` | 0.6 × 0.5 × 0.4 | M: Wall | above the stove |
| `home.kitchen.kitchenette` | 1.2–1.8 × 0.6 × 0.9 | C, S | studio: sink, two rings, fridge under |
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

| Key | Size (m) | Marks | Notes |
|---|---|---|---|
| `home.bath.toilet` | 0.4 × 0.7 × 0.8 | C | against a wall; clearance in front |
| `home.bath.sink` | 0.6 × 0.45 × 0.85 | C, S | mirror and cabinet above (M: Wall) |
| `home.bath.handbasin` | 0.4 × 0.3 × 0.8 | C | WC |
| `home.bath.tub` | 0.75 × 1.7 × 0.55 | C, S (rim) | needs 2 cells of length |
| `home.bath.tub.freestanding` | 0.8 × 1.7 × 0.6 | C | mansion |
| `home.bath.shower.tray` + `.screen` / `.curtain` | 0.8 × 0.8 | C | `ShowerSet` |
| `home.bath.shower.cabin` | 0.9 × 0.9 × 2.0 | C | modern |
| `home.bath.washingmachine` | 0.6 × 0.6 × 0.85 | C, S | if no utility room |
| `home.bath.towelrail` | 0.5 × 0.1 × 0.8 | M: Wall | doubles as a radiator |
| `home.bath.bidet` | 0.4 × 0.6 × 0.4 | C | mansion |
| tabletop: toothbrush cup, soap, bottles, towels | small | tabletop | |

### Storage, utility, boiler, cellar, garage, attic

- Shelving units (S), boxes and crates (S), jars (tabletop).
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
- Elevator landing door, closed (`g.sealed`, M: Wall), on a sealed shaft and on an empty shaft's other storeys. The forced-open door is an opening (`home.elevator.forced`). Sealed flat door (`g.sealed`, M: Wall): the doors of flats the level doesn't use.
- A pram, a bike, a plant on the landing.

### Decor and clutter (every room)

- **Decor:** pictures and paintings (M: Wall), photos (tabletop), clocks (M: Wall), mirrors (M: Wall), plants (floor and tabletop), vases (tabletop), rugs (Surface), curtains (opening dressing), crucifix or icon (M: Wall, `old`).
- **Clutter:** books, magazines, newspapers, bottles, cans, cups, shoes, clothes, toys, cardboard boxes, a laundry basket. All small and `t.tabletop`; `VariantScope: Piece`.
- **Radiators:** panel (modern), ribbed cast iron (soviet, old). Wall-mounted under windows, so they don't claim the window's faces.

## Lights

| Key | Light | Notes |
|---|---|---|
| `home.lamp.ceiling.pendant` / `.flush` / `.chandelier` / `.fluorescent` | point, ~1–2 | one per room; chandelier in mansion rooms, fluorescent tube in cellars and garages |
| `home.lamp.floor` | point, ~0.8 | living rooms |
| `home.lamp.table` / `.desk` / `.bedside` | point or spot, ~0.4–0.6 | tabletop |
| `home.lamp.wall` | point, ~0.6 | sconces in halls, mansion corridors |
| `home.lamp.stair` | point, ~1 | landings, timer switch (later: light states) |

## POI assets and lock families

### For now: debug spheres

Decided 2026-12-14 with 05's open question 5 deferred: every graph element is a debug sphere, easy to tell from boxes and furniture. The editor app draws each as a sphere inscribed in its box (the box's smallest extent as diameter), because its material has the param `shape` = `sphere`; it doesn't know the keys *(2026-12-26)*. All five are assets of home's own `_assets.json`: a world has one catalog, and the debug catalog has no `debug.poi.*`.

| Key | Kind | Box (m) | Tags | Colour | Notes |
|---|---|---|---|---|---|
| `debug.poi.start` | Poi | 0.6 × 0.6 × 1.8 | `g.poi.start` | green | the player's box; the sphere floats at chest height |
| `debug.poi.exit` | Poi | 0.6 × 0.6 × 0.6 | `g.poi.exit` | white | on the floor |
| `debug.poi.goal` | Poi | 0.3 × 0.3 × 0.3 | `g.poi.goal`, `t.tabletop` | gold | on a surface when there is one |
| `debug.poi.solution` | Poi | 0.3 × 0.3 × 0.3 | `g.poi.solution`, `t.tabletop` | cyan | on a surface or the floor |
| `home.marker.lock` | Dressing | 0.3 × 0.3 × 0.3 | `g.marker.lock` | red | fits every passable opening kind; at its pivot, over the opening, on the front |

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

## A first playable set

Enough for H4–H6 (one flat in every subtheme and era). About 160 assets, of which about 40 are structure pieces and parts of openings:
- **Structure:** every boundary type and structure piece above, about 30 materials.
- **Openings:** the interior, bathroom and entrance doors, the glazed door, two windows, the attic hatch, the bookcase and panel secret doors, with their components, twins and joined parts; dressing: curtains and blinds.
- **Rooms:** for each of the six H4 rooms, its fixtures, one or two main pieces and three or four decor and clutter items.
- **Graph and light:** the five debug graph markers, ceiling and table lamps.

Everything else above follows with H5, H8 and H9.
