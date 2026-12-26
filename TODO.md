# TODO

- Before undertaking 05, analyze it.

Review `UNDERTAKING_05.md`:
- Compare what was done in 04 (we did more than originally planned) and how it impacts 05.
- Verify it in general: gaps, mistakes, errors, contradictions in specification.


- Before undertaking 05, change order.
  Analyze undertaking 05 and order of its phases. Why in this order? Investigate how to change order so:
  - We can do things bottom-up. Meaning we start from single rooms, then flats, then storeys, and only then entire buildings.
  - We do `home` theme, `block` subtheme first fully as described above. Then we just need to add missing things for `house` and then `mansion`.

## Possible issues

- placement rules don't know how deep an opening's dressing is.
  - `LilOpening` holds only the keys of its dressings (`DressingFront`, `DressingBack`), so the map editor and the validator can't tell how far one reaches into the room. `FrameProtrusion` is stored, therefore frames are respected.
  - It works today by luck: a `Body` keeps 0.1 m (`MapTolerances.WallContactDistance`) from the frame, which stands out 0.02 m. So a dressing can be up to 0.12 m deep; the debug curtain is 0.04 m.
  - A deeper one (heavy drapes, blinds in a box, a flower box) can be drawn inside furniture, and no issue is reported.
  - Possible fix: store the depth of the dressing on each side of the opening, as `FrameProtrusion` is, and measure from it in `EntityPlacementRules.CheckDrawnOpenings`. It changes the map format, and `MapCatalogChecks` should compare the depth with the catalog.
  - Look at it when the first theme with real dressings arrives.

