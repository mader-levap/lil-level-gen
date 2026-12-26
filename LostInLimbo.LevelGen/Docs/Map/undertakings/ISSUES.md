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

Issues 01–39 came from the general review of `05/UNDERTAKING_05.md` (2026-12-26). They were worked into 05 and the documents around it on 2026-12-27 and removed here. This file in commit `27a0ce2` still has them, with their reasons and measurements.

# Issues

## 40: `GENERATOR.md` compares node sizes by volume, 05 by floor area
- **Where:** `GENERATOR.md`, Graph (`LilNode.RelSize`, `LilPoi`); `05/UNDERTAKING_05.md`, decision 6 and Features (Elevator shaft).
- **What:**
  - `GENERATOR.md` says that a node with twice the `RelSize` is roughly twice as big "volume-wise", that "the volume of taken space matters", and that such a node could even be a 1x1x17 chimney.
  - 05 counts floor area since the solution of 22, so that a room on a 4 m storey doesn't count a third more than the same room on a 3 m one. By that rule the chimney has 1 m² of floor and is far too small for any node.
  - The case isn't only theoretical: 05 allows an elevator shaft to be a node of its own. It has 2 × 2 cells, so 4 m² of floor over any number of storeys, and is always below the range of the smallest node (6–18 m²). 05 doesn't say how a space over several storeys counts, neither a shaft nor a mansion's grand hall.
  - Found beside it: `LilPoi` lists the types `Start`, `Exit`, `Goal` and `Solution`. `OptionalGoal` is missing.
- **Effect:** Two documents give different rules for the same number. The allotment's score would work against shafts as nodes, although 05 allows them.
- **Possible fix:**
  - Recommended: floor area everywhere, and a space over several storeys counts its floor once for each storey it spans. A shaft over four storeys then has 16 m², and the grand hall counts its two storeys. `GENERATOR.md` gets the same rule with an example in floor cells; the chimney stays, as a tall space of degenerated levels. Add `OptionalGoal` there.
  - Or: floor area, counted once. Simpler, but shafts and other tall spaces are always too small.
  - Or: volume again, as in `GENERATOR.md`. Then higher storeys make their rooms count more, which 22 wanted to avoid.
- **Solution:** Agreed 2026-12-27: first fix, made exact, and with shafts as circulation. Worked into the documents the same day.
  - **Rule:** for each storey of its building, count the floor cells the space covers there, then add them up. A space without storeys of its own building around it (a room started alone, a skybridge) counts once. The height of a storey doesn't matter.
  - **An empty shaft is circulation**, like landings (22): it helps a node that is too small, but never makes one too large. Otherwise a shaft of 5 storeys (20 m²) used only as a way would be too much for the smallest node (6–18 m²). It is recognized by the tag `f.shaft`.
  - **The grand hall** counts 120 m² with its gallery instead of 72 m², so it suits nodes from about `RelScale` 3.3 up instead of 2. Accepted: it really takes floor from two storeys, and a building sizes itself by the sum of its nodes. It only affects the score.
  - **`GENERATOR.md`:** floor area, with the example in floor cells; the chimney stays, counted per storey; `OptionalGoal` added.
  - Tests: a shaft as a way, as part of a node, and as a node of its own; the size of a grand hall.
  - In the documents: 05's decision 6, Features (Elevator shaft, The grand hall), P7 and P10; `home-assets.md`, Tags; `GENERATOR.md`, Graph.

## 41: The main room of a studio or bedsit has no bed, and nobody places a bedsit's sink and hotplate
- **Where:** `05/pages/home-program.md`, Units, Kinds of rooms, Contents; `05/UNDERTAKING_05.md`, Sub-builders (Furnishing), P2 and P4.
- **What:**
  - A studio and a bedsit have one main room, built by `room.living` with `m.studio`. Its contents are those of a living room: sofa, armchairs, TV and so on. A bed is listed only for bedrooms, which neither unit has. Nothing says what `m.studio` changes.
  - A bedsit is "one room with a sink and a hotplate". `room.living` has no fixtures, and a kitchenette is a leaf of its own, which the bedsit's row doesn't name.
  - The smallest size of the room (3 × 4) was checked for a living room, not with a bed.
- **Effect:** Studios without a place to sleep, and bedsits without a sink.
- **Possible fix:**
  - Recommended: `room.living` with `m.studio` also uses `BedSet`, before the sofa: a bed is required there, or a sofa bed as a later asset; armchairs and wall unit come after it, if they fit. A bedsit gets a kitchenette leaf like a studio, so only the kitchen builder places sinks and stoves; the two units then differ only in size and in the shared bathroom. The row "Main room of a studio or bedsit" gets its own contents and smallest size, checked as the other rooms were.
  - Or: the main room of both is a `room.bedroom` with `m.studio`, which already has the bed and adds a table and an armchair.
- **Solution:** Agreed 2026-12-27: first fix for the studio; the bedsit is one room without a kitchenette leaf. Not yet worked into the documents.
  - **Studio** (`room.living` with `m.studio`): also uses `BedSet`. A single bed is required and comes first. Then a wardrobe, a small table with chairs, a sofa and a TV, as far as they fit.
    - Main room: smallest 3 × 4, typical 4 × 4. A double bed fits only from about 4 × 5.
    - With a 1 × 2 hall, a 2 × 2 shower room and a 2 × 2 kitchenette, the smallest studio has 22 m². So its row in Units becomes 22–30 (was 20–30).
  - **Bedsit** (`room.living` with `m.studio` and the new modifier `m.bedsit`): one room, as its row in Units says.
    - Sink and hotplate are one piece of furniture, `home.kitchen.kitchenette`, which `room.living` places through `KitchenRun`. So kitchen units still have one owner. The bed and this piece are required.
    - Smallest 3 × 4, typical 4 × 4. The row's 12–20 m² and one node stay.
    - It has no hall: its entrance opens straight into the room, an exception in the circulation rules.
    - Why no kitchenette leaf: it costs at least 4 m² and an open side, so the smallest bedsit would have 16 m² instead of 12.
  - **Checked** as in 29, but roughly: without windows and radiators, one door, and in the studio also 2 cells open to the kitchenette (30 random layouts per size).
    - Studio: at 3 × 4 the bed fits nearly always, with wardrobe, table and sofa rarely; at 4 × 4 all of them always. At 3 × 3 even the bed fits rarely.
    - Bedsit: at 3 × 4 bed and kitchenette piece fit for 8 of 10 door places, a wardrobe never; at 4 × 4 all three always.
  - **Later:** a sofa bed. It suits soviet flats, but made no more furniture fit, and it needs a rule so that the room doesn't get a second sofa.
  - Tests:
    - P2: both rooms from the smallest size up: the bed is there, in a bedsit the kitchenette piece too. Where a door place leaves no room, the usual rule applies (31): left out and counted;
    - P4: a studio as a whole flat;
    - P5: a bedsit, with the shared bathroom and WC on the public corridor.
  - In the documents: `home-program.md`, Units, Circulation rules, Kinds of rooms, Contents; `home-assets.md`, Tags (`m.bedsit`) and Kitchen; 05's Room builders (`room.living`), P2, P4 and P5.
