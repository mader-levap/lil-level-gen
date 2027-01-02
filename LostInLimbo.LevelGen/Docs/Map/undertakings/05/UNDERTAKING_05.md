# UNDERTAKING_05: Home theme builders

This undertaking covers the builders that turn a graph and the theme catalog into a home: apartment blocks, houses and mansions, their storeys, flats and rooms, down to the keys on the kitchen table. It also completes the builder framework that `UNDERTAKING_02.md` started (MAP-NOTES, undertaking list):
- builders recursing over the area tree;
- builder choice per area;
- planned passages tied to graph edges;
- stairs and other features;
- elevator shafts and several storeys.

Design background:
- `MAP-NOTES.md` (D1–D12);
- `UNDERTAKING_04.md`: the catalog, selection and realization that 05 builds on.

What 05 finds out refines 04; see Feedback for UNDERTAKING_04.

Resources:
- `pages/home-program.md`: what a realistic residential building contains;
- `pages/home-assets.md`: the assets it needs;
- pictures in `img/`.

## Status

- Draft 2026-12-13, reviewed twice (see below). Do not execute without an explicit command.
- Four questions were decided with the user before writing (2026-12-13):
  - the full graph contract is part of 05;
  - home's subthemes are building types;
  - levels with several style groups get a simple layout;
  - stacking is designed here (moved to `UNDERTAKING_03a.md` 2026-12-14; stair shapes and `PathKeeper` followed the same day).
- Open questions 2, 3, 4, 7, 10, 11 and 12 decided 2026-12-13, open questions 1, 6, 8 and 9 on 2026-12-14. Open question 5 deferred 2026-12-14: graph elements are debug spheres for now.
- Feedback F1–F14 decided 2026-12-20: all of it. F3 and F5 changed 2026-12-26, F4 2026-12-27.
- The prerequisites are done: 04 (finished 2026-12-24, with additions on 2026-12-25 and 26) and 03a's stacking (S1–S2), stair shapes (R1) and walking paths (W1).
- Reviewed 2026-12-26 against what 04 really built, which is more than planned (see History).
- Reviewed 2026-12-26 in general: 39 issues, all decided with the user and worked in 2026-12-27, with a new order of phases (P1–P11, was H1–H10; see Phases and History).
- Bigger phases are split into steps since 2026-12-27 (P1.1, P1.2, …). Stop after every step.
- P1.1 to P1.4, P2.1, P2.1a and P2.1b are built (2026-12-27), and P2.2 (2026-12-28).

## Goals

- **The builder framework**, completing 02's minimal one:
  - the builder contract and builder choice per area;
  - who writes which faces;
  - planned passages realized;
  - a standalone start at any level of detail;
  - helpers that later themes reuse.
- **The graph from the start.** Every builder receives its share of the graph and hands it down:
  - nodes become regions of the map, edges become passages and openings;
  - conditions become locks, and POIs become entities;
  - secret and one-way edges become openings of their kind.

  Building without a graph is a case of its own (decision 5): for rooms started alone, and where the graph is empty or ignored.
- **The `home` theme as catalog data:** subthemes, zones, knobs, defaults and includes, plus home's share of `_assets.json`.
- **Home builders at every level of detail:**
  - buildings (apartment block, house, mansion), storeys, flats and rooms;
  - the sub-builders they share: furniture ensembles, fixtures, structural parts.
- **Features and storeys:** stair shapes, stairwells, ladders and hatches, elevator shafts, roof slabs, basements, balconies.
- **Several buildings in one level**, joined by doors and skybridges.
- **Stacking:** things standing on furniture, such as a TV on its stand or keys on a table. Already built (`UNDERTAKING_03a.md`); the room builders here only use it, for clutter, goals and lamps on furniture.
- **Realism:** a full program of what a residential building contains, and the assets it needs.

## Non-goals

- **Other themes.** Function builders (`room.*`) are written for reuse, but only home uses them in 05.
- **Morphers and degeneration effects (07+):** stairs that stop at the second storey, furniture on the ceiling.
  - 05 reads degeneration only through selection (04). Its rules leave room for more: see decisions 16 and 17.
- **Per-area degeneration overrides** (decision 12).
- **The map ↔ graph validator (06).**
  - 05's tests check their own builders' graph invariants with a test helper (see Graph contract, Invariants).
  - 06 turns those invariants into map checks.
- **Sloped roofs and diagonal walls.** They need D2's cell shapes.
  - Roofs are flat.
  - Attics are mansard-like: vertical knee walls and a flat ceiling.
- **Working elevators** come later *(decided 2026-12-13, open question 3)*. In 05 a shaft has no cabin: it is either sealed behind closed doors, or empty.
- **Anything outside the buildings except balconies** *(decided 2026-12-13, open question 11)*: no yards, gardens, terraces, walkable roofs or streets. Everything outside is void. A skybridge between two buildings is an enclosed room, so it is no exception.
- **Conservatories that stick out of the building.** In 05 one lies inside the building's shape, with glass outer walls (decision 4, W3).
- Multi-cell panels (as in 04).
- **The look of graph elements** *(deferred 2026-12-14, open question 5)*: real start, exit, goal and solution assets, lock families and their doors. For now graph elements are debug spheres (see Edges, locks, secrets, POIs).
- **Changes to the editor app beyond P2.2** *(decided 2026-12-26)*. P2.2 brings what working on home needs: choosing where generation starts, and the markers. It has no choice of era or wealth: they come from the seed *(confirmed by the user 2026-12-28)*. A form for editing the style (`CnfStyle`: themes, subthemes, knobs), which 04 left to 05's real theme, waits longer; until then a style comes from a config.

## Glossary

- **Node:** a node of the level's graph: a stage of the playthrough, not a room or a building *(2026-12-26)*.
  - The graph is the *flow* of the level: the player going around, fulfilling goals, solving problems, reaching the exit.
  - So a node may become a room, two rooms, half a flat, a flat, a whole storey, or even half a building. See decision 5 for what is strict and what is free.
- **Level of detail:** how coarse an area is. Home uses five:
  - *level*: the whole map;
  - *building*;
  - *storey*: plus cores spanning storeys;
  - *unit*: a flat, a public corridor, a cellar block;
  - *room*: a leaf.

  Depth in the area tree is not fixed: a house has no unit level.
- **Builder:** a registered `AMapBuilder`, named in `LilMapArea.Builder`, that works on one area per step.
- **Sub-builder:** an internal helper that a builder calls within its own step.
  - What it builds: a structural part (a stair flight, a balcony), a layout (a flat's rooms), or a furniture ensemble (a bed with its nightstands, a kitchen counter run).
  - It isn't registered and is never named in an area. Like builders, it is stateless and deterministic.
  - For example, a bathroom's fixtures are one sub-builder. Showers are an ensemble of their own: a home bathroom uses one now, a pool or a prison later.
- **Function:** what a room is for: a bathroom, a kitchen.
  - It is stored as a theme-neutral area tag (`f.bathroom`), so function builders work in any theme.
  - The zone, which is theme data, gives the room its look.
- **Brief** (`AreaBrief`): everything a builder needs to know about the area it works on.
  - Derived from the map and the graph at the start of the step, never stored.
  - Contents: the cells, theme path, degeneration and tags; the nodes and the POIs handed to the area; the passages the area must honour; its envelope and facades.
- **Envelope:** the faces on an area's outer boundary. They are written before the area is expanded (decision 4).
- **Facade:** one straight outer wall of a building: its position, the direction it faces, and its pattern of bays. Stored in a list on the building's area (decision 9).
- **Bay:** a vertical strip of a facade, 2 or 3 cells wide, running through every storey. It can hold one window or a balcony, or stay plain wall. A facade is a row of bays without gaps.
- **Slot:** a planned child of the area being expanded, before nodes are allotted to it. It has cells, a function, neighbours, and the kinds of passage possible to each neighbour.
- **Allotment:** the assignment of an area's graph nodes to its slots, and of graph edges to pairs of slots.
- **Hard rule, normal rule:** a hard rule always holds; a normal rule only adds to the score of a layout (decision 16).
- **Pinned passage:** a passage, planned by an ancestor, that reaches the area being expanded.
  - The slot holding its end must hold the node at that end.
- **Program:** the spaces a building, storey or unit should contain, with target sizes (`pages/home-program.md`).
- **Kitchenette** (kitchen annex): a kitchen corner open to the living room. It is a leaf of its own (zone `kitchen`, tag `m.kitchenette`), joined to the living room by an `Open` passage.
- **Sealed space:** volume that a building needs in order to look real, but that the graph doesn't use, such as another family's flat.
  - It is a `Reserved` leaf, never reachable. Its doors are real openings that nobody can pass (`EnOpeningPass.None`), so they look like any other door.
- **Core:** vertical circulation spanning storeys: a stairwell, an elevator shaft, or a mansion's grand hall.
- **Hallway:** the small shared room next to the core on a storey with point access, from which the flats open.
- **Skybridge:** an enclosed corridor in the air between two buildings, at any storey; on the ground storey it is a connecting passage.
- **Support:** the entity another one stands on (see Stacking, `UNDERTAKING_03a.md`).
- **Standalone start:** generation that begins at a lower level of detail, such as one flat or one room, instead of a whole level.

## Decisions

1. **Builders are organised by level and by function, not by theme.**
   - Builder names are lowercase and dotted:
     - `level`, the root, is theme-neutral;
     - `home.*` builders handle a home's building, storey and unit levels;
     - `room.*` and `core.*` are function builders, reusable by every theme.

     A function builder takes its look from the area's path, through selection. It takes its behaviour from the function tag, the modifiers and the size, never from a subtheme's name. So one `room.bathroom` builds a studio's 2 × 2 shower room and a mansion's bathroom with a freestanding tub. How rooms still differ between subthemes: see Framework, Differences.
   - Public toilets with stalls (school, office) would be a separate function builder (`room.washroom`) that uses the same fixture sub-builders.
   - Folders under `Internal/Generator/Map/Builders/`:
     - `Framework/`: brief, standalone start, allotment, test hooks;
     - `Level/`;
     - `Home/`: home-specific builders;
     - `Rooms/`: function builders;
     - `Parts/`: sub-builders, with `Structure/`, `Layout/` and `Furnishing/` below it.
   - `Placeholder/` and `Test/` stay as they are.
2. **Every builder can start standalone.**
   - A builder's `BuildRoot` creates what its parent would otherwise have given it:
     - a space;
     - the area, sized from `CnfMap.Start.Size` or from its own `Demand` (see Framework);
     - the envelope with its facades and windows. A building writes its own outer walls (W1);
     - an entrance: a real door that nobody can pass, since the outside is void;
     - the theme path, picked as for a style group (04, decision 9) unless `CnfMap.Start` names it.
   - Then the area is expanded as usual.
   - `CnfMap.Start` names the builder to start with; generated configs start at `level` (see Config).
   - **A room started alone ignores the graph**, unless `CnfMap.Start.UseGraph` says otherwise (decision 5). Uses: tests, debugging, and special purposes in the game, such as a main screen where rooms generated on the spot are seen through cracks in the darkness.
   - A level of detail that can't hold the graph fails the run with `BuildFailed` and a message naming the limit. Example: a room with `UseGraph` holds one node. Size alone is never a reason to fail (decision 17).
3. **Plan, allot, write.** Every expansion runs these stages in order:
   - read the brief;
   - lay out the slots;
   - allot nodes and POIs to slots;
   - write: areas, faces, openings, features, entities;
   - change the area's state.

   All search and retrying happens in memory before the first write, so no write is ever undone. Cancellation is checked before the first write, as now. Leaves are different: a room's furniture is checked against what already stands in the map, so nothing is planned in memory there (decision 11).
4. **Write ownership.**
   - **W1:** the builder that splits an area writes every face between two of its new children.
     - Faces between the area and its siblings make up the area's envelope, which the parent wrote.
     - **The building owns its outer walls** *(2026-12-26)*. It decides its shape, writes every face to free void on the edge of that shape, and stores where these walls are (facades, decision 9). Builders below only cut openings into them.
     - `level` writes only what lies between two of its children: party walls between touching buildings, and the ends of skybridges. It gives each building a box and says which sides are shared. The building fills those sides completely, and reaches the side of its box wherever a skybridge ends; elsewhere it may stay back.
     - The part of a wall above a lower neighbour's roof belongs to the taller building, as a blank wall without windows.
     - A face that an ancestor has already written isn't written again. The wall between a flat's room and its balcony lies on the building's facade, so it stays the building's.
   - **W2:** in the same step, it realizes every passage it plans between its children.
     - It cuts the openings and builds the features.
     - It places their clearances on both sides (`Clearances`, 04).
     - It marks the passage realized.
   - **W3:** a face with one playable side and one non-playable side (free void, a sealed leaf) may get openings from any builder of the playable side's subtree. So windows are cut by whoever decides the room behind them (decision 9). In addition:
     - the builder that seals an area may cut windows with closed dressing into that area's facade, although neither side is playable, and it cuts the area's doors: real openings with `EnOpeningPass.None`;
     - the flat may cut openings between a room and the balcony of the same flat;
     - **glass outer walls** *(2026-12-26)*: the builder that creates the room behind a face to free void may change the boundary type of that face, in the same step. So a conservatory gets `wall.glass`. The new type must block movement, be no thicker than the old one (openings beside it are fitted to its thickness), and be set before anything is cut into the wall. Walls to sealed space, party walls and the wall behind a balcony stay fixed.
   - **W4:** only leaf builders place furniture, props, POIs and lights, and only in their own cells. Splitting builders place only reservations, such as opening clearances.
   - **W5:** the writer picks a shared face's boundary type with `BorderBoundaryType`, from the paths of both sides as they are when it writes. Structural choices, such as a party wall, are its own. It sets `Dominant` where the rule picks the wrong side.
     - **Written before the zones are known** *(2026-12-26)*. A child that will be split has no zone yet when its walls and doors are written, but realization later resolves every face with the final paths, zone ranks included. So the dominant side can change after the wall is written. The boundary type and the opening's asset stay as the writer chose them (both are stored); only looks follow the final paths. Two rules follow: the writer always stores an opening's asset, never leaving it to the default of a path that may still change, and a builder that gives an area its zone doesn't expect that zone's boundary type and opening defaults to apply to the envelope (except for glass, W3).
   - **W6** *(2026-12-27)*: a builder that creates an area nobody works on later finalizes it in the same step. Such an area names no builder. This covers sealed flats and their balconies, and both kinds of elevator shaft. Without it, generation would stop at the first sealed flat: a planned area without a registered builder is an error.
   - Consequences:
     - when an area is expanded, its walls to siblings and every opening in them are fixed, and the builder lays its children out around them. Faces to free void still get windows, and may become glass (W3);
     - only the building decides which cells it has;
     - a splitting builder hands on all cells of its area, balcony cells included;
     - this is what 04's theme-border note asks for: areas get their paths when they are created, so the writer knows both sides.
   - This refines D5's "lower-level builders realize them":
     - a passage is planned and realized in one step;
     - lower builders honour it as a pinned passage;
     - MAP-NOTES D5 is updated in P11.
   - Rejected: children realizing the passages their parent planned. Two siblings would both write the shared wall, and the first one expanded would decide the door alone.
5. **The graph enters at every level** *(decided 2026-12-13 with the user: the full contract in 05)*.
   - Every expansion allots the area's nodes and POIs to its slots and plans a passage for each edge between slots (see Graph contract).
   - **What is strict, and what is free** *(2026-12-26)*:
     - strict, because it is the flow of the playthrough: which regions connect and in what order; locks, secrecy and direction; start, exit, goals and solutions lie in their node; a node's region is connected;
     - free, because it is only the building: which rooms a node consists of, their size, shape and look, and how many flats or storeys it covers.
   - **Without nodes:** an area without nodes, because the graph is empty or ignored, is built without allotment. Every slot is an ordinary room, neighbours get the doors the program wants, nothing is sealed for lack of a node, and the graph invariants don't apply. There is no start, exit, goal, solution or lock.
     - This isn't the same as a one-node graph, which has a start and an exit.
     - The graph is still generated and stays in the world, but no area refers to it.
   - 06 adds the validator.
6. **Size comes from the graph, scale from the config.**
   - `RelSize` is a rough ratio, not an exact size *(2026-12-26)*. The middle of a node's allowed floor area is `RelScale(node) × RoomArea`:
     - `RelScale` is `RelSize` divided by the smallest `RelSize` in the whole graph (graph index, Framework);
     - `RoomArea` is `CnfMap.Scale.RoomArea`, default 12 m², times a factor in the building builder's tuning (block 1, house 1.2, mansion 2; see Framework, Tuning).
   - The range around it is ± `CnfMap.Scale.SizeTolerance` (first value 0.5): with `RoomArea` 12, a node of `RelScale` 1 may have 6–18 m², one of 2 may have 12–36 m². Ranges overlap, so a node of 2 may end up smaller than one of 1; only the tendency counts.
   - Inside the range there is no size error. Outside, the score gets worse with the distance, but nothing fails. There is no upper limit for a node.
   - **Circulation** (lobby, public corridors, stair landings, empty elevator shafts: space shared between units or storeys) may count toward a node's size, but doesn't have to:
     - too small: its rooms and circulation *together* are below the range;
     - too large: its rooms *alone* are above it;
     - so a node that is only a corridor is fine, and so is a small node that owns the lobby and a landing besides its room;
     - it is recognized by the tags `m.public`, `f.landing` and `f.shaft`. A flat's own hall and corridor count as rooms, and so does a mansion's grand hall.
   - Floor area counts, not volume: otherwise the same room would count a third more on a 4 m storey.
   - **Spaces over several storeys** *(2026-12-27)*: for each storey of its building, the floor cells that the space covers there are counted, then added up. A 2 × 2 shaft through 5 storeys counts 20 m².
     - So the areas of a building add up to all its storeys, and a building that sizes itself by its nodes doesn't come out too small.
     - A space without storeys of its own building around it (a room started alone, a skybridge) counts once.
     - The height of a storey doesn't matter, also when it is one cell high or very tall.
   - **A building sizes itself** to the sum of its nodes' middle sizes, plus the circulation its layout needs and a share of sealed space so its shape looks real, within `MaxStoreys`, `MaxFootprintLength`, `MaxFootprintWidth` and `MaxSealedShare`.
     - `MaxSealedShare` limits only buildings larger than the smallest of their type. The smallest building is always allowed, however much of it is sealed.
     - Small groups aren't stretched beyond their range to fill a building; the rest is sealed.
     - A group too large for the largest building is no error: its nodes share the floor area in proportion, below their range if needed. Only fewer rooms than nodes gives `BuildFailed`.
   - The allotment's score, the seed sweep and the later map validator use the same rule.
7. **Home's subthemes are building types** *(decided 2026-12-13)*: `block` (an apartment block), `house` (a single-family house) and `mansion`.
   - A unit's kind (studio, one- to three-bedroom flat) is its program, chosen by the floor area its nodes need. So one block mixes studios and family flats, as real ones do.
   - Each subtheme names its building builder (feedback F3).
8. **Zones are room functions.** Home has 26 (see The home theme).
   - A room area carries both its zone (look) and its function tag (behaviour). Area tags come in three namespaces (04, Glossary, Tags; feedback F11): **function** `f.` (`f.kitchen`, `f.bathroom`), the same strings as the asset tags for where a thing belongs, so 04's `AreaTagFactor` favours fitting assets; **modifier** `m.` (`m.salon`, `m.wine`, `m.public`), a variety of a room or unit, also matched against assets (wine racks carry `m.wine`); and **structural** `s.` (`s.storey`, `s.unit`), which builders read and selection ignores.
   - One table in `pages/home-program.md` (Rooms) lists every kind of room with its builder, tags and zone. In code it belongs to the tuning of the builders that lay rooms out, so zone names appear nowhere else.
   - **Rooms come from the program** of the building or flat, not from nodes. Zone hints (`ThmZoneGraph`) say only which room of a node suits a POI, and which rooms suit a secret. They are preferences, never filters.
   - Whether a region is a hub or a dead end is a matter of position (how many other regions it touches), not of the kind of room. So corridors, halls and stairwells become hubs because of where they lie.
9. **Storeys, doors, windows and facades.**
   - Storeys are 3 cells high (mansion ground storeys 4).
   - Slabs and walls are centred on their planes (D1); thicknesses are in `pages/home-assets.md`.
   - Doorways are 1 × 3 faces (double doors 2 × 3), as 04 predicted.
   - Windows sit in rows 1–2 (a bathroom's low, wide one only in row 2, right under the ceiling).
   - **The building stores its facades** *(2026-12-26)*: a list on its `LilMapArea`, one entry per straight outer wall: position, direction, bay pattern.
     - An entry (`LilFacade`, built 2026-12-27) holds the faces of the wall (`Rect`, so its height too), the outer side (`Front`) and the bay widths along U (`Bays`).
     - Together the entries describe the building's outline, also one with wings or an attached garage. A lower part is an entry of its own. Entries of one area don't overlap.
     - The list is set when the building creates its shell (`LevelMapEditor.SetFacades`, once only) and never changes afterwards. `ResetArea` keeps it, as it keeps the walls. Builders below read it. So a flat needs to know nothing about the building's builder or tuning.
     - Shared sides and blank walls (W1) get no bays, so no windows.
     - An area without a building above it (a flat or room started alone) gets its facades from `StandaloneStart`.
   - **Bays are 2 or 3 cells wide**, in a pattern picked at random by seed, for example `2 3 3 2`, `3 2 2 3`, `2 3 2 3` or `2 2 3 3`, that adds up to the length of the side. That works for any length from 2 cells up.
     - Mirrored patterns are only more likely, not required (tuning).
     - Every side has its own pattern. Sides of equal length usually get the same one, in the same direction, so walls can run straight through the building.
     - It is the same on every storey.
     - A stairwell on a facade stands on a 2-cell bay, so its side needs one there.
   - **Windows are centred in their bay** by being narrower than their cells:
     - the large window (1.7 m with its frame) takes all cells of its bay, 2 or 3;
     - the narrow window (0.84 m) takes both cells of a 2-cell bay, or the middle cell of a 3-cell bay;
     - joined narrow windows fill a whole bay;
     - the high window of a bathroom (1.32 m) takes all cells of its bay.
   - A window is allowed when the cells it takes lie in one room. A room of 3 cells or more can then always have one; a room of 2 cells can at most positions, and the layout avoids the others for rooms that need a window.
   - **Windows are cut by the builder that creates the area behind them**, in the same step, into the building's bays (W3) *(decided 2026-12-14, open question 6)*:
     - flats and house storeys, for their rooms;
     - the block storey builder, for public corridors and the lobby;
     - `core.stairs`, for the half landings;
     - the room's builder says which windows it wants (`Demand`: none, high, narrow or large, and how likely; `pages/home-program.md`, Windows);
     - a partition prefers bay boundaries.
   - **Sealed space gets closed windows.** The builder that seals an area cuts windows into its bays with closed dressing (tag `g.sealed`: a lowered roller shutter on the front, or drawn curtains on the back; see Opening dressing), so facades seen from balconies look lived-in and nothing inside shows.
   - Why not the building cutting every window up front:
     - windows go only where rooms need them, never into a WC or a closet;
     - layouts follow the graph and differ between storeys, and they need no fixed points to work around;
     - columns still line up, because bays repeat on every storey; a room without a window leaves a gap, as in real blocks.
   - **Balconies** *(refined 2026-12-26)*:
     - the building plans them, stacked, in whole bays. It claims their cells outside the facade and writes slab, railing and the wall behind (W1). It gives the cells to the storey, the storey to the flat, and the flat makes them one `room.balcony` leaf;
     - the flat cuts the balcony door and the windows beside it (W3);
     - hard rule: a balcony lies in front of exactly one flat, so no party wall ends inside its bay, and never in front of a stairwell or a public corridor;
     - normal rule: its door opens from the living room, a bedroom or the kitchen;
     - a sealed flat's balcony is a `Reserved` leaf of its own, made by the storey, with a closed door nobody can pass;
     - a flat started alone may get one too, by seed (`BalconyWriter` in `StandaloneStart`).
10. **Stairs are shaped features in cores that span storeys.**
    - `LilFeature.Shape` is new (see Features; built in `UNDERTAKING_03a.md`, R1). Stairwells and elevator shafts are children of the building, spanning its storeys. A stairwell has one landing leaf per storey.
    - **Stairs are always a core, in houses too** *(2026-12-26)*, so no storey has to plan around stairs that already stand in one of its rooms. In a house it looks like stairs in the hall: one side of each landing has no wall and is an `Open` passage to the storey.
    - **Every storey has a shared leaf next to the core:** a hallway or public corridor in a block (the lobby on the ground storey), the hall in a house. The building makes one opening per storey from the landing into it, and the storey cuts all other doors.
    - A mansion's grand hall is a core too, two storeys high *(decided 2026-12-13, open question 4)*. Other double-height spaces come later.
    - An attic is reached by a stairwell that goes up to it, otherwise by a hatch with a ladder. Usually it is stairs in a mansion and a ladder in a house.
    - Ladders and their hatches stay in ordinary rooms and get no core.
    - Flat roofs only, and only as structure: nobody walks on them (Non-goals).
11. **Rooms are furnished in two stages** *(order changed 2026-12-26: POIs come last in stage 1, so that a goal can stand on furniture)*.
    - Stage 1:
      1. walking paths between the room's doors, kept clear;
      2. kept spots for the room's POIs, as reservations on free floor cells: one cell each for start and exit, one shared cell for all goals, optional goals and solutions. A path leads to the cell beside each, not into it;
      3. required fixtures (marked in the room table);
      4. radiators, then main furniture, with clearances;
      5. the POIs. Start and exit go to their kept cells. A goal or solution goes on a surface, if a path can reach the cell in front of that furniture, and the surface doesn't forbid it in the catalog (`AllowPoi`, *2027-01-02*); otherwise to the shared cell. Then the kept spots are removed.
         - *(Built 2026-12-27)* A surface counts as reachable up to 1.5 m high (`RoomTuning.ReachHeight`), with enough headroom. Several goals stand side by side on one surface if they fit.
         - Kept spots avoid the clearance of the doors and never cut the room in two. When a room has too few free cells, they are shared: first the exit with the goals, then more.
    - Stage 2: ceiling lamps, what belongs to the furniture (lamps, mirrors), decor, clutter.
    - A placement planner tries spots in a fixed order (wall runs, corners, under windows), asks the catalog for candidates that fit (`MaxBox`), and tests each with `FindEntityConflicts`. It refuses furniture whose clearance covers a kept spot itself: the map wouldn't notice, since reservations never conflict with each other.
    - **Fixtures stand side by side along the wall, in real metres**, not one per cell. Clearances still take whole cells (D11).
    - **Required fixtures are laid out together** *(built 2026-12-27)*, by a small search with a fixed limit (`FixtureLayout`): the first free place is often the wrong one in a small room. When not everything fits, it tries smaller assets, then puts things back to back on a line through the middle of the room *(built 2026-12-27, P2.1a)*, then leaves out as few as possible. In bathrooms and WCs the toilet is the last to go, then the sink, then the bath or shower.
    - **Everything with a clearance stays usable** *(built 2026-12-27)*: the cell in front of it stays joined to the doors by free cells.
    - **The smallest size comes from the same search** *(built 2026-12-27)*, run for growing boxes with the door at every place. So `Demand` and the real room can't disagree. It assumes outer walls on at most two sides that meet in a corner.
    - **What hangs on a wall claims the wall, not the floor** *(built 2026-12-27)*: radiators, towel rails, wall lamps, mirrors, paper holders. The player can walk past, and nothing can stand against them, so they need no clearance of their own. The planner hangs nothing over a kept spot, since the map wouldn't notice.
    - **When something doesn't fit:**
      - a fixture: a smaller asset, otherwise it is left out and counted in `LilStats`. A bathroom without a bath is odd, but playable;
      - a POI: its kept spot always works. Only a room where no arrangement gives every POI a place fails the run with `BuildFailed`, for example one without a free floor cell. The allotment avoids such rooms. A theme without POI assets, such as the debug catalog, fails the run too.
12. **No per-area degeneration overrides yet** *(decided 2026-12-13, open question 7)*. Builders leave `LilMapArea.Degeneration` null, so every area inherits the map's value. Overrides, such as a pristine room in a ruined flat, come later.
13. **Stacking** *(decided 2026-12-13: designed in 05; mechanism decided 2026-12-14, open question 8: a field, `LilEntity.Support`, one level)*. Entities may stand on other entities' top surfaces. The design moved to `UNDERTAKING_03a.md` 2026-12-14 and was built there, before 04. Chains of any depth and surfaces per rest face were added there as phase S3 (2026-12-14).
14. **Real catalog files live in `Catalog/` at the repository root** *(decided 2026-12-13, open question 2)*: `_assets.json` (with its parts since 2027-01-01, see `pages/home-assets.md`), `_degeneration.json` and one file per theme. The library never reads files; tests and the seed sweep load them.
    - **One folder per catalog** *(decided 2026-12-26)*: home's is `Catalog/Home/`, with the catalog id `home`. A catalog has an id since 04, and there can be several.
    - **It is the source of truth.** Tests here depend on it, so it lives beside the code that needs it. The editor app keeps a copy among its own catalogs (`Resources/Game/<folder>/Catalog/`), as the game will; a copy is refreshed by hand when the library is updated there.
15. **Opening dressing is part of the opening** *(decided 2026-12-14, open question 9)*. Curtains, blinds, shutters and number plates are asset keys on the opening, picked by the builder that cuts it. See Opening dressing.
16. **Rules are hard or normal** *(decided 2026-12-26)*. This holds for all builders.
    - **Hard rules** always hold. They are about the flow of the playthrough (which nodes connect, locks, secrecy, direction, POIs in their node, regions connected) and about what is physically needed (a stair box with its approach and arrival cells, a door that isn't blocked).
    - **Normal rules** describe what a sane building looks like: stairs open into a hall, bedrooms are dead ends, the WC lies near the entrance. They never forbid a layout, they only change its score.
    - All normal rules share one weight, which high degeneration can lower later. Then stairs may open straight into a bathroom. In 05 the weight is always 1.
    - Where the two kinds disagree, the graph wins: nodes without an edge get a wall between them, even where a sane flat would have a door.
17. **Builders cope with any size** *(decided 2026-12-27)*. Smallest sizes and limits describe normal results. Degeneration can make rooms and buildings abnormally small or large, and no builder refuses an area because of its size, whether a parent, `CnfMap.Start.Size` or degeneration made it so.
    - **Smaller:** what doesn't fit is replaced by something smaller or left out, required fixtures too. The room still has its floor, walls, doors and the paths between them. A 1 × 1 bathroom may hold a toilet or nothing. A building too small for its usual stairs takes smaller ones or a ladder.
    - **Larger:** the builder goes on by the same rules, with more of the same or more empty space, and the work grows no faster than the area.
    - **Unnaturally large rooms** *(decided and built 2026-12-27, P2.1a)*: more than 2 times the usual area *(changed 2026-12-27 by the user, before from 5 times on)*.
      - **The usual size follows from the room's tags:** `f.bathroom` means 2 × 3 m, together with `m.grand` 4 × 4 m. So a bathroom that is large on purpose isn't taken for an unnatural one.
      - **Up to 5 times** (or below 26 m²) such a room is always filled: one set of furniture per usual area, at most four, each thing anywhere in the room. It has dividing walls as often as a filled huge room.
      - **From 5 times on**, and at least 26 m², it is huge and draws what it becomes:

      | Outcome | Chance | What it looks like |
      |---|---|---|
      | Filled | 60% | sets of furniture all over the room: copies of one set, sets laid out anew, or rows of one kind each (equally often). With place for fewer than four patches: as up to 5 times |
      | Spread out | 20% | one set, each thing anywhere, much empty space |
      | Bunched up | 20% | one to three sets close together in one place, the rest is empty |

      - Dividing walls stand in 60% of the filled rooms and 25% of the others, about one per 30 m². Three of four start at a main wall, and 60% reach the ceiling. They never cut off a part of the floor and never start at a door or window.
      - Where a set has no wall, its things stand back to back along a line. Mirrors, paper and towel rails need a wall and are missing there.
      - Every room says what one set is and what size is usual, or that it may be of any size (corridors, lobbies).
      - The draw uses its own random sequence, so rooms of ordinary size don't change.
      - Halogens stay in rooms that aren't huge.
      - All numbers are first values (`LargeRoomTuning`).
    - **Height too:** a storey may be one cell high, or very tall.
    - `BuildFailed` remains only when the flow can't be kept: fewer rooms than nodes, or a passage or POI without any place.
    - In 05 nothing makes such sizes yet, but the builders are written and tested for them from the start.

## The builders

![The area tree of an apartment block, with the builder of each area](img/builder-tree.svg)

| Builder | Level | Expands into | Writes (W1–W3) | Steps |
|---|---|---|---|---|
| `level` | level | one building per style group, skybridges | party walls between touching buildings and the doors in them; skybridges with floor, roof, walls, windows and doors; portals | 1 |
| `home.block` | building | storeys (basement, ground, typical, top), stairwell, elevator shaft (finalized at once) | outer walls and facades, slabs between storeys, the roof slab, balconies with slabs and railings, core walls and one opening per storey from the core, the shaft's doors and ladder, the front door | 1 |
| `home.house` | building | storeys (basement, ground, upper, attic), stairs, garage | as above without a shaft, plus the garage door | 1 |
| `home.mansion` | building | storeys, the grand hall (two storeys high), service stairs | as above without a shaft, plus the doors of the grand hall and its gallery | 1 |
| `home.storey.block` | storey | hallway, public corridor or lobby, flats, common rooms, cellar blocks, sealed flats and their balconies (finalized at once) | party walls (`wall.party`), corridor walls, flat entrance doors, corridor and lobby windows, closed doors and windows of sealed flats | 1 |
| `home.storey.house` | storey | the storey's rooms (house and mansion) | partitions, doors, windows, a conservatory's glass walls | 1 |
| `home.flat` | unit | the flat's rooms, balcony | partitions, doors, windows, the balcony door | 1 |
| `home.cellars` | unit | a basement corridor and cellar cages | mesh walls (`wall.mesh`), cage doors | 1 |
| `core.stairs` | core (spans storeys) | one landing per storey | stair flights (features), railings, the stairwell holes, grilles and gates, the half-landing windows | 1 |
| `core.hall` | core (spans storeys) | a mansion's grand hall: the hall, two storeys high, and its gallery on the upper storey | the gallery's slab and railing, the grand staircase (a feature) | 1 |
| `room.*` | room | (leaf) | nothing but its entities | 2 |

An elevator shaft needs no builder in 05: the building makes it (Features). One may come with working elevators and their cabins.

**Room builders** (function builders). `pages/home-program.md`, Rooms, lists every kind of room with its builder, tags, zone, sizes and contents:
- **Rooms of a home:**
  - `room.hall`: entrance hall, foyer; a mansion's grand hall by size;
  - `room.corridor`: an internal corridor; with `m.public` a public corridor, a hallway or a skybridge; with `m.gallery` a grand hall's gallery;
  - `room.living`: living room; a salon with the tag `m.salon`; the main room of a studio with `m.studio`, which also gets a bed (`BedSet`); a bedsit with `m.bedsit` beside it, which gets a sink and hotplate too (`KitchenRun`);
  - `room.kitchen`: also a kitchenette (`m.kitchenette`), a leaf open to the living room, and a mansion's service kitchen (`m.servants`);
  - `room.dining`;
  - `room.bedroom`: tags `m.master`, `m.child`, `m.guest`, `m.servants`;
  - `room.study`: a library with the tag `m.library`;
  - `room.bathroom`, `room.toilet`;
  - `room.storage`: pantry, closet, box room; with `m.wardrobe` a walk-in wardrobe, dressing room or cloakroom; with `m.bikes` or `m.rubbish` a block's common rooms;
  - `room.utility`: laundry, drying room; a boiler room with the tag `f.boiler`; a meter room with `m.meters`.
- **Rooms elsewhere in a building:**
  - `room.cellar`: a private cellar cage or a house cellar; a wine cellar with `m.wine`, a workshop with `m.workshop`;
  - `room.garage`;
  - `room.attic`: with `m.shared` a block's drying attic;
  - `room.balcony`: balcony, loggia: the only outdoor space;
  - `room.lobby`: a block's entrance lobby;
  - `room.landing`: a storey's landing in a stairwell;
  - `room.conservatory`.

  All of these are leaves with two stages.

**Sub-builders** (`Parts/`):
- **Structure:**
  - `ShellWriter`: envelope faces by boundary role;
  - `PartitionWriter`;
  - `OpeningCutter`: chooses the column, the asset and everything else about an opening (Framework, Cutting openings);
  - `PassagePlanner`: a passage from an edge;
  - `FacadeBays`: bay patterns, and which cells a window takes;
  - `DividerWriter`: dividing walls inside an unnaturally large room *(built 2026-12-27)*;
  - `StairFlight`;
  - `LadderShaft`;
  - `BalconyWriter`.
- **Layout:**
  - `RectSplitter`;
  - `UnitLayout`: a flat's or a house storey's rooms, by constrained growth;
  - `CorridorSpine`: a block storey's access;
  - `NodeAllotment`;
  - `VerticalAllotment`: nodes to storeys.
- **Furnishing.** Whoever places a piece of furniture also places what belongs to it; everything else has exactly one owner *(2026-12-26)*:
  - `PlacementPlanner`;
  - `PathKeeper`: walking paths between doors, as `reserve.path` chains (D11); built in `UNDERTAKING_03a.md` (Walking paths, W1). It accepts paths that already exist as part of its network;
  - `PoiPlacer`: the kept spots, and the POIs at the end of stage 1;
  - `Lighting`: ceiling and wall lamps. One ceiling lamp per started 16 m², and one every 4 cells in corridors (first values, `RoomTuning`). Where none can hang, a wall lamp takes its place. A room may prefer small spotlights (`t.lamp.spot`), one per started 1.5 m² in an even grid, instead of ceiling lamps, where the look has them *(2026-12-27, user)*: modern bathrooms and toilets have halogens, but huge ones don't. *(Built 2026-12-27, without the rule for corridors, which comes with them in P3.)* All ceiling lamps of a room are alike. Flat ones hang in any room, hanging ones only where 2.1 m stay free below. A room where no lamp fits has none; this isn't counted. *(Built 2026-12-27, P2.1a)* Rooms higher than 4 m get wall lamps too, up to one per 16 m² and at least 3 m apart, since the light from the ceiling doesn't reach the floor. The middle of a huge, tall room may stay dark. A ceiling lamp that would hit a dividing wall moves to a cell beside it;
  - `LargeRoomPlan`, `RoomPatches`, `LargeRoomFurnishing`: what an unnaturally large room becomes (decision 17). A few sets go anywhere in the room; the floor of a huge one is cut into patches of about the usual size with free lanes between them, and each patch is furnished as a small room *(built 2026-12-27)*;
  - `Radiators`: radiators and towel rails. One radiator under each window; when it can't go there, for example behind a kitchen counter, it goes on another wall or is left out. A bathroom gets a towel rail instead, or in a modern look sometimes a radiator of its own kind (`t.radiator.bath`), seldom both. None in cellars, garages, attics, storage and on balconies. *(Built 2026-12-27)* Windows joined side by side count as one. The first room with radiators comes in P2.3;
  - `BedSet` (with bedside lamps), `SofaSet` (with a floor lamp, and a TV on a stand), `DiningSet`, `DeskSet` (with a desk lamp);
  - `KitchenRun`: straight, L, U or galley. Units stand side by side, 0.6 m apart, from a corner on, without a filler panel at the other end; wall units and the hood line up with the units below them;
  - `BathroomFixtures`: toilet, sink with its mirror, bath or shower, washing machine. *(Built 2026-12-27)* Bath or shower is drawn by weight; when the drawn one doesn't fit, the other is tried. The narrow hand basin is the sink's smaller replacement. At most one mirror per sink, and exactly one wherever the wall above is free. Mirrors are hung before the towel rail, so that it can't take their place;
  - `ShowerSet`: a tray with a screen or curtain, or a cabin *(both built 2026-12-27; the shower head is part of these models)*, or a walk-in shower (later). Which version of the screen, the curtain or the cabin it is, is no longer decided here *(2026-12-31)*: the planner takes the version for the walls around it for everything it places (`VersionOf` and `NeedsWalls` in 04);
  - `WardrobeWall`, `ShelfWall`: bookshelves, or the soviet wall unit with its TV. The room builder decides first whether the room gets a TV on a stand or a wall unit;
  - `Decor`: pictures, clocks, rugs, plants, vases. No mirrors: one over a dresser or in the hall belongs to the room builder that places that furniture;
  - `Clutter`: small props on surfaces and floors; items on a surface are picked to fit its headroom (`FindSurfaceHeadroom`, `UNDERTAKING_03a.md`), so a low, degenerated room gets nothing it can't hold;
  - `DoorDressing`: doormats, also the one inside a flat's entrance, and nameplates beside flat doors in public corridors (entities); number plates are opening dressing, set by the cutter.

  A sub-builder never names an asset. It asks for a role by tag (`t.mirror`, `t.radiator`, `t.lamp.ceiling`; `ThmQuery.Require`), and every role it asks for is a tag of its own in `pages/home-assets.md`. There is no list of roles in code.

## Framework

- **Context** *(built 2026-12-27)*. `MapBuildContext` gains:
  - `Graph`, the world's graph, for every builder (feedback F1): a read-only index built once per map generator, with nodes by id and the edges of each node, all returned sorted by id. It is never null but may be empty (hand-made or editor maps). An area without `GraphNodeIds` is built without nodes (decision 5). The index also carries the smallest `RelSize` in the graph and `RelScale(node)` = `RelSize / smallest` (a float), the one relative size used for floor area (decision 6). In code it is `MapGraph`. An area or passage that names a node, POI or edge the graph doesn't have is an error;
  - `Themes` *(2026-12-26)*, one `ThemeSelector` with its `ThemeResolver` (`ThemeResolver.ForStyle`, 04), built once per map generator for the config's style. So every builder resolves paths and selects assets with the style's knob values, and resolved paths are shared between steps. Until now no builder selects anything; the placeholder asks for fixed keys.

  The catalog is there already (`MapBuildContext.Catalog`, 04). Editor, graph and themes are kept in one object, `MapBuildShared`, which the map generator hands to every step.
- **What exists already** *(2026-12-26)*. 04 and 03a built much of what the sub-builders need. It is reused, and logic that now sits in the placeholder moves to `Parts/`, so there is one copy, used by the placeholder too:

  | Part of 05 | Built on |
  |---|---|
  | graph index (F1) | `GraphIndex` (`Internal/Generator/Graph/Meta/`): visit orders, lookup by id, edges per node |
  | `ShellWriter`, `PartitionWriter` | `ThemeBorders`: dominant side, boundary role, `BorderBoundaryType` |
  | `OpeningCutter` | `OpeningMargins`, `OpeningFit`, `ThemeSelector.FitOpening`, `OpeningParts`, `Clearances`, `CatalogEntries`; and from `PlaceholderRoom` how a door, a joined row of windows (`PickJoins`) and dressings are added |
  | `StairFlight`, `LadderShaft` | `FeatureSizing`, `StairRules` |
  | `Clutter` | `SurfaceHeadroom`, and from `PlaceholderFurnishing` how things are put on surfaces and piled |
  | paths between doors | `PathKeeper` |
- **Cutting openings** *(2026-12-26, interior and bathroom doors and windows built 2026-12-27)*. `OpeningCutter` cuts an opening so that it passes 04's catalog checks:
  - **Where** (fitting rule decided 2026-12-20, F10): it tries the columns whose `OpeningMargins` leave room for the opening first (real flats put doors a little off corners anyway); it uses a default asset only when it fits the slot, otherwise selects a fitting asset by slot. When nothing fits, see "When no door fits" below. Common forced slots: a door in a room's corner, at the end of a 1-cell corridor (trimmed on both sides), a flat's door beside a party wall. Home's 1-cell doors are 0.84 m wide with their frame, so they fit in nearly all of them (`pages/home-assets.md`, Openings).
    - *(Built 2026-12-27)* Order for a door: the columns one cell from a corner, then the others, the corners last, by seed within each group. The first column where the default asset fits wins, then the first where any suitable asset fits.
    - A column counts only when it is one whole uncut wall, nothing stands in the door's clearance, and, for a passage, it lies between the passage's two areas and within its `Region`.
    - A door is 1 × 3 faces, so a room 1 or 2 cells high takes none. Until P4.1 the cutter then returns nothing.
  - **When no door fits** *(decided 2026-12-27, built in P4.1)*. A low room must not fail a level (decision 17), so the cutter tries, in this order:
    1. a door 1 × 3, in any wall its caller offers. For an edge the parent offers every wall between rooms that may carry it, not only one;
    2. a low door where the wall is lower: 1 × 2 in a wall 2 cells high, 1 × 1 in a wall 1 cell high, to crawl through (tag `t.door.low`). They are never used in higher walls. Locks and direction work as on any door;
    3. a `Hole` without an asset, as large as the wall allows, counted as a fallback. It keeps the lock, secrecy and direction of its edge in the data, so the playthrough stays right even if it looks odd. The map rules allow that for holes, but not for arches.

    Only when there is no free piece of wall between the two sides at all, the run fails with a reason (`MapBuildContext.Fail`). The entrance of a room started alone gets a low door too, but never a hole: nobody could pass it anyway.
  - **Which asset.** It always names one. The default of the kind and boundary role is right for ordinary doors and windows only, because the role says nothing about what is behind the wall:
    - a flat's entrance lies between two enclosed areas, so its role is `InteriorWall`, and the default would be an interior door;
    - a balcony door lies in an `ExteriorWall`, so the default would be an entrance door;
    - a `Hole` has no default, and without an asset it draws nothing.

    So the builder says what it needs (an entrance, a balcony door, a cage door, a front door, a garage door, a gate, an elevator door), and the cutter selects by tag and slot. The column "Picked by" in `pages/home-assets.md` lists which.
  - **What it copies** from the asset: the clear size as the `Inset`, and `FrameProtrusion`. The key is interned with `CatalogEntries.AddAsset`.
  - **What it copies** from the passage: locks, secrecy, direction. Then it links the passage and calls `MarkPassageRealized`. A door that nobody can pass (`EnOpeningPass.None`: sealed flats, closed elevator doors, the entrance of a standalone start, a front door that isn't the exit, a kitchen's vent) has no passage and no locks (the editor and the validator refuse both); the player learns it by trying the door.
  - **`Front`** *(rules of 2026-12-26 and 27)*. The first rule that applies wins:
    1. *a secret opening:* the disguise faces the node that isn't secret, when only one of the two is. Otherwise it faces the node closer to the start, counted in edges and ignoring locks, since the player normally gets there first; when both are equally close, the node the edge starts from. This holds for one-way secret doors too. A secret hatch always faces up (Edges, Secret edges);
    2. *a one-way door:* the side from which it can be passed, so the bolt is where it can be opened;
    3. *any opening in an outer wall* (`ExteriorWall`): outside. This covers windows, front doors, balcony doors and garage doors, so curtains always hang inside;
    4. *a flat's door:* into the hallway or public corridor;
    5. *an attic hatch:* down; *a floor hatch:* up;
    6. *any other door:* into the room with the higher zone rank, and on a tie to side A.
  - **`Mirrored`:** picks the side of the hinges, so that the leaf opens against the nearer perpendicular wall; with none near, the asset as it is. *(Built 2026-12-27)* Near means within 2 cells (`MapBuilderTuning.HingeWallDistance`), and with a wall as near on both sides the asset stays as it is too. The side of the hinges is read from the anchor of the asset's moving part.
  - **Joined windows:** the cutter first decides which neighbours join, since a joined window is another part, with another clear size and inset. A row shares its asset, `Front`, `Mirrored` and dressings, and is linked with `Joined`.
  - **Clearances** are linked to the opening with `Bound`, so they go when it goes. There is none on a side that is void.
  - **Windows** *(built 2026-12-27)*. `FacadeBays` says which faces a window takes in a bay, the cutter which asset:
    - every bay with the room behind it gets a window; a room that wants a high one gets only one, in a bay drawn by seed;
    - large windows or rows of joined narrow ones: drawn once per room, so its windows match (chance of a row: `MapBuilderTuning.WindowRowChance`, first value 0.3). Their asset and dressing are the same in the whole room too;
    - what doesn't fit becomes smaller: large, joined row, narrow, small, none. A high one that doesn't fit is left out. So low rooms and bays cut off by a partition work too;
    - a window starts 1 row above the room's own floor, a small or a high one 2 rows; less in low rooms. A high one touches the ceiling of a normal storey; in a higher room it stays in the same row, in line with the other windows of the facade *(2026-12-27)*;
    - a wall with something solid or an enclosed area in front of it gets no window;
    - a catalog without a window of the wanted tag gives the default window of the place.
  - *(Built 2026-12-27)* A **secret passage** is refused until its doors come (P4.3).
- **Brief.** `AreaBriefs.Read(context, area)` returns the area's:
  - cells (a mask over its bounds);
  - resolved path, degeneration and tags;
  - nodes, sorted by id, with `RelSize` and the edges among them and to the outside, and the POIs handed to this area (`PoiIds`);
  - pinned passages (below);
  - envelope: every outer face, with its boundary and opening, and what lies beyond: another area, a sealed one (`Reserved`), a solid cell or the end of the coordinates, or nothing. The areas beyond are listed once each, with their paths. Joining the faces into walls is up to `ShellWriter` and `FacadeBays`;
  - facades: the building's, or the area's own when it was started alone.
- **Pinned passages:** every live passage with an end at this area or at an ancestor whose openings, features or portals touch this area's cells.
  - The brief gives each one's cells in the area and the nodes that may hold them *(2026-12-27)*: usually one, both ends of the edge when the area holds both.
  - An `Open` passage pins the cells along its open faces, within its region if it has one. One of them in the right slot is enough, since the border stays a way through while any face of it is left. An opening, feature or portal needs all its cells in one slot.
  - The slot that holds those cells must hold the node of the passage's edge on this side.
  - A passage without an edge (architectural) pins the same node as the other side, since D5 allows one only within a node. The leaves right behind it say which node that is; when they hold none, the area at its far end does.
  - Each lands in a room, and no partition ends at one (a hard rule).
  - Besides passages, a feature that already stands in the area pins its cells. They come in two lists, each of which lies in exactly one slot *(2026-12-27)*: the foot (the feature's box and the cells it is climbed from, for a ladder the one in front of it) and the arrival cells. An area over two storeys may give them to two slots.
- **Demand** *(built 2026-12-27)*. `AMapBuilder.Demand(context, request)` is a sizing query:
  - input: nodes, a path and tags;
  - output: the smallest and the preferred box of a normal result, and which windows a room wants (none, high, narrow or large), with tags of what may hang on them (`t.curtains`, `t.blinds`; *2026-12-27*). One of them is drawn per room; without tags the windows stay bare.

  - **`WindowChance`** *(2026-12-27)*: how likely the room gets its windows at all, 1 unless said otherwise. `Demand` draws nothing itself, since parents may ask it several times. Whoever creates the room draws once (`RoomDemand.DrawWindows`). A bathroom has 0.15 (`RoomTuning.BathroomWindowChance`), so a flat's layout doesn't look for an outer wall for it; when it lies at one anyway, the chance decides.

  Parents size their slots with it and cut the windows it asks for, and `BuildRoot` sizes a standalone start with it. The smallest box is no limit: decision 17. The default is "any box, no windows".
- **Standalone start.** `StandaloneStart` is the shared part of every `BuildRoot`:
  - space and area;
  - the path: `CnfMap.Start` names theme, subtheme and zone, each optional. Theme and subtheme default to what the root rule picks. Without a zone, a builder names only its function tag (`room.bathroom` → `f.bathroom`), and the zone is the theme's zone of the same name (`bathroom`), or none when there is no such zone. So `room.*` builders know no zone names;
  - the envelope through `ShellWriter`:

    | Start | Walls |
    |---|---|
    | room | a facade opposite the entrance if it gets a window; the others are partitions |
    | flat | a facade opposite the entrance, by seed also a second one (a corner flat); the others are party walls |
    | storey, core | facades on all sides |
    | building | writes its own (W1) |

  - bay patterns for its facades, and the windows the builder wants; for a flat, by seed, a balcony;
  - an entrance: a real door cut by `OpeningCutter`, passable from neither side. So the area sees it like any other door, with its clearance and as a start for paths;
  - `GraphNodeIds` = every node of the graph, and `PoiIds` = every POI, or both empty when the graph is ignored (decision 5).
  - **Rooms** *(built 2026-12-27)*:
    - the theme is drawn by weight within the style (`StylePicker`). The subtheme too, but only among those that allow the room's zone, and without looking at their node ranges: a room alone could otherwise never be a mansion's. When none allows it, the room has no subtheme;
    - a subtheme that `CnfMap.Start` names stays, and a default zone it doesn't allow is left out;
    - a function tag in `CnfMap.Start.Tags` replaces the builder's own, and the default zone follows it: `room.utility` with `f.boiler` is a boiler room;
    - tags a parent gives to only some rooms are drawn *(2026-12-27)*: a builder names them with their chances (`PossibleTag`). A bathroom alone has `m.washing` in 30%; in a home, the unit builder still gives it to exactly one room;
    - size: `Start.Size`, otherwise the preferred box, otherwise the smallest, otherwise 4 × 4 × 3. The room starts at cell (0, 0, 0);
    - the facade's side is drawn among those at least 2 cells long, if there are any. The ceiling is a roof slab, since nothing is above;
    - where no door fits, not even a low one (P4.1), the entrance is left out. Nobody could pass it anyway.
- **Failing a run** *(built 2026-12-27)*. `MapBuildContext.Fail(message)` ends the run with `BuildFailed` and the reason, for cases that are no mistake in the code: a room that uses a graph of several nodes, a style without a theme, a theme without a boundary type for a wall it needs.
- **Hand-down of POIs** *(2026-12-26)*. `LilMapArea.PoiIds`, sorted, stands next to `GraphNodeIds`. Whoever hands nodes to children hands down their POIs in the same step (Graph contract, Allotment, POIs). A room places exactly the POIs in its list.
  - Rules *(built 2026-12-27)*: a POI goes to one child only, unlike a node, which may be split. A `Reserved` area lists none. The entity of a listed POI must stand in the leaf that lists it. A POI that no area lists may stand anywhere, so maps made by hand stay valid. That every listed POI has an entity is an invariant (6), not a rule of the map.
- **Progress** *(2026-12-26, built 2026-12-27)* = steps done ÷ (steps done + steps expected).
  - **Done** are the steps the world has counted (`LilStats.Steps`). The map alone can't tell: a sealed area took no step of its own.
  - **Expected** is asked of the builder of every pending area: what is left of its own steps (`AreaSteps`, at least one), and what everything below will take (`StepsBelow`, default 0).
  - A builder that splits an area answers `StepsBelow` from the floor area: about two steps per 11 m² (first value, `MapBuilderTuning.StepsFor`). It counts the floor itself, since only it knows its storeys. Sealed areas count nothing.
  - It never goes back, since the generator doesn't publish a lower value. It depends only on the world, so it goes on correctly after a pause or a load.
  - Simulated on three levels (51, 550 and 1,667 steps), it stands still for at most 2% of the steps and is wrong by 1–4%. Children sharing their parent's credit was rejected: wrong by up to 45%, because all storeys are built before any flat, and all flats before any room.
- **What the builders need from the catalog** *(decided 2026-12-26, changes F3)*. 04 lets a builder name entries it can't do without (`CatalogNeeds`), and `Start` and `Restore` check those of the root builder only. With builders that hand areas to other builders:
  - `AMapBuilder.FindCatalogProblem` becomes virtual and gets the style too. It stays the only thing `Start` and `Restore` ask, and they ask only the root builder.
  - A builder also names the builders it may hand areas to. The default check covers its own needs and, through them, theirs. So a standalone flat is refused when the catalog lacks something its bathroom needs.
    - *(Built 2026-12-27)* `ChildBuilders` holds the names. They may form cycles. A name that isn't registered is skipped, and the message names the builder that has the need.
  - `level` overrides it, because the builders of its groups are named by the catalog. For every theme the style can draw, and each of its subthemes, it checks that the named builder is registered, that it can build a group inside a given area, and its needs. It also refuses a style without a drawable theme.
  - Why not `Start` for every root, as F3 said: with a catalog that names a building builder that isn't registered yet, every standalone room and flat would be refused because of a builder it never uses.
  - Needs stay few: a builder that picks by tags and defaults has none. Those of home's builders are the keys and tags they ask for by name: `wall.party`, `wall.mesh`, `wall.bars`, `wall.glass`, the elevator doors (a need of `home.block`), the graph markers.
- **Registry and root.**
  - `MapBuilderRegistry` registers every builder above.
  - The root builder is `CnfMap.Start.Builder`, or `level` when it is null. Until `level` exists (P8), the default stays `placeholder`.
  - `CnfMap.Start.Builder` replaced `CnfMapDebug.ForcedBuilder` (see Config).
- **Tuning** *(decided 2026-12-14, open question 1)*: tuning records in code.
  - Each builder family has an internal immutable record with a `Default` instance:
    - `MapBuilderTuning` (framework: the floor area per expected step; `AllotmentTries` joins it in P4.2 and `VerticalTries` with the building builders);
    - `HomeBlockTuning`, `HomeHouseTuning`, `HomeMansionTuning`: storey heights, how often bay patterns are mirrored, core sizes, the elevator threshold, the balcony share, the room-size factor;
    - `HomeFlatTuning`: unit types, programs and their growth order, typical room sizes, the table of rooms;
    - `RoomTuning`: furnishing settings such as the placement order, and lamps and spotlights per m².
  - A builder receives its record through its constructor, when `MapBuilderRegistry` registers it. Tests construct builders with their own records (tiny storeys, one allotment try).
  - Tuning belongs to builders, never to subtheme names. Data says which builder builds a subtheme (F3), so a new subtheme that reuses a builder gets that builder's tuning without code, and code never names a subtheme.
  - Data names that tuning needs, such as the knob values `old` and `soviet` (bedsits), zones and function tags, appear only in tuning records. The catalog test checks that each one exists.
  - Smallest sizes aren't tuned. A room builder computes its smallest normal size from what its required fixtures need, and reports it through `Demand`. Typical sizes belong to the tuning of the builder that lays the rooms out (the flat's program).
  - Level scale and limits stay in config (`CnfMap.Scale`). A record can later move to config (as a `Cnf*Opt` record, like the graph processors') or to theme data, one record at a time, when a second theme or the editor needs it.
- **Differences between subthemes** *(2026-12-26)*. Room builders behave the same everywhere. Every difference comes from one of four places:

  | Source | Example |
  |---|---|
  | includes: what exists | piano, bidet, bench in the hall |
  | weights: which one is picked | plain or freestanding tub |
  | size: how much fits | single or double sink |
  | modifier, set by the unit or building builder | which room gets the washing machine (`m.washing`) |

  - A room builder asks for its optional items by role in every home, for example a bathroom for `t.bidet` when there is room. Home has bidets only for rich homes (`wealth`), so in others the query finds nothing and nothing is placed. That is no error for an optional item. Weights can't keep things out: the lowest result is 1 (`SelectionWeights`).
  - The unit builder gives `m.washing` to exactly one room: the utility room, otherwise the bathroom, otherwise the kitchen.
- **Test hooks** *(built 2026-12-27, in `Helpers/` of the test project)*.
  - `GraphFixtures`: hand-made graphs — one node; a chain; a hub; with a lock; with a secret node; with a one-way edge; two plain edges between the same nodes, and two with the same lock; a secret loop (A to S and back, both one-way); a group in two parts; a building with several entrance nodes; a node with three POIs.
  - `BuilderInvariants`: checks the graph invariants below, that no passage is left planned, and that after every step each planned area names a registered builder (W6).
  - `StandaloneRun`: runs one builder as the root and returns the world, with the checks after every step, the progress and the recorder.
  - `CatalogRequestRecorder`: catalog requests that find nothing (Phases). `ThemeSelector` reports them through an optional callback, which real runs don't set.

## Graph contract

What is strict and what is free: decision 5. Which rules are hard: decision 16. An area without nodes skips all of this.

### Allotment

Every expansion that creates children allots its nodes to them. `NodeAllotment` is shared by every splitting builder. Picture: `img/node-allotment.svg`.

![A four-node graph allotted onto a flat: slots coloured by node, an architectural door within a node, a locked door, a secret door, and the pinned entrance](img/node-allotment.svg)

- **Input:**
  - the slots, each with:
    - cells and capacity;
    - function;
    - suitability for POIs and secrets: zone hints for rooms, builder rules above that;
    - neighbours, with the passage kinds possible to each (door through a shared wall; hatch, hole or stairs through a shared slab);
  - the nodes, with their size ranges (decision 6);
  - the edges;
  - the POIs handed to the area;
  - the pinned passages.
- **Output:**
  - **Slots:** each slot's nodes (`GraphNodeIds`). A leaf slot holds at most one node. A slot that will be expanded may hold several, which its own builder allots later. So a program needs at least as many rooms as nodes.
  - **POIs:** each slot's POIs (`PoiIds`), see below.
  - **Edges:** for each edge whose nodes sit in different slots, the slot pair and the kind of its passage.
  - **Leftovers:** slots without a node are sealed (`Reserved`) or merged into a neighbour of a node.
- **Procedure.** Deterministic: nodes are ordered by id, slots by position, and ties are broken by key.
  1. Seed the slots that pinned passages force.
  2. Grow the nodes in breadth-first order from all pinned ones at once:
     - parts of the graph that no pinned node reaches start from the node holding `Start`, or else from their first node by id. Parts needn't hang together: a group often has several, and the player gets from one to the other through another building;
     - a node takes a free slot next to a slot of an already placed graph neighbour, so the edge between them can be realized there;
     - a node keeps taking adjacent slots until it is inside its size range, so a node can span a hall, a living room and a kitchen;
     - a node of several flats also owns the public corridor between them, since flats connect only through it. Two such nodes on one storey split the corridor with a door.
  3. Choose a slot pair for every edge between slots, among all pairs that the hard rules allow:
     - every edge gets one passage of its own. Another crossing between the same two nodes is never added for a chokepoint edge;
     - two edges between the same nodes each get a passage of their own. They prefer different pairs of rooms, such as hall–kitchen and living room–kitchen (a normal rule). For a secret loop this also keeps the way out from giving away the way in.
  4. Give no opening to neighbouring slots of different nodes that share no edge: they are walls.
  5. Score the result: size error (decision 6), the normal rules, number of fallbacks. Retry with up to `AllotmentTries` (4, framework tuning) layout variants; keep the best.
- **Hard rules of an edge's place:**
  - `Open` passages and arches have no leaf, so they can't be locked, secret or one-way. They are allowed only inside a node, or between two nodes joined by a plain edge (no conditions, not secret, both ways). So a kitchenette belongs to the living room's node or to one joined to it by a plain edge; otherwise it gets a wall.
  - See-through walls (mesh, glass, bars) never hold a secret door, and never stand between a secret node and another node. So a cellar cage is never secret.
- **Normal rules of a flat:** the circulation rules in `pages/home-program.md`, inside a node as well as between nodes. For example, the bathroom prefers the node that owns the hall. When that node is too small, it goes elsewhere: an only bathroom behind a locked door is odd, but playable.
- **POIs** *(2026-12-26)*. A node in only one child passes all its POIs to it. A node split over several children gives each POI to exactly one of them.
  - Hard rules:
    - every POI ends up in exactly one leaf, and that leaf holds the POI's node;
    - never in an elevator shaft or in sealed space. So the allotment gives every node with POIs at least one room that can hold them;
    - a room can hold POIs only when it has floor cells that no door needs: one each for start and exit, one for all others together (decision 11). The allotment knows the doors, so it can check this. A 1 × 2 hall with two doors holds none.
  - Normal rules:
    - the room's zone suits the POI (`PoiKinds`). An exit in a bathroom is odd, but allowed;
    - a node's POIs are spread over its rooms, so the player has a reason to walk through all of it. This also keeps start and exit apart when they share a node;
    - rooms that can hold the POIs beside their required fixtures come first. In a WC, a 1 × 2 storage or a 2 × 2 bathroom a fixture is left out for the POI;
    - larger rooms first; narrow corridors and stair landings last, since a POI there can block the way.
  - POIs with the fewest suitable rooms choose first (usually start and exit), ties by id.
  - Above the rooms (level, building, storey) the children have no zones yet. There the choice uses the builder's rules and the size.
- **Fallbacks.** Used only when the best try still leaves an edge without a pair. The run never fails for a merely awkward graph.
  1. A short corridor taken from a neighbouring slot of one of the two nodes, so the slots touch. It must keep that node's cells connected.
  2. A portal between two doorways in the two nodes' slots: deliberate wrongness, the last resort.

  Fallbacks are counted in `LilStats` (`GraphFallbacks`, `PortalFallbacks`), and the seed sweep reports them as suspicious. Between storeys and between buildings there are more ways before a portal; see below.

### Across storeys

Rewritten 2026-12-26: nodes are spread so that few edges need a way up, instead of by their distance from the entrance.

- **`VerticalAllotment`** (building level) tries several ways to spread the nodes over the storeys and keeps the best, as `NodeAllotment` does. The tries come from the area's seed; their number is framework tuning.
  - Connected nodes stay on the same storey where possible. A node may cover several storeys, and then also owns the core's landings between them.
  - The score counts the edges that stairs and shaft don't cover. Edges that skip a storey count much more. Storeys filled beyond their size cost too, but only softly.
  - Nodes with an entrance get a room on the storey of that entrance. A front door to the outside is on the ground storey; `level` chooses the storeys of the others (Between buildings).
  - Dead ends may go to the basement or, under the roof, to the attic.
- **How an edge between storeys is realized**, in this order:
  1. the stairwell (below). It also serves an edge that skips a storey, when one of its nodes owns the landings between;
  2. an empty elevator shaft, if there is one and the edge suits it (Features);
  3. between neighbouring storeys, a hatch with a ladder, or a hole for a one-way edge down. A secret edge uses this only downwards (Edges, Secret edges);
  4. an edge that still skips a storey: one of its nodes also gets a small room on each storey between, with ladders up and down. The room belongs to that node, so the flow doesn't change;
  5. a portal, only when no such room fits.

  The last two are counted as fallbacks. Whatever the building places in plan, both storeys' builders receive as a pinned passage. Simulated on 10,000 graphs with storeys of 150–300 m²: 0.9–1.0 edges per building of several storeys are left after stairs and shaft, and 3–6% of the buildings have an edge left that skips a storey.
- **The stairwell in the graph.** Where an edge goes depends on what the flow needs:
  - *an open flight*, for an edge without conditions, secrecy and direction, or inside one node;
  - *a gate at the foot of a flight* closes off everything above. It stands on the faces between the landing and the flight's first step, and the flight behind it belongs to the upper node. So the gate lies on the border between the two nodes, and the edge is an ordinary `Door` passage; the flight itself is architectural. It carries conditions, and direction either way, so one-way edges upwards work too;
  - *a door between landing and hallway* closes off only that storey, and the stairs go on. Then that side of the landing has a wall with a door instead of the open side.
- **Nodes and landings:** a node may own the whole stairwell, with other nodes branching off on several storeys. The allotment prefers that, since the stairwell is the natural hub. The landings at both ends of a flight hold the same node, or the two ends of an edge. Otherwise the flight between them is sealed (Features).

### Between buildings

*(2026-12-26)* `level` places the ways between buildings before it creates the buildings.

- **Order of the buildings:** in one row, or in two rows facing each other across a gap.
  - There are at most 5 groups, so `level` tries every order in one row and in two, and counts the edges between buildings without a direct way. The fewest win; among equals the seed decides, so single rows still occur.
  - In two rows a building reaches those beside it in its row and those across the gap. The rows never touch, so the facades along the gap keep their windows. `level` shifts the buildings along the gap so that those with an edge face each other, with enough overlap for their bridges.
  - Measured on 4,998 levels with several groups: 10.7% of the edges between groups have no direct way in one row, 0.4% in two rows. With 2 or 3 groups every pair has one.
- **Two forms**, chosen for each pair of neighbouring buildings:
  - *touching:* a door in the shared party wall, only between floors of equal height;
  - *with a gap:* a skybridge, on any storey both have. The sides facing each other are then ordinary facades with bays and windows, so detached houses and mansions become possible. The bridge takes the place of a window.
- **Storeys:** `level` knows from `Demand` roughly how high each building gets, and gives each edge a storey whose floor is equally high in both buildings: the ground storey first, spread over more storeys when there are many. Edges of the same node go to the same storey where possible. These are normal rules.
  - The building treats the ways as pinned passages: the edge's node gets at least one room there, on that storey. A building has 2.4 entrance nodes on average, one in ten more than 4.
- **Floors of different height** *(the user's idea)*: a mansion's ground storey is 4 m, a block's 3 m, so their upper floors differ by 1 m. A skybridge can join them with stairs or a ramp inside. The stairs need 2 cells of length (6 risers) and a free cell at each end, so the bridge is at least 4 cells long. In a longer bridge a ramp may take their place (first value: from 6 cells of ramp). They are features inside the bridge's one leaf, so they need no passage of their own.
- **The skybridge** is a leaf area, a child of `level`, 2 cells wide, with its own floor, roof, walls and windows, written by `level` (W1) and furnished by `room.corridor` with `m.public`. It belongs to one of the edge's two nodes, and the edge is the `Door` passage at the other node's end, so it can have conditions, secrecy and direction.
- **Edges without a direct way:** a skybridge that runs along inside the gap, past the buildings between, on a storey where the gap is free. Bridges that cross use different storeys. When that doesn't fit either, a portal, counted as a fallback.
- Rejected: bridges over a lower building in a single row. Most buildings are about equally low, so it helps only when others get a sealed storey more.

### Edges, locks, secrets, POIs

- **Passage kind by situation:**

  | Situation | Passage | Realized by |
  |---|---|---|
  | rooms side by side | `Door` | a doorway; an arch between living and dining, where the hard rules allow it |
  | open plan (a kitchenette off a living room), a landing's open side | `Open` | a virtual passage: faces without a boundary, and a seam where the floor changes |
  | across a slab | `Climb` | a hatch with a ladder |
  | down, one-way | `Drop` | a hole or hatch, no ladder |
  | between storeys at a core, plain edge | `Stairs` | a stair flight between landings |
  | between storeys at a core, any other edge | `Door` | a gate at the foot of a flight, or a door between landing and hallway |
  | between storeys through an empty shaft | `Door` | the shaft's door on the other node's storey; the shaft belongs to one of the two nodes |
  | between buildings | `Door` | a door in the party wall, or at one end of a skybridge |
  | no way at all (fallback) | `Portal` | two doorways joined by a portal |

  `Vent` is no passage in 05: every wall that takes an ordinary door also takes a secret one. The kind stays in the data for later, for example for degeneration. Vents are decoration here: an internal kitchen gets one instead of a window, as an opening nobody can pass.

- **Locks.**
  - The edge's conditions are copied onto its opening's `Locks`.
  - One door carries all of an edge's locks. For now it is an ordinary door of the dominant path, marked by the lock dressing (see POIs below).
  - **Lock families** *(deferred 2026-12-14 with open question 5)* pair a solution's look with its door's (home: `key`, `code`, `fuse`, `crowbar`; `pages/home-assets.md`). They come back with the real POI assets. The design kept for then:
    - the door's asset is picked with each condition's lock-family tag, or `g.lock.multi` when no asset has them all (`multi` is reserved, never a family name);
    - the door is cut at a higher level than the room holding the key, so the family of a solution POI is a pure function: a seeded draw from the world seed and the POI's id over the families that the theme's assets support. The door cutter and the room builder compute the same answer independently.
- **Secret edges** get secret openings, tagged `g.secret`: the dominant path's `SecretOpenings` default (the bookcase in walls, the hatch under a rug in floors), or one the builder asks for (the wardrobe in bedrooms, the panel door where no furniture suits).
  - From the disguised side it can't be told from furniture or wall; from the other side it looks like an ordinary door or hatch (Framework, Cutting openings, `Front`).
  - Through a slab a secret edge leads only downwards, from the disguised side above: a ladder below the hatch would show where it is. Otherwise it gets a secret door, at a stairwell the one between landing and hallway. A gate never hides anything.
  - A secret node prefers rooms whose zone hint allows secrets: storage, attic, cellar, study.
- **One-way edges:**
  - a door with `PassableFrom` set. It is bolted on one side (asset tagged `g.oneway`), unless the edge is secret too: secrecy chooses the asset, and the direction is only stored. In generated graphs every one-way edge is secret, so only hand-made graphs have bolted doors;
  - or, between storeys, a drop.
- **POIs.** Each POI gets a `Poi` entity, placed at the end of stage 1 by the room that lists it (decision 11). For now every graph element is a debug sphere *(decided 2026-12-14, open question 5 deferred)*, easy to tell from the debug boxes and from home's furniture:
  - `Start`: `debug.poi.start`, its box the player's box;
  - `Exit`: `debug.poi.exit`, on the floor;
  - `Goal`: `debug.poi.goal`, on a surface when one can be reached (stacking, 03a);
  - `OptionalGoal`: `debug.poi.optional`, like a goal;
  - `Solution`: `debug.poi.solution`, on a surface or on the floor;
  - obstacles: a locked opening's dressing is `shared.marker.lock`, a sphere over the opening, on both sides (see Opening dressing). A locked secret opening gets none, so it shows no sphere.

  The assets carry the tags `g.poi.start`, `g.poi.exit`, `g.poi.goal`, `g.poi.optional`, `g.poi.solution` and `g.marker.lock` (`pages/home-assets.md`), so real assets replace them later through data alone. The editor app draws them as spheres inscribed in their boxes (the box's smallest extent as diameter). It learns that from the catalog, not from the keys, which it doesn't know since 04's T8 *(decided 2026-12-26)*: the markers' materials have the param `shape` = `sphere` besides their `color`.

  Every POI must be reachable: `PathKeeper` reserves a path to the cell beside it.
- **Size:** decision 6.

### Invariants

These are checked by `BuilderInvariants` in 05's tests, and by 06's validator later. They hold for maps built from a graph; a map whose root area has no nodes isn't tied to one.
1. Every node of an area is in at least one child. A finalized leaf holds at most one node. A leaf without a node is `Reserved`.
2. A node's cells are connected without passing through another node.
3. A crossing between two nodes exists only for an edge of the graph, and every edge has at least one passage. A chokepoint edge has exactly one.
4. Every pinned passage lands in a slot that holds its node.
5. Direction, secrecy and conditions are copied from the edge to its passage and openings.
6. The POI lists of the children add up to their parent's, and each POI's entity stands in the leaf that lists it, which holds the POI's node.

## Features

![Stair shapes on the 1 m grid: a straight flight crossing the slab, stacked U-turn flights in a shaft, and a spiral](img/stairwell.svg)

- **Shapes and their rules** (`LilFeature.Shape`, rise and run, the box per shape, the checks) moved to `UNDERTAKING_03a.md` (Stair shapes, phase R1) on 2026-12-14. What follows is how the builders use each shape. The sizes are for 3 m storeys; a 4 m storey (a mansion's ground storey) needs larger boxes: `Straight` W × 7 × 5 or `UTurn` 2W × 5 × 4.
- Smallest sizes of stairs are hard rules, since stairs can't be built below them. Which stairs a builder picks when several fit is a normal rule.
- **`Straight`:**
  - box W × 5 × 4 (W = 1 to 4);
  - it crosses the upper slab's plane, so the box itself is the stairwell hole (01, Features). The upper landing owns the box's top layer;
  - the stairs of a house, and the grand staircase of a mansion's grand hall (3 or more wide);
  - the arrival cell is beyond the box's far end, on the upper floor. With one cell to step on, a core takes 1 × 7 cells.
- **`UTurn`:**
  - box 2W × 4 × 3 per storey: two flights side by side, with the half landing at the far end;
  - boxes of consecutive storeys stack in a shaft;
  - the faces between stacked boxes are empty, so the well stays open and gives headroom;
  - the floor landings lie outside the boxes, at the near end. A core takes 2 × 6 cells;
  - the stairwell of a block, the service stairs of a mansion;
  - **storeys of different height:** all flights of one stairwell have the length of the longest, and the 3 m ones get a deeper half landing (box 2W × 5 × 3). Flights of 4 cells above ones of 5 would leave an open gap behind every upper flight.
- **`Spiral`:** box 2 × 2 × 3 per storey, stacked like `UTurn`; compact stairs in a small house, or a tower. A core takes 2 × 3 cells. Only for 3 m storeys.
- **Ladders:** a 1 × 1 column with a `Hatch` on its top face (the attic ladder), or the maintenance ladder of an empty shaft.
- **The stairwell core** (`core.stairs`), in blocks, houses and for a mansion's service stairs:
  - A child area of the building spanning its storeys.
  - Expanded in one step into one landing leaf per storey (`room.landing`). The building gives the landings their zone: `stairwell` in a block and for service stairs, `hall` in a house.
    - Each flight is a feature in the lower landing's cells, linked to the passage between the two landings.
    - Railings go on the faces along flights and around holes.
    - The core's opening to each storey was made by the building (W2): an open side, or a wall with a door where the flow needs it. In a block the hallway behind it has the zone `stairwell` too, so both look like one larger landing with flat doors around it.
  - Hard rules: no partition runs through a flight, its approach cells or its arrival cells, and the open side or door of a landing isn't blocked. Normal rule: the open side prefers a hall or corridor.
  - **Grille and gate:** a wall of bars (`wall.bars`) one cell wide at the foot of a flight, with a gate in it (Across storeys). In a `UTurn` the flight from below ends beside the gate, so the gap between the two flights is closed by bars up to the ceiling: a second stairs asset, named through `LilFeature.Asset`. The open sides of other shapes are closed by the grille or a wall. In a house it is a normal door at the foot of the stairs, with walls along the flight (a normal rule).
  - **Sealed flight:** a grille without a gate; in a house a plain wall.
  - **Windows** of a stairwell on a facade: in rows 2–3 of the storey the flight starts from, one per flight, so it stands about 0.8 m above the half landing. It crosses the line between two storeys, where the core has no slab. No window above the last flight.
- **The grand hall** (`core.hall`, mansions only):
  - A child area of the mansion spanning its ground and first storeys, at least 6 × 10 cells: 1 to step on, 7 of stairs, and a gallery 2 deep.
  - Expanded in one step into two leaves:
    - the hall (`room.hall`, zone `grand_hall`): its floor on the ground storey, open up to the first storey's ceiling except under the gallery;
    - the gallery (`room.corridor`, tag `m.gallery`, zone `grand_hall`): a walkway on the first storey along one or more of the hall's walls.
  - It writes the gallery's slab and the railing along its open edge (W1).
  - It builds the grand staircase (W2): a `Straight` flight in the hall's cells, arriving on the gallery, linked to the passage between the two leaves.
  - **Its doors** to rooms on both storeys are placed by the mansion, before the storeys are laid out (W2):
    - which: one for each graph edge from the hall's node to a node on that storey, and at least one to rooms of the hall's own node, if it has any there. The same for the gallery;
    - where: at regular, preferably symmetric places (a normal rule);
    - the storey treats them as pinned passages.
  - Its size counts on both storeys (decision 6): 120 m² for the smallest hall with its gallery. So it suits larger nodes better, but a smaller one can still get it.
  - The hall and the gallery act as the two landings of a flight, so the rule of Nodes and landings applies to them.
- **Elevator shaft**, made by the building *(2026-12-26)*:
  - 2 × 2 cells over every storey, one leaf with the function tag `f.shaft`, finalized at once (W6). No cabin in 05 *(decided 2026-12-13, open question 3)*. Two forms:
    - **Sealed** (the default): a `Reserved` leaf. Its closed doors on each storey are openings nobody can pass.
    - **Empty:** a playable leaf that serves the graph.
  - **What an empty shaft is in the graph is free:**
    - *a way* between two storeys. Its cells belong to one of the edge's two nodes, for a one-way edge to the lower one, and the edge is the `Door` passage at the other node's door;
    - *part of a node:* a tall, narrow room of it. Each of the node's edges to other storeys may get a door there, so one shaft can serve several storeys;
    - *a node of its own:* a small hub between storeys. In 05 only for a node without POIs, since no room builder furnishes a shaft.

    In all three cases it counts as circulation (decision 6): it can make up for a node that is too small, but never makes one too large. Otherwise a shaft used only as a way would be too much for a small node: 20 m² over 5 storeys, where the smallest may have 6–18 m².
  - Which edges suit it: without conditions and not secret, since a jammed open door blocks and hides nothing. A shaft passes storeys without touching them, so it suits edges that skip a storey.
  - **Direction:** a maintenance ladder over the whole height makes it two-way; it is within reach of every open door. Without a ladder, or with a gap in it too large to cross upwards, it is one-way, down (`PassableFrom` on the door).
  - **Doors:** where the shaft serves a storey, a `Hole` with a jammed, half-open door. Elsewhere closed doors. Both take the two cells of the wall (2 × 3) and stand in the middle: 1.4 m clear, 1.6 m with the frame (first values), so they fit between walls of any kind.
  - Working elevators come later. They need a feature kind (`Lift`), a passage kind, a cabin entity and game behaviour.
- **Feature realization** is built (04, feedback F5). The asset is the default of the path at the feature's base cell, by shape, then kind.
  - **`LilFeature.Asset`** *(decided 2026-12-26, built in P6)*: a builder may name the asset, as for openings (an interned key, 0 = the default). One default per shape isn't enough for home: a house has straight stairs of two widths and a mansion a grand staircase, a stairwell with a gate needs stairs with a closed gap, and a ladder under a hatch differs from one in a shaft. Zones can't tell them apart, since an elevator shaft has none and a hall may hold any stairs.
    - The realizer uses the named asset; one that doesn't fit gives `debug.missing`, as now.
    - The catalog stage checks that a named asset exists, is a `Feature` and fits the kind, the shape and the size.
  - **Sizes:** a flight between walls is drawn narrower than its box, and the rise follows the floors' thickness. So home's stairs stretch along X and Z, and ladders along Z; otherwise they wouldn't fit their space.
- **For the map check of 06:** a staircase connects only its foot and its arrival cells, not every cell of its box.

## Stacking

Stacking needs no catalog, so its design moved to `UNDERTAKING_03a.md`. It is built:
- the data (`LilEntity.Support`, `LilEntityType.Surfaces`);
- the editor and validator rules;
- the removal cascade;
- realization;
- a placeholder demo.

05's builders use it for tabletop items, POIs on tables, books on shelves, a TV on its stand, and a lamp on a nightstand. The catalog side (`ThmAsset.Surfaces`) is built too (04, feedback F6).

## Opening dressing

Things that belong to an opening without being the opening asset: curtains, blinds, roller shutters, number plates, tape. D10 forbids entities claiming faces cut by an opening, so they are part of the opening instead.

The data, the asset kind, realization and checks are built (04). What is left for 05 is home's dressings, picking them, and their depth.

- **Data:** `LilOpening.DressingFront` and `DressingBack`, interned asset keys (0 = none). Front is the side the opening's `Front` names: the outside of a window or a balcony door, the corridor side of a flat door.
- **Asset kind `Dressing`** (built in 04, feedback F7):
  - `Fits` names the opening kinds it dresses;
  - the realizer fits it to the opening's clear area: stretched (curtains, blinds, shutters, tape), or placed at its `Anchor` in the clear area for a fixed-size item (a number plate at the top centre);
  - variants give colours and wear, such as torn curtains;
  - `Parts` serve joined openings, as for windows.
- **Who picks:** the builder that cuts the opening, at cut time (decision 9 says who). It selects in the context of the area on that side: curtains in bedrooms, blinds in kitchens, none in bathrooms, torn ones when degenerated.
  - **Drawn by the opening** *(2026-12-26)*: the dressing's variant is drawn with the opening's dominant area, on both sides, since a dressing belongs to its opening. So the choice of the asset follows the room, but its colour or wear may follow the neighbour. That matters only where both sides are rooms, and windows, which have most dressings, have one.
- **Depth** *(decided 2026-12-26, built 2026-12-27 in P1.1)*. Placement rules knew how far a frame stands out, but not how deep a dressing is, so furniture could stand inside heavy drapes. So `LilOpening` stores the depth of the dressing on each side (0 without one), set by the builder from the asset's box. `EntityPlacementRules.CheckDrawnOpenings` measures from it or from the frame, whichever stands out more, and `MapCatalogChecks` compares it with the catalog.
  - The limits are those of the frame: at least 0 and below 0.5 m. The catalog check refuses deeper dressing assets.
  - The depth is that of the part or mirrored twin that is really drawn there (`OpeningParts.DressingDepth`).
- **Look only:** dressing never changes what passes. Movement and sight still come from the boundary and the opening.
- **No dressing on secret openings:** the disguise is the opening asset.
- **Lock marker** *(for now, open question 5 deferred)*: the cutter gives a locked opening the dressing tagged `g.marker.lock` (`shared.marker.lock`, a debug sphere over the opening) on both sides, in place of any other dressing there, so the player sees it before going in *(both sides since 2026-12-26)*. A locked flat door has no number plate for now. Secret openings stay bare, also locked ones: the marker would give them away. The game reads the lock from the opening.
- **Joined openings:** every part gets the same dressing.
- **Sealed space:** its windows are normal windows with closed dressing, tagged `g.sealed`: a lowered roller shutter on the front, or drawn curtains on the back (decision 9). Its doors are ordinary doors that nobody can pass, with number plates like the others.
- **Door numbers:** a number plate is dressing. The digits aren't data yet; that waits for a later label field.
- **Why fields:**
  - D10 needs no exemption;
  - the stored depth keeps furniture out of the curtain's space;
  - the dressing goes with its opening when the opening is removed;
  - choice comes through selection, like any other asset;
  - it is small: two keys and two depths, one asset kind, one realizer rule.
- **Rejected:**
  - entities bound to their opening: they would need two D10 exemptions, one for the faces the opening cuts and one for the opening's own clearance;
  - dressed opening assets: 04's variants change materials only, so every window and dressing pair would be an asset of its own.

## The home theme

The catalog data for home (`home.json`), sketched here. It grows with the phases: `block` first, `house` with P9 and `mansion` with P10, so `level` never picks a builder that doesn't exist yet. Lists of assets and materials: `pages/home-assets.md`.

- **Theme:** `home`, `Enclosure` `Enclosed`, `StructuralRank` 10, `Weight` 1, `Builder` `home.block` (each subtheme also names its own, F3).
- **Subthemes:**

  | Subtheme | Rank | Weight | Builder (F3) | Group size (F2) | Context |
  |---|---|---|---|---|---|
  | `block` | 0 | 3 | `home.block` | any | `c.cheap` 2, `c.luxury` 0.3 |
  | `house` | 1 | 2 | `home.house` | up to 12 nodes | neutral |
  | `mansion` | 2 | 1 | `home.mansion` | 6 nodes or more | `c.luxury` 4, `c.cheap` 0.1 |

  Of the types that suit the node count, one is drawn only if the group fits into its largest size at the smallest sizes allowed for its nodes (decision 6; the builder's `Demand` knows that) *(2026-12-26)*. When no type passes, the one with the largest buildings is taken. Every node needs at least one room, so the node count stays the first check.

- **Knobs:**
  - `era`: `modern` (default), `soviet` (prefab flats: brown wallpaper, wall units, lino, terrazzo stairs), `old` (pre-war: panelling, ornaments, iron beds);
  - `wealth`: `poor`, `middle` (default), `rich`. Its `Prefer` multiplies on top of the subtheme's, so a poor mansion is faded grandeur.
- **Zones** (graph hints per 04's `ThmZoneGraph`, which are preferences: which room of a node suits a POI, and which rooms suit a secret):

  | Zone | Enclosure | Rank | POIs | Secret |
  |---|---|---|---|---|
  | `hall` | Enclosed | 0 | Start, Exit | no |
  | `corridor` | Enclosed | 0 | – | no |
  | `living` | Enclosed | 1 | all | no |
  | `kitchen` | Enclosed | 1 | Goal, OptionalGoal, Solution | no |
  | `dining` | Enclosed | 1 | Goal, OptionalGoal, Solution | no |
  | `bedroom` | Enclosed | 1 | Start, Goal, OptionalGoal, Solution | no |
  | `study` | Enclosed | 1 | Goal, OptionalGoal, Solution | yes |
  | `bathroom` | Enclosed | 2 | Solution | no |
  | `toilet` | Enclosed | 2 | Solution | no |
  | `storage` | Enclosed | 1 | Goal, OptionalGoal, Solution | yes |
  | `utility` | Enclosed | 1 | Solution | no |
  | `boiler` | Enclosed | 1 | OptionalGoal, Solution | yes |
  | `cellar` | Enclosed | 1 | Goal, OptionalGoal, Solution | yes, but never a cage with mesh walls |
  | `garage` | Enclosed | 1 | Exit, Solution | no |
  | `attic` | Enclosed | 1 | Goal, OptionalGoal | yes |
  | `balcony` | Attached | 1 | Goal, OptionalGoal | no |
  | `stairwell` | Enclosed | 0 | Start, Exit | no |
  | `lobby` | Enclosed | 0 | Start, Exit | no |
  | `hallway` (public corridor) | Enclosed | 0 | – | no |
  | `laundry` (common) | Enclosed | 1 | Goal, OptionalGoal, Solution | no |
  | `salon` | Enclosed | 1 | all | no |
  | `library` | Enclosed | 1 | Goal, OptionalGoal, Solution | yes |
  | `grand_hall` | Enclosed | 1 | Start, Exit | no |
  | `servants` | Enclosed | 0 | OptionalGoal, Solution | yes |
  | `wine_cellar` | Enclosed | 1 | Goal, OptionalGoal, Solution | yes |
  | `conservatory` | Enclosed | 1 | Goal, OptionalGoal | no |

  A goal is never in a secret node, but an optional goal may be; that is why `boiler` and `servants` host only the optional one.

  The subthemes' `Zones` lists keep mansion zones out of blocks, and public zones (`hallway`, `lobby`, `laundry`) out of houses.
- **Defaults:**
  - **Boundary types by role:**
    - `InteriorWall` → `wall.partition` (0.12);
    - `ExteriorWall` → `wall.exterior` (0.3);
    - `FloorSlab` → `slab.floor` (0.25);
    - `RoofSlab` → `slab.roof` (0.3);
    - `Railing` → `railing.metal`.

    Builders pick `wall.party` (0.2) between units, `wall.mesh` for cellar cages, `wall.bars` for grilles and `wall.glass` for conservatories.
  - **Finishes by role:**
    - home: white paint, laminate floor, rendered facade, roofing felt, raw concrete undersides;
    - zones override them: tiles in bathrooms and toilets, oil-painted dado walls and terrazzo floors in a block's stairwell, concrete in cellars and garages, tiles on balconies;
    - `era = soviet` brings brown wallpaper and lino; `old` brings damask and herringbone parquet; a mansion brings oak parquet and silk wallpaper.
  - **Openings by kind and role:** interior door, entrance door, narrow window, attic hatch. Secret openings: the bookcase for `InteriorWall`, the hatch under a rug for `FloorSlab`. Outer walls have no secret default: the only thing to walk onto behind them is a balcony, which can't be hidden. The builder names every other opening (Framework, Cutting openings).
  - **Structure pieces** *(2026-12-26, needed since 04 realizes from the catalog; keys in `pages/home-assets.md`)*. Whatever has no entry is drawn as `debug.missing`:
    - `Panels` for walls, slabs and railings: a two-sided panel, a half panel for faces whose sides look different, and a fill panel around openings. `wall.mesh`, `wall.bars`, `wall.glass` and `railing.metal` are see-through, so they need a two-sided panel of their own;
    - `Mass`, the bare surface of solid cells, and `Filler`, the notches where walls and slabs meet;
    - `Seams`: floor, wall, ceiling, and the threshold under every door without a lower frame;
    - `Features` by shape and kind: the narrow straight stairs, the U-turn for 3 m storeys, the spiral, the attic ladder. Builders name the others.
- **Includes** (sketch). They decide what exists, since they can be limited to subthemes and zones (Framework, Differences between subthemes):
  - one broad `{ "tags": ["o.home"], "exclude": ["t.fixture", …] }`, which also excludes everything that only some subthemes or rooms have, such as `t.piano`;
  - zone includes for fixtures: kitchen units only in kitchens (but the one-piece kitchenette, `t.kitchenette`, in living rooms, where only a bedsit asks for it), sanitary ware only in bathrooms and toilets, boilers in boiler rooms and utility rooms;
  - subtheme includes: pianos and freestanding tubs for `mansion`;
  - degenerated intrusions with ranges, as in 04's example.
- **First values** *(P1.2, to be tuned)*:
  - `modern` prefers `c.modern` and makes `c.soviet` and `c.old` rare; `soviet` and `old` exclude `c.modern`; `wealth` only shifts the weights of `c.cheap`, `c.luxury` and `w.*`;
  - the theme makes `w.worn` (0.2) and `w.broken` (0.02) rare. Degeneration, from 20 up to 200, raises them by 3 and 4;
  - `ComponentMismatch` 0.3.

## Config

- **`CnfMap.Start`** (`CnfMapStart`):
  - `Builder`: a registered builder to start with; null means `level`;
  - `Size`: the start area in cells; null means the builder's `Demand`;
  - `Theme`: one the style can draw; null means picked as for a group. `Subtheme` and `Zone` need it, since they belong to a theme;
  - `Subtheme`: null means picked as for a group;
  - `Zone`: null means the theme's zone with the name of the builder's function tag (Framework, Standalone start). A landing's zone, `stairwell`, isn't named like its tag, so it must be given;
  - `Tags`: the function and modifiers of a room or unit start, e.g. `["f.bathroom"]` or `["m.studio"]`; area tags only (`f.`, `m.`, `s.`);
  - `UseGraph` (`bool?`): null means that a room ignores the graph, while a flat and everything larger uses it. True: a room uses it too, for testing where POIs are placed. False: the graph is ignored at every level of detail.

  `Validate` rejects an unknown builder. Theme, subtheme and zone are checked against the catalog and the style by `LevelGenSession.Start` and `Restore` (`StartCheck`). It replaced `CnfMapDebug.ForcedBuilder`, which also forced the `test` builder. `CnfMapDebug` stays, empty for now (the user's decision, 2026-12-27).
- **`CnfMap.Scale`** (`CnfMapScale`):
  - `RoomArea` (m², default 12);
  - `SizeTolerance` (default 0.5): how far a node's floor area may be from its middle size (decision 6);
  - `MaxStoreys` (above ground, default 8) and `MaxFootprintLength` × `MaxFootprintWidth` (cells, default 48 × 24; the width is at most the length), for one building. A level needs no limit, since it has at most 5 buildings;
  - `MaxSealedShare` (default 0.5), for buildings larger than the smallest of their type.

  These limits are for normal results (decision 17). The map resolver leaves the defaults, and generated configs start at `level`.
- **Builder tuning** is not config: it lives in code, as tuning records (see Framework, Tuning). Of the builders' numbers, config holds only the level's scale and limits (`CnfMap.Scale`).

## Map and data changes

These change the map, world, catalog and config formats. That is fine: nothing is released (AGENTS.md). The changes for stacking and stair shapes are `UNDERTAKING_03a.md`'s.

- **Areas:** `LilMapArea.PoiIds` and `LilMapArea.Facades` (P1.1, built), with the editor, the validator (`MapObjectChecks`) and serialization.
- **Openings:** `EnOpeningPass.None`, passable from neither side (P1.1, built). The editor and the validator refuse it for an opening of a passage, with locks, at a portal's end, and for an arch. They also refuse a locked, secret or one-way arch.
- The depth of the dressing on each side: `LilOpening.DressingFrontDepth` and `DressingBackDepth` (P1.1, built). The dressings themselves are built (04, F7); 05 only fills them.
- `LilFeature.Asset` (P6).
- `LilStats`: `GraphFallbacks`, `PortalFallbacks`, and `FixturesLeftOut` (P1.1, built; raised by the builders that come later).
- **Catalog:** `ThmZoneGraph` loses `RelSizeMin`, `RelSizeMax`, `Hub` and `DeadEnd`, with their checks and tests (P1.1, built).
- **Config:** `CnfMap.Start`, `CnfMap.Scale`; `CnfMapDebug.ForcedBuilder` removed (P1.1, built).
- **Comment** of `EnAreaRole.Reserved`: sealed flats and elevator shafts joined its examples (P1.1, built).
- Internal: `MapBuildContext.Graph` and `Themes`, `AMapBuilder.Demand`, `ChildBuilders`, `StepsBelow` and `EstimateProgress`, and `FindCatalogProblem` virtual, with the style (P1.3, built).

## Feedback for UNDERTAKING_04

Requirements found while designing 05. They were decided for 04 one by one, as questions 9–14 were.

**State 2026-12-26:** 04 built F6, F7, F9, F11 and F12, its side of F2, F3 and F4 (the data), F5 (to be extended in P6), and F8's see-through rule. Left for 05: F1 (P1), the use of F2 and F3, the change of F4 (P1), and the content of F8 and F10. F13 needs nothing. F14's lock families wait for open question 5.

- **F1. The graph for every builder.** Decision 7 gives the graph only to 05's root builder; every builder needs it (nodes, POIs, edges). *(Decided 2026-12-20: 04's decision 7 rewritten. The graph is a read-only index sorted by id, never null and possibly empty; it is built in P1.)*
- **F2. Subtheme graph hints.** Decision 9 picks a group's subtheme by the group's size. A subtheme needs data for that: `ThmSubtheme.Graph` with `NodesMin` and `NodesMax`. *(Decided 2026-12-20: `ThmSubthemeGraph` in 04's data model, the rule in its decision 9. Size is the node count; the range filters, then weight draws; when none fits, the nearest range wins and `GraphFallbacks` counts it; an empty graph counts as one node. The picking is built in P8.)* *(Extended 2026-12-26: after the node count, a second check compares the group's size with the type's largest building; see The home theme, Subthemes.)*
- **F3. Which builder builds a group.** `ThmSubtheme.Builder` (default `ThmTheme.Builder`) names the registered builder for a group of that path. `Start` rejects an unknown name. Data, so a new subtheme can reuse a builder. *(Decided 2026-12-20: `ThmTheme.Builder` required, `ThmSubtheme.Builder` an optional override, in 04's data model and decision 9. `Start` checks every theme and subtheme in the catalog against the registry; an unknown name in a loaded world fails with `BuildFailed`. No capability flag: a builder that can't hold its group fails as a too-low standalone start does. The check is built in P1, the use in P8.)* *(Changed 2026-12-26: `Start` asks only the root builder, and only `level` checks the names, in P8; see Framework, What the builders need from the catalog. So a flag is needed after all, that a builder can build a group inside a given area: the placeholder can't.)*
- **F4. Relative `RelSize` hints.** `RelSize` values depend on the graph config (`MinSize` 1–4, growth), so `ThmZoneGraph.RelSizeMin` and `RelSizeMax` are read relative to the graph's smallest `RelSize`. *(Decided 2026-12-20: relative to the smallest `RelSize` in the whole graph, not per group and not the config's `MinSize`, since hand-made and loaded graphs have no graph config. The ratio is computed once, as `RelScale` on F1's graph index, and shared with decision 6's volume. The hints are floats, an inclusive range, `RelSizeMin` default 0, `RelSizeMax` null for no limit. How strongly a hint weighs the zone choice stays with the allotment.)* *(Changed 2026-12-26: a node isn't a room, so `ThmZoneGraph` loses the size hints, `Hub` and `DeadEnd` in P1. `PoiKinds` and `Secret` stay. `RelScale` stays for decision 6.)*
- **F5. Feature assets.** `Feature` stops being reserved:
  - `Fits` by feature kind, shape and box;
  - `Defaults.Features` by kind and shape;
  - the realizer places stairs and ladders.

  Required in 04 (T5) since 2026-12-14: 03a's R1 realizes the placeholder's stairs before 04, so the catalog realizer must keep realizing them, and T4's `DebugThemeCatalog` carries `debug.feat.stairs.straight` and `debug.feat.ladder` as `Feature` assets; T5 also realizes the ladder's `Hole` opening. *(Details decided 2026-12-20: `Fits` by feature kinds and stair shapes, the box fit derived from the asset's box and `Stretch`; `Defaults.Features` by shape, then kind, used by the realizer without selection; the dressing path of the area at the feature's base cell; `debug.missing` when nothing fits, reported by the catalog check; all three stair shapes and the ladder in the debug catalog. Home's own feature assets come with their builders, from P6 on.)* *(Extended 2026-12-26: a builder may name the asset, `LilFeature.Asset`; the default stays for 0. Built in P6; see Features.)*
- **F6. Stacking data.** `ThmAsset.Surfaces` (each with the rest face it holds things on, default `Bottom`, from 03a's S3) and `ThmAsset.RestFaces`, copied by `AddToMap` into `LilEntityType.Surfaces` and `RestFaces` (built in `UNDERTAKING_03a.md`). Carrying is opt-in in the catalog *(decided 2026-12-14)*: an asset that doesn't set its rest faces gets `Bottom` when tagged `t.tabletop` and `None` otherwise, so a wardrobe can't end up on a table. An asset may set its own, such as a book's `Bottom | XMinus` or a crate's faces for crates stacked on crates. The map layer stays permissive (`LilEntityTypeSpec` defaults to `Bottom`): it judges only what fits, and the catalog says what is meant to be carried. Plus a check: surfaces are boxes within the asset's box (a flat one is open above), each for exactly one face, only on assets with `Body` occupancy. Required since stacking moved to 03a (2026-12-14): 03a's placeholder demo puts items on the debug table, so T4's `DebugThemeCatalog` must carry its surface and give the debug items their rest faces (set, or through `t.tabletop`), or they would be `None`. 03a revises D10's "stacking out of scope". *(Details decided 2026-12-20: `RestFaces` is nullable, so unset falls to the `t.tabletop` rule while an explicit `None` stays; `AddToMap` passes the resolved value explicitly; a warning for a surface that can never be offered; variants never change stacking data. Added: `ThmAsset.InnerMin` and `InnerMax`, the clip box 03a's C1 gave entity types, which 04 lacked. In the debug catalog the vase uses `t.tabletop`, the book explicit faces.)*
- **F7. Opening dressing** *(form decided 2026-12-14, open question 9; see Opening dressing)*:
  - a new asset kind `Dressing`: `Fits` by opening kind; stretched to the clear area or placed at its pivot; variants; `Parts` for joined openings;
  - `LilOpening.DressingFront` and `DressingBack` (interned asset keys, 0 = none), with `AddToMap` interning them;
  - the realizer emits dressing pieces with the opening;
  - checks: a dressing key names a `Dressing` asset that fits the opening's kind (catalog stage); no dressing on a secret opening (map stage).

  *(Decided 2026-12-20: 04 builds it, in T1, T2, T4 and T5, since it already changes `LilOpening` and writes the realizer. Stretched axes come from `Stretch` (X, Z); fixed items sit at `Anchor`, fractions of the clear area; the pivot lies on the boundary's surface on its side, the back turned 180°; `Parts` follow the opening's links, `Mirror` serves mirrored openings; the piece's source is the opening. The debug catalog carries `debug.dress.curtain` and `debug.dress.lock`. P4 only picks dressing.)*
- **F8. Boundary types:**
  - `wall.party`;
  - `wall.mesh`: blocks movement, not sight, not mountable;
  - `wall.glass`: conservatory;
  - `wall.bars`: grilles in stairwells *(added 2026-12-26)*.

  This is content only. *(Decided 2026-12-20: content, in home's `_assets.json`. One rule changed in 04: a face whose boundary type lacks `BlocksSight` (mesh, glass, railing) is dressed by the dominant path on both sides as one piece, so a cage wall or a glass pane never splits into two looks. How notch fillers behave next to see-through walls is checked with the Pictures tool when cellar cages are built, P5.)*
- **F9. A top margin for openings.** A 3-row doorway reaches the ceiling slab's plane, so `OpeningSlot` and `FitOpening` need a top margin (half the ceiling slab) as well as the bottom one. 04's 2-row example never reached a slab. *(Decided 2026-12-20, widened to all four edges: perpendicular walls cut into a rect at its sides too. `OpeningSlot.Margins` replaces the bottom margin, computed by a shared `OpeningMargins` helper from 03a's `OpeningTrims` plus a doorway's floor top and threshold; the map check requires trim + frame; wall fill stays inside the margins. 05's cutters use the helper.)*
- **F10. Clear sizes for home's doors and windows,** as listed in `pages/home-assets.md`. They confirm that 3-row doorways fit. *(Decided 2026-12-20: content only, no 04 change. With F9's margins, height fits everywhere, but most 1-cell doors (clear plus frames 0.96–1.0 m) fit only with no perpendicular wall at their sides. Real sizes are kept; `OpeningCutter` places by fit (Framework), and tests check home's openings against typical slots.)* *(Changed 2026-12-26: 1-cell doors and the narrow window are 0.84 m wide with their frame, so they fit beside any single wall and between most pairs of walls.)*
- **F11. Function tags.** Area function tags are asset "where it belongs" tags, so `AreaTagFactor` favours fitting assets. Structural tags (`storey`, `unit`) match no asset and do nothing. No change, only stated. *(Decided 2026-12-20, beyond the proposal (user's decision): one tag vocabulary gave double meanings (`storage` was both what a thing is and where it belongs) and left structural tags silent only by luck. So every tag has an obligatory namespace, one letter and a dot: `t.` type, `c.` character, `f.` function, `m.` modifier, `w.` wear, `g.` game conventions, `o.` origin, `s.` structural (04, Glossary, Tags). Areas carry `f.`, `m.`, `s.`; only `f.` and `m.` weigh selection; theme data never carries `s.`, which a catalog check enforces, so home's data needs no guard test. The map layer enforces area tags already.)*
- **F12. The example.** 04's sketch uses `studio` and `mansion`. It becomes `block`, `house` and `mansion`. *(Decided 2026-12-20: 04's excerpt follows this document's home theme, with `builder` (F3) and `graph` (F2) shown and bathroom rank 2; its heading says 05 and the real `home.json` are authoritative.)*
- **F13. Degeneration overrides.** 05 sets none yet (decision 12); 04's `LilMapArea.Degeneration` stays for later. No change, only stated. *(Decided 2026-12-20: kept in 04, unused by 05. 05 reads degeneration only through selection, where `ResolveDegeneration` gives the map's value; standalone starts take the map's value too.)*
- **F14. Lock families** *(partly deferred 2026-12-14 with open question 5: only the `g.poi.*` convention and the lock dressing's marker tag are needed now)*. The tag conventions `g.poi.*`, `g.solves.<family>` and `g.lock.<family>`, plus a catalog warning when a theme supports a family on only one side (a solution without a matching lock, or the reverse). *(Decided 2026-12-20: the part needed now is in place: `g.poi.*`, and the marker tag, renamed `g.marker.lock` so it doesn't look like the parent of `g.lock.<family>`. Lock families, `g.lock.multi` (`multi` is reserved, so the warning skips it) and the warning come with open question 5; 04 lists them in its Non-goals. Tags stay the mechanism, since door selection is by tag.)* *(2026-12-26: `g.poi.optional` added.)*

## Phases

The prerequisites, 04 and 03a's S1–S2, R1 and W1, are done. Tests mirror the source folders (without `Internal/`) and use hand-made graphs; there are no full-pipeline regression tests (AGENTS.md).

- **Order** *(2026-12-26)*: `block` is built completely first, bottom-up from single rooms to the whole level, then `house`, then `mansion`. Each part is built with its first user, and home's data grows with each step.
- **Steps** *(2026-12-27)*: phases that are too big for one review are split into steps (P1.1, P1.2, …), as 04's T8 was. **Stop after each step.** Each ends with a build and all tests. A step has about 1,000–4,000 new lines, tests and data included (estimated from 04's phases).
- **First without a graph, then with one:** flats (P4) and blocks (P7) are first built without nodes. So a bad layout and a bad allotment can't be confused.

| Step | Builds | Was |
|---|---|---|
| **P1 Start** | | H1, H3 |
| P1.1 Map and config data *(built 2026-12-27)* | new fields and checks of the map, the catalog and the config | |
| P1.2 First home data *(built 2026-12-27)* | `Catalog/Home/` with structure, materials, the first doors and windows | |
| P1.3 Framework *(built 2026-12-27)* | context, brief, demand, tuning, catalog needs, progress, test hooks | |
| P1.4 Openings and standalone start *(built 2026-12-27)* | walls, bays, cutting openings, starting a room alone | |
| **P2 First rooms** | | H4, H4a |
| P2.1 Furnishing, bathroom and WC *(built 2026-12-27)* | placement, POIs, lamps; `room.bathroom`, `room.toilet` | |
| P2.1a Unnaturally large rooms *(built 2026-12-27)* | filled, spread out or bunched up; dividing walls | |
| P2.1b Real outline of openings, two steps *(built 2026-12-27)* | things beside, under and over windows and doors; free space of openings | |
| P2.2 Editor app, two steps *(built 2026-12-28)* | collision boxes; home's catalog, start form, markers | |
| P2.3 Kitchen and bedroom | decor and clutter; `room.kitchen`, `room.bedroom` | |
| P2.4 Living room and hall | `room.living`, also as studio and bedsit; `room.hall` | |
| **P3 Other block rooms** | dining, study, storage, utility, cellar, attic, corridor, lobby | H5 |
| **P4 Flats** | | H1, H6 |
| P4.1 Flats without a graph | layout, `home.flat`, balconies | |
| P4.2 Allotment | nodes and POIs to slots, on abstract slots | |
| P4.3 Flats with a graph | allotment in flats; locked, secret and one-way doors | |
| **P5 Block storeys** | | H8 |
| P5.1 Typical storey | `home.storey.block`, sealed flats | |
| P5.2 Basement, ground and top storey | `home.cellars`, common rooms, bedsits | |
| **P6 Cores** | | H7 |
| P6.1 Stairwell | `core.stairs`, `room.landing`, gates | |
| P6.2 Ladders and shafts | hatches, ladders, elevator shafts | |
| **P7 Blocks** | | H8 |
| P7.1 Block without a graph | `home.block`, stacked balconies | |
| P7.2 Block with a graph | nodes to storeys, ways between them, limits, measuring | |
| **P8 Level** | | H10 |
| P8.1 One row of buildings | `level`, party-wall doors, portals, the seed sweep with home | |
| P8.2 Skybridges and two rows | bridges, the order of buildings | |
| **P9 House** | `home.house`, its storeys and rooms | H5, H9 |
| **P10 Mansion** | | H5, H9 |
| P10.1 Mansion rooms | the varieties of rooms, `room.conservatory` | |
| P10.2 Grand hall | `core.hall`, stairs for 4 m storeys | |
| P10.3 Mansion | `home.mansion`, wings, uneven skybridges | |
| **P11 Wrap-up** | documents, the full seed sweep | H10 |

Entries of the History before 2026-12-27 use the old numbers; "Was" translates them. H2 (stacking) moved to `UNDERTAKING_03a.md`.

**In every step that adds builders or data:**
- **Data:** the step adds the assets, tags, zones and includes that its own builders ask for (`pages/home-assets.md`, Assets by step).
- **Tests of the data:**
  - the catalog validates clean;
  - every builder, tag and zone that a row of the room table names exists, and every zone is used by at least one row; a row whose builder comes in a later step is checked from that step on. Every knob value a tuning record names exists;
  - every role that a sub-builder asks for has at least one asset;
  - every default is there, so nothing is drawn as `debug.missing`;
  - home's openings so far against a table of typical slots (`pages/home-assets.md`, Openings: walls beside the opening), each in every boundary type it is meant for: each fits where the page says it does. So a data change that breaks a common slot fails here, not as fallbacks in the sweep (F10).
- **What is missing shows itself:** a test builds the step's rooms, flats or buildings in each era and each subtheme that exists so far, and records every request to the catalog that finds nothing. Each must be on a short list of intended gaps in the test, such as no bidet in a home that isn't rich.
- **Openings:** a step that brings new openings adds their cases to the tests of `OpeningCutter`: the asset, `Front` and `Mirrored` as Cutting openings says, and that they pass the catalog stage.
- **Any size** (decision 17): every new builder with sizes far below and far above its normal ones (a room of 1 × 1, 1 × 10 and 40 × 40 cells, one cell high, very tall) gives a valid map or, only when the flow can't be kept, `BuildFailed`, and never an exception.
- **Many seeds:** from P2.1 on, the seed sweep starts each new builder alone (`--start`, P1.4): no errors and no `debug.missing`; it reports fixtures left out and fallbacks.
- **Determinism:** the same seed and inputs give the same output.
- After every step of generation each planned area names a registered builder (W6).

### P1. Start

#### P1.1. Map and config data *(built 2026-12-27)*

- **Areas:** `LilMapArea.PoiIds` and the list of facades with their bay patterns, with editor, validator and serialization.
- **Openings:** `EnOpeningPass.None`; arches that are locked, secret or one-way refused.
- **Required passages:** the map validator reports a `Required` passage that is still `Planned` in a finished map (a new `EnIssueCode`); during the build, and for optional passages, `Planned` is fine. Finished means `LilWorld.Phase` is `Finalization` or later; a map checked without a world counts as unfinished.
- **The depth of dressings** (Opening dressing), with its placement rule.
- **Config:** `CnfMap.Start` and `CnfMap.Scale` (`ForcedBuilder` removed).
- **Counters** in `LilStats`.
- **Catalog:** `ThmZoneGraph` without sizes, hub and dead end.
- Tests:
  - a passage with a `None` opening is refused; so are a locked, a secret and a one-way arch;
  - POI lists and facades survive saving and loading;
  - a required passage that was never built is reported in a finished map only;
  - a body in front of a deep dressing is refused, one beside it isn't, and a depth that differs from the catalog's is reported;
  - `Start` validation: an unknown builder, theme, subtheme or zone.

#### P1.2. First home data *(built 2026-12-27)*

- The files in `Catalog/Home/` (decision 14); AGENTS.md's repository layout gains the folder:
  - `home.json`, with the subtheme `block` only;
  - `_assets.json`: the catalog id `home`, boundary types, materials and assets, with logical model ids; `Description`s, from which the models are made; and the material params the editor reads (`color`, `pattern`, `patternSize`, and `shape` for the markers);
  - `_degeneration.json`, which the loader requires: `StartDegeneration`, `FullDegeneration`, the decay context (more `w.worn` and `w.broken`), `ComponentMismatch`.
- The loader, `CatalogFolder`, moves from the seed sweep to `LostInLimbo.LevelGen.Support`, since tests need it as well; the seed sweep loads home with its option `--catalog`.
- Tests:
  - the tests of the data above, with the slot table, which later steps extend;
  - the graph markers (`debug.poi.*`, `shared.marker.lock`) are included through home's `g.poi.*` and `g.marker.lock` tags;
  - every zone, era and wealth has a complete default look, and finishes to choose from that suit the room;
  - a small flat made by hand is realized in every era without `debug.missing` and passes the map validator with its catalog stage.
- **What comes later:** a default comes with its asset, since a default without one is an error. So far only the interior door, the narrow window and the bathroom door (as default of `bathroom` and `toilet`) are there. The entrance door joins in P4.1, the secret openings in P4.3 and P6.2, stairs and ladders in P6 and P9, the attic hatch in P9. The same goes for `wall.mesh` (P5.2), `wall.bars` (P6.1), `wall.glass` (P10.3), and the zones `garage`, `salon`, `library`, `grand_hall`, `servants`, `wine_cellar` and `conservatory` (P9, P10).
- **The room table** exists in code only from P4.1 on. Until then a test checks that `block` lists exactly the zones the theme has.

#### P1.3. Framework *(built 2026-12-27)*

- **Context and brief:** `MapBuildContext.Graph` (the read-only graph index, empty for maps without a graph) and `MapBuildContext.Themes`, `AreaBrief`, `Demand`.
- **Tuning:** `MapBuilderTuning`, and the pattern of tuning records passed in at registration; the registry and folders.
- **Catalog needs:** `FindCatalogProblem` virtual, with the style, and the needs of the builders a builder hands areas to (Framework). Builder names in the catalog are checked by `level`, in P8.1.
- **Progress** by steps (Framework, Progress).
- **Test hooks:** `GraphFixtures`, `BuilderInvariants`, the standalone runner, the recorder of catalog requests.
- Tests, with small builders of their own:
  - catalog needs: a missing entry of a builder that areas are handed to is refused, and an unregistered builder name isn't, for a root other than `level`;
  - progress on a hand-made tree of areas never falls, doesn't stand still for long, and is the same after saving and loading;
  - a brief on a hand-made map: nodes, edges inside and outside, pinned passages, envelope, facades.

#### P1.4. Openings and standalone start *(built 2026-12-27)*

- **Structure sub-builders:** `ShellWriter`, `FacadeBays` (bay patterns, windows), `OpeningCutter`, built on what exists (Framework). What the placeholder shares with them moves to `Parts/`; its output doesn't change.
- `OpeningCutter` gets the cases for the openings that exist so far: interior and bathroom doors, windows. Each later opening comes with its first user.
- `StandaloneStart` for rooms. At the end of the step a test builder without furniture gives an empty room in home's look.
- The seed sweep gets an option `--start <builder>`, so that every later builder can run alone with many seeds.
- Tests:
  - the opening cutter: clearances on both sides but none on a void one, passage realized; the asset, `Front` and `Mirrored`; a window has its front outside; a joined row; every cut opening passes the catalog stage;
  - bay patterns add up to any length from 2 cells on; windows are centred and fit between every pair of wall types;
  - a standalone start with a theme, a zone, neither, and an unknown one; `UseGraph` null, true and false; its entrance is a door nobody can pass;
  - the shell writer at a theme border.

### P2. First rooms

#### P2.1. Furnishing, bathroom and WC *(built 2026-12-27)*

- `PlacementPlanner`, `PoiPlacer` (the kept spots, the debug spheres), `Lighting`, `Radiators` (with towel rails); rooms keep their paths with `PathKeeper` (03a's W1), which learns to accept existing paths.
- `BathroomFixtures`, `ShowerSet`; the rooms `room.bathroom` and `room.toilet`, each standalone.
- Tests of every room, repeated for each room of the later steps:
  - a room started alone with a large graph builds a normal room, without POIs;
  - every value of `EnPoiType` is placed and reachable, in each room's smallest size too; a room with three POIs; start and exit in one room;
  - a goal on furniture, one on the floor when no surface can be reached; no kept spot is left at the end;
  - paths to all doors and POIs are kept clear;
  - every room of every size from its smallest normal one up, with the door at every place, has its required fixtures when it holds no POI. In a room too small for a required fixture, the fixture is left out and counted;
  - a lamp in every room, nothing in front of a radiator;
  - stage 1 leaves a valid map;
  - selection follows subtheme and era; no builder's code names a subtheme.
- Tests of these two: one mirror per sink.
- Not in this step: other bottles, towels and air freshener come with `Clutter` (P2.3); freestanding tub and double sink come with the mansion (P10.1). The bidet came on 2027-01-01, for rich homes.
- `room.toilet` sometimes has a small cabinet or a shelf over the toilet *(2026-12-27, user)*: 30% in 1 × 2 m, 73% in 2 × 2 m and 95% from 5 m² on; larger ones may also have the other one elsewhere. Where a high cistern or the mirror leaves no room over the toilet, it goes on another wall. In 1 × 2 m there is none: the space at the door stays free, and so does that of who sits on the toilet or stands at the basin. So there about 20% of the `modern` ones have something, 11% of the `soviet` and 4% of the `old` ones.
- Bathrooms and toilets sometimes have small mats *(2026-12-27, user)*, `BathroomMats`: one around the foot of the toilet, and in bathrooms one in front of the bath or shower, and one around the foot of a bidet *(2027-01-01, user)*. Each is drawn for itself, 35% to 70%. Nothing but the toilet or bidet stands on its mat; where no mat fits, there is none. All mats of a room have the same color *(2027-01-01, user)*, drawn from the color set `bathmat`.
- Small things at sinks *(2027-01-02, user)*, `SinkThings`, each drawn for every sink: soap 85%, a bar or, in `modern` homes only, mostly a bottle; a cup 60%, only in bathrooms and not in those with `m.shared`, where nobody leaves personal things; detergent 50% in the cabinet below the sink, where there is one; a can of shaving foam 35%, in the same bathrooms as cups, but only in `modern` homes. Never two soaps at one sink. They pick one of the places of the sink at random (`PlacementPlanner.StandOn`).
- Shower gel, soap and shampoo in showers *(2027-01-02, user)*, `ShowerThings`: 60% of the trays have a bottle of gel (modern homes) or a bar of soap (homes without gel) on their rim, never both, only at a wall, where the screen or curtain leaves room, and not in bathrooms with `m.shared`. It faces the middle of the tray; a bar, which is too long for that, lies along the rim. In modern homes 60% of the trays also have a bottle of shampoo, drawn apart from the gel. Shower cabins get both with the same chances, on their two shelves, turned toward the door *(2027-01-02, user)*. Nothing else is put there, as these are compartments behind a door.
- Modern homes draw shower trays as often as cabins *(2027-01-02, user)*: the look `modern` prefers the tag `t.shower.tray` as much as `c.modern`. Before, there were three times as many cabins.
- They sometimes have a large mirror on a free wall *(2026-12-27, user)*. Its chance is 25% to 60% times the theme's liking for `c.luxury`, at most 80%: 7.5% to 18% in a `block`, 25% to 60% in a `house`, 80% in a `mansion`. So the builder needs to know no subtheme, and `wealth` counts too. A wall for one is free in about half of the bathrooms of 2 × 3 and 3 × 3 m, 9 of 10 at 3 × 4 m and nearly all larger ones.
- A laundry basket and a bath keep 35 cm above them free, and a mirror over a sink 30 cm in front of it *(2026-12-27, user)*, with `MapCollisions`. Before, a paper holder could hang right above a basket, and a shelf in front of a mirror. 
- **Space for people** *(2026-12-27, user)*, as clear boxes in `MapCollisions`: over a toilet, 50 cm wide, from 20 cm in front of the wall to its front edge; at a sink, as wide as the sink and 40 cm deep in front of it; both from 1 to 1.8 m high. So nothing hangs where one sits or washes, but a shelf or cabinet still fits over a low cistern. These spaces may overlap each other. A toilet with a high cistern needs none, since its own box is that high.
- A modern bathroom sometimes has a radiator *(2026-12-27, user)*: 35% to 60%, if a wall has room for it. Then it has a towel rail too in only 25% to 40% of cases; without a radiator it always gets the rail. It is an asset of its own, tall and narrow (`home.bath.radiator`), and keeps 30 cm from the wall free of furniture. `soviet` and `old` have none, and neither has `room.toilet`.
- **Larger rooms get more** *(2026-12-27, user)*, so that they don't look empty. A chance is a range (`ChanceRange`): its low end counts up to the usual floor of the room, its high end from 2.5 times that on, evenly in between. That is 6 to 15 m² for a bathroom and 2 to 5 m² for a toilet.
  - No range ends above 95%. What always comes stays so: fixtures, mirror over the sink, paper holder, radiator or towel rail.
  - Cabinet, wall shelf and laundry basket: 60% to 95% each. A second one of the same model where the first is: 0% to 60%. A toilet's second piece is the other one of cabinet and shelf.
  - Windows and the washing machine don't depend on the size.
  - A room more than 2 times its usual size gets further sets (P2.1a); its chances are those of its size, and each further set brings more small things. In huge rooms each patch is furnished like a room of the usual size.
  - Every later room does it the same way: `RoomBuilder` works out how spacious the room is, and `PlacementPlanner.Draws` draws.
- `room.toilet` in its smallest size has no space for a POI and both fixtures: a fixture is left out and counted.
- A room 1 or 2 cells high has no entrance until P4.1. It is furnished as if one were on the entrance side. In one 1 cell high, toilet and sink don't fit; they are left out and counted.
- The seed sweep counts fixtures left out, graph fallbacks and portal fallbacks. The picture `furnished-rooms` shows both rooms in several sizes.

#### P2.1a. Unnaturally large rooms *(built 2026-12-27)*

*(Added 2026-12-27 by the user.)* Decision 17 has the rules. Every later room builds on it.
- New parts: `LargeRoomPlan`, `RoomPatches`, `LargeRoomFurnishing`, `DividerWriter`; settings in `LargeRoomTuning`.
- `RoomBuilder` asks each room for one set of what it needs (all of it, or one kind), for the furniture that goes with a set, and for its small things. An ordinary room has one set.
- Fixtures left out are counted per kind for the whole room, not per set.
- Extras come about once per set. Mirrors, towel rails and shelves need a wall; baskets and washing machines may stand in the middle of a patch.
- In a filled room, patches at a dividing wall are always used.
- When a POI has no place outside the lanes, the lanes are given up and the room is furnished as spread out.
- A room one cell wide is always spread out: it has no space for lanes.
- Tests: every outcome by itself; every room at 6 × 6, 5 × 20, 12 × 16, 9 × 7 with 8 cells height, and 40 × 40. A 40 × 40 bathroom takes about 0.15 s.
- The picture `large-rooms` shows the outcomes of huge rooms with and without dividing walls.
- **Rooms between 2 and 5 times the usual size** *(2026-12-27, user)*: they had one set and looked almost empty. Patches with lanes don't suit them, since often only one fits. So whole sets are placed one after the other anywhere in the room (`EnLargeRoomStyle.Loose`), until there are enough or nothing of a set fits any more.
  - Where the limits lie:

    | Room | Usual | Ordinary up to | Several sets | Huge |
    |---|---|---|---|---|
    | Bathroom | 2 × 3 m | 12 m² | 13–29 m² | from 30 m² |
    | Bathroom, `m.grand` | 4 × 4 m | 32 m² | 33–79 m² | from 80 m² |
    | Toilet | 1 × 2 m | 4 m² | 5–25 m² | from 26 m² |

  - A dividing wall may stand on any line at least 2 m from the parallel walls.
  - A builder names the usual size by tags (`UsualFloorOf`), and what a further set brings (`CompleteMore`).
  - How many small things a room has still counts from its plain usual size, so an `m.grand` bathroom has many.
  - In a room 1 m wide a second set hardly ever fits.
  - The picture `larger-rooms` shows them.

#### P2.1b. Real outline of openings

*(Added 2026-12-27 by the user.)* The map took every face with an opening as covered completely. So a shower didn't fit under a high window, and a shelf not above a door. Now the hole and its frame count. The rules are in the map editor and the validator, so they hold for every builder. Stop after each step.

**P2.1b-1. Things that stand** *(built 2026-12-27)*
- The map stores the width of the frame (`LilOpening.Frame`), copied from the asset. It is checked against the inset, and against the catalog (a warning).
- `OpeningOutline`: hole plus frame, per face. Doors and arches reach down to the floor. On a side with a curtain or blind the whole faces count.
- Things may stand under or beside the outline in the same faces. The 10 cm kept in front of an opening stay.
- `LayoutPlace` compares with the real box a fixture keeps clear, as the map does. Before, it assumed one 15 cm inside the cells, and a shower pushed off an outer wall could end up refused.
- Result: bath or shower stands in a corner in all of 1,200 bathrooms from 2 × 2 to 3 × 4 m, with and without a window. In 2 × 2 m with a window none did before.

**P2.1b-2. Things that hang, and free space of openings** *(built 2026-12-27)*
- What hangs on a wall may share a face with an opening, if it doesn't cover the outline and 80% of its back lies on real wall. The same for floors and ceilings.
- What stands on a floor may still reach up to 20% over the edge of a hole, unless a frame stands out there.
- Found while building: the fit of a hung thing (`DrawnFit`) refused every thing whose cells had a framed opening in the same wall. Now the outline decides that too.
- Free space in front of openings gets its real size: as wide and high as the outline, as deep as the catalog says, at least 15 cm off floor, walls and the sides of its cells (`EnOccupancy.Exact`, a reservation judged by its box). So a shelf fits above a door in a corridor 3 m high.
- Paths, places for POIs and free space of furniture stay whole cells. So does the cell a door opens into, for furniture.
- `PlacementPlanner.HasWallAbove` asks for real wall at the size of the mirror.
- Not in this step: the shelf's asset and the builder that hangs it. They come with the corridors (P3).

**Left as it is:** beside a window, furniture still stands off the wall by the depth of the frame (2 cm in home). Dividing walls, stairs and ladders keep the rule of whole faces.

#### P2.2. Editor app *(built 2026-12-28)*

*(Added 2026-12-26 as P2a; sibling repository `lil-level-editor`.)* So that rooms can be looked at as soon as they exist. Stop after each step.

**P2.2-1. New version of the library** *(built 2026-12-27)*
- The editor works with the library as of P2.1b.
- The debug overlay shows the collision boxes of assets.

**P2.2-2. Home and the start form** *(built 2026-12-28)*
- A copy of home's catalog among the editor's catalogs, refreshed by hand.
- The editor lists the builders of each catalog itself, since the library doesn't tell them. **So every new builder needs its entry in the editor's `ThemeCatalogs`**, along with a new copy of the catalog and a new version of the library.
- A form for `CnfMap.Start`: builder, size, theme, subtheme, zone, tags, whether to use the graph. Its lists follow the catalog; the library checks the values. Importing a map fills it, and the tools of the inspection know it. It is the part "Map" of the editor's "Config override", next to "Graph", and counts only while that is active *(2026-12-28, user)*.
- Home is drawn by "Advanced placeholder". Models that don't exist yet are boxes.
- Materials with the param `shape` = `sphere` are drawn as spheres (the graph markers).
- The catalog test generates rooms from every catalog with each of its builders.
- Seen there: halogens leave the top of the walls dark and light the rest evenly. A bathroom of 8 × 8 m has 49 of them, all with shadows, and ran at 70 to 74 frames per second in 1920 × 1080 on an RTX 2060 SUPER. So there is no limit on their shadows for now.
- Not seen yet: the sphere of a lock on a door, only tested. It comes with P4.3.

#### P2.3. Kitchen and bedroom

- `Decor`, `Clutter`; the ensembles `KitchenRun`, `DiningSet` (a kitchen's table), `BedSet`, `WardrobeWall`, `DeskSet` (a child's desk).
- The rooms `room.kitchen` and `room.bedroom`, each standalone. Each names its set and its usual size, by its tags, for unnaturally large rooms (P2.1a).
- Tests: those of every room, and
  - a kitchen also with two doors; no gap between kitchen units, and wall units above their base units;
  - a goal on a nightstand without its lamp.

#### P2.4. Living room and hall

- `SofaSet`, `ShelfWall`; `DoorDressing` for the doormat in the hall.
- The rooms `room.living`, also as a studio's main room and as a bedsit, and `room.hall`, each standalone. Each names its set and its usual size, by its tags such as `m.studio` (P2.1a).
- Tests: those of every room, and
  - at most one TV per room;
  - the main room of a studio has its bed, and a bedsit its bed, sink and hotplate, from the smallest size up. Where the door's place leaves no room, the fixture is left out and counted.

### P3. Other block rooms

- `room.dining`, `room.study`, `room.storage`, `room.utility`, `room.cellar`, `room.attic`, `room.corridor` (also public), `room.lobby`, with their modifiers in a block. `room.balcony` comes with `BalconyWriter`, in P4.1.
- Each names its set and its usual size, by its tags (P2.1a). Corridors and lobbies have no usual size, so they are never unnaturally large.
- Tests: those of every room (P2.1).

### P4. Flats

#### P4.1. Flats without a graph

- `RectSplitter`, `PartitionWriter`, `UnitLayout` (program by floor area, constrained growth, partitions on bay boundaries, the circulation rules as a score).
- `home.flat`: doors, arches, windows, the kitchenette's open side, a kitchen's vent. Dressing is only picked here; everything else about it is built. Windows side by side in one room are joined where their asset allows.
- `BalconyWriter`, `room.balcony`, the balcony door. The writer draws the balcony's floor from the catalog (`t.floor`) and doesn't leave it to the default: a zone's default is the same in every era, and only a drawn floor can be bare concrete with `era = soviet`.
- `StandaloneStart` for flats, with their entrance and by seed a balcony.
- `OpeningCutter`: low doors, and a hole when no door fits (Framework, Cutting openings).
- Tests:
  - a flat with an empty graph, and one with `UseGraph` false, has all its rooms and doors, and nothing is sealed; in a flat of normal size the circulation rules hold (`pages/home-program.md`);
  - a flat's entrance and a balcony door get their own assets, with the front to the hallway and outside;
  - no way leads through a kitchen's vent;
  - a balcony's cells and slab keep an owner after each step of generation, and the wall behind it is written once;
  - `room.balcony` alone: the tests of every room, but no lamp is expected;
  - a studio as a whole flat;
  - doors in walls 1, 2 and 3 cells high, each with its own asset and valid for the map check; a low door never in a higher wall; a passage whose door is too wide everywhere gets a hole, also with a lock or one-way, and without any free wall the run fails with a reason;
  - exactly one room of a flat gets `m.washing`.

#### P4.2. Allotment

- `NodeAllotment`: growth from pinned passages, slot pairs for the edges, hard rules, POIs, score, tries, fallbacks. It works on abstract slots, so nothing is written to a map yet.
- Tests:
  - allotment on abstract slot graphs: connected nodes, pinned passages, chokepoints, sealed leftovers, parts that don't hang together, each fallback, determinism;
  - POIs: a node with three POIs over three rooms and in a single room; start and exit in one node; a node that is only a corridor, with a solution;
  - nodes without an edge, or with a locked, secret or one-way one, never meet at an `Open` passage or an arch; no secret door in a see-through wall;
  - an edge gets its door even when only a badly suited pair of rooms touches, and no fallback is counted.

#### P4.3. Flats with a graph

- `PassagePlanner`; allotment in `home.flat`, over several layouts; sealed leftovers.
- `OpeningCutter` copies locks, secrecy and direction, and gets the secret and the bolted doors with the lock marker, and the low disguises for low walls.
- Measured: time per flat, realization time.
- Tests:
  - every graph of `GraphFixtures` that fits a flat: the invariants hold; a node larger than one room;
  - one node, a hub, and a chain of four, each in a flat with enough suitable rooms: the circulation rules hold. A flat where no sane layout is possible is still built. No test expects sane circulation from every graph;
  - the side of the disguise for every pair of nodes and for edges in both directions; every opening in an outer wall has its front outside, except secret and one-way ones;
  - a secret edge between low rooms gets a low disguise; where none fits, a hole that is secret in the data;
  - a secret one-way door has a `g.secret` asset and the right `PassableFrom`; a one-way door that isn't secret is bolted;
  - a locked door has the marker on both sides, a locked secret door on neither; a secret loop whose two doors both look like doors from inside.

### P5. Block storeys

#### P5.1. Typical storey

- `CorridorSpine`, `home.storey.block` for typical storeys: point access with a hallway, and corridor access; sealed flats with closed doors and windows, and their balconies.
- `StandaloneStart` for storeys.
- **Before the cores exist,** a storey started alone gets a plain door where the core would be. Its area can have a notch for the core, which is tested with hand-made areas.
- Tests:
  - standalone storeys without a graph, and with chain, hub and branching graphs; a storey with point access and four flats; a node larger than a flat;
  - a sealed flat's door uses the same asset as a playable flat's, and no way leads through it; a sealed flat's balcony; closed dressing on its windows;
  - the invariants.

#### P5.2. Basement, ground and top storey

- `home.storey.block` for the other storeys: the lobby on the ground storey, common rooms, the drying attic; bedsits with their shared bathroom and WC. `home.cellars` with its cages.
- How notch fillers behave next to mesh walls (F8) is checked with the Pictures tool.
- Tests:
  - each kind of storey alone, without a graph and with one: the invariants;
  - bedsits, with their shared bathroom and WC on the public corridor;
  - a secret node never gets a cage.

### P6. Cores

#### P6.1. Stairwell

- `LilFeature.Asset`: data, editor, serialization, realizer, catalog check (Features).
- `StairFlight` (sizing boxes with 03a's `StairRules`; `EnFeatureShape` and its checks are 03a's R1), `core.stairs`, `room.landing`, half-landing windows, grilles and gates.
- `StandaloneStart` for cores.
- Tests:
  - every stair shape so far has a default; a named feature asset is drawn instead of it, and one that doesn't fit is reported;
  - every core so far at its smallest size;
  - stacked U-turns with an open well; the stairwell window at every half landing;
  - a locked gate, whose upper storeys can't be reached without the solution; a one-way gate upwards; a sealed flight can't be passed;
  - a node that owns the whole stairwell;
  - `room.landing`: the tests of every room.

#### P6.2. Ladders and shafts

- Hatches, ladders, and elevator shafts with their doors (`LadderShaft`), tested with hand-made areas. The building uses them from P7 on.
- Tests:
  - the ladder has a default;
  - a ladder with its hatch, and no partition through either; an ordinary drop never uses a `g.secret` asset; a secret edge down through a slab uses the secret hatch;
  - an empty shaft: one with doors on three storeys, a drop without a ladder and one with a gap, both one-way; its doors between every pair of wall types.

### P7. Blocks

#### P7.1. Block without a graph

- `home.block`: outline and facades, storeys, cores, the opening from each landing to its storey, sealed elevator shaft, stacked balconies, front door, roof slab.
- Tests:
  - standalone blocks without nodes, of several sizes: every room can be reached;
  - every core in the smallest building that may have it;
  - facades stay the same after balconies are added and after every step of generation below; balconies of different flats are stacked; an L-shaped building.

#### P7.2. Block with a graph

- `VerticalAllotment`; every way between storeys (Across storeys): stairwell, doors between landing and hallway, empty shafts, hatches, rooms with ladders, portals; entrance nodes; a size from the nodes, with sealed space.
- **Measured on a big block:** time per level, realization time (so far known only for the placeholder's one room), and the size of a saved world, which carries its whole catalog. The targets are agreed with the user afterwards and written into Done when. If realization takes long, it gets a share of its own in the progress (`GenerationProgress`).
- Tests:
  - standalone blocks with chain, hub and branching graphs, a group in two parts, several entrance nodes, a node larger than a storey, and a graph with one node;
  - every edge between storeys has a way the player can walk or climb, and no portals in the graphs of `GraphFixtures`; an edge that skips a storey through the stairwell, a shaft, and rooms with ladders;
  - a locked storey door with open stairs beside it; a secret storey door;
  - a node made of a room and a shaft has its POIs in the room;
  - sizes: a shaft counts on every storey it passes, and as circulation, so it never makes a node too large: as a way, as part of a node, and as a node of its own;
  - the sealed share is within the cap, except in the smallest building;
  - the limits of `CnfMapScale`: a group too large for them is built with smaller rooms, and fewer rooms than nodes gives `BuildFailed`;
  - the invariants.

### P8. Level

#### P8.1. One row of buildings

- `level`: group paths (04, decision 9; subthemes by node count and size, F2), each group built by its path's builder (F3), one row of touching buildings in the best order, party-wall doors. An edge without a direct way gets a portal for now, so many portals are expected until P8.2.
- The default root becomes `level`.
- `level`'s catalog check (Framework, What the builders need from the catalog), in `Start` and, until the map phase is over, in `Restore`:
  - unknown builder names, a style without a drawable theme, and the needs of the groups' builders;
  - the debug catalog *(open since 2026-12-24, decided 2026-12-26)*: its theme names `placeholder`, which builds only a whole level. So `Start` refuses it under `level`, saying that `Start.Builder` must be set. A placeholder that fills a given area was rejected: it would be a second one to keep up, only for this case. Tests, the seed sweep's debug runs and the editor app set `Start.Builder` to `placeholder`.
- The seed sweep runs home levels at every difficulty, with and without `ManyThemes` (`--catalog`), and reports fallbacks, nodes outside their size range, fixtures left out, unrealized passages, stand-ins (`debug.missing`), issues of the catalog stage, time per level and size of a saved world.
- Tests:
  - two edges between the same two buildings; a door on an upper storey; a portal when nothing else fits;
  - two touching buildings of different height and depth;
  - a building started alone and in a level has the same outer walls for the same box and seed;
  - each problem of the catalog check is refused.

#### P8.2. Skybridges and two rows

- Gaps and skybridges, one or two rows of buildings with their order and shifts, bridges that run along the gap.
- The seed sweep's target for portals (Done when) counts from here.
- Tests:
  - hand-made graphs with 2 to 5 groups; five groups that all have edges to each other;
  - a skybridge with a locked door; crossing bridges on different storeys; every pair of neighbours overlaps enough for its bridges.

### P9. House

- The subtheme `house`; `home.storey.house`, `home.house` (garage, attic, basement, stairs in a core that looks like part of the hall), `room.garage`; straight and spiral stairs; the attic hatch with its ladder.
- Tests: as for blocks, and
  - a straight flight crossing a slab, and a spiral, each in a core of its smallest size;
  - a house storey planned around a core and around a ladder, with no partition through either; stairs still reachable when no hall fits at the open side;
  - which stairs a house of each size gets.

### P10. Mansion

#### P10.1. Mansion rooms

- The mansion's varieties of rooms and `room.conservatory`, each standalone (its glass walls come in P10.3). Each has its own usual size by its tags, such as `m.salon` (P2.1a).
- The bathroom of the master suite has the tag `m.grand`: the builders know it since P2.1a, but nothing sets it before the mansion. Its freestanding tub and double sink come here, and it may make bidets more likely than `RoomTuning.BidetChance` does for all rich homes; until then it has one ordinary set and looks rather empty above 20 m².
- The subtheme `mansion`, which these rooms need. Until P10.3 it names no builder and has a `NodesMin` that no group reaches. So `level` never picks it, and its catalog check still passes.
- Tests: those of every room, and
  - a large bathroom in a mansion can have a bidet (in a block only a rich home has one, tested since 2027-01-01);
  - `level` never picks a mansion yet.

#### P10.2. Grand hall

- `core.hall` with the grand staircase and its gallery; U-turn stairs for 4 m storeys, for the service stairs.
- Tests:
  - the gallery is reached by the grand staircase; the grand hall at its smallest size;
  - a stairwell through a 4 m and two 3 m storeys without a gap.

#### P10.3. Mansion

- `home.mansion` (service stairs, wings, the doors of the grand hall), the conservatory's glass walls. The subtheme gets its builder and its real group size.
- Skybridges between floors of different height, with stairs or a ramp.
- Tests: as for houses, and
  - the grand hall has doors on both storeys, each leading into a room; its size counts on both storeys;
  - a building with wings; a mansion beside a block; a bridge between floors that differ by 1 m, with stairs and with a ramp;
  - a conservatory's outer walls are glass, and its neighbours' windows still fit.

### P11. Wrap-up

- The full seed sweep with all three subthemes.
- Docs: `GENERATOR.md` (builders, graph contract, progress), `MAP.md`, MAP-NOTES D5 (planned and realized in one step), and the undertaking list.

## Done when

- `dotnet build` and `dotnet test` pass.
- A generated config at any difficulty gives a home level, with one group or several, that:
  - passes map validation, including 04's catalog stage;
  - holds 05's graph invariants.
- Each builder starts standalone with a graph its level can hold.
- In the seed sweep:
  - no home level has a `debug.missing` piece or an issue of the catalog stage;
  - no level fails because a POI found no place;
  - portals are in at most 1% of the levels; other fallbacks are reported.
- The targets for time and size agreed after P7 are met.

## Open questions

1. ~~**Where builder tuning lives.**~~ Decided 2026-12-14: tuning records in code, one internal immutable record per builder family with a `Default` instance, passed into builders at registration (see Framework, Tuning). Level scale and limits stay in config. Records can move to config or theme data later, one at a time.
2. ~~**Catalog file location.**~~ Decided 2026-12-13: a `Catalog/` folder at the repository root with `_assets.json`, `_degeneration.json` and one file per theme; since 2026-12-26 one folder per catalog in it, `Catalog/Home/` (decision 14).
   - Tests and the seed sweep read it (copied to their output).
   - The editor app and the game have their own copies.
3. ~~**Elevators.**~~ Decided 2026-12-13: working elevators come later. In 05 a shaft is either sealed behind closed doors, or empty (no cabin) and used as a vertical link (see Features). A working elevator needs a feature kind (`Lift`), a passage kind, a cabin entity and game behaviour.
4. ~~**Double-height spaces and maisonettes.**~~ Decided 2026-12-13: a mansion's grand hall is two storeys high, a core of the mansion (`core.hall`, see Features). Other double-height spaces and maisonettes (two-storey flats) come later.
5. **The exit in home.** *Deferred 2026-12-14:* for now graph elements (start, exit, goals, optional goals, solutions, and locks as obstacles) are debug spheres, see Edges, locks, secrets, POIs. Real POI looks and lock families come back with this question. What `poi.exit` should look like:
   - proposed: a door that shouldn't be there, light leaking under it, hung on a wall of a hall, lobby, stairwell or garage;
   - alternatively the building's front door.
6. ~~**Who cuts windows.**~~ Decided 2026-12-14: the builder that creates the area behind a window cuts it, in the same step, into the building's bays; the builder that seals an area cuts windows with closed dressing (a lowered roller shutter, drawn curtains) into its bays (see decision 9 and Opening dressing). The building cutting every window up front was rejected.
7. ~~**Contrast rule tuning.**~~ Decided 2026-12-13: cut. 05 sets no degeneration overrides (decision 12); the pristine room in 04 was only an example of why an area may carry its own degeneration.
8. ~~**Stacking as a field.**~~ Decided 2026-12-14: a field, `LilEntity.Support`, rather than a D12 link; one level of stacking in 05. The design, with the reasons, moved to `UNDERTAKING_03a.md` 2026-12-14; chains of any depth came later, as 03a's phase S3 (2026-12-14). Rejected: a directed link kind, and a geometric relation with no reference.
9. ~~**Opening dressing** (F7).~~ Decided 2026-12-14: `LilOpening.DressingFront` and `DressingBack`, asset keys of a new asset kind `Dressing`, picked by the builder that cuts the opening (see Opening dressing). Sealed space uses closed dressing instead of a closed window asset. Rejected: entities bound to the opening with D10 exemptions, and dressed opening assets.
10. ~~**Sealed space.**~~ Decided 2026-12-13: sealed space is `Reserved` volume, never reachable, with closed-door props where its doors would be. Free void was rejected: it would leave holes in facades seen from balconies. Changed 2026-12-26: its doors are real openings that nobody can pass (`EnOpeningPass.None`), so they look like any other.
11. ~~**The lot.**~~ Decided 2026-12-13: no outdoor spaces for now except balconies. There are no lots, yards, gardens or walkable roofs; everything outside the buildings is void. Skybridges (2026-12-26) are enclosed rooms.
12. ~~**The kitchenette.**~~ Decided 2026-12-13: the kitchenette (kitchen annex) is a leaf of its own, zone `kitchen` with the tag `m.kitchenette`. Its passage to the living room is `Open`, a virtual passage: no boundary between the two, and a seam where the kitchen's tiles meet the living room's floor.

## History

Entries before 2026-12-27 use the old phase numbers H1–H10; the table in Phases translates them.

- 2026-12-13: first draft. Decided with the user before writing:
  - the full graph contract is in 05;
  - home's subthemes are building types (`block`, `house`, `mansion`);
  - levels with several groups get a simple row layout in 05;
  - stacking is designed in 05.
- 2026-12-13: open question 3 decided: working elevators come later; in 05 a shaft is sealed behind closed doors, or empty as a vertical link.
- 2026-12-13: open question 12 decided: the kitchenette (kitchen annex) is a leaf of its own, joined to the living room by an `Open` passage with a floor seam.
- 2026-12-13: open question 10 decided: sealed space is `Reserved` volume with closed-door props, as proposed.
- 2026-12-13: open question 2 decided: the catalog files live in `Catalog/` at the repository root, as proposed.
- 2026-12-13: open question 4 decided: a mansion's grand hall is two storeys high (`core.hall`); other double-height spaces later.
- 2026-12-13: open question 7 decided: the contrast rule is cut; 05 sets no per-area degeneration overrides (decision 12), and the Degeneration section is removed.
- 2026-12-13: open question 11 decided: nothing outside the buildings except balconies; everything outside is void. Lots, yards, gardens, terraces and walkable roofs removed (`room.yard`, `room.roof`, `Parapet`, zones `garden`, `yard`, `roof`).
- 2026-12-14: open question 1 decided: builder tuning lives in code, as tuning records per builder family; level scale and limits stay in config.
- 2026-12-14: open question 6 decided: windows are cut by the builder that creates the area behind them, into the building's bays; sealed space gets closed windows.
- 2026-12-14: open question 9 decided: opening dressing is two asset keys on the opening (`DressingFront`, `DressingBack`) of a new asset kind `Dressing`, picked by the cutter; sealed space uses closed dressing, and `home.window.closed` is dropped.
- 2026-12-14: open question 8 decided: a carried entity names its support in a field, `LilEntity.Support`; one level of stacking in 05. Stacking refined: surface tests in the support's local frame, surfaces only on `Body` types, supports with lower ids, no face-slot claims in the support's cells, a support index in the editor.
- 2026-12-14: stacking moved to `UNDERTAKING_03a.md`, to be built before 04: the Stacking section became a pointer, H2 moved out (as 03a's S1–S2), and F6 keeps the catalog side only, now required by 04.
- 2026-12-14: F6 follows 03a's surfaces: each is a box, the compartment where things may stand, flat when open above.
- 2026-12-14: F6 adds rest faces (`ThmAsset.RestFaces`), following 03a: how a carried item may rest, so a book may lie or stand.
- 2026-12-14: `Clutter` picks surface items by headroom (`FindSurfaceHeadroom`, 03a's new part B: bodies clear of boundary thickness).
- 2026-12-14: open question 5 deferred. For now graph elements are debug spheres: `debug.poi.start`, `.exit`, `.goal` and `.solution` entities, and the lock dressing `debug.dress.lock` on locked openings (obstacles). Lock families are deferred with it (locked doors are ordinary doors; F14 keeps only `poi.*` and `lock`); the editor app draws the spheres.
- 2026-12-14: F6 follows 03a's new phase S3 (stacks of any depth): each surface names the rest face it holds things on.
- 2026-12-14: F6 makes carrying opt-in in the catalog: an asset without its own rest faces gets `Bottom` when tagged `tabletop`, `None` otherwise; the map layer's default stays `Bottom`.
- 2026-12-14: stair shapes and `PathKeeper` moved to `UNDERTAKING_03a.md` (phases R1 and W1), as standalone parts that need no catalog: Features keeps how builders use each shape, H4 and H7 lose their parts, and the prerequisites add R1 and W1.
- 2026-12-14: F5 is required in 04 (T5), since 03a's R1 now realizes placeholder stairs onto the roof before 04; H7 keeps only home's feature assets.
- 2026-12-14: F5 follows 03a's R1 demo, which adds a ladder with a `Hole` above it: the debug catalog carries `debug.feat.ladder`, and T5 realizes `Hole` openings.
- 2026-12-20: F1 decided: every builder reads the graph through `MapBuildContext.Graph`, a read-only index sorted by id, never null, possibly empty; 04's decision 7 rewritten, the code built in H1.
- 2026-12-20: F2 decided: subthemes carry a node-count range (`ThmSubthemeGraph`); the root builder filters by it, draws by weight, and falls back to the nearest range (counted in `GraphFallbacks`); an empty graph counts as one node.
- 2026-12-20: F3 decided: the theme names a group's builder (required), the subtheme may override it; `Start` checks every name in the catalog; `BuildFailed` for an unknown name in a loaded world; no capability flag.
- 2026-12-20: F4 decided: zone size hints and node volume share one relative size, `RelScale` on the graph index (`RelSize` / the graph's smallest); hints are floats with an inclusive range.
- 2026-12-20: F5's details decided: feature fitting by kind, shape and a box derived from `Stretch`; defaults by shape, then kind; the base cell's path; `debug.missing` when nothing fits.
- 2026-12-20: F6's details decided: nullable `RestFaces`, resolved rest faces passed explicitly, a warning for unreachable surfaces, and the inner box added to `ThmAsset`.
- 2026-12-20: F7 decided: 04 builds opening dressing (data, realization, checks, two debug dressings); H6 only picks it.
- 2026-12-20: F8 decided: the boundary types are content; 04 dresses see-through faces by the dominant path on both sides.
- 2026-12-20: F9 decided, widened: four margins per opening slot from a shared `OpeningMargins` helper (03a's `OpeningTrims` plus the threshold).
- 2026-12-20: F10 decided: content only. Checked against F9's margins: heights fit, but most 1-cell doors don't fit beside a perpendicular wall. Real sizes kept; `OpeningCutter` places by fit (columns with room first, a default only when it fits, slot selection otherwise, a counted fallback); H3 tests openings against typical slots; `pages/home-assets.md` corrected.
- 2026-12-20: F11 decided beyond its proposal: obligatory tag namespaces (`t. c. f. m. w. g. o. s.`), one meaning per tag; decision 8 names function, modifier and structural area tags; tag mentions namespaced (bedroom varieties as `m.` modifiers, `boiler` as a function, graph conventions under `g.`); map area tags enforced in code now.
- 2026-12-20: F12 decided: 04's `home.json` excerpt follows 05's home theme.
- 2026-12-20: F13 decided: `LilMapArea.Degeneration` stays in 04, unused by 05.
- 2026-12-20: F14 decided: lock families wait for open question 5; the lock marker's tag is `g.marker.lock`; `multi` is reserved. All feedback for 04 is decided.
- 2026-12-22: H1 gains the validator check for `Required` passages that were never realized (found in the code review, `BUGS.md` open question 4).
- 2026-12-22: 04's review: boundary roles got enum names (`InteriorWall`, `ExteriorWall`, `FloorSlab`, `RoofSlab`, `Railing`), used in Defaults here and in `pages/home-assets.md`; H1's builder-name check covers `Restore` too, until the map phase is over (04's question 19). 04's question 16, decided the same day, keeps the frame of a stretched opening (`home.arch`) at its width, so home's `Clear` ranges and frames stay as listed.
- 2026-12-22: 04's question 16 changed to fixed sizes (user's decision): opening assets no longer stretch. `home.arch` becomes three arches, `home.arch.1x3`, `.2x3` and `.3x3`, each free to have its own shape. All other home openings already had one size. Dressing (curtains, blinds) still stretches to the clear area.
- 2026-12-24: 04's questions 21–24 decided. Home's openings need `Place`, `Depth` and `Components` before H3 (noted in `pages/home-assets.md`); a wall with relief on both sides needs two half panels.
- 2026-12-24: H10 gains an open point: the debug catalog's theme names `placeholder`, which can't build a group inside `level`. From 04's T7 on, `Start` and `Restore` refuse a catalog without what the root builder needs (04, Config).
- 2026-12-25: the shared catalog files are now `_assets.json` and `_degeneration.json` (user's decision; decision 14, see 04's History).
- 2026-12-26: reviewed against what 04 built. Stale text fixed (prerequisites, stacking, dressing, feedback); the parts that exist are listed under Framework, so that they are reused; structure pieces added to home's defaults; rules added for cutting openings and for zones that are set after walls are written; the skylight removed from the defaults, since there is no asset and no builder for it. Decided with it (user's approval):
  - F3 changed: only the root builder checks the catalog, and only `level` checks builder names and drawable themes. Otherwise H3's `home.json` would block every standalone start until H9.
  - The debug catalog is refused under `level` unless `Start.Builder` is set, which closes H10's open point.
  - F5 extended: `LilFeature.Asset`, so that builders can choose between several stairs or ladders (H7).
  - Decision 14 kept and refined: `Catalog/Home/` in this repository is the source of truth; the editor app has a copy.
  - Phase H4a added: choosing the start and drawing the markers in the editor app. The style form stays out.
  - Graph markers are drawn as spheres by a material param, not by key. The lock marker is `home.marker.lock`, since `debug.dress.lock` became a padlock in the debug catalog.
  - The depth of dressings is stored on the opening and respected by placement (H3).
- 2026-12-27: general review worked in. It ran 2026-12-26 over the whole document, found 39 issues, and each was decided with the user (`ISSUES.md` of that day, in git, has the reasons and measurements). The main changes:
  - **Purpose of nodes** (the user's rule): a node is a stage of the playthrough, not a room. So `RelSize` is a rough ratio with a range, zones lose their size and hub hints, and rooms come from the program.
  - **Rules are hard or normal** (decision 16), because degeneration must be able to warp every layout; and **builders cope with any size** (decision 17).
  - **Without nodes** is a case of its own; a room started alone ignores the graph.
  - **Ownership:** the building owns its outer walls and stores its facades; `level` writes only between its children; balconies belong to the building's shell; whoever creates an area nobody works on finalizes it (W6); outer walls may become glass (W3).
  - **Bays** are 2 or 3 cells wide, in random patterns, with windows centred in them.
  - **Sealed entrances** are real doors that nobody can pass, not props; the sub-builder `Barricade` is gone.
  - **Stairs** are always a core, with a shared leaf beside it on every storey; gates and storey doors carry the edges that a flight can't. The building makes elevator shafts itself; `core.elevator` is gone.
  - **Storeys:** nodes are spread to need few ways up, no longer by their distance from the entrance.
  - **Several buildings** stand in one or two rows, joined by doors and skybridges (the user's idea for floors of different height: stairs or a ramp inside).
  - **POIs:** handed down in `PoiIds`; optional goals added; placed last in stage 1 (the user's idea), with a kept place on the floor.
  - **Openings:** 0.84 m wide doors; the disguise of secret doors faces the room that must be fooled; the lock marker is on both sides; `Vent` is no passage.
  - **Furnishing:** one owner per item, roles are tags, fixtures side by side in metres; differences between subthemes come from data.
  - **Allotment:** the fallback "a link wherever slots touch" is gone, since step 3 already considers every allowed pair.
  - **Phases:** new order P1–P11, bottom-up, `block` first. There is no fixed first asset set; each phase adds what its builders ask for, and a test finds what is missing.
- 2026-12-27: issue 40 decided with the user: a space over several storeys counts its floor on each of them, and an empty shaft (tag `f.shaft`) counts as circulation. `GENERATOR.md` now compares nodes by floor area too. Rejected: counting such a space once (shafts would always be too small, and mansions with a grand hall too) and volume (higher storeys would make their rooms count more).
- 2026-12-27: issue 41 decided with the user: the main room of a studio has a bed, and a bedsit is one room whose sink and hotplate are one piece of furniture. The smallest studio has 22 m². A sofa bed may come later. Rejected: a kitchenette leaf for bedsits (at least 4 m² more), and `room.bedroom` as the main room.
- 2026-12-27: phases reviewed for their size with the user: eight of them are split into steps, 25 in all, with a stop after each. P2a became P2.2. Mistakes found and fixed with it:
  - P1 tested secret, bolted and flat entrance doors, whose assets come only with flats. Each opening's cases now come with its first user (P4.1, P4.3 and later).
  - `room.balcony` moved from P3 to P4.1, since only `BalconyWriter` can write its slab and railing.
  - The locked and the secret storey door moved from P6 to P7.2, since the building makes the opening between landing and storey; the straight flight's test moved from P6 to P9, where its asset comes.
  - The things of the lobby and public corridors come in P3, with their rooms, not in P5.
  - `StandaloneStart` for storeys and cores was in no phase (now P5.1 and P6.1).
  - `mansion` joins the catalog in P10.1, for its rooms, but no group can get it before its building exists (P10.3).
  - New: the seed sweep can start any builder alone (`--start`, P1.4), so that each step is tested with many seeds.
- 2026-12-27: P1.1 built. Decided on the way, and written where it belongs above:
  - facades are set once (`SetFacades`) and kept by `ResetArea`; a door nobody can pass has no locks either; a POI goes to one child only; a start subtheme or zone needs a start theme; the footprint limit is two settings, length and width;
  - `CnfMapDebug` stays though it is empty (the user's decision);
  - the placeholder room stores the depth of its curtains and padlocks. So its spawn, which stands 0.2 m from the wall's plane, no longer fits under a curtained window. The room always has other free cells for it.
- 2026-12-27: P1.2 built. Decided on the way, and written where it belongs above and in `pages/home-assets.md`:
  - defaults, see-through walls, zones and materials come with their first user;
  - finishes have tags for their surface, and includes by zone, so a living room can't get bathroom tiles;
  - graph markers have neither `t.tabletop` nor `o.home`;
  - door handles are components of their own;
  - balconies are tiled, or of bare concrete with `era = soviet` (the user's decision);
  - the editor app isn't changed: its copy of the catalog comes in P2.2.
- 2026-12-27: P1.3 built. Decided on the way, and written where it belongs above (Framework):
  - progress counts the steps in `LilStats.Steps`, and a builder answers `StepsBelow` for what its area will be split into;
  - pinned passages name candidate nodes; an open border needs only one of its cells in the right slot;
  - a feature's foot and its arrival cells are pinned separately;
  - tuning holds only what is used, so `AllotmentTries` and `VerticalTries` come with their users.
- 2026-12-27: P1.4 built. Decided on the way, and written where it belongs above (Framework):
  - where doors stand, how windows are chosen, and how a room alone gets its look, size and sides;
  - builders can fail a run (`MapBuildContext.Fail`);
  - facades are inherited only within a space, since their planes mean nothing in another one;
  - left open: a passage whose door fits nowhere (issue A42, below).
- 2026-12-27: issue A42 decided with the user: low doors for low walls, and a hole in the wall when no door fits at all (Framework, Cutting openings). Normal doors stay 1 × 3: a 2 m door with its frame ends about 2.19 m above the cell border, since half the floor slab lies in the lowest cell. Rejected: failing the run when the edge has a lock, is secret or goes one way.
- 2026-12-27: P2.1 built. Decided on the way, and written where it belongs above (decision 11, Furnishing, P2.1):
  - required fixtures are searched for together, and the smallest size of a room comes from the same search;
  - what hangs on a wall claims only the wall. Clearance boxes for radiators and towel rails were planned first, but claimed whole cells or conflicted with the radiator itself;
  - joined windows get one radiator;
  - kept spots are shared in tiny rooms, and the space above them stays free too;
  - hanging lamps only in living rooms, bedrooms, kitchens, dining rooms and studies (an include in `home.json`);
  - a narrow mirror for the space over a hand basin.
- 2026-12-27: P2.1a added by the user and built: until then a huge bathroom got one set of furniture and stayed nearly empty. Decided with the user:
  - that stays as one outcome of several (decision 17);
  - repeating furniture comes in three ways, drawn per room;
  - dividing walls mostly in filled rooms;
  - large means 5 times the usual area, and at least 26 m².
- 2026-12-27: windows of bathrooms changed by the user, after looking at the picture `furnished-rooms`:
  - rare: 15% of bathrooms, where every one at an outer wall had one before;
  - a kind of their own: low, wide and right under the ceiling (`home.window.high`). The small square one stays for rooms where no larger one fits.
- 2026-12-27: P2.1b added by the user, after asking why a shower wasn't in a corner: openings count with their real outline. Decided with the user:
  - hung things and the free space of openings too, so that a shelf fits above a door;
  - two steps, with a stop after each. P2.1b-1 built.
- 2026-12-27: P2.1b-2 built. Free space of furniture stays whole cells: its boxes in the catalog claim cells and aren't to scale.
- 2026-12-27: decided by the user: a separate toilet sometimes has a cabinet or a shelf. A modern home has toilets with an enclosed cistern; visible cisterns are only for `old` and `soviet`.
- 2026-12-27: assets may say how they look from above (`topDown`, user), so that room plans tell them apart. Toilets, sinks, baths, showers, mats, washing machine, towel rail, laundry basket and the large mirror have it so far; other things are plain boxes.
- 2026-12-27: small mats in bathrooms and toilets added by the user.
- 2026-12-27: a bathroom generated alone sometimes has the washing machine (user), so that single rooms and pictures show it.
- 2026-12-27: a large mirror for a free wall added by the user: rare, but often in a mansion.
- 2026-12-27: assets may have a map collision size larger than their real one (user), for space above or in front of them.
- 2026-12-27: a radiator for modern bathrooms added by the user: an asset of its own, only sometimes, and seldom together with a towel rail.
- 2026-12-27: chances grow with the floor of a room (user), since larger ordinary rooms looked empty. Decided with the user:
  - the upper end is reached at 2.5 times the usual floor, and is at most 95%;
  - spacious rooms may get a second cabinet, shelf or basket.
- 2026-12-27: modern bathrooms and toilets are lit by several halogen lamps instead of one ordinary lamp (user), each with a weak spot light of its own.
- 2026-12-27: a toilet and a sink keep the space of a person free (user), after a shelf hung beside a sitting one. In 1 × 2 m a cabinet or shelf hangs only over the toilet again.
- 2026-12-27: shelves were rare in toilets of 1 × 2 m (1%, cabinets 11%): the shelf was too wide to hang beside the mirror's free space, and no other wall was tried. Decided with the user: a narrow shelf, and other walls when there is no room over the toilet.
- 2026-12-27: rooms are unnaturally large from more than 2 times their usual size on (user), since those between 2 and 5 times were almost empty. Decided with the user:
  - they are always filled, with dividing walls allowed; empty on purpose are only huge rooms;
  - the usual size follows from the tags, with the new tag `m.grand` for bathrooms that are large on purpose.
- 2026-12-28: P2.2 built, in two steps with a stop after each. Decided with the user:
  - no choice of era and wealth in the editor; they come from the seed;
  - home is drawn by "Advanced placeholder", with boxes for models that don't exist yet;
  - the collision boxes of assets are shown in the debug overlay;
  - the list of builders lives in the editor, not in the library.
- 2026-12-28: the start form moved into the editor's "Config override" (user), since two forms with a "Builder" each were confusing. Switched off, the map starts with the first builder of the catalog.
- 2026-12-28: two model ids of home written with `_` like all others (`mirror_narrow`, `wallshelf_narrow`): the editor's asset tool doesn't take `-`.
- 2027-01-01: toilet paper (user). A paper holder holds a half-used roll with a chance of 0.83 (`RoomTuning.PaperOnHolderChance`), only the cardboard tube of a used up one with a chance of 0.02 (`PaperTubeChance`), and otherwise nothing (`BathroomFixtures.HangPaper`, `PlacementPlanner.PutInHold`; the roll is an entity of its own, see `Holds` in 04), and with a chance of 0.5 a spare roll stands on the box of a modern toilet, unless a cabinet or shelf right above leaves no room (about every fourth has one; `BathroomFixtures.StandPaper`, `PlacementPlanner.StandOn`). All of it has the tag `t.toiletpaper`, which the theme includes only in bathrooms and toilets. Seeds give other bathrooms and toilets than before, because there are more draws.
- 2027-01-01: mats without a cutout for toilets that hang on a wall (user). The tag `t.toilet.hung` of the toilet decides which kind `BathroomMats.LayAtToilets` lays. Both kinds keep the tag `t.mat.toilet`.
- 2027-01-01: the color of mats (user). The three materials `home.mat.terry.blue`, `.grey` and `.pink` became one, `home.mat.terry`, whose color is drawn from the color set `bathmat` (nine colors), one set for all homes. The mats have no variants any more.
- 2027-01-01: home's `_assets.json` is split into four files (user); what goes where is in `pages/home-assets.md`. Then the keys of the common file that began with `home.` got `shared.` (user): 22 materials, such as `shared.mat.chrome`, and `shared.marker.lock`. `debug.poi.*` and all tags stayed.
- 2027-01-01: sinks and bidets (user). New: `home.bath.sink.iron` for old and soviet homes, the doors of `home.bath.sink.cabinet`, and two bidets, one on a foot and one that hangs. `BathroomFixtures.PlaceBidet` places one beside the first toilet of a large bathroom, of the same kind as this toilet, with a chance that grows to 0.6 (`RoomTuning.BidetChance`). Only rich homes have them; before, they were planned for the mansion only. Huge rooms that are furnished in patches have none, because each patch counts as a room of the usual size. Seeds give other sinks in old and soviet homes, and other large bathrooms in rich ones; all other rooms stayed the same.
- 2027-01-01: `home.bath.sink.cabinet.back` and `home.bath.sink.iron.back` (user), the versions of the modern and the old sink for a wall behind them, whose drains go into the wall. The same seeds give the same rooms, only with these versions at walls.
- 2027-01-01: mats at bidets (user), `BathroomMats.LayAtBidets`: the same mats as at toilets, with the same chance, drawn for itself, and with the one color of the room. If the toilet has a mat, that of the bidet is the same model where it fits. Only bathrooms with a bidet changed.
- 2027-01-02: soap, cups and detergent at sinks (user), `SinkThings`, version 0.0.68 together with the mats at bidets. `RoomTuning.SoapChance`, `CupChance` and `DetergentChance`; the color sets `soap` and `cup`, from which each thing draws its own color. Old iron sinks have more places for things and the hand basin has its first ones, and the cabinet below the modern sink has two compartments. `PlacementPlanner.StandOn` takes either places that are open above or compartments, and picks among them at random. `PoiPlacer` puts nothing into compartments behind doors, where nobody would see it. All of it is drawn after the other furniture, so seeds give the same bathrooms and toilets as before, only with these things; but goals and keys in them are drawn later and may be at other places now, and huge bathrooms furnished in patches can change.
- 2027-01-02: labels (user), version 0.0.69. Each bottle of detergent has a color of the color set `detergent` and a label of the texture set `label.detergent`, drawn independently; bottles of soap got a label of `label.soap`. The brand names are made up. Nothing else in a level changed.
