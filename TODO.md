# TODO

- Decide issue 41 in `LostInLimbo.LevelGen/Docs/Map/undertakings/ISSUES.md` (found while the review of undertaking 05 was worked in), before phase P2 of 05.

## Possible issues

- placement rules don't know how deep an opening's dressing is.
  - `LilOpening` holds only the keys of its dressings (`DressingFront`, `DressingBack`), so the map editor and the validator can't tell how far one reaches into the room. `FrameProtrusion` is stored, therefore frames are respected.
  - It works today by luck: a `Body` keeps 0.1 m (`MapTolerances.WallContactDistance`) from the frame, which stands out 0.02 m. So a dressing can be up to 0.12 m deep; the debug curtain is 0.04 m.
  - A deeper one (heavy drapes, blinds in a box, a flower box) can be drawn inside furniture, and no issue is reported.
  - Possible fix: store the depth of the dressing on each side of the opening, as `FrameProtrusion` is, and measure from it in `EntityPlacementRules.CheckDrawnOpenings`. It changes the map format, and `MapCatalogChecks` should compare the depth with the catalog.
  - Planned in undertaking 05, phase P1 (Opening dressing, Depth).

