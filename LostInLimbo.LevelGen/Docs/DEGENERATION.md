# Degeneration

Concept of degeneration is critical to planned game codenamed Lost in Limbo.

As player gets deeper and deeper in Limbo, they will get access to harder, but more rewarding levels. And with difficulty one other thing rises: degeneration. It impacts look&feel and in stronger cases it can make gameplay harder.

## Why now

Degeneration won't be implemented any time soon. But various effects of degeneration strongly influences map and game design. We need to know about degeneration from day one, as implementing something later might be very painful. Better to take degeneration in account from beginning.

## Degeneration and wear

A level has two numbers, both fixed when it is generated. An area may have its own.

- **Wear** (0 to 1) is natural ageing: chips, cracks, rust, grime. The easiest levels show next to none, and it grows with difficulty.
- **Degeneration** (0 to about 220) is everything else on this page. On surfaces it shows as **corruption**, such as meat under the paint: nothing up to 60, all of it from 200 on. A catalog can set other limits (`startCorruption`, `fullCorruption`).

## Degrees of degeneration

### Mild
Mild effects that aren't too unusual or unnatural.

- Entities and geometry has slightly worn appearance.
- Slight mismatches, like using toilet mat with cutout for modern toilet that does not need such cutout.
- Layer of dust or rusty surfaces.
- Things or geometry missing. For example, missing floor strip or skirting board.
- Mess in rooms.
- Doorframes or windows barricaded with bricks.
- Cracks, missing sockets (only hole with cables remain) and other damage.

### Noticeable
Things that while not supernatural, they are out-of-place. I mean, more than they already are.

- Items not matching style of setting:
  - Smartphone in soviet flat.
  - Drill in child's room.
  - Mismatch between style of frame of door and door itself.
- Unusual damage, like destroyed common toilet seat in luxury mansion.
- Layouts that no sane architect would make:
  - Toilet annex in place of kitchen annex.
  - Elevator serving only half of storeys with some storeys skipped and with buttons that make no sense.
  - Missing walls, like flat fully open to public corridor.
  - Door in floor or ceiling, or at unusual height.
- Large-scale destruction, like big hole in side of building.

### Medium
Hints of impossibilities start taking shape.

- Furniture and other objects stand on walls or ceiling in defiance of gravity.
- You can see meat or similarly improbable materials in cracks and holes.
- Unusual scenery that you can see through windows. For example, black nothingness or pure white fog.
- Train station with endless train going forever. Can double as exit POI: when all objectives are fulfilled, train stops and open doors.

### Strong
At this stage, there is no doubt there is something very *wrong* with reality in this place.

- Non-euclidean spaces:
  - Room has apparently infinitiely high ceiling.
  - Door leads to very different place.

### Severe
It shouldn't be here, but it *exists* anyway. Why...?

- Entire storey one cell tall (1 meter, in practice less due to slabs). Player is forced to crawl, making it harder to move and fight. Also very claustrophobic.
- Unnatural scenery that you can see through windows. For example, fleshy gigastructures out of meat and bones, screaming sky.

### Extreme
We are in hell.

- Areas and themes blending into each other.
- Meat everywhere, something straight out Saya no Uta.
