# TODO

Found while comparing 05 with 04 (done 2026-12-26):
- `CnfMapStart` has `Subtheme` and `Tags`, but no zone. A theme-neutral `room.*` builder started alone can't know its zone, so its room would get only the theme's look.


- Solve the issues found in the general review of undertaking 05 (done 2026-12-26): fill in the Solutions in `LostInLimbo.LevelGen/Docs/Map/undertakings/ISSUES.md`, then work them into 05.

- Before undertaking 05, change order.
  Settled 2026-12-26 by the solution of 37 in `ISSUES.md` (phases P1 to P11); done when that is worked into 05.
  Analyze undertaking 05 and order of its phases. Why in this order? Investigate how to change order so:
  - We can do things bottom-up. Meaning we start from single rooms, then flats, then storeys, and only then entire buildings.
  - We do `home` theme, `block` subtheme first fully as described above. Then we just need to add missing things for `house` and then `mansion`.
  - Nothing in `Start` stands in the way: since 2026-12-26 only the `level` builder checks that the catalog's builders exist, so rooms and flats start without the building builders.

## Possible issues

- placement rules don't know how deep an opening's dressing is.
  - `LilOpening` holds only the keys of its dressings (`DressingFront`, `DressingBack`), so the map editor and the validator can't tell how far one reaches into the room. `FrameProtrusion` is stored, therefore frames are respected.
  - It works today by luck: a `Body` keeps 0.1 m (`MapTolerances.WallContactDistance`) from the frame, which stands out 0.02 m. So a dressing can be up to 0.12 m deep; the debug curtain is 0.04 m.
  - A deeper one (heavy drapes, blinds in a box, a flower box) can be drawn inside furniture, and no issue is reported.
  - Possible fix: store the depth of the dressing on each side of the opening, as `FrameProtrusion` is, and measure from it in `EntityPlacementRules.CheckDrawnOpenings`. It changes the map format, and `MapCatalogChecks` should compare the depth with the catalog.
  - Planned in undertaking 05, phase H3 (Opening dressing, Depth).

