# Home program: what a residential building contains

A reference for `UNDERTAKING_05.md`: the spaces that make a home believable, from the building down to each room's contents.

Sizes are in cells; a cell is 1 m. A floor size such as 3 × 4 is clear of the walls' centre lines: a 3 m room loses half a wall on each side (D1).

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
| Doorway | 1 × 3 faces | door clear about 0.8 × 2.0 m; frame and wall fill above |
| Double door, arch | 2 × 3 faces | |
| Window | 1 × 2 or 2 × 2 faces, rows 1–2 | sill about 0.9–1.0 m |
| Small window (bathroom, cellar) | 1 × 1 face, row 2 | |
| Stair rise per storey | 3 m | 17 risers × ~0.18 m, treads ~0.28 m |

## Buildings

### Apartment block (`block`)

A housing-estate block or a smaller city block. The most flexible type: it scales from one playable flat inside a mostly sealed building to the whole building.

- **Size:** 2–8 storeys above ground (12+ would be a tower, later). Footprint 10–48 × 10–14 cells.
- **Access:**
  - *point access*: 2–4 flats around the stair landing on each storey (small and narrow blocks);
  - *corridor access*: a double-loaded public corridor along the block, with the stairwell (and elevator) in the middle or at the ends (long blocks).
  - Gallery access (an outdoor corridor along one facade) comes later.
- **Basement** (optional, likely):
  - a corridor and cellar cages, one per flat, with mesh walls;
  - a boiler or heat-exchanger room;
  - a common laundry and drying room;
  - a bike and pram room;
  - a meter room and a rubbish room (or bins at the rubbish chute's foot);
  - a workshop or a shelter (old blocks).
- **Ground storey:**
  - the entrance with a vestibule (double doors), a lobby with mailboxes, a notice board and an intercom panel;
  - the stairwell foot and the elevator door;
  - the bike or pram room if the basement has none;
  - flats as on typical storeys.
- **Typical storeys:** landing or public corridor, flats, the rubbish chute hatch, a fuse box in the corridor.
- **Top storey:**
  - the elevator machine room;
  - a drying attic in older blocks.
- **Cores:**
  - a U-turn stairwell (2 × 6);
  - an elevator shaft (2 × 2) from about 5 storeys, or by chance from 4.
- **Facade:** bays of 3 cells, windows centred in bays; stacked balconies or loggias on the living-room side.

### Single-family house (`house`)

- **Size:** 1–2 storeys above ground, optional basement, optional attic. Footprint 7–12 × 7–10 cells.
- **Basement:** boiler and fuel store, laundry, storage and pantry shelves, a workshop.
- **Ground storey:**
  - the entrance;
  - hall, living room, kitchen (with dining area or a separate dining room), WC;
  - stairs up;
  - the garage, attached or inside, with a door to the hall or utility room.
- **Upper storey:** landing, bedrooms (master, children), bathroom, storage closet.
- **Attic:** reached by a pull-down ladder through a hatch; storage, or a converted bedroom.
- **Cores:** internal stairs in the hall, `Straight` or `Spiral`.

### Mansion (`mansion`)

- **Size:** 2–3 storeys plus basement and attic. Footprint 16–36 × 10–20 cells, often symmetric with wings.
- **Basement:**
  - the service kitchen (old mansions), the wine cellar, the boiler room;
  - laundry, storage, servants' passages.
- **Ground storey:**
  - the grand hall, two storeys high, with a `Straight` grand staircase up to a gallery on the first storey;
  - salon or drawing room, dining room, library, study, conservatory (glass walls);
  - a ballroom (rare);
  - guest WC, cloakroom.
- **First storey:** master suite (bedroom, dressing room, en-suite bathroom), guest bedrooms with bathrooms, a gallery around the hall's upper part.
- **Attic:** servants' rooms off a narrow corridor, storage.
- **Cores:** the grand staircase in the hall; service stairs (`UTurn` or `Spiral`) at the back, from the basement to the attic.

## Units

A unit is one household's home inside a block. A house is one unit, so it has no unit level; a mansion is one unit too.

| Unit | Floor area | Rooms (beyond hall and bathroom) | Nodes it usually holds |
|---|---|---|---|
| Bedsit | 12–20 | one room with a sink and a hotplate; no bathroom of its own | 1 |
| Studio | 20–30 | one room with a kitchenette; shower room | 1–2 |
| One-bedroom flat | 35–50 | living room, bedroom, kitchen | 2–3 |
| Two-bedroom flat | 50–65 | living room, 2 bedrooms, kitchen, WC | 3–4 |
| Three-bedroom flat | 65–85 | living room, 3 bedrooms, kitchen, WC, storage | 4–6 |

A balcony comes with about half the flats of two rooms or more.

Bedsits appear in `old` and `soviet` blocks with corridor access. Their storey gets a shared bathroom and WC off the public corridor: common rooms built by `room.bathroom` and `room.toilet` with the tag `m.shared` (no personal items, a bolt on the inside).

**Programs** grow by volume, in this order: hall and bathroom → main room with kitchenette → separate kitchen → bedroom → second bedroom → WC separate from the bathroom → storage → third bedroom → dining area. A mansion adds its zones on top.

## Circulation rules

- The entrance opens into a hall (a studio's hall may be 1 × 2). The hall reaches the living room, the bathroom or WC, and either every bedroom or an internal corridor that does.
- No bedroom is reached only through another bedroom or a bathroom. An en-suite bathroom opens from its bedroom, and the flat has another bathroom or WC off the hall.
- The kitchen opens from the hall or the living room, and lies next to the dining area when there is one.
- The WC lies near the entrance; the bathroom near the bedrooms when the flat is large.
- The balcony door opens from the living room (sometimes a bedroom, or the kitchen in blocks).
- Doors sit near a corner (about one cell in), not in the middle of a wall, leaving wall runs for furniture.
- Graph edges may add doors these rules wouldn't (a locked door between two bedrooms). They never remove the hall's role: the entrance node owns the hall.

## Windows

Windows are cut by the builder that creates the area behind them, into the building's bays (`UNDERTAKING_05.md`, decision 9).

Dressing (`UNDERTAKING_05.md`, Opening dressing): curtains or blinds in living rooms and bedrooms, blinds in kitchens, none in bathrooms, external roller shutters on soviet and modern blocks.

| Room | Windows |
|---|---|
| Living room, bedroom | at least one 1 × 2; living rooms often 2 × 2 or two windows |
| Kitchen | one; an internal kitchen in a small block flat gets a vent instead |
| Bathroom | none, or one small (row 2) on an exterior wall |
| WC, hall, storage | none |
| Stairwell | one per storey on the facade, at the half landing (blocks) |
| Cellar | small windows high in the wall, into light wells, or none |
| Attic | skylights (later, `Window` in a roof slab) or gable windows |
| Sealed space | windows in its bays with closed dressing (a lowered roller shutter or drawn curtains) |

## Rooms

What each room contains, in placement order: fixtures, main furniture, secondary furniture, decor, clutter. Lights in every room: a ceiling lamp, plus lamps where noted (standing on furniture through stacking).

| Room | Min / typical size | Contents |
|---|---|---|
| Hall | 1 × 2 / 2 × 3 | coat rack or hooks, shoe cabinet, mirror, bench (house), umbrella stand, fuse box (flats: often here), intercom handset, doormat inside the entrance |
| Internal corridor | width 1 | pictures, runner rug, a cabinet where wide enough |
| Living room | 3 × 4 / 4 × 5 | sofa, armchairs, coffee table, TV on a stand, wall unit or bookshelves, rug, floor lamp, plants, pictures, radiator under the window; fireplace (house, mansion); piano (mansion) |
| Kitchen | 2 × 3 / 3 × 3 | counter run (base units, sink under the window when possible, stove, wall units, hood), fridge at a run's end, dishwasher, microwave, kettle and toaster on the counter, small table with 2–4 chairs, bin, calendar, clock |
| Kitchenette (kitchen annex) | 2 × 2 / 2 × 3 | a counter run one cell deep: sink, two-ring stove, small fridge under the counter, wall cupboard. A leaf of its own, open to the living room: no wall or door between them, and the kitchen's tiles end at a seam |
| Dining room | 3 × 3 / 4 × 5 | table with chairs, sideboard, display cabinet, chandelier |
| Bedroom | 3 × 3 / 3 × 4 | bed (single 1 × 2, double 2 × 2), nightstands with lamps, wardrobe, dresser with mirror, chair, rug; child: bed, desk, toy box, shelves, posters; master: larger bed, dressing table |
| Study, library | 2 × 3 / 3 × 4 | desk with chair and lamp, bookshelves, filing cabinet, armchair; library: shelf walls, reading chair, globe |
| Bathroom | 2 × 2 / 2 × 3 | toilet, sink with mirror and cabinet, bath (needs 2 cells of length) or shower, washing machine (when there is no utility room), towel rail or heated radiator, laundry basket, shelf; mansion: freestanding tub, double sink, bidet |
| WC | 1 × 2 / 1 × 2 | toilet, small hand basin, paper holder, air freshener |
| Storage, pantry, closet | 1 × 1 / 2 × 2 | shelves, boxes, jars (pantry), hanging rail (walk-in wardrobe), vacuum cleaner, ironing board |
| Utility, laundry | 2 × 2 / 2 × 3 | washing machine, dryer, drying rack, sink, shelves; boiler or water heater |
| Boiler room | 2 × 3 / 3 × 3 | boiler or furnace, pipes, meters, fuel store (coal pile in old basements), tool shelf |
| Cellar (private) | 2 × 2 / 2 × 3 | shelves with jars, crates of potatoes, old furniture, bike, tools, wine rack (house) |
| Cellar cage (block) | 2 × 2 | mesh walls and door with a padlock, shelves, junk |
| Garage | 3 × 6 / 6 × 6 | car (later; a tarp-covered shape), workbench, tool wall, shelves, tyres, bike, lawnmower, freezer |
| Attic | storey | boxes, chests, old furniture under sheets, a dress form, a rocking horse, rafters as decor, a water tank |
| Balcony, loggia | 1 × 2 / 2 × 4 | plants, chairs and a small table, drying rack, satellite dish, junk |
| Public corridor | width 2 | ceiling lamps, flat doors with numbers and doormats, fuse box, chute hatch, notice board, fire extinguisher |
| Lobby | 3 × 4 | mailboxes, notice board, intercom panel, plant, bench (old blocks), elevator door |
| Landing | 2 × 2 per storey | ceiling lamp, window at the half landing, elevator door (when there is a shaft), plant, a forgotten pram |
| Salon (mansion) | 6 × 8 | as a living room, larger: several seating groups, fireplace, piano, portraits, chandelier, display cases |
| Grand hall (mansion) | 6 × 8, two storeys | grand staircase, chandelier, statues, a long rug, coat stand, portraits along the stairs |
| Servants' room | 2 × 3 | iron bed, washstand, small wardrobe, crucifix or a picture, a bell board in the corridor |
| Wine cellar | 3 × 4 | wine racks, barrels, a tasting table |
| Conservatory | 4 × 5, glass walls | plants, wicker chairs, a fountain (rare) |

## Building services

Where the solution POIs of home live naturally (lock families: `key`, `code`, `fuse`, `crowbar`). For later: lock families are deferred with 05's open question 5, and for now solutions are debug spheres in the zones that host them.

- **Fuse box and meters:** hall (flats), public corridor (block storeys), basement meter room. The `fuse` family's lock is a door on an electric lock or a dark corridor.
- **Mailboxes:** lobby. A key can be in one.
- **Boiler:** basement or utility room. A valve or a fuse.
- **Rubbish chute:** hatches on landings, a room at the foot.
- **Elevator machine room:** above the shaft, off the stairwell's top landing, locked.
- **Intercom panel:** at the entrance. The `code` family.

## What is out of scope for now

Sloped roofs and dormers (D2's diagonal shapes), double-height spaces other than a mansion's grand hall, maisonettes, gallery access, shops on a block's ground storey, underground garages, swimming pools, cars as more than a covered shape, and anything outside the buildings except balconies: yards, gardens, terraces, walkable roofs, streets. Everything outside is void.
