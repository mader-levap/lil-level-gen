# Home program: what a residential building contains

A reference for `UNDERTAKING_05.md`: the spaces that make a home believable, from the building down to each room's contents.

Sizes are in cells; a cell is 1 m. They are sizes of normal results: degeneration may make rooms and buildings much smaller or larger, and builders cope with that (`UNDERTAKING_05.md`, decision 17). A floor size such as 3 × 4 is clear of the walls' centre lines: a 3 m room loses half a wall on each side (D1).

Builders turn this into tuning records (`UNDERTAKING_05.md`, Framework, Tuning). Assets and tags are in `home-assets.md`.

## Common measures

| Measure | Value | Note |
|---|---|---|
| Storey height | 3 cells | floor to floor; mansion ground storey 4 |
| Floor slab | 0.25 m | floor top 0.125 m above the plane |
| Roof slab | 0.3 m | |
| Exterior wall | 0.3 m | |
| Party wall (between units) | 0.2 m | |
| Partition | 0.12 m | a 1-cell corridor is about 0.88 m clear |
| Doorway | 1 × 3 faces | door 0.74 m clear, 0.84 m with its frame, so it fits beside a wall; wall fill above. Walls 1 or 2 cells high get low doors, 1 × 1 and 1 × 2 |
| Double door, arch | 2 × 3 faces | |
| Bay | 2 or 3 cells of a facade | holds one window or a balcony, or stays plain wall |
| Narrow window | rows 1–2 | 0.84 m wide with its frame, centred in its bay; sill about 0.9–1.0 m |
| Large window | rows 1–2 | 1.7 m wide with its frame, centred in its bay |
| High window (bathroom) | row 2, all cells of its bay | 1.32 × 0.47 m with its frame, centred in its bay, right under the ceiling *(2026-12-27)* |
| Small window | 1 × 1 face, row 2 | only where no larger window fits |
| Stair rise per storey | 3 m | 17 risers × ~0.18 m, treads ~0.28 m |

## Buildings

A level has one building per style group, at most 5. They stand in one row, or in two rows facing each other across a gap. Neighbours either touch and share a party wall, with doors in it, or stand apart and are joined by skybridges: enclosed corridors 2 cells wide, on any storey (`UNDERTAKING_05.md`, Between buildings).

### Apartment block (`block`)

A housing-estate block or a smaller city block. The most flexible type: it scales from one playable flat inside a mostly sealed building to the whole building.

- **Size:** 2–8 storeys above ground (12+ would be a tower, later). Footprint 10–48 × 10–14 cells.
- **Access.** Every storey has a shared room next to the stairwell, from which the flats open:
  - *point access*: a small hallway, usually 2 × 2, that looks like a part of the landing, with 2–4 flats around it (small and narrow blocks). From 10 cells of depth with 2 flats per storey (stairwell 6, hallway 2, the rest belongs to the flats beside it), from 12 with a third or fourth flat behind the hallway;
  - *corridor access*: a double-loaded public corridor along the block, with the stairwell (and elevator) in the middle or at the ends (long blocks). From 12 cells of depth: stairwell 6, corridor 2, flats 4.
  - Gallery access (an outdoor corridor along one facade) comes later.
- **Basement** (optional, likely):
  - a corridor and cellar cages, one per flat, with mesh walls;
  - a boiler or heat-exchanger room;
  - a common laundry and drying room;
  - a bike and pram room;
  - a meter room and a rubbish room (at the rubbish chute's foot);
  - a workshop or a shelter (old blocks).
- **Ground storey:**
  - the entrance (double doors), a lobby with mailboxes, a notice board and an intercom panel;
  - the stairwell foot and the elevator door;
  - the bike or pram room if the basement has none;
  - flats as on typical storeys.
- **Typical storeys:** landing or public corridor, flats, the rubbish chute hatch, a fuse box in the corridor.
- **Top storey:** a drying attic in older blocks.
- **Cores:**
  - a U-turn stairwell (2 × 6), where needed with a grille and a gate at the foot of a flight, as in many real blocks;
  - an elevator shaft (2 × 2) from about 5 storeys, or by chance from 4.
- **Facade:** bays of 2 and 3 cells in a pattern, the same on every storey; windows centred in bays; stacked balconies or loggias on the living-room side, each a whole bay wide. A stairwell on the facade stands on a 2-cell bay.

### Single-family house (`house`)

- **Size:** 1–2 storeys above ground, optional basement, optional attic. Footprint 7–12 × 7–10 cells.
- **Basement:** boiler and fuel store, laundry, storage and pantry shelves, a workshop.
- **Ground storey:**
  - the entrance;
  - hall, living room, kitchen (with dining area or a separate dining room), WC;
  - stairs up;
  - the garage, attached or inside, with a door to the hall or utility room.
- **Upper storey:** landing, bedrooms (master, children), bathroom, storage closet.
- **Attic:** reached by the stairs when they go up to it, usually by a pull-down ladder through a hatch; storage, or a converted bedroom.
- **Cores:** stairs that look like a part of the hall: one side of each landing is open to it. `Spiral` (2 × 3) fits every house; `Straight` (1 × 7) is preferred only from about 9 cells of length, so it doesn't take a whole side.

### Mansion (`mansion`)

- **Size:** 2–3 storeys plus basement and attic. Footprint 16–36 × 10–20 cells, often symmetric with wings.
- **Basement:**
  - the service kitchen (old mansions), the wine cellar, the boiler room;
  - laundry, storage, servants' passages.
- **Ground storey** (4 m high):
  - the grand hall, two storeys high, with a `Straight` grand staircase up to a gallery on the first storey;
  - salon or drawing room, dining room, library, study, conservatory (glass walls);
  - guest WC, cloakroom.
- **First storey:** master suite (bedroom, dressing room, en-suite bathroom), guest bedrooms with bathrooms, a gallery around the hall's upper part.
- **Attic:** servants' rooms off a narrow corridor, storage.
- **Cores:** the grand staircase in the hall; service stairs (`UTurn`) at the back, from the basement to the attic. All their flights are 5 cells long, because the 4 m storey needs that.

## Units

A unit is one household's home inside a block. A house is one unit, so it has no unit level; a mansion is one unit too.

| Unit | Floor area | Rooms (beyond hall and bathroom) | Nodes it usually holds |
|---|---|---|---|
| Bedsit | 12–20 | one room with a sink and a hotplate; no hall and no bathroom of its own | 1 |
| Studio | 22–30 | one room with a kitchenette; shower room | 1–2 |
| One-bedroom flat | 35–50 | living room, bedroom, kitchen | 2–3 |
| Two-bedroom flat | 50–65 | living room, 2 bedrooms, kitchen, WC | 3–4 |
| Three-bedroom flat | 65–85 | living room, 3 bedrooms, kitchen, WC, storage | 4–6 |

A balcony comes with about half the flats of two rooms or more.

Bedsits appear in `old` and `soviet` blocks with corridor access. Their storey gets a shared bathroom and WC off the public corridor: common rooms built by `room.bathroom` and `room.toilet` with the tag `m.shared` (no personal items, a bolt on the inside). A bedsit is a single leaf: its sink and hotplate are one piece of furniture, not a kitchenette, which would cost at least 4 m² more.

**Programs** grow by floor area, in this order: hall and bathroom → main room with kitchenette → separate kitchen → bedroom → second bedroom → WC separate from the bathroom → storage → third bedroom → dining area. A mansion adds its zones on top. A program has at least as many rooms as the unit has nodes.

The washing machine stands in exactly one room, which gets the tag `m.washing`: the utility room, otherwise the bathroom, otherwise the kitchen.

## Circulation rules

These are normal rules (`UNDERTAKING_05.md`, decision 16): they describe a sane flat and only score a layout, inside a node as well as between nodes. The graph decides which nodes are joined by doors. Nodes without an edge get a wall between them, even where these rules would want a door.

- The entrance opens into a hall (a studio's hall may be 1 × 2; a bedsit has none, so its entrance opens straight into the room). The hall reaches the living room, the bathroom or WC, and either every bedroom or an internal corridor that does.
- **Pass-through rooms:** a room that must be crossed to reach another one is a hall, corridor, living room, dining room or kitchen. Bedrooms, bathrooms, WCs and storage are dead ends. An en-suite bathroom behind its bedroom is fine.
- **Bathroom:** the flat's bathroom or WC is reached from the hall without crossing a bedroom, a lock or a secret door.
- The kitchen opens from the hall or the living room, and lies next to the dining area when there is one.
- The WC lies near the entrance; the bathroom near the bedrooms when the flat is large.
- The balcony door opens from the living room (sometimes a bedroom, or the kitchen in blocks).
- Doors sit near a corner (about one cell in), not in the middle of a wall, leaving wall runs for furniture. No door is at the end of a room 1 cell wide between thick walls, where it doesn't fit.

## Windows

Windows are cut by the builder that creates the area behind them, into the building's bays (`UNDERTAKING_05.md`, decision 9). Which ones a room wants is the answer of its builder (`Demand`: none, high, narrow or large) and how likely.

Dressing (`UNDERTAKING_05.md`, Opening dressing): curtains or blinds in living rooms and bedrooms, blinds in kitchens, none in bathrooms, external roller shutters on soviet and modern blocks.

| Room | Windows |
|---|---|
| Living room, salon, dining room, conservatory | large, or two or more narrow ones |
| Bedroom, study, library | narrow, at least one |
| Kitchen | one narrow; an internal kitchen in a small block flat gets a vent instead, which nobody can pass |
| Bathroom | usually none, even at an outer wall; in 15% one high window *(2026-12-27)*. The layout doesn't look for an outer wall for it |
| WC, hall, storage, utility, cellar | none. Cellar windows may come with outdoor spaces: now there is no ground outside, so no light wells |
| Stairwell | one per flight on the facade, at the half landing: rows 2–3 of the storey the flight starts from |
| Attic | gable windows; skylights later (`Window` in a roof slab) |
| Sealed space | windows in its bays with closed dressing (a lowered roller shutter or drawn curtains) |

## Rooms

### Kinds of rooms

One row per kind of room *(2026-12-27)*. In code this table belongs to the tuning of the builders that lay rooms out; nothing else names a zone.

| Room | Builder | Function | Modifiers | Zone |
|---|---|---|---|---|
| Hall | `room.hall` | `f.hall` | – | `hall` |
| Grand hall (mansion) | `room.hall` | `f.hall` | – | `grand_hall` |
| Internal corridor | `room.corridor` | `f.corridor` | – | `corridor` |
| Public corridor | `room.corridor` | `f.corridor` | `m.public` | `hallway` |
| Hallway next to a stairwell | `room.corridor` | `f.corridor` | `m.public` | `stairwell` |
| Skybridge | `room.corridor` | `f.corridor` | `m.public` | `hallway` for a node in a block, otherwise `corridor` |
| Gallery of a grand hall | `room.corridor` | `f.corridor` | `m.gallery` | `grand_hall` |
| Living room | `room.living` | `f.living` | – | `living` |
| Main room of a studio | `room.living` | `f.living` | `m.studio` | `living` |
| Bedsit | `room.living` | `f.living` | `m.studio`, `m.bedsit` | `living` |
| Salon (mansion) | `room.living` | `f.living` | `m.salon` | `salon` |
| Kitchen | `room.kitchen` | `f.kitchen` | `m.washing` | `kitchen` |
| Kitchenette | `room.kitchen` | `f.kitchen` | `m.kitchenette` | `kitchen` |
| Service kitchen (mansion) | `room.kitchen` | `f.kitchen` | `m.servants` | `kitchen` |
| Dining room | `room.dining` | `f.dining` | – | `dining` |
| Bedroom | `room.bedroom` | `f.bedroom` | `m.master`, `m.child`, `m.guest` | `bedroom` |
| Servants' room (mansion) | `room.bedroom` | `f.bedroom` | `m.servants` | `servants` |
| Study | `room.study` | `f.study` | – | `study` |
| Library (mansion) | `room.study` | `f.study` | `m.library` | `library` |
| Bathroom | `room.bathroom` | `f.bathroom` | `m.shared`, `m.washing` | `bathroom` |
| Bathroom of a master suite (mansion) | `room.bathroom` | `f.bathroom` | `m.grand` | `bathroom` |
| WC | `room.toilet` | `f.toilet` | `m.shared` | `toilet` |
| Storage, pantry, closet, box room | `room.storage` | `f.storage` | – | `storage` |
| Walk-in wardrobe, dressing room, cloakroom | `room.storage` | `f.storage` | `m.wardrobe` | `storage` |
| Bike and pram room (block) | `room.storage` | `f.storage` | `m.bikes` | `storage` |
| Rubbish room (block) | `room.storage` | `f.storage` | `m.rubbish` | `storage` |
| Utility room | `room.utility` | `f.utility` | `m.washing` | `utility` |
| Common laundry, drying room (block) | `room.utility` | `f.utility` | `m.shared` | `laundry` |
| Meter room (block) | `room.utility` | `f.utility` | `m.meters` | `utility` |
| Boiler room | `room.utility` | `f.boiler` | – | `boiler` |
| Cellar, cellar cage, shelter | `room.cellar` | `f.cellar` | – | `cellar` |
| Workshop | `room.cellar` | `f.cellar` | `m.workshop` | `cellar` |
| Wine cellar (mansion) | `room.cellar` | `f.cellar` | `m.wine` | `wine_cellar` |
| Garage (house) | `room.garage` | `f.garage` | – | `garage` |
| Attic | `room.attic` | `f.attic` | – | `attic` |
| Drying attic (block) | `room.attic` | `f.attic` | `m.shared` | `attic` |
| Balcony, loggia | `room.balcony` | `f.balcony` | – | `balcony` |
| Lobby (block) | `room.lobby` | `f.lobby` | `m.public` | `lobby` |
| Landing | `room.landing` | `f.landing` | – | `stairwell`; `hall` in a house |
| Conservatory (mansion) | `room.conservatory` | `f.conservatory` | – | `conservatory` |

A vestibule, a ballroom and an elevator machine room come later.

### Contents

What each room contains, in placement order: fixtures, main furniture, secondary furniture, decor, clutter. **Bold** contents are required: they come first, and are left out only when they don't fit (`UNDERTAKING_05.md`, decision 11). Lights in every room but balconies: ceiling lamps, plus lamps where noted (standing on furniture through stacking).

The smallest size is that of a normal room, with one door at any place and no POI. It is checked with the real sizes of the furniture.

| Room | Smallest / typical size | Contents |
|---|---|---|
| Hall | 1 × 2 / 2 × 3 | coat rack or hooks, shoe cabinet, mirror, bench (house), umbrella stand, fuse box (flats: often here), intercom handset, doormat inside the entrance |
| Internal corridor | width 1 | pictures, runner rug, a cabinet where wide enough |
| Living room | 3 × 4 / 4 × 5 | sofa, armchairs, coffee table, TV on a stand or a wall unit with one, bookshelves, rug, floor lamp, plants, pictures, radiator under the window; fireplace (house, mansion); piano (mansion) |
| Main room of a studio | 3 × 4 / 4 × 4 | **bed** (single; a double one from about 4 × 5), wardrobe, small table with chairs, sofa, TV, then as a living room |
| Bedsit | 3 × 4 / 4 × 4 | **bed** (single), **sink and hotplate** (one piece, at least 1.2 m wide), wardrobe (from about 4 × 4), small table with chairs, then as a living room |
| Kitchen | 2 × 3 / 3 × 3 | counter run (base units, **sink**, under the window when possible, **stove**, wall units, hood), fridge at a run's end, dishwasher, microwave, kettle and toaster on the counter, small table with 2–4 chairs, bin, calendar, clock; washing machine with `m.washing` |
| Kitchenette (kitchen annex) | 2 × 2 / 2 × 3 | a counter run one cell deep: sink, two-ring stove, small fridge under the counter, wall cupboard. A leaf of its own, open to the living room: no wall or door between them, and the kitchen's tiles end at a seam |
| Dining room | 3 × 3 / 4 × 5 | table with chairs, sideboard, display cabinet, chandelier |
| Bedroom | 3 × 3 with a single bed, 3 × 4 with a double one / 3 × 4 | **bed** (single 1 × 2, double 2 × 2), nightstands with lamps, wardrobe, dresser with mirror, chair, rug; child: bed, desk, toy box, shelves, posters; master: larger bed, dressing table |
| Study, library | 2 × 3 / 3 × 4 | desk with chair and lamp, bookshelves, filing cabinet, armchair; library: shelf walls, reading chair, globe |
| Bathroom | 2 × 2 with a shower, 2 × 3 with a bath / 2 × 3 | **toilet**, **sink** with mirror and cabinet, **bath or shower**, washing machine with `m.washing`, towel rail, laundry basket, shelf, paper holder; rich homes, larger than usual: bidet; mansion: freestanding tub, double sink |
| Bathroom, `m.grand` (mansion) | 2 × 2 / 4 × 4 | as a bathroom |
| WC | 1 × 2 / 1 × 2 | **toilet**, small hand basin, paper holder, air freshener |
| Storage, pantry, closet | 1 × 2 / 2 × 2 | shelves, boxes, jars (pantry), hanging rail (walk-in wardrobe), vacuum cleaner, ironing board |
| Bike and pram room, rubbish room | 3 × 3 / 3 × 5 | bikes and prams; bins under the chute |
| Utility, laundry | 2 × 2 / 2 × 3 | washing machine, sink; from 2 × 3 also dryer, drying rack, shelves; boiler or water heater |
| Meter room | 2 × 2 / 2 × 3 | electricity, gas and water meters, pipes |
| Boiler room | 2 × 3 / 3 × 3 | boiler or furnace, pipes, meters, fuel store (coal pile in old basements), tool shelf |
| Cellar (private) | 2 × 2 / 2 × 3 | shelves with jars, crates of potatoes, old furniture, bike, tools, wine rack (house); workshop: workbench, tool wall |
| Cellar cage (block) | 2 × 2 | mesh walls and door with a padlock, shelves, junk |
| Garage | 3 × 6 / 6 × 6 | car (later; a tarp-covered shape), workbench, tool wall, shelves, tyres, bike, lawnmower, freezer |
| Attic | storey | boxes, chests, old furniture under sheets, a dress form, a rocking horse, rafters as decor, a water tank; drying attic: washing lines |
| Balcony, loggia | 1 × 2 / 2 × 4 | plants, chairs and a small table, drying rack, satellite dish, junk |
| Public corridor | width 2 | ceiling lamps, flat doors with numbers and doormats, fuse box, chute hatch, notice board, fire extinguisher |
| Hallway next to a stairwell | 2 × 2 | ceiling lamp, flat doors with numbers and doormats, fuse box |
| Skybridge | width 2 | ceiling lamps, windows on both sides, a plant |
| Lobby | 3 × 4 | mailboxes, notice board, intercom panel, plant, bench (old blocks), elevator door |
| Landing | 2 × 2 (U-turn), 1 cell before and after other stairs | ceiling lamp, window at the half landing, elevator door (when there is a shaft), plant, a forgotten pram |
| Salon (mansion) | 6 × 8 | as a living room, larger: several seating groups, fireplace, piano, portraits, chandelier, display cases |
| Grand hall (mansion) | 6 × 10, two storeys | grand staircase, chandelier, statues, a long rug, coat stand, portraits along the stairs |
| Servants' room | 2 × 3 / 3 × 3 | **iron bed**, washstand and small wardrobe if they fit, crucifix or a picture, a bell board in the corridor |
| Wine cellar | 3 × 4 | wine racks, barrels, a tasting table |
| Conservatory | 4 × 5, glass outer walls | plants, wicker chairs, a fountain (rare) |

## Building services

Where the solution POIs of home live naturally (lock families: `key`, `code`, `fuse`, `crowbar`). For later: lock families are deferred with 05's open question 5, and for now solutions are debug spheres in the zones that host them.

- **Fuse box and meters:** hall (flats), public corridor (block storeys), basement meter room. The `fuse` family's lock is a door on an electric lock or a dark corridor.
- **Mailboxes:** lobby. A key can be in one.
- **Boiler:** basement or utility room. A valve or a fuse.
- **Rubbish chute:** hatches on landings, a room at the foot.
- **Elevator machine room** (later): above the shaft, off the stairwell's top landing, locked.
- **Intercom panel:** at the entrance. The `code` family.

## What is out of scope for now

Sloped roofs and dormers (D2's diagonal shapes), double-height spaces other than a mansion's grand hall, maisonettes, gallery access, shops on a block's ground storey, underground garages, swimming pools, cars as more than a covered shape, and anything outside the buildings except balconies: yards, gardens, terraces, walkable roofs, streets. Everything outside is void; skybridges between buildings are enclosed rooms.
