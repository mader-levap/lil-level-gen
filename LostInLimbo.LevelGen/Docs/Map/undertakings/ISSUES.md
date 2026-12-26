Issues found while reviewing undertakings that are not built yet. The review only writes them down; it changes neither the undertaking nor any code.
Number issues in `twodigitnumber` format, for example `01`. New issues always at end, do not reuse numbers or gaps in numbering. If no issues present, start from `01`.
Remove an entry when its solution is worked into the documents.

Issue template:

## X-99: One-sentence summary of issue
- **Depends on:** Issues to solve before or together with this one. Left out when there are none.
- **Where:** Where it is: document and section.
- **What:** What it is, with the evidence.
- **Effect:** What goes wrong if it is built as written.
- **Possible fix:** Proposed way or ways to deal with issue, the recommended one first.
- **Solution:** Only reviewer fills it, you should leave it empty. Proceed with fix only when Solution is filled.

Review of `05/UNDERTAKING_05.md`: done 2026-12-26, all eight slices (ownership, graph contract, sizes and cores, openings, rooms, home data, framework and phases, whole document). 39 issues.

The issues stand in groups, not in the order of their numbers. Issues that depend on each other are in the same group where possible, and **Depends on** names them. Read from top to bottom: an issue only depends on issues above it, except where it says to solve two together.

- **A. Openings:** 24, 26, 27, 28
- **B. Facades, bays and what a building decides:** 03, 01, 05, 09, 10, 36
- **C. Sizes:** 20, 22, 21
- **D. Stairs, cores, shafts and sealed space:** 02, 04, 25, 06, 11, 07, 12, 13
- **E. Graph and layout:** 17, 18, 16, 19, 23
- **F. POIs and furnishing:** 14, 15, 31, 29, 30, 32
- **G. Home data:** 33, 34, 35
- **H. Phases, limits and small errors:** 37, 38, 08, 39

Figures about graphs come from 10,000 generated graphs, with the seeds and settings of the last seed sweep (`TestResults/20261224-173127`). Floor areas assume `RoomArea` 12 m².

# Issues

# A. Openings

## 24: Most doors don't fit beside a wall, not even in the document's own picture
- **Where:** `UNDERTAKING_05.md`, Sub-builders (`OpeningCutter`), feedback F10; `pages/home-assets.md`, Openings (Width); `pages/home-program.md`, Rooms, Circulation rules; `img/node-allotment.svg`.
- **What:**
  - An interior door is 0.96 m wide with its frame, an entrance door 0.99 m, the bookcase and the wardrobe door 1.0 m. They fit a 1 m rect only when no wall meets it at either side, and walls on *both* sides of the door count (`OpeningTrims`). So the two rooms must share at least 3 cells of straight wall, and only its middle cells can hold the door.
  - Rooms with a side of 2 or 1 have no such place on that side: hall 1 × 2, storage 1 × 1 and 2 × 2, a 2 × 3 kitchen on its short side, the end of a corridor, the near wall of a 2 × 2 landing.
  - In the picture, 3 of the 6 doors don't fit: hall to living (2 shared cells, a wall at each end), hall to bedroom (1 shared cell) and the wardrobe door into the 2-wide box room.
  - The rule for forced slots is "a narrower door". The only ones are the bathroom door (0.86 m) with its vent grille and the mesh door of a cellar cage. There is no narrow entrance door and no narrow bolted door. Among the secret doors only the flat panel door is narrow.
  - `home-assets.md` says "the secret doors (1.0 m)" fit only without walls. The panel door is 0.8 m wide without a frame and fits beside any wall.
- **Effect:** Fallbacks in most flats: bathroom doors in bedrooms, open passages, or edges without a door.
- **Possible fix:**
  - Recommended: make the common doors as wide as the bathroom door, 0.86 m with the frame (0.74 clear, 0.06 frame): interior, entrance, bolted, glazed, lock variants, and the bookcase and wardrobe openings. They then fit beside one wall of any kind but an outer wall, and between two partitions. 0.74 m is above `MinWalkWidth` (0.6). In the picture only the wardrobe door then has to move, one cell to the left, since it stands beside an outer wall. Let H3's slot table include every room of its smallest size.
  - Or: keep the sizes and add a narrow twin for each of these doors. Real sizes where there is room, but about eight more assets with their parts.
  - Or: keep the sizes, and layouts must give every door 3 shared cells. That rules out many small flats.
- **Solution:** Agreed 2026-12-26: first fix, but 0.84 m wide instead of 0.86 m, which fits in two more places.
  - **Doors 1 cell wide** are 0.84 m with their frame: 0.74 m clear, frame 0.05 m. These are the interior, bathroom, entrance, bolted, balcony (glazed) and lock doors, and the bookcase and the wardrobe. The cage door becomes 0.84 m too. The panel door stays 0.8 m without a frame.
  - Doors of the same height share frame, back face and lining.
  - **The narrow window** gets a frame of 0.07 m (0.7 m clear), so it is 0.84 m wide too and fits beside an outer wall. The parts of joined windows follow.
  - **Where they fit,** by the walls at both sides of the 1 m cell (walls on both sides of the door count):

    | Walls beside the door | Free (m) | 0.86 | 0.84 |
    |---|---|---|---|
    | none | 1.00 | yes | yes |
    | one partition | 0.94 | yes | yes |
    | one party wall | 0.90 | yes | yes |
    | two partitions | 0.88 | yes | yes |
    | one outer wall | 0.85 | no | yes |
    | partition and party wall | 0.84 | no | yes |
    | two party walls | 0.80 | no | no |
    | partition and outer wall | 0.79 | no | no |
    | party wall and outer wall | 0.75 | no | no |
    | two outer walls | 0.70 | no | no |

  - A flat's entrance often has a party wall beside it in the hallway and a partition behind it in the flat, so the small hallway of 04 needs the second new place.
  - The last four occur only at the end of a room or corridor 1 cell wide. The layout avoids a door there (normal rule, 16); otherwise a fallback is counted.
  - **Cost:** entrance doors are narrow, real ones have about 0.8–0.9 m clear. A wider twin can be added later as catalog data alone, used where there is room.
  - Rejected: narrow twins from the start (about eight more assets); three shared cells for every door (rules out many small flats); 0.78 m, which fits in two more places, but leaves only 0.68 m clear.
  - In the picture no door has to move: the wardrobe door now fits beside the outer wall.
  - Tests: the slot table covers every row above for every door, and every room of its smallest size.
  - In the documents: `home-assets.md`, Openings (Width, both tables, Joined windows); 05's Sub-builders (`OpeningCutter`), F10 and the slot test.

## 26: A secret door can show its disguise to the wrong room
- **Where:** `UNDERTAKING_05.md`, Framework, Cutting openings (`Front`).
- **What:**
  - The front of a secret door "looks to the side that must be fooled, the one of the node the secret edge starts from". I wrote this rule in the last review, and it is wrong.
  - A secret room with a second way out gets an edge that starts *in* the secret room (`ProcRelSecrets`: `From = nodeId`). That is 4% of all secret edges, in 8% of the levels. Edges of hand-made graphs can start anywhere.
  - Found while discussing it (2026-12-26): the back of the bookcase and the wardrobe door is "the bare wall" (`home-assets.md`), and the back faces the secret room. 410 of 18,346 secret rooms in 10,000 graphs are loops: the player comes in through one door, which can't be opened from inside, and must leave through another. Inside, both look like bare wall, so the player seems trapped.
- **Effect:** The bookcase stands inside the secret room, and the ordinary room sees the bare back of the door.
- **Possible fix:** The front looks to the node that isn't secret (`LilNode.Secret`). When both or neither are, it looks to the edge's start. A one-way secret door follows the same rule, not the one for bolted doors.
- **Solution:** Agreed 2026-12-26: the fix above, with a better rule for two secret nodes and with a visible back.
  - **The disguise (the front) faces:**
    1. the node that isn't secret, when one is and the other isn't (94% of the secret edges);
    2. otherwise the node closer to the start, counted in edges and ignoring locks, since the player normally gets there first (two secret nodes: 6%; two ordinary ones only in hand-made graphs);
    3. when both are equally close, the node the edge starts from.
  - A one-way secret door follows the same rule, not the one for bolted doors.
  - **From the other side a secret door looks like an ordinary door:** its back face is a normal frame with a visible leaf, instead of the bare wall. A hatch under a rug looks like a normal hatch from below. This changes only assets.
  - Tests: the side of the disguise for every pair of nodes, for edges in both directions; a secret loop whose two doors both look like doors from inside.
  - In the documents: 05's Cutting openings (`Front`); `home-assets.md`, the second table of Openings (back faces of `home.secret.*`, which includes the hatch under a rug since 39).

## 27: Every one-way edge in generated graphs is also secret, and no asset or rule covers both
- **Depends on:** 26 (which way it looks).
- **Where:** `UNDERTAKING_05.md`, Edges (Secret edges, One-way edges); The home theme (Zones); `pages/home-assets.md`, Openings.
- **What:**
  - In 10,000 graphs there are 770 one-way edges, and all 770 are secret: the loop into a secret room and out again. 51 of them also have conditions.
  - A secret edge asks for an asset tagged `g.secret`, a one-way edge for `g.oneway`. No asset has both tags, and nothing says which wins. `home.door.bolted` would never be used by a generated graph.
  - Zone `cellar` may be secret, but a cellar cage has mesh walls: one can see through them, and at 0.05 m they are too thin for any secret door (at least 0.12 m).
- **Effect:** A visible bolted door where a secret one was meant, or a failed selection.
- **Possible fix:** Secrecy chooses the asset. Direction only sets `PassableFrom`, and a secret one-way door needs no sign of it. The bolted door stays for hand-made graphs and later graph builders. Cellar cages are never secret; other cellars may be.
- **Solution:** Agreed 2026-12-26: the fix above, with a more general rule instead of the one for cellar cages.
  - **Secrecy chooses the asset.** The direction is only stored in `PassableFrom`; the player learns it by trying the door.
  - The bolted door stays for one-way edges that aren't secret. Today only hand-made graphs have these.
  - **See-through walls** (without the flag for sight, such as mesh and glass) never hold a secret door, and never stand between a secret node and another node. This is a hard rule (16), since secrecy is part of the flow. So a cellar cage is never secret; other cellars may be.
  - Tests: a secret one-way door has a `g.secret` asset and the right `PassableFrom`; a one-way door that isn't secret is bolted; no secret door in mesh or glass; a secret node never gets a cage.
  - In the documents: 05's Edges (Secret edges, One-way edges), Allotment and the zone table; `home-assets.md`, Openings.

## 28: The lock marker is often visible only from inside the locked room
- **Where:** `UNDERTAKING_05.md`, Framework, Cutting openings (`Front`), Opening dressing (Lock marker).
- **What:** A locked opening gets the marker "on its front". An ordinary door's front "looks into the room with the higher zone rank". For a locked bathroom door that is the bathroom (rank 2). The player in the hall sees no marker.
- **Effect:** Doors that don't open, without a hint why. For debugging the graph the marker is then useless.
- **Possible fix:** The marker goes on both sides (`DressingFront` and `DressingBack`), in place of any other dressing. Nothing else changes.
- **Solution:** Agreed 2026-12-26: the fix above.
  - The marker goes on both sides, in place of any other dressing there. A locked flat door has no number plate for now, which is fine for a debug marker.
  - A locked secret door (13% of the secret edges) still gets none, since the marker would give it away. The game reads the lock from the opening.
  - Tests: a locked door has the marker on both sides, a locked secret door on neither.
  - In the documents: 05's Opening dressing (Lock marker) and Edges (POIs, obstacles); `home-assets.md`, For now: debug spheres.

# B. Facades, bays and what a building decides

## 03: By W1 the level writes the facades, by the table the building does
- **Where:** `UNDERTAKING_05.md`, decision 2, decision 4 (W1, Consequences), The builders (`level`, `home.block`), Framework (Standalone start).
- **What:**
  - W1: "the builder that splits an area writes every face between two of its new children, and every face between a child and free void." The buildings are children of `level`, so `level` would write every facade and roof.
  - The table gives `level` only "party walls between neighbouring buildings", and gives facades and roof slab to the building.
  - The consequence "when an area is expanded, its envelope and every opening in it are fixed" is therefore wrong for buildings: they write their own envelope, and enlarge it with balconies.
  - A standalone building gets its envelope from `BuildRoot` (`ShellWriter`), and then writes facades again when it is expanded.
  - Buildings of different height or depth in a row have a wall that is a party wall in part and a facade in part. Nobody is named for the rest.
- **Effect:** Facades are written twice or not at all, depending on which sentence is followed, and differently when a building is started alone.
- **Possible fix:**
  - Recommended: name the exception. Faces to free void are written by the building, because it decides its shape; `level` writes only the faces two buildings share. Below the building, the envelope is fixed as described. `StandaloneStart` writes an envelope only for storeys, units, cores and rooms, not for buildings.
  - Or: `level` decides the exact shape of each building and writes all of it. Then storey count, basement and balconies would have to be known in `level`.
- **Solution:** Agreed 2026-12-26: first fix, made exact.
  - **The building owns its outer walls.** It decides its shape, writes every face to free void on the edge of that shape, and stores where these walls are (05). Builders below only cut openings into them. A room may turn its wall to the void into glass (09).
  - **`level` writes only faces between two of its children:** party walls between buildings, and the ends of skybridges (17).
  - **Shared sides:** `level` can write a party wall only where both buildings really stand. So it gives each building a box and says which of its sides are shared. The building fills those sides completely; on the others it may stay back.
  - **Different heights:** the part of a wall above a lower neighbour's roof belongs to the taller building, as a blank wall without windows.
  - **Different floor heights** (a mansion's ground storey is 4 m, a block's 3 m): see 17.
  - `StandaloneStart` writes outer walls only for storeys, units, cores and rooms. A building started alone writes its own.
  - Tests: two touching buildings of different height and depth; a mansion beside a block; an L-shaped building; a building started alone and in a level has the same outer walls for the same box and seed.
  - In the documents: 05's decision 2, decision 4 (W1, Consequences), The builders (`level`, `home.*`), Framework (Standalone start).

## 01: Three builders own the balcony, and no rule covers the wall behind it
- **Depends on:** 03 (who writes facades).
- **Where:** `UNDERTAKING_05.md`, decision 4 (W1, W3), decision 9, The builders (table); `img/builder-tree.svg`.
- **What:**
  - Decision 9 lets the building plan balconies: "their cells claimed outside the facade, their slabs and railings written by it (W1)". The table and the picture make the balcony a child of the flat.
  - The building's claim doesn't last. `FillChildren` (`Api/Editor/LevelMapEditor.Areas.cs`) frees every cell of the parent that no child claims. So the storey must claim the balcony cells again for the flat, and the flat for `room.balcony`. Neither is said.
  - The wall between a room and its balcony lies between two children of the flat, so by W1 the flat writes it. The table gives facades to `home.block`.
  - W3 allows windows only in "a face with one playable side and one non-playable side". A balcony is playable, so a window beside the balcony door is allowed only to the flat (as the splitter), and only if the flat also writes that wall.
  - The balconies of sealed flats have no owner at all. Decision 9 wants facades that "look lived-in", but a sealed flat is a single `Reserved` leaf with no rooms.
- **Effect:** Balcony cells fall back to free void when the storey or the flat expands, and slabs and railings are left without an owner on either side, which the validator reports. Or two builders write the same wall.
- **Possible fix:**
  - Recommended: the building stays the planner and writes everything of a balcony (slab, railing, the facade wall behind it), as part of the envelope of the storey and the flat. New rules: a splitting builder hands on all cells of its area, balcony cells included; a flat's balcony cells become one `room.balcony` leaf; W1 gets the exception that a face already in the envelope plan isn't written again; W3 also allows openings between a room and its own balcony. A sealed flat's balcony is a `Reserved` leaf of its own, made by the storey.
  - Or: the building only picks the bays, and the flat claims the cells and writes slab, railing and wall. Simpler ownership, but stacked balconies share slabs between two flats, so two flats would write one face.
- **Solution:** Agreed 2026-12-26: first fix.
  - **The building** plans balconies in whole bays (10) and writes slab, railing and the wall behind. It gives the cells to the storey, the storey to the flat, and the flat makes them one `room.balcony` leaf. A splitting builder hands on all cells of its area.
  - **W1:** a face that an ancestor has already written isn't written again. The wall between a flat's room and its balcony lies on the building's facade (05), so it stays the building's.
  - **The flat** cuts the balcony door and the windows beside it. W3 therefore also allows openings between a room and the balcony of the same flat.
  - **Hard rule:** a balcony lies in front of exactly one flat, so no party wall ends inside its bay, and never in front of a stairwell or a public corridor.
  - **Normal rule** (16): its door opens from the living room, a bedroom or the kitchen.
  - **Sealed flat:** its balcony is a `Reserved` leaf of its own, made by the storey, with a closed door nobody can pass (07).
  - **Flats started alone** can get a balcony too, by seed: `StandaloneStart` uses the same `BalconyWriter` as the building.
  - Tests: balcony cells and slabs keep an owner after each step; the wall behind a balcony is written once; a balcony of a playable, of a sealed and of a lone flat; stacked balconies of different flats.
  - In the documents: 05's decision 4 (W1, W3), decision 9, The builders, Framework (Standalone start); `builder-tree.svg` (who writes what).

## 05: Bays can't be recomputed, because a building's bounds change
- **Where:** `UNDERTAKING_05.md`, decision 9.
- **What:**
  - "The building lays out facade bays as a pure function of its area (bounds and seed). Any descendant can recompute them, so no builder stores them."
  - `LilMapArea.Bounds` is the "tight box of cells owned by it and its same-space descendants" (`Data/Result/Map/LilMapArea.cs`; D4: "Bounds are always tight"). It changes with every claim below the building.
  - Example: a 24 × 12 block with balconies one cell deep along one side has bounds 24 × 13 after its first step. Its short facades are now 13 cells instead of 12, so their 3-cell bays shift, and the long facade no longer lies on the edge of the bounds.
- **Effect:** The building and the flats compute different bays. Windows leave their columns, and partitions "on bay boundaries" miss them.
- **Possible fix:**
  - Recommended: the building stores its footprint, a new nullable box on `LilMapArea` that never changes after planning. Bays are a pure function of footprint and seed.
  - Or: bays depend on absolute coordinates and an offset from the building's seed only. No new data, but bays can't be centred on a facade, and corners get leftover strips.
- **Solution:** Agreed 2026-12-26: the building stores its facades, instead of the footprint of the first fix.
  - **Facades:** a list on the building's `LilMapArea`, one entry per straight outer wall: its position, the direction it faces, and its bay pattern (10). It is set when the building creates its shell and never changes afterwards.
  - Together the entries describe the building's outline, so no separate footprint is needed. A box with four sides would not describe a mansion with wings or a house with an attached garage.
  - Shared sides (03) and blank walls get no bays, so no windows.
  - Builders below read the facades and don't recompute them. So a flat needs to know nothing about the building's builder, tuning or stairwells, and a hand-made building can have any pattern.
  - This replaces decision 9's "Any descendant can recompute them, so no builder stores them".
  - Areas without a building above them (a flat or room started alone) get their facades from `StandaloneStart`, see 36.
  - Tests: facades stay the same after balconies are added and after every step below; a building with wings; saving and loading.
  - In the documents: 05's decision 9; `MAP.md` (areas). In code: `LilMapArea`, the editor, the validator, serialization.

## 09: A glass wall can't be built, because the facade is written before the room is known
- **Depends on:** 03 (who writes facades).
- **Where:** `UNDERTAKING_05.md`, decision 4 (W5), The builders; `pages/home-program.md`, Rooms (Conservatory); `pages/home-assets.md`, Boundary types (`wall.glass`).
- **What:**
  - A conservatory has "glass walls", and `wall.glass` exists for it. It stands on the facade.
  - The building writes the facade. The storey decides later which room is the conservatory. W5: "The boundary type and the opening's asset stay as the writer chose them".
- **Effect:** A conservatory gets ordinary outer walls, or a lower builder has to break the rule that an envelope is fixed.
- **Possible fix:**
  - Recommended: leave the conservatory out of 05 (zone, room and `wall.glass`). It also has no builder (33).
  - Or: the mansion plans the conservatory itself, as it does balconies: it reserves bays on the ground storey, writes them in glass, and the storey must put that room there.
- **Solution:** Rethink rule that "an envelope is fixed". Maybe we should allow builders to modify shell of building after creation in some cases, like conservatory?
  - Agreed 2026-12-26: the conservatory stays in 05, and decision 4 is narrowed. What may change after an area is created depends on what is behind the wall:
    - **Shared with a sibling:** fixed, as now. That is the reason for the rule: two siblings would both write the wall.
    - **Face to free void:** its boundary type may be changed by the builder that creates the room behind it, in the same step, as W3 already allows for windows.
    - **Shape of the building** (its cells): only the building. A conservatory that sticks out of the building comes later, planned by the building as balconies are.
  - Limits:
    - the new type blocks movement;
    - the type is changed before anything is cut into the wall, and never to a thicker one, since openings beside it are fitted to its thickness;
    - walls to sealed space, party walls and the wall behind a balcony stay fixed.
  - So the building writes ordinary outer walls, and `home.storey.house` changes those of the conservatory to `wall.glass`.
  - In 05: W3, W5 and the consequence "its envelope and every opening in it are fixed" are reworded. The last one was already wrong for windows.

## 10: Rooms two cells wide never get a window, and a two-cell window can't be centred in its bay
- **Depends on:** 05 (how bays are computed).
- **Where:** `UNDERTAKING_05.md`, decision 9; `pages/home-program.md`, Apartment block (Facade), Windows, Rooms.
- **What:**
  - Bays are 3 cells wide, and "a bay split by a partition gets no window". A room 2 cells wide on the facade never holds a whole bay. That is a kitchen of 2 × 3, a study of 2 × 3 and most bathrooms, though the Windows table gives a kitchen "one" window and allows a bathroom a small one.
  - "Windows centred in bays" works for a 1-wide window. A 2 × 2 window, the usual one for living rooms, can't be centred in 3 cells on a 1 m grid.
  - Footprints that aren't a multiple of 3 (10, 11, 13, 14) leave a strip, and nothing says where it goes.
- **Effect:** Kitchens without windows, and lopsided living room windows.
- **Possible fix:**
  - Recommended: a bay names the columns its window may use: the middle one for 1 × 2, the middle one and a neighbour (the same side for the whole facade) for 2 × 2. A window is cut when its own columns lie in one room and fit there, whether or not a partition splits the rest of the bay. Leftover cells go to both ends of the facade.
  - Or: bays of 4 cells, where 2-wide windows are centred and two 2-wide rooms share a bay. Then 1-wide windows are off centre.
- **Solution:** Windows smaller than 2x2m? Would still take 2x2 cells, but fit between side walls.
  - Agreed 2026-12-26: bays 2 or 3 cells wide in a random pattern, and windows centred in them by being narrower than their cells.
  - **Definition for the Glossary:** a bay is a vertical strip of a facade, 2 or 3 cells wide, running through every storey. It can hold one window or a balcony, or stay plain wall. A facade is a row of bays without gaps.
  - **Pattern:**
    - The builder that creates the shell of the building picks it, at random by seed, for example `2 3 3 2`, `3 2 2 3`, `2 3 2 3`, `3 2 3 2` or `2 2 3 3`. It adds up to the length of the side, which works for any length from 2 cells up.
    - Mirrored patterns are only more likely, not required. How likely is tuning, and replaces the "bay width" of the tuning records.
    - Every side of the building has its own pattern. Sides of equal length usually get the same one, in the same direction, so walls can run straight through the building.
    - It is the same on every storey.
    - A stairwell on a facade stands on a 2-cell bay, so its side needs one there.
  - **Windows:**
    - The large window (`home.window.2x2`) becomes 1.7 m wide with its frame (1.5 m clear), so it fits between any two side walls. At 1.8 m it misses by 1 cm between a partition and an outer wall.
    - Large window: takes all cells of its bay (2 or 3) and stands in the middle.
    - Narrow window (0.84 m, 24): in a 2-cell bay it takes both cells and stands in the middle; in a 3-cell bay it takes the middle cell.
    - Joined narrow windows fill a whole bay.
  - **When a window is allowed:** the cells it takes lie in one room. This replaces "a bay split by a partition gets no window". A room of 3 cells or more can then always have a window. A room of 2 cells can at most positions, and the layout avoids the others for rooms that need one.
  - **Balconies** take whole bays.
  - In the documents: 05's Glossary, decision 9 and tuning records; `home-program.md`, Facade and Windows; `home-assets.md`, the size of the large window.

## 36: A room or flat started alone lacks its zone, its windows and its theme
- **Depends on:** 03 (who writes a building's envelope) and 05 (bays).
- **Where:** `UNDERTAKING_05.md`, decision 2, Framework (Standalone start), Config (`CnfMap.Start`), H4, H4a.
- **What:**
  - **Zone:** `CnfMapStart` has `Subtheme` and `Tags` but no zone, so a lone bathroom has the theme's look without tiles (already noted in `TODO.md`).
  - **Theme:** with several themes in the style, `Start` can't name one. The path is "picked as for a style group", so it is random.
  - **Windows:** they are cut by the builder that creates the area behind them, never by the room. A lone room has none. H4 then can't show or test a sink under a window, radiators or curtains.
  - **Bays:** a lone flat has no building to take them from.
  - **Entrance:** it is a prop, not an opening. The brief and `PathKeeper` start at the entrance, but a prop is neither a pinned passage nor an opening in the envelope.
- **Effect:** H4 and H4a, which exist so that rooms can be looked at early, show rooms that look unlike the finished ones.
- **Possible fix:** `StandaloneStart` stands in for the missing parent.
  - `CnfMapStart` gains `Theme` and `Zone`. When `Zone` is null, the builder names its usual zone for the tags (`room.bathroom` → `bathroom`).
  - It computes bays from its own area, with a facade on one side, chosen by the seed. For a room it also cuts the windows, as the room's parent would.
  - It cuts a real, closed entrance (a locked opening), or adds the prop's place to the brief as an entrance. The first needs a rule for an opening to the void, the second a new field in the brief. I recommend the second.
- **Solution:** Agreed 2026-12-26. It differs from the fix above in the zone, the entrance and the windows.
  - **Theme and zone:** `CnfMapStart` gains `Theme` and `Zone`, both optional.
    - `Theme` must be one the style can draw. Null means picked as for a group, as now.
    - `Zone` null: the builder names only its function tag (`room.bathroom` → `f.bathroom`), and the zone is the theme's zone with the same name (`bathroom`), or none when the theme has no such zone. So `room.*` builders know no zone names and stay usable by every theme.
  - **Graph:** `CnfMapStart` gains `UseGraph` (`bool?`), see 23.
    - Null (default): a room ignores the graph; a flat and everything larger uses it.
    - True: a room uses it too, and fails with `BuildFailed` if it has more than one node. For testing where goals and solutions are placed (H4).
    - False: the graph is ignored at every level of detail.
    - When it is ignored, `StandaloneStart` leaves `GraphNodeIds` empty, instead of "every node of the graph".
  - **Entrance:** a real door, cut by `OpeningCutter` like any other, not a prop. The area then sees it in its envelope, with its clearance and as a start for paths, so a room started alone runs the same code as one in a flat. It leads to the void, as a building's front door does. The cutter skips clearances on a void side.
  - **Windows:** `Demand` also reports which windows a room wants: none, small, narrow or large. The parent cuts them, whether it is a flat or `StandaloneStart`. The Windows table of `home-program.md` becomes the room builders' answers.
  - **Bays:** `StandaloneStart` picks a pattern (10) and stores it as facades on the start area (05).
  - **Walls:**
    - Room: a facade opposite the entrance if it wants a window; the other walls are partitions.
    - Flat: a facade opposite the entrance, by seed also a second one (a corner flat); the other walls are party walls.
    - Storey: facades on all sides.
    - Building: writes its own (03).
  - In 05: decision 2 (also "a room holds one node"), Framework (Standalone start, Demand, Cutting openings), Config (`CnfMap.Start`), H1 and H4. The note on the missing zone in `TODO.md` is then done.

# C. Sizes

## 20: Relative size has no upper limit, so some nodes are huge and suit no zone
- **Where:** `UNDERTAKING_05.md`, decision 6, The home theme (Zones), feedback F4; `UNDERTAKING_04.md`, `ThmZoneGraph`.
- **What:**
  - A node's floor area is its `RelScale` × 12 m². In the sweep 23% of the nodes have a `RelScale` above 4, in 43% of the levels. The largest per level is 24 at the 99th percentile and 81 at most: 288 and 972 m² for one node.
  - Every zone's size range ends at 4 or below, so 23% of the nodes suit no zone.
  - Zones with the single value 1 (`bathroom`, `storage`, `corridor`, `balcony`) accept only nodes of exactly the smallest size, a third of all nodes.
  - The hints treat a node as one room, but most nodes will be several: the median node has `RelScale` 2 and the mean 3.2, so 38 m². 04 warns about this: "such nodes may need hints at the subtheme or area level". 05 has none.
  - "How strongly a hint weighs the zone choice stays with the allotment" (F4), and the allotment doesn't say.
- **Effect:** Buildings of extreme size, and zone hints that do nothing for the larger nodes.
- **Possible fix:**
  - Recommended: limit `RelScale` in the graph index with a new `CnfMap.Scale.MaxNodeScale`, default 6 (the 90th percentile), so volume and hints still agree. Hints then choose the node's *main* room only, whose size range is open at the top for the large zones (`living`, `salon`, `attic`, `grand_hall`, `garage`); the node's other rooms come from the unit's program. A hint is a factor in the score, never a filter.
  - Or: limit growth in the graph (`ProcRelSizeResolver`). It would change graphs for all themes.
- **Solution:** Agreed 2026-12-26. Neither fix above: they treat a node as a room or a flat, which it isn't.
  - **Purpose of a node:** nodes determine the *flow of the level's playthrough*: the player going around, fulfilling goals, solving problems, reaching the exit. They don't determine rooms, flats or buildings. So a node may become a room, two rooms, half a flat, a flat, part of a storey, a whole storey, or even half a building.
    - Strict, because it is the flow: which regions connect and in what order; locks, secrecy and direction; start, exit, goals and solutions lie in their node; a node's region stays connected.
    - Free, because it is only the building: which rooms a node consists of, their size, shape and look, and how many flats or storeys it covers.
  - **No limit on node size**, and no `MaxNodeScale`.
  - **`RelSize` is a rough ratio, not an exact size.** `RelScale` × `RoomArea` is the middle of a range of allowed real sizes.
    - The range is the middle ± a share of it, a new `CnfMap.Scale.SizeTolerance`. First value 0.5, to be tuned: with `RoomArea` 12, a node of `RelScale` 1 may have 6–18 m², one of 2 may have 12–36 m².
    - Ranges overlap, so a node of 2 may end up smaller than one of 1. Only the tendency counts.
    - Inside the range there is no volume error. Outside, the score gets worse with the distance, but nothing fails. The seed sweep and the map validator report only sizes outside the range.
  - **Rooms come from the program** of the building or flat, not from nodes. The allotment lays the nodes over them as connected regions. A program needs at least as many rooms as nodes, since a finalized leaf holds at most one.
  - **`ThmZoneGraph` loses `RelSizeMin`, `RelSizeMax`, `Hub` and `DeadEnd`.** Being a hub or a dead end is a matter of position (how many other regions a node's region touches), not of the kind of room. `PoiKinds` and `Secret` stay: they say which room of a node suits a POI, and which rooms suit a secret. They are preferences, never filters.
  - **A node of several flats** also owns the public corridor between them, since flats connect only through it. Two such nodes on one storey split the corridor with a door. **A node of several storeys** also owns the core's landings between them (12).
  - Tests: a node larger than a flat, and one larger than a storey.
  - In the documents: 05's Glossary (Node), decision 6 ("one ordinary room per RelSize step"), decision 8, Allotment, Edges (Volume), the zone table, feedback F4, `CnfMapScale`; 04's decision 9 and `ThmZoneGraph`; `MAP-NOTES.md`, D5 (purpose of nodes; `RelSize` → owned volume). In code: `ThmZoneGraph`, its catalog checks and tests.

## 22: Circulation is counted twice, or not at all
- **Where:** `UNDERTAKING_05.md`, decision 6, Edges (Volume), Invariants (1); MAP-NOTES D5.
- **What:**
  - Decision 6: a building sizes itself "to the sum over its nodes, plus circulation". Graph contract: "Circulation (halls, corridors, landings) counts toward the node it belongs to."
  - It matters for small groups. A block's lobby (12 m²), one core landing with its flight (12 m²) and a 2 × 10 corridor (20 m²) take 44 m² on one storey. A node of the smallest size has 12 m².
  - By D5 every reachable cell belongs to a node, so lobby, stairwell and corridor always take some node's volume.
- **Effect:** Two builders that read different sentences compute different sizes.
- **Possible fix:**
  - Recommended: public circulation (lobby, landings, public corridor) comes on top of the nodes' volume and isn't counted in any, though its cells belong to a node. Circulation inside a unit (hall, internal corridor) counts. The volume check and the sweep's volume errors follow the same rule.
  - Since sizes are ranges now (20), the exact rule matters less, but all builders still need the same one.
  - Or: everything counts, and nodes that own public space simply have smaller rooms.
- **Solution:** Agreed 2026-12-26: circulation may count toward a node's size, but doesn't have to.
  - **Too small:** a node's rooms and circulation *together* are below its range (20).
  - **Too large:** its rooms *alone* are above its range.
  - So a node that is only a corridor is fine (a typical hub), and so is a small node that owns the lobby and a landing besides its room.
  - **Circulation** is only space shared between units or storeys: the lobby, public corridors and stair landings. A unit's own hall and internal corridor count as rooms, and so does a mansion's grand hall.
  - It is recognized by tags: `m.public`, which the lobby gets too (public corridors have it), and `f.landing` (33).
  - **A building's size** is the sum of its nodes' middle sizes plus the circulation its layout needs, as decision 6 says. The sentence "Circulation (halls, corridors, landings) counts toward the node it belongs to" goes.
  - **Floor area, not volume:** sizes are compared in m² of floor. With volume, the same room would count a third more on a mansion's 4 m ground storey than on a 3 m one.
  - The allotment's score, the seed sweep and the map validator use the same rule.
  - In the documents: 05's decision 6, Allotment, Edges (Volume) and H10 ("volume errors"); `MAP.md` and `MAP-NOTES.md` D5 (`RelSize` → owned floor area).

## 21: Most small groups can't fill even the smallest block, and large ones overflow houses and mansions
- **Depends on:** 20 (sizes are ranges, without a limit) and 22 (what counts toward a node's size).
- **Where:** `UNDERTAKING_05.md`, decision 6, Config (`CnfMapScale`), The home theme (Subthemes); `pages/home-program.md`, Buildings.
- **What:**
  - The smallest block has 10 × 10 cells and 2 storeys, 200 m². With `MaxSealedShare` 0.5, a group must fill 100 m². 44% of all groups are smaller, at least one in 49% of the levels. `block` accepts any group size.
  - `home-program.md` wants the opposite: a block "scales from one playable flat inside a mostly sealed building".
  - A house has at most 12 × 10 cells and 2 storeys, 240 m² without basement and attic. Of the groups with up to 12 nodes, 26% need more (room factor 1.2); 7.5% need more than 480 m².
  - Of the groups with 6 nodes or more, 5.5% need more than the largest mansion (36 × 20 × 3, room factor 2). For blocks it is 0.2%.
  - No rule says what happens then. The subtheme is chosen by node count (F2), which says little about volume.
  - Added after the solution of 20: with sizes as ranges (± 0.5), nodes may be larger or smaller without any error, so fewer groups have the problem, but it stays. When every node takes the top of its range, 31% of the groups are still under 100 m², in 39% of the levels. When every node takes the bottom, 7.5% of the groups for a house are still over 240 m², 1.5% of those for a mansion over its largest size, and 0.03% for a block.
- **Effect:** Limits that contradict each other in almost half of the levels.
- **Possible fix:**
  - Recommended: `MaxSealedShare` limits only what a building adds beyond its smallest size. The smallest building is always allowed, however empty; sealed space costs little. Choose the subtheme by the group's floor area (the sum of its `RelScale`) instead of its node count, so F2's range changes its meaning. A group first uses the range of its sizes (20): small groups grow to fill the building, large ones shrink. Changing floor area doesn't change the flow of the playthrough. When a group is still too large at the bottom of its range, its nodes shrink further, in proportion, which is counted as a fallback. When it is still too small at the top, the rest is sealed.
  - Or: smaller smallest buildings (one storey, a single stairwell). A block of 100 m² hardly looks like one.
- **Solution:** Agreed 2026-12-26: mostly solved by 20 and 22. One rule is added.
  - **New rule:** `MaxSealedShare` limits only buildings larger than the smallest size of their type. The smallest building is always allowed, however much of it is sealed. The cap still stops a builder from adding sealed space only for looks. H8's test "sealed share within the cap" gets the same exception.
  - **Small groups** aren't stretched beyond their range to fill a building; the rest is sealed. With circulation counted (22) and nodes at the top of their range, 14–21% of the groups still use less than half of the smallest block.
  - **Too large for the largest building:** its nodes share the floor area in proportion, below their range if needed. By 20 that fails nothing, and it isn't a counted fallback; the size report shows it. Even a house of 240 m² leaves at least 20 m² for each of its up to 12 nodes.
  - **The building type is still chosen by node count** (F2), not by floor area as proposed above: floor area is soft, but every node needs at least one room. No change to `ThmSubthemeGraph`. *(Changed 2026-12-26 with 38: size is checked as well, see below.)*
  - **Second check, added 2026-12-26 with 38:** of the types that suit the node count, one is drawn only if the group fits into its largest size at the smallest sizes allowed for its nodes (20). The builder's `Demand` knows that. Node count alone isn't enough: assuming 360 m² for a house (12 × 10 cells, three levels), 15% of the groups with up to 12 nodes are too large at their middle sizes, and 3% even at the smallest. Such a group would still fit in a house by the rule above, only cramped, so this is about a believable building, not about failing. When no type passes, the one with the largest buildings is taken.
  - In the documents: 05's decision 6, `CnfMapScale` and H8.

# D. Stairs, cores, shafts and sealed space

## 02: Internal stairs and ladders stand in rooms that don't exist yet
- **Where:** `UNDERTAKING_05.md`, decision 4 (W2), The builders (`home.house`, `home.storey.house`), Features, Framework (Pinned passages); `pages/home-program.md`, Single-family house.
- **What:**
  - `home.house` builds the internal stairs and the ladder to the attic, because they link two of its children (W2). `home-program.md` puts the stairs "in the hall", and the hall is a room that `home.storey.house` creates in a later step.
  - The table calls the internal stairs a child area of the house. Then they are not in the hall. If they are not an area, nothing says who owns their cells.
  - A `Straight` flight's box is W × 5 × 4 for a 3 m storey, so its top layer lies in the storey above. "Each flight is a feature in the lower landing's cells" can't hold for this shape, neither in a house nor in a core.
  - Pinned passages say which *node* gets the cells a feature touches. They don't say that all its cells in a storey go to one leaf, that no partition may cross them, or that the cells in front of the first and after the last step must stay free.
- **Effect:** The storey builder can run a partition through a flight (faces inside a feature's box must be empty, D2), split it between two rooms, or put a wall across the arrival cell. The stairs are then broken or can't be reached.
- **Possible fix:**
  - Recommended: stairs are always a core. A house uses `core.stairs` too, a child of the house with one landing leaf per storey, joined to the hall by an `Open` passage, so it still looks like stairs in the hall. For ladders and hatches in rooms, add a layout rule: a feature that is already there, with its approach and arrival cells, is a fixed block that lies in exactly one slot. For `Straight`, say that the upper landing owns the top layer.
  - Or: no stairs core in houses, and only the layout rule, for stairs as well. Fewer areas, but every storey layout has to work around a 5-cell block in both storeys.
- **Solution:** Agreed 2026-12-26: first fix, with additions.
  - **Stairs are always a core**, in houses too. The house reserves the cells and gives them to `core.stairs`, with one landing leaf per storey. For a `Straight` flight, the upper landing owns the top layer.
  - **It looks like stairs in the hall:** one side of each landing has no wall and is an `Open` passage to the storey. Where the flow needs the way closed, for example by a lock, that side gets a wall with a door instead.
  - **Look:** the building gives the landings their zone: `stairwell` in a block, `hall` in a house. `core.stairs` doesn't choose it.
  - **Hard rules:**
    - no partition runs through a flight, its approach cells or its arrival cells;
    - the open side or the door of a landing isn't blocked;
    - a ladder in a room, with the cell in front of it and the arrival cell, lies in exactly one slot. Ladders and attic hatches stay in ordinary rooms and get no core.
  - **Normal rule:** the open side prefers a hall or corridor. It is only a score (split into hard and normal rules, see 16), so with high degeneration, or when nothing else fits, stairs may open into a bathroom.
  - Floor area per storey: spiral 2 × 3 cells, straight 1 × 7, U-turn 2 × 6. Which fits which house is 13.
  - Tests: a house storey planned around a core and around a ladder, with no partition through either; stairs still reachable when no hall fits at the open side.
  - In the documents: 05's decision 10, The builders (`home.house`, `core.stairs`), Features, Framework (Pinned passages), H7 and H9; `home-program.md`, Single-family house (Cores).

## 04: Flats around a stair landing get doors that the storey can't cut
- **Depends on:** 02 (what a core is) and 24 (door widths).
- **Where:** `UNDERTAKING_05.md`, decision 4 (W1, W2), The builders (`home.storey.block`), Features (`core.stairs`, `core.hall`); `pages/home-program.md`, Apartment block (Access).
- **What:**
  - Point access means "2–4 flats around the stair landing on each storey". The landing is a child of `core.stairs`, the flats are children of the storey. The wall between them separates two children of the building, so by W1 and W2 the building writes it and cuts the doors.
  - The table gives flat entrance doors to `home.storey.block`, and the flats are laid out there, one step after the building has cut the doors.
  - The same holds for the grand hall: "The doors to rooms on both storeys were cut by the mansion (W2)", before `home.storey.house` has made any room.
- **Effect:** The building must decide how many flats a storey has, which nodes they hold and where their doors go, which is the storey's job. Otherwise the flats' doors have no builder.
- **Possible fix:**
  - Recommended: a storey always has a public leaf of its own (`room.corridor`, tag `m.public`), a small hallway with point access. The building cuts one opening per storey from the core into it, and the storey cuts all flat doors. This also takes the doors off the 2 × 2 landing, where an entrance door hardly fits (24). For the grand hall, the mansion cuts one door for each graph edge or node that borders the hall, and the storey treats them as pinned.
  - Or: a new write rule, that a storey may cut doors into the walls of a neighbouring core. It suits the grand hall better, but then two builders write one core's walls.
- **Solution:** Agreed 2026-12-26: first fix, made simpler by 02.
  - **Every storey has a shared leaf of its own next to the core.** The building makes one opening per storey from the landing into it, and the storey cuts all other doors.
    - Block with point access: a small public hallway, `room.corridor` with `m.public`, usually 2 × 2. Up to two doors fit on each of its three closed sides (0.84 m wide, 24).
    - Block with corridor access: the public corridor. Ground storey: the lobby. House: the hall.
  - Landing and hallway are joined by an `Open` passage without a wall, and both get the zone `stairwell` in a block, so they look like one larger landing with flat doors around it.
  - A lock for the whole storey goes between them, as a wall with a door instead of the open side (02).
  - **Grand hall:** the mansion places its doors before the storeys are laid out.
    - Which: one for each graph edge from the hall's node to a node on that storey, and at least one to rooms of the hall's own node, if it has any there. The same for the gallery on the upper storey.
    - Where: at regular, preferably symmetric places (a normal rule, 16).
    - The storey treats them as pinned passages: each leads into a room, and no partition ends at one (a hard rule).
  - Rejected: storeys cutting doors into the walls of a neighbouring core. The core's leaves might be furnished first, and a new door could end up behind a cabinet.
  - Tests: a block storey with point access and four flats; a storey behind a locked door; a grand hall with doors on both storeys, each leading into a room.
  - In the documents: 05's decision 4 (W1, W2), The builders (`home.block`, `home.storey.block`, `home.mansion`), Features (`core.stairs`, `core.hall`), H8 and H9; `home-program.md`, Apartment block (Access) and Rooms.

## 25: The forced elevator door doesn't fit its own shaft
- **Depends on:** 06 (who cuts it) and 24 (door widths).
- **Where:** `UNDERTAKING_05.md`, Across storeys, Features (Elevator shaft); `pages/home-assets.md`, Openings (`home.elevator.forced`).
- **What:**
  - The shaft is 2 × 2, so each cell of its walls touches a corner. The door is 1.0 m wide with its frame, and beside a party wall only 0.9 m is left. It never fits.
  - The passages don't work either. A passage's openings must lie between its two areas (`MapObjectChecks`), but the shaft is a third area between the two storeys. And a `Drop` needs its opening in a floor (`PassageRealization`), while the shaft's openings are in walls.
- **Effect:** The empty shaft can't be built as a vertical link.
- **Possible fix:**
  - Recommended: the shaft belongs to the edge's lower node. The edge is a `Door` passage at the upper storey, between that storey and the shaft, one-way when the shaft has no ladder. The lower door is architectural, inside the node. The door is 0.86 m wide with its frame, like the others.
  - Or: leave empty shafts out of 05. Every shaft is sealed, and hatches with ladders remain. Less to build, and `core.elevator` isn't needed at all (06).
- **Solution:** Agreed 2026-12-26: empty shafts stay, and the building makes them itself (06).
  - **What a shaft is in the graph is free** (20): it may realize an edge, be part of a node, or be a node of its own.
    - *Edge:* a way between two storeys, such as a one-way passage down. In the data its cells still belong to one of the edge's two nodes, since every reachable cell has a node (D5); for a one-way edge, to the lower one. The edge is the `Door` passage at the other node's door.
    - *Part of a node:* a tall, narrow room of the node. Each of its edges to other storeys may get a door there, so one shaft can serve several storeys.
    - *Node of its own:* a small hub between storeys. In 05 only for a node without POIs, since no room builder furnishes a shaft.
  - **Direction:**
    - a ladder over the whole height: both ways. It is within reach of every open door;
    - no ladder, or a ladder with a gap too large to cross upwards: one-way, down (`PassableFrom` on the door).
  - **Which edges:** without conditions and not secret, since a jammed open door blocks and hides nothing. A shaft passes storeys without touching them, so it suits edges that skip a storey (12).
  - **Doors:** the window trick of 10. The door takes both cells of the 2-cell wall (rect 2 × 3) and stands in the middle: 1.4 m clear, 1.6 m with its frame (first values). Between two party walls 1.8 m are free, between two outer walls 1.7 m, so it always fits with some wall to spare. The closed elevator door has the same size and place; it is an opening too (07).
  - Storeys the shaft doesn't serve get closed doors.
  - Tests: a shaft for an edge that skips a storey; one with doors on three storeys; a drop without a ladder and one with a gap, both one-way; the door between every pair of wall types.
  - In the documents: 05's Across storeys (Other vertical links), Edges (Passage kind by situation), Features (Elevator shaft), H7 and H8; `home-assets.md`, `home.elevator.forced`, `home.ladder.metal` and the closed elevator door.

## 06: The elevator shaft's form and doors are decided by the building, not by `core.elevator`
- **Depends on:** solve together with 25, whose second option drops empty shafts and `core.elevator`.
- **Where:** `UNDERTAKING_05.md`, The builders (`core.elevator`), Features (Elevator shaft); `img/builder-tree.svg`.
- **What:**
  - The table lets `core.elevator` expand into "a sealed shaft behind closed doors, or an empty shaft", and write "its forced-open doors when empty".
  - Sealed means the role `Reserved`. A role is set only when the area is added (`AddArea`); no editor call changes it later. So the building decides the form.
  - The doors lie between the shaft and a storey, two children of the building, so by W1 and W2 the building cuts them.
  - What is left for the builder is the ladder of an empty shaft. The picture shows `core.elevator` on a sealed shaft, but "none (Reserved)" on a sealed flat.
- **Effect:** `core.elevator` can't do what the table says. Followed literally, it would need a child area just to be sealed.
- **Possible fix:**
  - Recommended: the building adds the shaft as a `Reserved` leaf without a builder, or as a playable leaf with `core.elevator`, which then is a leaf builder (ladder, dressing of the shaft). The building cuts the forced-open doors. Table, Features and picture follow.
  - Or: drop `core.elevator` in 05 and let the building place the ladder too.
- **Solution:** Agreed 2026-12-26: second fix. `core.elevator` goes.
  - The building creates the shaft as one leaf, sealed (`Reserved`) or empty, places its doors and its ladder (W2), and finalizes it in the same step.
  - Closed elevator doors are real openings that nobody can pass, cut by the building (07).
  - A builder for shafts may return with working elevators and their cabins.
  - In the documents: 05's The builders (table), Features, Framework (`home.elevator.forced` becomes a need of `home.block`), H7; `builder-tree.svg`; `home-assets.md` (`home.ladder.metal` is picked by the building).

## 11: Half of the edges between storeys can't use the stairs
- **Depends on:** 02 and 04 (what a core is and where its doors are). Decide together with 12.
- **Where:** `UNDERTAKING_05.md`, Graph contract, Across storeys (Core landings), Edges (Passage kind by situation, One-way edges).
- **What:**
  - "The flight between two landings realizes that edge". But locks and secrecy live on openings, and a flight has none. `PassageKinds.AllowsDirection` also refuses one-way `Stairs` and `Climb`.
  - Measured on the 10,000 graphs of the last sweep, with storeys of 200 m²: 32% of the edges between storeys have conditions and 16% are secret.
  - A one-way edge that leads up has no solution at all: "between storeys, a drop" only leads down. It occurs in 1.6% of the levels.
  - A secret link across a slab needs a hatch, but the ladder below it shows where it is.
- **Effect:** Locked doors between storeys lose their lock, or the rule about copying conditions (invariant 5) fails.
- **Possible fix:**
  - Recommended: a flight realizes only an edge without conditions, secrecy and direction. For any other edge, the next landing keeps the node of the landing before it, and the edge goes on the core's door to that storey. A door can carry all three, and it can be one-way upwards. Where that breaks the walk for the storeys above, a hatch with a ladder carries the lock (its `Hatch` can). Secret links across a slab are only used from above.
  - Or: a wall with a door across the stairwell at such a landing. It keeps the walk, but needs a longer core.
- **Solution:** Agreed 2026-12-26. It replaces the first fix and improves the second: stairs can be closed by a **grille with a gate**, as in many apartment blocks.
  - **Where an edge between storeys goes**, depending on what the flow needs:
    - *a gate at the foot of a flight* closes off everything above;
    - *a door between landing and hallway* (02, 04) closes off only that storey, and the stairs go on;
    - *an open flight* for an edge without conditions, secrecy and direction, or inside one node.
  - **The gate:**
    - The grille stands on the faces between the landing and the flight's first step, one cell wide, with the gate in it. The flight behind it belongs to the upper node, so the gate lies on the border between the two nodes and the edge is an ordinary `Door` passage. The flight itself is then architectural.
    - It carries conditions, and direction either way (`PassableFrom`), so one-way edges upwards work too.
    - Nobody can climb around it. In a `UTurn`, the flight from below ends beside the gate, so the gap between the two flights is closed by bars up to the ceiling: a second stairs asset, named through `LilFeature.Asset`. The open sides of other shapes are closed by the grille or a wall.
    - In a house it is a normal door at the foot of the stairs, with walls along the flight, instead of a grille (a normal rule, 16).
  - **Secret edges** never use a gate, since a grille hides nothing. They get a secret door between landing and hallway, or a hatch used from above, because a ladder below would show it.
  - **Nodes and landings:** a node may own the whole stairwell, with other nodes branching off on several storeys. The allotment prefers that, since it is the natural hub (20). The walk rule stays only for the flights: two landings hold the same node, or the two ends of an edge. Otherwise the flight between them is sealed (07).
  - **Assets:** boundary type `wall.bars` (blocks movement, see-through) with its panel, a gate (`Doorway`, 1 × 3), and the U-turn stairs with a closed gap. The cellar cage's `wall.mesh` and `home.door.cage` are close to them.
  - For the later map check (06): a staircase connects only its foot and its arrival cells, not every cell of its box.
  - Tests: a block with a locked gate, whose upper storeys can't be reached without the solution; a one-way gate upwards; a locked storey door with open stairs beside it; a secret storey door; a node that owns the whole stairwell.
  - In the documents: 05's Across storeys (Core landings), Edges (Passage kind by situation, One-way edges), Features (`core.stairs`), H3, H7 and H8; `home-assets.md`, Boundary types, Openings and Features; `stairwell.svg`.

## 07: Closed-door props and barricades have no builder that may place them
- **Depends on:** 11 (which flights are sealed: by its solution, only those between two nodes without an edge).
- **Where:** `UNDERTAKING_05.md`, Glossary (Sealed space), decision 4 (W4), Sub-builders (`Barricade`), Across storeys, Features (Elevator shaft).
- **What:**
  - W4: "only leaf builders place furniture, props, POIs and lights, and only in their own cells. Splitting builders place only reservations, such as opening clearances."
  - The door of a sealed flat, the closed elevator doors "on each landing" and the junk of a `Barricade` are props. The builders that know where they belong are the storey, the building and `core.stairs`, which all split.
  - No leaf builder is given the job. A corridor sees a sealed neighbour in its envelope, but not where that flat's door should be, nor that a flight is sealed.
  - `DoorDressing` is fine: its doormats stand in the public corridor, a leaf, beside doors that are already cut.
- **Effect:** Sealed flats without doors, elevators without doors, and open flights where the graph has no edge, so the player can take a way the graph doesn't have.
- **Possible fix:**
  - Recommended: W4 gets one exception: a splitting builder places the props that stand for structure (closed doors, barricades), in the same step as the wall or flight. This works in the data, since an entity belongs to whichever area owns its cell at the time (`AddEntity`). Leaf builders see them in the brief and keep them.
  - Or: the splitting builder leaves a reservation with a tag, and the leaf builder puts the prop there. W4 stays pure, but every leaf builder that can border sealed space must know the tags.
- **Solution:** Agreed 2026-12-26: whoever seals something also closes it, in the same step. Sealed entrances must look like real ones, so they *are* real ones. No props, and no exception to W4.
  - **Closed doors** of sealed flats and elevators are ordinary openings that nobody can pass: `EnOpeningPass` gains `None` (passable from neither side).
    - The builder that seals the area cuts them with `OpeningCutter`, as it already cuts closed windows (W3). So they get the same assets, variants, fit, number plate and clearance as any other door, and the corridor's builder puts doormats at them without knowing the difference.
    - Why not a prop: it would hang on the wall instead of standing in it, need its own copy of every door that can be sealed, and be missing on the other side, for example inside an empty shaft.
    - The opening has no passage and no locks. The game and the map checks read `None`; the player learns it by trying the door.
    - A passage's opening can't be `None`; the editor and the validator refuse it.
  - The entrance of a room or flat started alone (36), and the front door of a building that isn't the exit, are `None` too. So is a kitchen's vent (19).
  - **Sealed stairs:** a grille without a gate (`wall.bars`, 11), placed by `core.stairs`; in a house a plain wall. Unlike junk it is a real wall in the map. Junk in front of it is ordinary clutter of the landing. The sub-builder `Barricade` goes.
  - Tests: a sealed flat's door uses the same asset as a playable flat's; no way leads through it; a passage with a `None` opening is refused; a sealed flight can't be passed.
  - In the documents: 05's Glossary (Sealed space), decision 4 (W3), Across storeys (Core landings), Sub-builders, Features, open question 10, H1, H7 and H8; `home-assets.md`, the tag `g.sealed` (only for dressing now) and Public spaces; `MAP-NOTES.md` ("What can be one-way"). In code: `EnOpeningPass`, `MapRules`, the editor and the validator.

## 12: The rule for storeys doesn't keep edges between neighbouring storeys, and ignores nodes larger than a storey
- **Depends on:** 11 and 20 (nodes have no size limit, so one may cover several storeys).
- **Where:** `UNDERTAKING_05.md`, Across storeys (Layers to storeys); H8, Tests ("every edge between storeys is adjacent").
- **What:**
  - "Consecutive layers go to consecutive storeys, by volume. A layer may spill into the next storey, and the next layer starts where the previous one ended." Then: "So every edge joins nodes on the same or adjacent storeys." The conclusion is wrong: when one layer fills storeys 1 and 2 and the next fills 2 and 3, an edge can join storeys 1 and 3.
  - Simulated on the sweep's graphs: with 200 m² for nodes on each storey, 17% of the levels have such an edge; with 100 m², 43%.
  - A node belongs to one storey in this rule, but some are larger. With 200 m² per storey that is so in 2.7% of the levels. The largest storey of a block has 48 × 14 = 672 m²; the largest node in the sweep would need 972 m².
- **Effect:** Edges without a stairway, solved by portals; H8's test fails on real graphs.
- **Possible fix:**
  - Recommended: place nodes one by one, each on a storey at most one away from all its placed neighbours, and take the storey with the most room. An edge that still spans more is a counted fallback: it uses the core, whose landings in between take one of its nodes, or else a portal. A node may take several storeys, joined by the core, whose landings between them it owns. By the solution of 20 that is a normal case, not a fallback.
  - Or: keep the rule, call the conclusion wrong, and accept the portals.
  - Added after the solution of 25: before a portal, an edge that skips a storey uses the stairwell, if one of its nodes owns the landings between (solution of 11), or an empty elevator shaft, if the building has a shaft and the edge has no conditions and isn't secret. In a simulation, one shaft per building takes over about a third of these edges.
- **Solution:** Agreed 2026-12-26: nodes are spread over the storeys so that few edges need a way up, instead of by their distance from the entrance.
  - **`VerticalAllotment`** tries several ways to spread the nodes and keeps the best, as `NodeAllotment` does. Deterministic: the tries come from the area's seed. Their number is framework tuning.
    - Connected nodes stay on the same storey where possible. A node may cover several storeys (20).
    - The score counts the edges that stairs and shaft don't cover. Edges that skip a storey count much more. Storeys filled beyond their size cost too, but only softly (20).
    - Nodes with an entrance get a room on the storey of that entrance, which `level` has chosen (17). A front door to the outside is on the ground storey. Dead ends may still go to the basement or the attic.
  - **How an edge between storeys is realized**, in this order:
    1. the stairwell: a flight, a gate, or the door of a storey (11). It also serves an edge that skips a storey, when one of its nodes owns the landings between;
    2. an empty elevator shaft, if there is one and the edge suits it (25);
    3. between neighbouring storeys, a hatch with a ladder, or a hole for a one-way edge down;
    4. an edge that still skips a storey: one of its nodes also gets a small room on each storey between, with ladders up and down. The room belongs to that node, so the flow doesn't change;
    5. a portal, only when no such room fits.
  - The last two are counted as fallbacks.
  - Simulated on 10,000 graphs, storeys of 150–300 m², for buildings with more than one storey: 0.9–1.0 edges per building are left after stairs and shaft (1.5–1.7 with 05's rule), and 3–6% of the buildings have an edge left that skips a storey (7–13%).
  - Tests: H8's "every edge between storeys is adjacent" goes. Instead: every edge between storeys has a way the player can walk or climb; no portals in the graphs of `GraphFixtures`; an edge that skips a storey through each of the ways 1, 2 and 4; a node larger than a storey.
  - In the documents: 05's Across storeys (Layers to storeys, Core landings, Other vertical links), Allotment (Fallbacks), Framework (Tuning), H1 and H8.

## 13: Several core sizes don't work out
- **Depends on:** 02 (stairs in a house).
- **Where:** `UNDERTAKING_05.md`, decision 10, Features; `pages/home-program.md`, Buildings, Rooms (Grand hall), Windows (Stairwell); `pages/home-assets.md`, Features.
- **What:**
  - **Grand hall:** 6 × 8 cells. Its staircase is 7 long (4 m storey, `StairRules`), plus one cell to step on and one on the gallery to arrive: 9 cells. It doesn't fit.
  - **House:** a `Straight` flight needs 5 + 2 = 7 cells in a row, the whole side of the smallest house (7 × 7). A typical hall has 2 × 3.
  - **Block with a corridor:** the core is 6 deep and the corridor 2, so a block 10 deep has 2 cells left on the other side, too few for any main room. Flats of equal depth on both sides need 14.
  - **Stairwell window:** "at the half landing", which lies 1.5 m above the storey. Windows sit in rows 1–2, so the half landing cuts across the window.
  - **Attic:** decision 10 says "An attic is reached by a hatch plus a ladder." The mansion's service stairs run "from the basement to the attic".
  - **Spiral through 4 m:** Features mentions "a taller `Spiral`" and the mansion may use one, but no such asset is listed.
  - `Straight` has "W = 1 or 2", and three lines further the grand staircase is "3 or more wide".
  - All other stair boxes were checked against `StairRules` and are right.
- **Effect:** Cores that can't be placed at the sizes the program names.
- **Possible fix:**
  - Grand hall at least 6 × 10.
  - House: `Spiral` below 9 cells of length, `Straight` or `UTurn` above.
  - Corridor access from 12 deep (4 + 2 + 6), point access below.
  - Stairwell windows in rows 2–3; the core has no slab there.
  - Attic: hatch and ladder in houses, service stairs in mansions.
  - Add `home.stairs.spiral.4`, or allow only `UTurn` through a 4 m storey. Write W = 1 to 4.
- **Solution:** Agreed 2026-12-26. Minimum sizes are hard rules, since stairs can't be built below them. Which stairs a builder picks when several fit is a normal rule (16).
  - **Added 2026-12-27 with 08:** they are hard for the stairs, not for the building. A building too small for its usual stairs takes smaller ones or a ladder; it isn't refused.
  - **Grand hall:** at least 6 × 10 cells: 1 to step on, 7 of stairs, and a gallery 2 deep.
  - **House:** the builder picks stairs that fit. A `Spiral` core (2 × 3) fits every house; a `Straight` one (1 × 7) is preferred only from about 9 cells of length, so it doesn't take a whole side.
  - **Block, depth:**
    - corridor access from 12 cells: core 6, corridor 2, flats 4;
    - point access from 10 cells with 2 flats per storey: core 6, hallway 2 (04), the rest belongs to the flats beside it. A third or fourth flat behind the hallway from 12.
  - **Stairwell window:** in rows 2–3 of the storey the flight starts from, one per flight, so it stands about 0.8 m above the half landing. It crosses the line between two storeys, where the core has no slab. No window above the last flight.
  - **Attic:** a stairwell that reaches it leads there, otherwise a hatch with a ladder. Usually stairs in a mansion, a ladder in a house. Decision 10's sentence "An attic is reached by a hatch plus a ladder" goes.
  - **4 m storeys:** `UTurn` (2 × 5 × 4) or `Straight`. No tall `Spiral`; "a taller `Spiral`" goes from Features.
  - **Service stairs through a 4 m and 3 m storeys** *(found in this discussion)*: a flight of 5 cells below ones of 4 would leave an open gap one cell deep behind every upper flight. So all flights of one stairwell have the length of the longest, and the 3 m ones get a deeper half landing (`StairRules` gives only the least length). New asset: `home.stairs.uturn.3.long`, 2 × 5 × 3.
  - **Width** of a `Straight` flight: 1 to 4.
  - Tests: every core at its smallest size, in the smallest building that may have it; a stairwell through a 4 m and two 3 m storeys without a gap; the stairwell window at every half landing.
  - In the documents: 05's decision 10, Features, H7–H9; `home-program.md`, Buildings, Windows (Stairwell), Rooms (Grand hall); `home-assets.md`, Features.

# E. Graph and layout

## 17: The nodes of a group often don't hang together, and a building can have several entrances
- **Where:** `UNDERTAKING_05.md`, Across storeys, Allotment (step 2), Invariants (2), The builders (`level`); `UNDERTAKING_04.md`, decision 9.
- **What:**
  - Nodes are placed "breadth-first from the entry node". That reaches only nodes connected inside the building.
  - 04 calls groups that aren't contiguous a "last resort". Measured, they are common: with many themes, 30% of the groups (4,148 of 13,602) fall apart into separate parts, in 71% of those levels.
  - 05 speaks of one entry node, "the node at the front door". A level with several groups has 4.8 edges between groups on average, so a building usually has several pinned doors, on storeys that `level` must choose before the building has any.
- **Effect:** Nodes that are never placed, or are placed without a way to them.
- **Possible fix:**
  - Recommended: the allotment starts from all pinned doors at once. Each connected part of a group is placed for itself, around its own doors, and walls separate the parts. `level` cuts all doors between buildings on the ground storey, or gives only the wall and lets the building with the lower id choose the place. Add a group in two parts to `GraphFixtures`.
  - Also possible, as a task of its own: let `ProcNodeStyle` make connected groups wherever the graph allows it. That improves themes in general, but doesn't replace the rule, since hand-made graphs can still have such groups.
- **Solution:** Agreed 2026-12-26: groups needn't hang together, and a building may have several entrances.
  - **Separate parts of a group share one building** without a way between them: walls between nodes without an edge, a grille on the stairs (11). For the flow that is fine: the player leaves a building, passes through another and comes back into a part that couldn't be reached before. `ProcNodeStyle` isn't changed. Making each part a building of its own was measured and is worse (portals in 42% of the levels instead of 30%).
  - **Placing nodes starts from all entrances at once** instead of one front door. That reaches every node: in 13,602 generated buildings every separate part has a door to another building. A part without any entrance (hand-made graphs) starts from its first node by id.
  - **`level` places the ways between buildings before it creates the buildings**, as a mansion does for its grand hall (04).
    - It knows from `Demand` roughly how high each building gets, and gives each edge a storey whose floor is equally high in both buildings: the ground storey first, spread over more storeys when there are many. Edges of the same node go to the same storey where possible. These are normal rules (16).
    - A building has 2.4 entrance nodes on average, one in ten more than 4.
    - The building treats them as pinned passages: the edge's node gets at least one room there, on that storey. A node may cover several storeys (20).
    - The front door to the outside, if there is one, stays on the ground storey.
  - **Two forms**, chosen for each pair of neighbouring buildings:
    - *Touching:* a door in the shared party wall. Only between floors of equal height.
    - *With a gap:* a **skybridge**, an enclosed corridor in the air, on any storey both have; on the ground storey it is a connecting passage. The sides facing each other are then ordinary facades with bays and windows, so detached houses and mansions become possible. The bridge takes the place of a window.
    - *Floors of different height* *(added 2026-12-26, the user's idea)*: a mansion's ground storey is 4 m, a block's 3 m, so their upper floors differ by 1 m. A skybridge can join them with **stairs or a ramp inside**. The stairs need 2 cells of length (6 risers) and a free cell at each end, so the bridge is at least 4 cells long. In a longer bridge a ramp may take their place (first value: from 6 cells of ramp). They are features inside the bridge's one leaf, so they need no passage of their own. It comes with the mansion (P10), with assets for the short stairs and the ramp.
  - **The skybridge** is a leaf area, a child of `level`, 2 cells wide, with its own floor, roof, walls and windows, written by `level` (W1) and furnished by `room.corridor` with `m.public`. It belongs to one of the edge's two nodes, and the edge is the `Door` passage at the other node's end, so it can have conditions, secrecy and direction. "Everything outside is void" stays: a bridge is an enclosed room.
  - Tests: `GraphFixtures` gets a group in two parts and a building with several entrance nodes; a door on an upper storey; a skybridge with a locked door; one between floors that differ by 1 m, with stairs and with a ramp; two edges between the same two buildings.
  - In the documents: 05's Non-goals (outside the buildings), The builders (`level`), Allotment (step 2), Across storeys, H1, H8 and H10; `home-program.md`, Buildings; 04's decision 9 (groups that aren't contiguous are common, no "last resort"). `builder-tree.svg` shows a bridge too.

## 18: A single row of buildings needs portals in most levels with three or more groups
- **Depends on:** 17 (where doors between buildings go).
- **Where:** `UNDERTAKING_05.md`, The builders (`level`), H10, Done when ("portals stay rare").
- **What:**
  - In a row a building has at most two neighbours. An edge between groups that aren't neighbours becomes a portal.
  - Measured with the best possible order of each row: 60% of the levels with three or more groups still have such an edge. That is 30% of all levels with many themes, and 11% of all edges between groups.
  - The text doesn't say that the row's order is chosen at all.
- **Effect:** Portals are ordinary, not "deliberate wrongness, the last resort".
- **Possible fix:**
  - Recommended: choose the order with the fewest such edges (at most 5 groups, so all orders can be tried), and accept the rest as portals in 05. Set the target in "Done when" to match.
  - Or: place buildings on a grid of two rows, so each can touch up to three or more others. Fewer portals, but party walls on more sides, and fewer facades for windows.
- **Solution:** Agreed 2026-12-26: buildings stand in one row, or in **two rows facing each other across a gap**, joined by skybridges (17).
  - In two rows a building reaches those beside it in its row (a door or a skybridge) and those across the gap (skybridges). The two rows never touch, so the facades along the gap keep their windows.
  - **Choosing:** at most 5 groups, so `level` tries every order in one row and in two, and counts the edges between buildings without a direct way. The fewest win; among equals the seed decides, so single rows still occur.
  - `level` shifts the buildings along the gap so that those with an edge face each other, with enough overlap for their bridges.
  - **Edges without a direct way:** a skybridge that runs along inside the gap, past the buildings between, on a storey where the gap is free. Bridges that cross use different storeys.
  - **A portal** only when that doesn't fit either. It is counted as a fallback.
  - **Target for "Done when":** portals in at most 1% of the seed sweep's levels.
  - Measured on 4,998 levels with several groups: without a direct way are 10.7% of the edges between groups in one row (30% of the levels), but 0.4% in two rows (1.6% of the levels), before corridors along the gap. With 2 or 3 groups (82% of these levels) every pair has a direct way. The figures assume that buildings can always be shifted to face each other as needed; very short ones may not overlap enough.
  - Rejected: bridges over a lower building in a single row. Most buildings are about equally low, so it helps only when others get a sealed storey more.
  - Tests: hand-made graphs with 2 to 5 groups; five groups that all have edges to each other; crossing bridges on different storeys; every pair of neighbours overlaps enough for its bridges.
  - In the documents: 05's The builders (`level`), H10 and Done when; `home-program.md`, Buildings.

## 16: The rules for a home's layout and the rules of the graph contradict each other
- **Where:** `UNDERTAKING_05.md`, Allotment (step 4), Invariants (3), H6 Tests; `pages/home-program.md`, Circulation rules; `img/node-allotment.svg`.
- **What:**
  - Home: "The hall reaches the living room, the bathroom or WC, and either every bedroom or an internal corridor that does." Graph: nodes without an edge get a wall between them.
  - For a chain A–B–C–D no hall can reach all rooms: the third and fourth node are reached only through the second. H6 tests that no bedroom lies behind another, but nothing makes the allotment avoid it.
    - Corrected 2026-12-26: a bedroom behind a bedroom isn't always forced, as this said before. Hall → living room → kitchen → bedroom is a chain too. It is forced only when the nodes passed through have nothing but bedrooms to use, or when the last node gets two bedrooms without a corridor between them.
  - "Graph edges may add doors these rules wouldn't" covers only half of it. The graph also forbids doors.
  - The picture breaks the rule itself: its only bathroom is reached only through the locked bedroom.
- **Effect:** H6's circulation test can't pass for every graph, and the allotment doesn't know which rule wins.
- **Possible fix:**
  - Added after the solution of 02: **layout rules are split into hard and normal ones**, for all builders.
    - **Hard** rules always hold, because the level doesn't work without them: the flow (order, locks, secrecy, direction, a node stays connected) and what is physically needed (stairs can be entered and left, no wall runs through them).
    - **Normal** rules describe what a sane building looks like: the circulation rules, stairs open into a hall, the WC lies near the entrance. They never forbid a layout, they only change its score.
    - All scores of normal rules go through one shared weight. In 05 it is always full. A later undertaking lets it fall with degeneration, without touching the builders: "Layouts that no sane architect would make" (`DEGENERATION.md`) belong to the noticeable effects. So 05's "05 reads degeneration only through selection" stays true, but its layouts are ready for it.
    - When no normal layout fits, the best odd one is built instead of failing.
  - Recommended: the graph wins between nodes, because it is the flow of the playthrough and the layout is only the building (20). The circulation rules are normal rules, so they only add to the score, inside a node as well as between nodes. The node that owns the hall gets a bathroom or WC too, when the flat has one. H6 tests circulation with one node and with a hub; a chain only has to keep the invariants. In the picture the bathroom goes to node A.
  - Or: the flat's hall and bathroom always belong to the entrance node, and every other node becomes one self-contained part behind its door. Clearer, but it needs larger flats.
- **Solution:** Agreed 2026-12-26: first fix, with the split into hard and normal rules, and with these additions.
  - **The graph wins between nodes.** Nodes without an edge get a wall between them, even where a sane flat would have a door. The circulation rules are normal rules: they only add to the allotment's score, inside a node as well as between nodes.
  - **Pass-through rooms** (normal rule, replaces "No bedroom is reached only through another bedroom or a bathroom"): a room that must be crossed to reach another one is preferably a hall, corridor, living room, dining room or kitchen. Bedrooms, bathrooms, WCs and storage are preferably dead ends. An en-suite bathroom behind its bedroom is fine.
  - **Bathroom** (normal rule): the flat's bathroom or WC is reached from the hall without crossing a bedroom, a lock or a secret door. So it prefers the node that owns the hall. When that node is too small, it goes elsewhere: an only bathroom behind a locked door is odd, but playable.
  - Rejected: hall and bathroom always in the entrance node, every other node a self-contained part. It ties nodes to rooms again (20) and needs larger flats.
  - Tests (H6):
    - one node, a hub, and a chain of four, each in a flat with enough suitable rooms: the circulation rules hold;
    - a flat where no sane layout is possible: it is still built, and the invariants hold;
    - no test expects sane circulation from every graph.
  - In the documents:
    - 05's Allotment (Procedure, steps 2 and 5), a new part on hard and normal rules for all builders, and H6;
    - `home-program.md`, Circulation rules: "Graph edges may add doors these rules wouldn't" becomes "the graph decides the doors between nodes, and these rules only score";
    - `node-allotment.svg`: the bathroom goes to node A, with a door from the hall and a wall to the bedroom. A then has 35 floor cells and C 20, both inside the range for `RelSize` 2 (12–36 m²).

## 19: Gaps in the table of passage kinds
- **Depends on:** 07 (`None`), 24 (narrower secret doors).
- **Where:** `UNDERTAKING_05.md`, Allotment (steps 3 and 4), Edges (Passage kind by situation), Framework (Test hooks).
- **What:**
  - **`Open`:** "an edge with conditions or a secret edge never lands there". A one-way edge can't either (`PassageKinds.AllowsDirection`). And two nodes *without* an edge must not meet there: with no wall, the way is open. So a kitchenette must belong to the living room's node, or to one joined to it by a plain edge.
  - **Arches:** "an arch between living and dining" realizes a `Door`. An arch has no leaf, so it can't be locked, secret or one-way.
  - **`Vent`:** listed for "degenerated, secret", but no rule ever picks it, and no phase tests it.
  - **Two edges between the same nodes:** 40% of the levels have some. Each needs a door of its own, which is unusual where rooms share one short wall. `GraphFixtures` has no such graph.
- **Effect:** Open ways the graph doesn't have, and locks on openings without a door.
- **Possible fix:**
  - `Open` and arches only inside a node or for a plain edge (no conditions, not secret, two-way).
  - Leave `Vent` out of 05, or name it as a fallback for secret edges where no secret door fits.
  - Add to `GraphFixtures`: two edges between the same nodes, and the secret loop (A to S and back, both one-way).
- **Solution:** Agreed 2026-12-26: first fix, with `Vent` left out of 05 as a passage, and with additions.
  - **`Open` and arches** have no leaf, so they can't be locked, secret or one-way. They are allowed only inside a node, or between two nodes joined by a plain edge (no conditions, not secret, both ways). This is a hard rule (16), since it is about the flow. So a kitchenette belongs to the living room's node or to one joined to it by a plain edge; otherwise it gets a wall.
    - The map check doesn't find a locked, secret or one-way arch today. The editor and the validator refuse it.
  - **`Vent` is no passage in 05.** Secret edges don't need it: with the narrower bookcase and wardrobe doors (24) and the panel door, every wall that takes an ordinary door also takes a secret one. The kind stays in the data for later, for example for degeneration.
    - **Vents as decoration:** an internal kitchen gets a vent instead of a window. A `Vent` opening can be crawled through (`OpeningKinds`), which would be a way the graph doesn't have. So it is an opening nobody can pass (`None`, 07).
  - **Two edges between the same nodes** each get a passage of their own. In the measured graphs all of them are chokepoints, so one wide opening can't stand for both.
    - Normal rule (16): the two edges prefer different pairs of rooms, such as hall–kitchen and living room–kitchen, as in real flats. Two doors in the same wall are the odd fallback.
    - For a secret loop this also keeps the way out from giving away the way in.
    - Measured on 10,000 graphs: 40% of the levels have such a pair, and no pair has more than two edges. 64% of the pairs are two plain edges, 32% two locked ones, always with the same locks, and 4% a secret loop (in and out, both one-way).
  - Tests:
    - `GraphFixtures` gets two plain edges between the same nodes, two edges with the same lock, and the secret loop (A to S and back, both one-way);
    - nodes without an edge, or with a locked, secret or one-way one, never meet at an `Open` passage or an arch;
    - a locked, a secret and a one-way arch are refused;
    - no way leads through a kitchen's vent.
  - In the documents: 05's Allotment (steps 3 and 5), Edges (Passage kind by situation), Framework (Test hooks), H1 and H6; `home-assets.md`, `home.vent.grille`; `home-program.md`, Windows (Kitchen). In code: `MapRules`, the editor and the validator.

## 23: Builders must work without a graph, but a room without a node must be sealed
- **Where:** `UNDERTAKING_05.md`, Framework (`Graph`), Allotment (Leftovers), Invariants (1).
- **What:** The graph "is never null but may be empty", and "a builder then works without nodes". But slots without a node "are sealed (`Reserved`) or merged into a neighbour of a node", and invariant 1 says "A leaf without a node is `Reserved`." With an empty graph everything would be sealed.
- **Effect:** An empty map for hand-made maps without a graph.
- **Possible fix:** With an empty graph the allotment is skipped: every slot is an ordinary room without a node, all neighbours in the program get their doors, and invariants 1 to 6 don't apply. `StandaloneStart` treats an empty graph like one node without POIs.
- **Solution:** Agreed 2026-12-26: building without nodes is a case of its own, for an empty graph and for an ignored one.
  - **A room started alone ignores the graph**, whatever its size: no graph but a single node fits into a room. It gets no nodes, no start, exit, goals or solutions, and no locks. Uses: tests, debugging, and special purposes in the game, such as the planned main screen, where rooms generated on the spot are seen through cracks in the darkness.
  - `CnfMap.Start.UseGraph` (36) can change that, for example for flats without a graph.
  - **Without nodes:** the allotment is skipped, every slot is an ordinary room, neighbours get the doors the program wants, and invariants 1 to 6 don't apply. So "A leaf without a node is `Reserved`" holds only when the area above it has nodes.
  - The graph is still generated and stays in the world, but no area refers to it. A map whose root area has no nodes isn't tied to the graph: the later check of map against graph (`MAP-NOTES.md`, 06) skips it.
  - "A one-node graph is the graph-free case" goes: a one-node graph has a start and an exit, a map without nodes has neither.
  - Tests: a room started alone with a large graph builds a normal room, without POIs; a flat with an empty graph and one with `UseGraph` false have all their rooms and doors, and nothing is sealed.
  - In the documents: 05's Goals, decisions 2 and 5, Framework (`Graph`, Standalone start), Allotment (Leftovers), Invariants, H1, H4 and H6; `MAP-NOTES.md`, 06.

# F. POIs and furnishing

## 14: A node can span several rooms, and nothing says which of them gets its POIs
- **Where:** `UNDERTAKING_05.md`, decision 5, Allotment, Edges (POIs), Invariants (6); decision 8 (zone hints).
- **What:**
  - Each POI is placed "by the room builder holding its node". A node "can span a hall, a living room and a kitchen", so three builders hold it.
  - The editor refuses a second entity for the same POI (`AddEntity`, `MapEntityPoiDuplicate`), so the second room fails.
  - The rooms can't settle it among themselves: depth differs, so a lobby is furnished before the rooms of a flat exist.
  - The zones' POI hints name suitable rooms, but only for choosing a zone. In the sweep a node has up to 5 POIs, and in 23% of the levels the start node also holds a goal, so one room rarely suits them all.
- **Effect:** An exception in the second room, or POIs in the wrong room (an exit in the bathroom).
- **Possible fix:**
  - Recommended: the allotment hands down POIs as it hands down nodes, in a new list `LilMapArea.PoiIds`. When a node is split over several slots, each POI goes to one of them, by the zones' hints, then size. A node's POIs are spread over its slots where possible, so the player has a reason to walk through all of the node (its purpose, see 20). A room places exactly the POIs in its list. `MapObjectChecks` can check that the lists of children add up to their parent's.
  - Or: the node's largest leaf takes them all. No new field, but the choice needs all leaves to exist, which isn't so in every order.
- **Solution:** Agreed 2026-12-26: first fix, with rules for the choice.
  - **`LilMapArea.PoiIds`**, sorted, next to `GraphNodeIds`. Whoever hands nodes down to children (level, building, storey, flat) hands down their POIs in the same step. `StandaloneStart` fills the list of the start area, or leaves it empty when the graph is ignored (23, 36).
  - A node in only one child passes all its POIs to it. A node split over several children gives each POI to exactly one of them.
  - A room places exactly the POIs in its list. It must be able to hold several.
  - **Hard rules:**
    - every POI ends up in exactly one leaf, and that leaf holds the POI's node;
    - never in an elevator shaft (25) or in sealed space. So the allotment gives every node with POIs at least one room that can hold them;
    - a room can hold POIs only when it has floor cells that no door needs: one each for start and exit, one for all others together (31). The allotment knows the doors, so it can check this. A 1 × 2 hall with two doors holds none.
  - **Normal rules** (16):
    - the room's zone suits the POI (`PoiKinds`). An exit in a bathroom is odd, but allowed;
    - a node's POIs are spread over its rooms, so the player has a reason to walk through all of it (20). This also keeps start and exit apart when they share a node;
    - rooms that can hold the POIs beside their required fixtures come first. A WC or storage of 1 × 2 and a bathroom of 2 × 2 can't: there a fixture is left out for the POI (29);
    - larger rooms first; narrow corridors and stair landings last, since a POI there can block the way.
  - **Order:** POIs with the fewest suitable rooms choose first (usually start and exit), ties by id.
  - Above the rooms (level, building, storey) the children have no zones yet. There the choice uses the builder's rules and the size.
  - **Checks:** the lists of the children add up to their parent's, and each POI's entity stands in the leaf that lists it. The second replaces invariant 6.
  - Measured on 10,000 graphs: 61% of the nodes have a POI, 15% have two or more (up to 5). A third of those with several are small (`RelScale` below 1.5), so about one room. Therefore spreading can only be a normal rule.
  - Rejected: the node's largest leaf takes them all. It needs every leaf to exist first, and leaves the rest of the node empty.
  - Tests: a node with three POIs over three rooms; one with three POIs in a single room; start and exit in one node; a node that is only a corridor, with a solution; a node of a room and a shaft; the same choice for the same seed.
  - In the documents: 05's decision 5, Allotment (Output, Procedure), Edges (POIs), Invariants (6), H1, H4 and H6; `MAP.md` (areas). In code: `LilMapArea`, the editor, `MapObjectChecks`, serialization.

## 15: Optional goals are missing from the whole document
- **Depends on:** decide after 14 (they are placed the same way).
- **Where:** `UNDERTAKING_05.md`, Edges (POIs), The home theme (Zones); `pages/home-assets.md`, Tags, For now: debug spheres; H4, Tests.
- **What:** `EnPoiType` has five kinds: `Start`, `Exit`, `Goal`, `OptionalGoal`, `Solution`. 05 knows four. No marker asset, no tag, no zone hint. 76% of the sweep's levels have an optional goal.
- **Effect:** Invariant 6 ("Every POI has its entity") fails in most levels.
- **Possible fix:** Add `debug.poi.optional` (tag `g.poi.optional`, its own colour, otherwise like the goal). Every zone that hosts `Goal` hosts `OptionalGoal` too, written out in the hints.
- **Solution:** Agreed 2026-12-26: fix accepted, with additions.
  - **Marker:** `debug.poi.optional`, tag `g.poi.optional`, violet, otherwise like the goal.
  - **Zones:** every zone that hosts `Goal` also hosts `OptionalGoal`, written out in the hints.
  - **Secret rooms:** a goal is never in a secret node, but an optional goal may be. So the zones `boiler` and `servants`, which suit secrets but host no goals, get `OptionalGoal` too.
  - **Test:** H4's "every POI kind is placed and reachable" goes through all values of `EnPoiType`, so a new kind can't be forgotten again.
  - In the documents: 05's Edges (POIs), the zone table, F14, open question 5 and H4; `home-assets.md`, Tags and For now: debug spheres ("All five" becomes six).

## 31: Goals belong on furniture, but POIs are placed before any furniture
- **Depends on:** 14 (which room places a POI).
- **Where:** `UNDERTAKING_05.md`, decision 5, decision 11, Edges (POIs).
- **What:**
  - "Rooms place their node's POIs first", and a goal stands "on a surface when there is one". When POIs come first there never is one. A carried entity also needs a support with a lower id (03a), so the table must exist first.
  - "`PathKeeper` reserves a path from the room's entrance to it." `PathKeeper` accepts only cells that nothing stands in, so the POI's own cell is refused as a target.
  - Nothing says what happens when a POI or an important fixture finds no place. Decision 11 lists an order, not what is required.
- **Effect:** Goals always on the floor, paths that are never made, and bathrooms without a toilet.
- **Possible fix:**
  - Recommended: stage 1 plans in memory in this order: one piece of furniture that can carry the room's goals and solutions; the POIs; paths from the entrance to the cell *in front of* each POI and to the doors; required fixtures; main furniture. The room table marks what is required (bathroom: toilet and sink; kitchen: sink and stove; bedroom: bed). When something required doesn't fit, the planner tries again without the optional things. A POI falls back to the floor. A POI without any place fails the run with `BuildFailed`, since the level would be broken; a missing fixture is only counted.
- **Solution:** Agreed 2026-12-26: POIs come **last in stage 1**, and a place on the floor is kept for them from the start. It replaces the fix above.
  - **Order in stage 1:**
    1. paths between the room's doors;
    2. kept spots for the POIs, as reservations on free floor cells: one cell each for start and exit, one shared cell for all goals, optional goals and solutions (0.3 m wide). A path leads to the cell beside each, not into it, since a path would keep the POI out. For the same reason the planner refuses furniture whose clearance covers a kept spot: the map wouldn't notice, since reservations never conflict with each other;
    3. required fixtures;
    4. radiators, then main furniture;
    5. the POIs. Start and exit go to their kept cells. A goal or solution goes on a surface, if a path can reach the cell in front of that furniture; otherwise to the shared cell. Then the kept spots are removed, so decor may use what is left.
  - Decor, clutter and lights stay in stage 2. Clutter before the POIs would fill the surfaces.
  - **Nothing is planned in memory.** Conflicts are checked against what is already in the map (`FindEntityConflicts`), and a carried entity needs its support there first. Trying again isn't needed either: required things come before optional ones, so these can't take their space.
  - **Required fixtures**, marked in the room table: bathroom toilet, sink, and bath or shower; WC toilet; kitchen sink and stove; bedroom bed. Other rooms have none.
  - **When something doesn't fit:**
    - a fixture: a smaller asset, otherwise it is left out and counted in `LilStats`, which the seed sweep reports. A bathroom without a bath is odd, but playable;
    - a POI: its kept spot always works. Only a room without a free floor cell fails the run with `BuildFailed`, since the level couldn't be finished. The allotment avoids such rooms (14); target in the seed sweep: none.
  - Cost: up to three cells are kept free while the furniture is placed. It matters only in the smallest rooms (29), where a fixture may be left out.
  - Rejected: POIs first, with furniture placed early to carry them. It needs an extra step, and goals can't choose among all surfaces.
  - `PathKeeper` accepts paths that already exist as part of its network. Overlapping paths are fine, since reservations never conflict with each other (D11).
  - Tests: a goal on furniture; one on the floor when no surface can be reached; every kind of POI in each room's smallest size; a room with three POIs; a room too small for a required fixture; paths to all doors and POIs; no kept spot is left at the end.
  - In the documents: 05's decision 5 ("Rooms place their node's POIs first"), decision 11, Edges (POIs), Sub-builders (`PoiPlacer`, `PathKeeper`), `LilStats`, H1 and H4; `home-program.md`, Rooms.

## 29: Smallest rooms can't hold their contents, because clearances take whole cells
- **Depends on:** 24 (where doors can be).
- **Where:** `pages/home-program.md`, Rooms (Min / typical size); `UNDERTAKING_05.md`, decision 11, H4 Tests ("fixtures fit from the minimum size up").
- **What:**
  - A clearance keeps out bodies cell by cell (D11, `Clearances`): the 0.9 m in front of a door is one whole cell, over the full height of the door, and an item marked C needs the whole cell in front of it.
  - **Storage 1 × 1:** the door's clearance is its only cell. Nothing fits.
  - **Bathroom 2 × 2:** the door takes one cell. Toilet (0.4 m) and sink (0.6 m) are too wide to share a cell (0.94 m), so toilet, sink and shower need the other three. The one diagonal to the door has no free cell in front. It works only with the 0.4 m hand basin next to the toilet.
    - Corrected 2026-12-26: this is wrong. Items needn't keep to cells. Side by side the three take 1.8 m of a 1.88 m wall, and they fit for every place of the door.
  - **Under a window:** its clearance (0.6 m) covers rows 1–2. So nothing taller than about 0.1 m may stand on a counter, desk or dresser below a window: no kettle, no lamp, no goal.
  - I checked only these by hand. The other rooms were checked for the solution.
- **Effect:** H4's test fails at the listed minimum sizes.
- **Possible fix:**
  - Recommended: storage from 1 × 2, bathroom from 2 × 3 (2 × 2 with a hand basin), and windows without a clearance; the rule that bodies stay off openings is enough. Each room builder's `Demand` proves its minimum in a test that furnishes every size from there up, with a door at every possible place.
  - Or: clearances as exact boxes instead of cells. More fits, but it changes D11 and code that is finished.
- **Solution:** Agreed 2026-12-26: first fix, with other sizes, since every room was checked by brute force (real sizes, the door at every place, with and without a kept POI spot).
  - **Shared rule with 30:** fixtures stand side by side along the wall, in real metres, not one per cell. Clearances still take whole cells, so D11 and finished code stay as they are.
  - **Smallest sizes** of normal rooms. Degeneration may make smaller ones, and the builders cope with them (08, added 2026-12-27):
    - storage 1 × 2 (was 1 × 1, where nothing fits);
    - bedroom with a double bed 3 × 4; 3 × 3 only with a single bed;
    - servants' room stays 2 × 3 with the bed required, washstand and wardrobe if they fit (all three need 3 × 3);
    - utility stays 2 × 2 with washing machine and sink, shelves from 2 × 3;
    - bathroom stays 2 × 2 with a shower, a bath from 2 × 3;
    - WC, kitchen, study, boiler room and living room keep theirs.
  - **Narrower assets:** a room 1 cell wide beside an outer wall has 0.79 m free. The 0.8 m shelf, and toilet and hand basin side by side (0.8 m), miss it by 1 cm. So there is also a shelf 0.6 m wide, and the hand basin is 0.36 m wide.
  - **Windows have no clearance.** The rule that bodies stay off openings is enough, so a kettle or a goal may stand on a counter below one.
  - Not checked: windows, radiators, small items, and dining rooms, garages, cellars and the mansion's large rooms. H4's and H5's tests cover them.
  - Tests: every room builder furnishes every size from its minimum up, with the door at every place; the required fixtures (31) are always there when the room holds no POI.
  - In the documents: `home-program.md`, Rooms (Min / typical size); `home-assets.md`, Bathroom, Storage and Openings (window clearance); 05's decision 11, H4 and H5.

## 30: Kitchen units are one per cell but only 0.6 m wide
- **Depends on:** 29 (clearances in small kitchens).
- **Where:** `pages/home-assets.md`, Kitchen (`home.kitchen.base`: "counter run, one cell per unit"); `pages/home-program.md`, Rooms (Kitchen).
- **What:** Units are 0.6 m wide. One per cell leaves gaps of 0.4 m in the counter. Base unit, sink, stove and fridge need four cells, more than the long side of a 2 × 3 kitchen. Placed side by side they take 2.4 m and fit.
- **Effect:** Counters with gaps, and kitchens without a fridge.
- **Possible fix:** `KitchenRun` places units side by side, 0.6 m apart, starting at a wall. Collision between items is by box, not by cell (D10), so this works. A filler panel closes the rest at the end.
- **Solution:** Agreed 2026-12-26: units stand side by side, 0.6 m apart, but without a filler panel.
  - A run starts in a corner. Wall units and the hood line up with the units below them.
  - The gap at the other end stays open. A filler would need assets in several widths.
  - Checked as in 29: sink, stove, fridge and one base unit fit a 2 × 3 kitchen with one door at every place. With two doors the base unit is sometimes left out; sink, stove and fridge always fit, except for a few door places when a POI spot is kept too.
  - Tests: no gap between units; wall units above their base units; sink and stove in every kitchen from the minimum size up, with one and two doors.
  - In the documents: `home-assets.md`, Kitchen ("one cell per unit"); 05's Sub-builders (`KitchenRun`) and H4.

## 32: Several sub-builders place the same things
- **Depends on:** 31 (order in stage 1), 29 (windows without clearance).
- **Where:** `UNDERTAKING_05.md`, Sub-builders (Furnishing), decision 11.
- **What:**
  - Mirrors: `BathroomFixtures`, `Decor`, and the hall's and dresser's own. Bedside lamps: `BedSet` or `Lighting`. Floor lamps: `SofaSet` or `Lighting`. The wall unit: `ShelfWall`, or `SofaSet` with the TV. Plants: `Decor` or `Clutter`. The towel rail "doubles as a radiator": `BathroomFixtures` or `Radiators`.
  - Radiators hang under windows, but no stage names them. After the main furniture, the wall is taken.
  - Lights come last. A room full of furniture and decor may have no place left for a lamp on a table.
- **Effect:** Two mirrors, or none; radiators missing.
- **Possible fix:** One owner each: an ensemble owns everything that belongs to its furniture (mirror over the sink, lamp on the nightstand, wall unit with the TV). `Lighting` places the ceiling lamp first in stage 2, then only counts what ensembles have added. `Decor` places mirrors only in halls. `Clutter` never places plants. `Radiators` runs in stage 1 between fixtures and main furniture, and skips rooms with a towel rail.
- **Solution:** Agreed 2026-12-26: one owner each, with some other owners than in the fix above.
  - **Rule:** whoever places a piece of furniture also places what belongs to it. Everything else has exactly one owner:

    | Item | Owner |
    |---|---|
    | mirror over a sink | `BathroomFixtures` |
    | mirror over a dresser or in the hall | the room builder that places the dresser or the hall's furniture |
    | bedside, desk and floor lamps | `BedSet`, `DeskSet`, `SofaSet` |
    | ceiling and wall lamps | `Lighting` |
    | radiators and towel rails | `Radiators` |
    | plants and vases | `Decor` |
    | doormats, also the one inside the entrance | `DoorDressing` |
    | TV | what it stands on: `SofaSet` (stand) or `ShelfWall` (wall unit). The room builder decides first which of the two the room gets |

  - `Decor` places no mirrors, and `Lighting` doesn't count lamps, since nothing uses the number.
  - **Roles are tags** (confirmed by the user): a sub-builder never names an asset, it asks for a role by tag. But the `t.` tags in `home-assets.md` are too broad for that. `t.fixture` with `f.bathroom` fits sink, toilet and bath alike, and nothing at all tells a mirror, radiator or plant from other decor.
    - So every thing that a sub-builder asks for gets a tag of its own: `t.mirror`, `t.radiator`, `t.towelrail`, `t.plant`, `t.tv`, `t.toilet`, `t.sink`, `t.tub`, `t.shower`, `t.stove`, `t.fridge`, `t.nightstand`, `t.wardrobe` and so on, and for lamps `t.lamp.ceiling`, `t.lamp.wall`, `t.lamp.floor` and `t.lamp.table`. The broad tags stay beside them.
    - No list of roles in code: a role is only the tag in a query (`ThmQuery.Require`).
  - **Order in stage 2:** ceiling lamps, what belongs to the furniture (lamps, mirrors), decor, clutter. The TV and radiators come in stage 1 with the furniture. So a goal may take a nightstand (31), and its lamp is then left out.
  - **Ceiling lamps:** one per started 16 m², and one every 4 cells in corridors (first values, `RoomTuning`). Where none can hang, a wall lamp takes its place.
  - **Radiators:** one under each window. When it can't go there, for example behind a kitchen counter, it goes on another wall or is left out. A bathroom gets a towel rail instead. None in cellars, garages, attics, storage and on balconies.
  - Tests:
    - at most one TV per room, and one mirror per sink; a lamp in every room but balconies; nothing in front of a radiator; a goal on a nightstand without a lamp;
    - every role that a sub-builder asks for has at least one asset in home's catalog.
  - In the documents: 05's decision 11, Sub-builders (Furnishing), H3 (tags) and H4; `home-assets.md`, Tags, Entities and Lights; `home-program.md`, Rooms.

# G. Home data

## 33: Zones, builders, tags and the program don't match each other
- **Where:** `UNDERTAKING_05.md`, Room builders, The home theme (Zones), decision 8; `pages/home-program.md`, Buildings; `pages/home-assets.md`, Tags; `img/builder-tree.svg`.
- **What:**
  - **A zone without a builder:** `conservatory`.
  - **Rooms in the program without zone, builder or tag:** bike and pram room, meter room, rubbish room, workshop, shelter, drying attic, elevator machine room, vestibule (block); service kitchen, ballroom, cloakroom, dressing room (mansion). The picture shows a "bike room" without a builder.
  - **Missing function tags:** corridor, lobby and landing, though decision 8 gives every room one.
  - **Modifiers that areas use but the asset list doesn't name:** `m.kitchenette`, `m.gallery`, `m.studio`. The kitchenette's own asset can't be favoured without its tag.
  - "Home has about 30" zones; the table has 26.
- **Effect:** H3's test "every zone and function tag that a builder uses exists" fails, and common rooms are left to chance.
- **Possible fix:**
  - Add `f.corridor`, `f.lobby`, `f.landing` and the three modifiers. The lobby also gets `m.public` (solution of 22).
  - Common rooms are `room.storage` or `room.utility` with a modifier, for 05 only `m.bikes`, `m.meters` and `m.rubbish`; workshop and shelter become `room.cellar`. Machine room, drying attic, vestibule, ballroom and service kitchen are marked as later. Dressing room and cloakroom are `room.storage`.
  - Conservatory: it stays in 05 (solution of 09), so it needs a builder: `room.conservatory`, in H5. Its function tag `f.conservatory` is added too. Its glass walls come with the mansion, in H9.
- **Solution:** Agreed 2026-12-26: first fix, with one table for all rooms.
  - **One table of rooms** in `home-program.md`, a row per kind of room: name, builder, function tag, modifiers, zone. Until now this is spread over three lists, which is why they don't match. In code it belongs to the tuning of the builders that lay rooms out, so zone names appear nowhere else.
  - **Tags added:** `f.corridor`, `f.lobby`, `f.landing`, `f.conservatory`. The asset list also names `m.kitchenette`, `m.gallery`, `m.studio` and the modifiers below. The lobby also gets `m.public` (22).
  - **Builder added:** `room.conservatory` in H5 (09). Its glass walls come with the mansion, in H9.
  - **Rooms without a home until now:**

    | Room | Becomes |
    |---|---|
    | bike and pram room, rubbish room | `room.storage` with `m.bikes`, `m.rubbish` |
    | meter room | `room.utility` with `m.meters` |
    | workshop | `room.cellar` with `m.workshop` |
    | shelter | an ordinary `room.cellar` |
    | drying attic | `room.attic` with `m.shared` |
    | service kitchen | `room.kitchen` with `m.servants` |
    | dressing room, cloakroom | `room.storage` with `m.wardrobe` |
    | vestibule, ballroom, elevator machine room | later |

  - "Home has about 30" zones becomes 26.
  - A landing's zone is `stairwell`, not named like its function tag. So a landing started alone gets no zone from its tag (36); `CnfMapStart.Zone` names it.
  - Tests (H3): every builder, tag and zone that a row names exists, and every zone is used by at least one row. A row whose builder comes in a later phase is checked from that phase on.
  - In the documents: 05's decision 8, Room builders, The home theme (Zones), H3 and H5; `home-program.md`, Buildings and Rooms; `home-assets.md`, Tags; `builder-tree.svg` ("bike room" gets its builder).

## 34: Room builders should behave by subtheme, but code may not name one
- **Depends on:** 32 (roles as tags).
- **Where:** `UNDERTAKING_05.md`, decision 1, Framework (Tuning); `pages/home-program.md`, Rooms.
- **What:** Decision 1: a function builder "takes its behaviour from the function tag, the subtheme and the size". Tuning: "code never names a subtheme". The room table needs a difference in many places: a bench in the hall (house), a piano (mansion), a freestanding tub, double sink and bidet (mansion), a washing machine only without a utility room.
- **Effect:** Either code with subtheme names, or bidets in every bathroom that is large enough.
- **Possible fix:** Decision 1 drops the subtheme. Differences come from three places: weights in the catalog (`c.luxury` on piano, bidet and tub, so a zero weight keeps them out), size, and modifiers that the building or unit builder sets on the room. Whether the home has a utility room becomes such a modifier, set by the unit.
- **Solution:** Agreed 2026-12-26: decision 1 drops the subtheme, as in the fix above, but the catalog keeps things out by includes, not by weights.
  - **A zero weight is impossible:** weights must be above 0, and the lowest result is 1 (`SelectionWeights`). With weights alone a cheap flat would sometimes get a bidet.
  - **What exists is decided by includes**, which can already be limited to subthemes and zones (`ThmInclude`):
    - a room builder asks for its optional items by role in every home, for example a bathroom for `t.bidet` when there is room;
    - home includes bidets only for `mansion`. In a block the query finds nothing, and nothing is placed. That is no error for an optional item;
    - the broad include of home must exclude the tags of such items, otherwise it brings them in anyway;
    - with high degeneration the degenerated includes may still bring one in.
  - **Every difference comes from one of four places:**

    | Source | Example |
    |---|---|
    | includes: what exists | piano, bidet, bench in the hall |
    | weights: which one is picked | plain or freestanding tub |
    | size: how much fits | single or double sink |
    | modifier, set by the unit or building builder | which room gets the washing machine |

  - **Washing machine:** the unit builder gives `m.washing` to exactly one room: the utility room, otherwise the bathroom, otherwise the kitchen.
  - Tests: a large bathroom in a block has no bidet, and one in a mansion can have one; exactly one room of a flat gets `m.washing`; no builder's code names a subtheme.
  - In the documents: 05's decision 1, Framework (Tuning), The home theme (Includes) and H3; `home-program.md`, Rooms; `home-assets.md`, Tags and Bathroom ("if no utility room").

## 35: The first asset set lacks things that its phases test
- **Depends on:** 24 (door sizes), 27 (whether the bolted door is needed), 15, 19, 32, 34 and 36 (what else is needed).
- **Where:** `pages/home-assets.md`, A first playable set; `UNDERTAKING_05.md`, H4–H6.
- **What:** The set is "enough for H4–H6". It lacks:
  - a closed door as a prop, which every standalone start shows as its entrance (H4). *Outdated by the solution of 36: the entrance is a real door, so no prop is needed. Sealed flats have real doors too (07);*
  - the bolted door: H6 tests a one-way edge;
  - an arch, used between living room, dining room and halls (H6).

  It has the attic hatch, which nothing uses before H9.

  Found when it was reopened (2026-12-26), mostly because of other solutions:
  - three windows instead of two: small, narrow and large (36);
  - radiators and towel rails, placed from H4 on (32);
  - the wardrobe secret door, meant for bedrooms, and the vent grille of internal kitchens (19), both in H6;
  - a second arch, `home.arch.2x3`, between living and dining room (H6);
  - the marker for optional goals: six graph markers instead of five (15);
  - furniture for the rooms of H5. The set covers only the six rooms of H4, but the flats of H6 also have storage, dining rooms and balconies.
- **Effect:** `debug.missing` in the first rooms and flats.
- **Possible fix:** Add `home.arch.1x3` and `home.door.bolted`. Move the attic hatch to H9. No closed-door prop is needed (07).
- **Solution:** Agreed 2026-12-26, after reopening. It replaces the fix above: there is no fixed first set any more. It was a copy by hand of what the builders need, so every change to a builder made it wrong again.
  - **Each phase adds the assets that its own builders ask for:**

    | Phase (37) | Adds |
    |---|---|
    | P1 | structure pieces, materials, graph markers, interior and bathroom doors, three windows with curtains and blinds |
    | P2 | radiators, towel rails, lamps, contents of the six rooms |
    | P3 | contents of the other rooms of a block |
    | P4 | entrance, balcony and bolted doors, two arches (`1x3`, `2x3`), three secret doors, vent grille |
    | P5 | cage door, closed dressing, number plates, things of the lobby and public corridors |
    | P6 | a block's stairs, ladders, floor hatch and secret hatch (39), elevator doors, the stairwell's grille and window |
    | P7 | a block's front door |
    | P9 | straight and spiral stairs, attic hatch and ladder, garage door and contents |
    | P10 | double doors, glass walls, the grand staircase, short stairs and a ramp for skybridges, contents of the mansion's rooms |

    The table only helps with planning. When it and a builder disagree, the builder is right.
  - **The test finds what is missing.** In every phase it builds the phase's rooms, flats or buildings in each era and each subtheme that exists so far, and records every request to the catalog that finds nothing. Each of them must be on a short list of intended gaps in the test, such as no bidet in a block (34). Nothing may be drawn as `debug.missing`.
  - The slot test for openings (H3) covers only the openings that exist so far, and grows with each phase.
  - In the documents: `home-assets.md`, "A first playable set" becomes "Assets by phase"; 05's Phases (what each adds, and the test).

# H. Phases, limits and small errors

## 37: Phases: things built twice, too late, or tested before they exist
- **Depends on:** 02, 04, 25 and 36, which move work between phases. Solve it together with the task on the order of phases in `TODO.md`.
- **Where:** `UNDERTAKING_05.md`, Phases, feedback F8.
- **What:**
  - `room.landing` is built in H5 ("lobby, landing") and again in H7.
  - H3 tests "every zone and function tag that a builder uses" and "every knob value a tuning record names". The builders and their tuning come in H4 to H9.
  - The fallback counters come in H10, but the fallbacks are built in H1 and used from H6 on.
  - F8 checks the fillers beside mesh walls "when cellars are built, H5". The cages and their walls are `home.cellars`, H8.
  - Added by the solution of 36: rooms started alone need bays, facades and windows in H4, but these are planned for H6 (windows) and H8 (bays).
  - Tests are missing for: portals and doors between groups inside a building (only the sweep sees them), several POIs in one node, `CnfMapScale` limits, and a graph too large for its building.
- **Effect:** Work done twice, and tests that can't be written in their phase.
- **Possible fix:** `room.landing` only in H7. The two H3 checks run in every phase from H4 on, for the builders that exist. Counters in H1. Bay patterns and window cutting as shared parts in H1, used by `StandaloneStart` from H4 on, and by flats and buildings later. F8's check in H8. The missing tests go to H1 (POIs, limits), H8 (too large) and H10 (portals, doors between groups).
- **Solution:** Agreed 2026-12-26, together with the task on the order of phases in `TODO.md`. `block` is built completely first, bottom-up, then `house`, then `mansion`. Each part is built with its first user, and home's data grows with each phase.

  | Phase | Builds | Was |
  |---|---|---|
  | P1 Start | context, `AreaBrief`, `Demand`, `CnfMap.Start` and `.Scale`, `StandaloneStart` with facades, bays and windows, `ShellWriter`, `OpeningCutter`, required passages, `PoiIds`, fallback counters, catalog needs, tuning, test hooks; the first home data and the depth of dressings | H1, H3 |
  | P2 First rooms | furnishing, POIs, `room.bathroom`, `.toilet`, `.kitchen`, `.bedroom`, `.living`, `.hall` | H4 |
  | P2a Editor app | start form, markers | H4a |
  | P3 Other block rooms | dining, study, storage, utility, cellar, attic, balcony, corridor, lobby | H5 |
  | P4 Flats | `NodeAllotment`, `PassagePlanner`, `PartitionWriter`, `RectSplitter`, `UnitLayout`, `BalconyWriter`, `home.flat` | H1, H6 |
  | P5 Block storeys | `CorridorSpine`, `home.storey.block`, sealed flats, `home.cellars` | H8 |
  | P6 Cores | `StairFlight`, `core.stairs`, `room.landing`, shafts, ladders, hatches, `LilFeature.Asset` | H7 |
  | P7 Blocks | `home.block`, `VerticalAllotment`, balconies, measuring | H8 |
  | P8 Level | `level`: several buildings, skybridges, portals, the default root, its catalog check; the seed sweep with home | H10 |
  | P9 House | garage and other rooms only a house has, `home.storey.house`, `home.house`, its stairs, the attic hatch | H5, H9 |
  | P10 Mansion | its varieties of rooms, `room.conservatory`, `core.hall`, service stairs, `home.mansion`, skybridges with stairs or a ramp (17) | H5, H9 |
  | P11 Wrap-up | documents, the full seed sweep | H10 |

  - **`level` right after blocks:** whole home levels work from P8 on, problems between buildings show up early, and the seed sweep tests real levels while house and mansion are built.
  - **Subthemes:** `home.json` has only `block` until P9 adds `house` and P10 `mansion`. So `level` never picks a builder that doesn't exist yet.
  - **Storeys before cores:** a storey started alone gets a plain door where the core would be. Its area can have a notch for the core, which P5 tests with hand-made areas.
  - **Flats before balconies:** `BalconyWriter` comes in P4, since flats started alone can have a balcony (01). The building plans stacked balconies in P7.
  - **The points above:**
    - `room.landing` is built once, in P6;
    - H3's checks of data run in every phase, for the builders that exist (33, 35);
    - counters, bays and windows are in P1;
    - F8's check of fillers beside mesh walls is in P5, with the cages;
    - the missing tests: several POIs in one node in P2 (one room) and P4 (several rooms); `CnfMapScale` limits and a graph too large for its building in P7; doors and portals between groups in P8.
  - **H-numbers** in the other solutions are the old phases. The column "Was" translates them when they are worked into 05.
  - In the documents: 05's Phases, feedback F8 and every mention of a phase; `home-assets.md`, Assets by phase.

## 38: Progress and limits for large levels are open
- **Where:** `UNDERTAKING_05.md`, Config (`CnfMapScale`), H8 ("measured on a big block"), Done when.
- **What:**
  - **Progress:** `AMapBuilder.EstimateProgress` is the share of finished areas among those that exist. Every expansion adds new ones, so the value falls again and again. Completion is never shown falling (`GENERATOR.md`), so the bar would stand still for long stretches. 05 doesn't mention it.
  - **Limits:** H8 measures time and file size, but no target says what is too much.
  - `MaxFootprint` and `MaxStoreys` don't say whether they hold for one building or the whole level. A row of 5 blocks may be 240 cells long.
- **Effect:** A useless progress bar, and no way to tell whether H8's measurement is good.
- **Possible fix:** The credit of an area is split among its children, so progress never falls: the root is worth 1, its children share it, and so on. The limits hold per building. Set targets after the first measurement in H8 and write them into "Done when".
- **Solution:** Agreed 2026-12-26: the limits as in the fix above, but another way to measure progress.
  - **Progress = steps done ÷ (steps done + steps expected).**
    - A builder that splits an area estimates the steps of everything below it from the floor area: about two per 11 m² (first value). A leaf's builder names its own steps, as now (`AreaSteps`). Sealed areas count nothing.
    - It still never goes back, since the generator doesn't publish a lower value.
    - It depends only on the map, so it goes on correctly after a pause or a load.
    - Simulated on three levels (51, 550 and 1,667 steps), built in the generator's order:

      | Method | Longest standstill | Largest error |
      |---|---|---|
      | today | 27–41% of the steps | 38–56% |
      | children share their parent's credit (the fix above) | 0–4% | 39–45% |
      | steps left, with estimates up to 50% off | 0–2% | 1–4% |

    - The fix above fails because all storeys are built before any flat, and all flats before any room: lobbies and landings would earn a large share early.
    - The simulation counts every step as equally long. Realization comes at the end; if P7 shows that it takes long, it gets a share of its own (`GenerationProgress`).
  - **Limits** are for normal results; degeneration may go beyond them, and builders cope with that (08, added 2026-12-27). `MaxStoreys` and `MaxFootprint` hold for one building. A level needs none, since it has at most 5 buildings.
  - **A group too large for its building is no error:** the building takes its largest size, and the rooms get smaller, since sizes are only scored (20). It is rare: 14 of 18,604 groups in 10,000 graphs need more than the largest block (48 × 14 cells, 8 storeys) at their middle sizes. Because of its size, a building gives `BuildFailed` only when it has fewer rooms than nodes, which only very low limits can cause.
  - **Houses** are chosen by node count, but nodes can be large, see 21.
  - **Targets:** P4, P7 and P8 measure the time per level, the time of realization and the size of a saved world, and the seed sweep reports them. The targets are agreed with the user after P7 and written into "Done when".
  - Tests: progress never falls and doesn't stand still for long on a hand-made tree of areas; it is the same after saving and loading; a group too large for its limits is built with smaller rooms; fewer rooms than nodes gives `BuildFailed`.
  - In the documents: 05's Config (`CnfMapScale`), Framework, Phases (P1, P4, P7, P8) and Done when; `GENERATOR.md`, Progress. In code: `AMapBuilder.EstimateProgress`.

## 08: Small errors in the decisions, the glossary and the builders table
- **Where:** `UNDERTAKING_05.md`, Glossary, decisions 1–4, The builders, Framework; `main/MAP.md`, Approach.
- **What:**
  - **`Reserved` leaves are never finished.** A new area starts `Planned`, and the generator fails on a planned area without a registered builder (`MapGenerator.ExecuteStep`). No text says that whoever seals an area also finalizes it.
  - **Standalone entrance:** decision 2 says "a closed door", Framework "an entrance door shown as a closed prop". One is an opening, the other an entity. A block's front door is a third case: an opening to the void.
  - **Level of `core.*`:** the table says "storey", though a core spans several. The Glossary says "*storey*: plus cores spanning storeys".
  - **Any size:** `MAP.md` says "Every builder must cope with any size, from a 1×1 bathroom to an endless one." Decision 2 lets a level of detail that can't hold the graph fail with `BuildFailed`, and `Demand` reports smallest boxes.
  - **Stale wording:** the heading "Decisions (proposed, for review)" stands over decisions already made; "The TODO's bathroom sub-builder" refers to a task that is no longer in `TODO.md`.
- **Effect:** Mostly confusion. The first one stops generation at the first sealed flat.
- **Possible fix:**
  - Add to W1: the builder that seals an area finalizes it in the same step.
  - Standalone entrance: a real door that leads to the void (solution of 36), so Framework's "closed prop" goes. The front door of a building is such an opening too, locked or marked as the exit.
  - Write "core (spans storeys)" as the level, as the picture does.
  - Reword `MAP.md`: a builder copes with any size from its `Demand` up.
  - Fix the heading and the sub-builder sentence.
- **Solution:** Agreed 2026-12-27. The first and the fourth point differ from the fixes above.
  - **Who finalizes** (a rule of its own in decision 4, not part of W1): a builder that creates an area nobody works on later finalizes it in the same step. Such an area names no builder. This covers sealed flats and their balconies, and both kinds of elevator shaft; an empty shaft isn't `Reserved`, so a rule for sealed areas only would miss it. The placeholder already does this with the rest around its room. No change in library code.
  - **Entrances** are settled by 36 and 07: real openings. The door of a room or flat started alone is `None`, and so is a building's front door that isn't the exit. "Locked or marked as the exit" above is outdated.
  - **Level of `core.*`:** "core (spans storeys)" in the table, for `core.stairs` and `core.hall` (`core.elevator` goes, 06).
  - **Any size: `MAP.md` is right and stays as it is.** Smallest sizes and limits describe normal results, sane architecture. Degeneration can make rooms and buildings abnormally small or large, and every builder must cope with that.
    - `Demand` reports the smallest size of a *normal* result. Parents ask for it when they plan. It isn't a limit: a builder never refuses an area because of its size, whether a parent, `CnfMap.Start.Size` or degeneration made it so.
    - **Smaller:** what doesn't fit is replaced by something smaller or left out, required fixtures too (31). The room still has its floor, walls, doors and the paths between them. A 1 × 1 bathroom may hold a toilet or nothing.
    - **Larger:** the builder goes on by the same rules, with more of the same or more empty space, and the work grows no faster than the area.
    - **Height too:** `MAP.md` names a storey one cell high and an infinitely tall room.
    - `BuildFailed` remains only when the flow can't be kept: fewer rooms than nodes, a passage or a POI without any place.
    - In 05 nothing makes such sizes yet, but the builders are written and tested for them from the start.
  - **Wording:** the heading becomes "Decisions". The glossary says "For example, a bathroom's fixtures are one sub-builder"; the sentence about showers stays.
  - **Comment** of `EnAreaRole.Reserved`: sealed flats and elevator shafts join its examples.
  - Tests: after every step each planned area names a registered builder (`BuilderInvariants`); every builder with sizes far below and far above its normal ones (a room of 1 × 1, 1 × 10 and 40 × 40 cells, one cell high, very tall) gives a valid map or, only when the flow can't be kept, `BuildFailed`, and never an exception.
  - In the documents: 05's Glossary (Sub-builder), Decisions (heading), decisions 2 and 4, The builders (table), Framework (Demand, Standalone start, Tuning), Tests of P1 and of every phase with builders. In code: the comment of `EnAreaRole`.

## 39: Small errors in the graph contract, the home theme and the pages
- **Where:** `UNDERTAKING_05.md`, Allotment, The home theme (Defaults), Framework (Cutting openings); `pages/home-program.md`, Windows; `main/MAP-NOTES.md`, Undertakings.
- **What:**
  - **Secret defaults:** "secret openings: bookcase door, panel door". A default holds one asset per kind and role (`ThmDefaults.SecretOpenings`), and `home-assets.md` gives the panel door to the builder. There is no secret default for a floor hatch.
  - **Balcony door:** its front looks to the higher zone rank, but balcony and living room both have rank 1. The tie goes to side A, so its uneven clearance (0.9 / 0.6) lies on either side by chance.
  - **Fallback 1** ("a link wherever slots of the two nodes touch") does what step 3 already does.
  - **Cellar windows** open "into light wells", though everything outside is void.
  - **MAP-NOTES** describes 05 as "builder framework" only, without home.
- **Effect:** Small wrong results and confusion.
- **Possible fix:**
  - The bookcase is the secret default for walls, the secret floor hatch for slabs; the builder asks for the panel door.
  - A balcony door's front looks to the balcony.
  - Fallback 1 means a pair that step 3 had rejected for size or suitability. Say so, or drop it.
  - Cellar windows: none in 05.
  - Extend the entry in MAP-NOTES in H10, with the other documents.
- **Solution:** Agreed 2026-12-27. The balcony door and fallback 1 are solved differently from the fix above.
  - **Secret defaults:** the bookcase for `InteriorWall`, the secret floor hatch for `FloorSlab`. The builder asks for the others: the wardrobe in bedrooms, the panel door where no furniture suits. Outer walls need none: the only thing to walk onto behind them is a balcony, which can't be hidden.
  - **Two hatches instead of one** *(found in this discussion)*: `home.hatch.floor` was both the trapdoor for drops and the secret hatch under a rug, so with its tag `g.secret` an ordinary drop would be disguised too. Now:
    - `home.hatch.floor`: a plain trapdoor without `g.secret`;
    - `home.secret.hatch`: under a rug, with `g.secret`, used only from above (11). From below it looks like a normal hatch (26).
  - **Outer walls:** every opening in an `ExteriorWall` has its front outside: windows, front doors, balcony doors, garage doors. The rules for secret (26) and one-way doors come first.
    - The clearance (0.9 / 0.6) isn't the reason, as "What" says: it is rounded up to whole cells, so both sides get one cell. The reason is dressing: curtains are the back dressing of a window, and with a random front those of a balcony door could hang on the balcony.
  - **Fallback 1 goes.** Size and suitability only score (16, 20), so step 3 already considers every pair that the hard rules allow. Two fallbacks remain: a short corridor, then a portal.
  - **Cellar windows:** none in 05, since there is no ground outside and so no light wells. Cellars answer "none" when asked for their windows (36), and `home.window.small` is only for bathrooms. They may come back with outdoor spaces.
  - **`MAP-NOTES.md`:** the entry of 05 is extended in P11 with home, its rooms and buildings, and the allotment of the graph.
  - Tests: an ordinary drop never uses a `g.secret` asset; a secret edge down through a slab uses the secret hatch; every opening in an outer wall has its front outside, except secret and one-way ones; an edge gets its door even when only a badly suited pair of rooms touches, and no fallback is counted.
  - In the documents: 05's Allotment (Fallbacks), Framework (Cutting openings), Edges (Secret edges), The home theme (Defaults); `home-assets.md`, both tables of Openings; `home-program.md`, Windows (Cellar); `MAP-NOTES.md`, Undertakings.
