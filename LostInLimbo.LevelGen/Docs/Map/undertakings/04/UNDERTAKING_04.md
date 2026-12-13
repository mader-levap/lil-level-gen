# UNDERTAKING_04: Theme catalog and realization

The theme catalog is the generator's knowledge of the game's assets and of how themes use them. It is loaded from JSON: one file with every asset, plus one file per theme. Builders ask it which assets fit a place: which TV goes in a living room, in which theme, subtheme and zone, at what degeneration. A new realization pass uses it to turn geometry into asset keys. This replaces the hardcoded `debug.*` keys of the placeholder realizer.

Design background: `MAP-NOTES.md` (D1, D4, D7, D8, D10). The builders that use the catalog for the `home` theme are `UNDERTAKING_05.md`. What 05 finds out will refine this document before any phase starts.

## Status

- Draft 2026-12-12, under review. Do not execute without an explicit command.
- All open questions of the first draft decided 2026-12-13. The design may still change after `UNDERTAKING_05.md` is designed.
- Stop after every phase.

## Goals

- **Theme data as plain records** in `Data.Theme` (prefix `Thm`), read from and written to JSON: `assets.json` holds every asset, material and boundary type; one `<theme>.json` per theme.
- **Asset selection by tags.** Builders describe what they need: required tags, a size limit, and the context (theme path, style, degeneration). The catalog returns weighted candidates. No table per combination of theme, subtheme and zone.
- **Rules for borders between themes** that grow linearly with the number of themes, never with the number of theme pairs.
- **Realization driven by the catalog:** faces, openings, entities, notch fillers and seams become asset keys, materials and variants, deterministically and incrementally (same rules as `UNDERTAKING_02.md` Part C).
- **Catalog checks:** the catalog validates itself, and map validation checks maps against a catalog.
- **A `debug` catalog built in code.** The placeholder builder runs on it, so the whole path is tested without files.

## Non-goals

- The real `home` theme content and its builders (05).
- Assets and themes other than `debug`. A `home` sketch appears only as an example.
- Features (stairs, ramps): the asset kind is reserved, but no builder creates features yet.
- Multi-cell panels (planned for a later undertaking, not dropped): panels cover exactly one face (1 × 1) in 04. Later, a panel asset declares a span in cells (`Fits.Span`, default 1 × 1, so existing catalogs and maps stay valid), and the realizer fills runs of faces with the largest fitting panels: run detection across chunks, openings, corners and theme borders; a tiling rule with end and corner pieces; incremental redo of whole runs. A possible step before that: 1 × 1 panels that know their neighbours (run start, middle, end, corner), like joined windows.
- Morphers and degeneration effects (07+). The catalog only carries the data they will need (degeneration ranges on includes).
- Changes to the editor app. Its piece-key table follows in a small follow-up in `lil-level-editor`; see Phases.

## Glossary

- **Asset:** one placeable thing: a 3D model and/or texture use, plus the data builders and realization need (tags, box, material slots, light). It is identified by its **asset key**, e.g. `home.tv.crt`. The generator never parses keys; the dotted form is only a naming convention.
- **Material:** a named surface look (`wallpaper.floral.green`, `tile.white.small`), with parameters that only the consumer reads. A map finish is a material (decision 2).
- **Theme / subtheme / zone:** as in `TODO.md` and D4. For example, `home` / `mansion` / `bathroom`. Areas store this path, and `LevelMapQueries.ResolveTheme` resolves it.
- **Style:** settings chosen in the config that change how a theme looks, given as values of the theme's **knobs**, e.g. `era = soviet`.
- **Tags:** free-form lowercase strings on assets and materials. By convention there are four sorts:
  - what the thing is: `furniture`, `seat`, `tv`;
  - its character: `luxury`, `cheap`, `modern`, `clinical`;
  - where it belongs: `kitchen`, `bathroom`;
  - its condition: `clean`, `worn`, `broken`.

  The catalog treats every tag the same way; the sorts are only a convention.
- **Context:** tag preferences coming from theme, subtheme, zone, style and the area. They scale the weights of candidate assets.
- **Surface role:** where a visible surface is, as seen from the side being realized: `WallInterior`, `WallExterior`, `Floor`, `Ceiling`, `Roof`, `Underside`, `Railing` and `Mass` (a solid cell's surface). Theme defaults are given per role.
- **Panel:** the asset realizing a face's boundary. A **two-sided panel** covers the whole thickness, with one material per side. A **half panel** covers one side, from the grid plane to that surface.
- **Dominant theme:** of two themes meeting at a border, the one with the higher `StructuralRank`. On a tie, the theme key that comes first in ordinal order wins.
- **Seam:** a trim piece where the look changes along a surface: a door-threshold strip on the floor, or a vertical trim where one wall run passes from one theme into another.

## Decisions (proposed, for review)

1. **An asset is an entity type** *(confirmed 2026-12-12)*. This revises D10, which planned one global table of semantic keys with a fixed box and themes mapping keys to assets.
   - Now the entity type key *is* the asset key. The type's box and occupancy come from the asset, and builders copy them into `LilMap.EntityTypes` with `AddEntityType`, exactly as they do now.
   - Reason: a mansion TV and a studio TV differ in size, and collision must use the real box.
   - Cost: re-theming a furnished room means placing its furniture again. Morphers rebuild in any case.
   - Exception: reservation types (`reserve.*`, kind `Reserve`) are not assets. Builders define them, as the placeholder does today. Realization never sees them.
   - The same asset may appear in any number of themes (`TODO.md`).
2. **A finish is a material.**
   - `LilFinish` keys are material keys from `ThmAssets.Materials`.
   - On a visible side, finish 0 still means "theme default". Realization resolves it from the side's theme path and surface role (see Defaults).
   - Builders that care write a real finish, such as bathroom tiles. Builders that don't leave 0.
3. **Global tables, theme files select** *(boundary types confirmed global 2026-12-13)*.
   - `assets.json` holds everything the themes share: assets, materials and boundary types. Boundary types are structure (thickness, flags), not look, so they don't depend on the theme, just as entity types don't.
   - Each theme file says which of them the theme uses, with what weight, and in which subthemes and zones.
   - In memory, `ThmCatalog` combines one `ThmAssets` and any number of `ThmTheme`s. It is not a file.
4. **Selection by tags and weights, not by combinations.**
   - A theme lists its assets through includes: explicit keys or tag queries, each with a weight and optional filters for subtheme, zone and degeneration.
   - Builders ask with required and excluded tags plus a size limit.
   - The context (theme → subtheme → zone → style → area tags) multiplies the weights of candidates whose tags it prefers or avoids.
   - Degeneration flattens the preferences and turns exclusions soft. Objects of another theme appear only through the receiving theme's own includes with a degeneration range, e.g. `{ "tags": ["hospital", "furniture"], "minDegeneration": 0.5, "weight": 0.2 }` in `home.json` for a hospital bed in a degenerated home.
   - *Dropped 2026-12-13:* `ThmTheme.Borrow` (a theme pulling in another theme's assets above a degeneration). Assets are global, so it only duplicated includes; the lending theme's subtheme and zone filters had no meaning for the receiving theme's zones; and a list naming other themes grows toward data per pair of themes. Bigger intrusions (whole rooms) are left to morphers (07+).
   - Data grows linearly with themes and tags, and needs no per-role or per-combination tables.
5. **Theme borders: each side belongs to its own area, and the structure is shared.** Every rule is either "own side" or "dominant theme", so each theme only provides assets for itself (see Theme borders).
6. **Style is theme knobs** *(confirmed 2026-12-13)*.
   - A theme declares knobs (`era`, `wealth`, `cleanliness`). Each knob value contributes a context, for example `era = soviet` prefers `soviet` and avoids `modern`.
   - `CnfStyle` names the themes a level may use, with weights, an optional subtheme, and knob values.
   - Style is level-wide for now. A per-area override could later use the same prefix inheritance as the theme path.
7. **The consumer loads the catalog.**
   - JSON crosses the library boundary only as strings, as with `LevelGenSerializer`: same options, camelCase, unknown members rejected, enums by name.
   - The caller hands the built `ThmCatalog` to `LevelGenSession.Start` and to `LevelGenConfig.Execute`. Builders and the realizer reach it through `MapBuildContext.Catalog`, which reads the world's snapshot (decision 10).
   - This is a breaking public API change, accepted only together with this design.
   - The catalog is immutable after it is built, so one instance can serve any number of sessions and threads.
8. **The map stays self-contained** (as D10).
   - Builders copy what they use into the map tables: boundary types, materials as finishes, and assets as entity types.
   - Pieces carry asset keys, plus resolved material ids where the asset takes them from the piece.
   - The map's validator and serializer, and the editor app's piece drawing, still work from the map alone. The catalog checks and realization read the world's snapshot.
9. **The hook for the graph** *(confirmed 2026-12-13; the details are built in 05, the data is reserved here)*.
   - The graph already splits nodes into style groups (`LilNode.Style.Group`, `ProcNodeStyle`; `PropMain.ManyThemes` gives two or more groups).
   - Each group gets one theme path (theme plus subtheme), picked with `CnfStyle` weights and the build's seeded random, at the start of the map phase (05's root builder). One path per group, not per node: a group is a contiguous region, so each theme forms one recognisable part of the level; mixing inside a group stays a degeneration effect (includes with degeneration ranges, morphers).
   - When `CnfStyle` lists fewer themes than there are groups, themes repeat across groups (possibly with different subthemes); groups are never merged.
   - Edges between groups are theme borders, so the Theme borders rules apply there (a door between groups is the dominant theme's door).
   - Inside a group, builders match nodes to zones by the zones' graph hints (`ThmZoneGraph`): size range against `RelSize`, suitability as a hub or dead end, which POI kinds a zone can host, and whether it may be secret. No further hints for now; 05 may add more.
   - If a later graph phase becomes theme-aware (06), the group-to-theme choice can move into a graph processor without any change to the catalog data.
10. **The world keeps its own copy of the catalog** *(decided 2026-12-12)*.
   - `LilWorld.Meta` (new, `LilWorldMeta`) holds `Catalog`: the `ThmCatalog` the run started with.
   - `Start` copies the whole given catalog into the new world: every theme, asset, material and boundary type, not only those the run uses *(changed 2026-12-13; pruning to the used themes was dropped)*. Every later step, `Resume`, and work continued on a loaded world use only that copy. Changing the JSON files afterwards never changes an existing world's generation.
   - So a later extension of a saved world may use any theme the catalog had when the world was started, not only the themes of its style.
   - The editor app gets the catalog from the world it shows (materials, lights, validation), so it needs no separate catalog for a loaded world.
   - Serialized as a new section of the world binary format, holding the catalog's canonical JSON (the assets and each theme, keys in ordinal order). So the same seed and the same catalog still give the same bytes.
   - The catalog is immutable, so `WorldCopy` and `LevelGenSession.World()` share the instance instead of copying it.
   - Cost (accepted): every saved world carries the whole catalog.

## Data model

Namespace `LostInLimbo.LevelGen.Data.Theme`. All types are sealed records with read-only collections, built once.

- **Dictionaries** are keyed by string key in JSON (an object per map). Generation never reads dictionary order: `ThmCatalog` builds sorted indexes (ordinal) when it is created.
- **Vectors** are written as `[x, y, z]` arrays through a converter in the serializer. `System.Numerics.Vector3` has fields, not properties.
- **Colours** are `"#RRGGBB"` strings.
- **Versioning:** `CatalogVersion` exists, but it stays 1 until Early Access (AGENTS.md).

### `ThmAssets` (`assets.json`)

| Field | Type | Meaning |
|---|---|---|
| `CatalogVersion` | int | format version, must match the library's |
| `BoundaryTypes` | key → `ThmBoundaryType` | structure only; mirrors `LilBoundaryTypeSpec` (`Kind`, `Flags`, `Thickness`) |
| `Materials` | key → `ThmMaterial` | surface looks; finish keys in maps |
| `Assets` | key → `ThmAsset` | everything placeable |

`ThmMaterial`:

| Field | Type | Meaning |
|---|---|---|
| `Tags` | string[] | e.g. `wallpaper`, `floral`, `cheap` |
| `Params` | string → string | opaque to the generator (shader, texture, tint, tiling); the consumer interprets it |

`ThmAsset`:

| Field | Type | Meaning |
|---|---|---|
| `Kind` | `EnThmAssetKind` | `Entity`, `Panel`, `HalfPanel`, `Opening`, `Filler`, `Seam`, `Feature` (reserved) |
| `Tags` | string[] | what it is, its character, where it belongs, its condition |
| `BoxMin`, `BoxMax` | Vector3 | local box in metres, D8 frame (Z up, +Y forward), relative to the pivot; for entities this becomes the entity type box |
| `Occupancy` | `EnOccupancy` | `Entity` only; copied into the entity type (D10) |
| `Mount` | `EnMount` | `Entity` only: its natural mount (floor, wall, ceiling), a hint for builders that isn't enforced (degeneration mounts anything anywhere, D10) |
| `Fits` | `ThmFits?` | `Panel`/`HalfPanel`: the boundary type keys it covers (`wall.glass`) and/or boundary kinds as a catch-all (`Wall`); one face each in 04, a span comes later (see Non-goals). `Opening`: opening kinds; it fits any rect large enough for its clear area plus frame (see `Clear` and `Frame`). Not used by `Entity`, `Filler` and `Seam`: entities fit through their box and collision, any filler fits any notch (it is stretched), and seams are chosen by the theme's `Defaults.Seams` slots |
| `Clear` | width and height ranges | `Opening` only, required: the clear (passable) width and height in metres, each as a min–max range; min = max for a fixed door, a range for stretchable openings such as a plain arch or a hole |
| `Frame` | `LilInset?` | `Opening` only, required: the frame's width in metres on each side, measured outward from the clear area. Clear area plus frame is the frame's outline, which the model covers; the pivot is the outline's min corner, in the panel frame as for faces. The rest of the opening's rect is wall, filled by the realizer (see Realization) |
| `Parts` | `ThmOpeningParts?` | `Opening` only: keys of the left, middle and right parts of a joined (wide) opening (D12); missing = the asset can't be joined |
| `Stretch` | axes | local axes the realizer may scale (panels: Y to the thickness; fillers: all) |
| `MaterialSlots` | `ThmMaterialSlot[]` | one per material slot of the model, see below |
| `Variants` | `ThmVariant[]` | look-only alternatives (material sets); empty = one look |
| `Light` | `ThmLight?` | light the consumer adds (lamps); replaces the editor's hardcoded light constants |
| `Model` | string? | opaque consumer reference (mesh path); null = a logical asset the consumer handles by key (spawn marker) |

- `ThmMaterialSlot`: `Slot` (the model's slot name), `From`, `Material`.
  - `From = Fixed` uses `Material`.
  - `From = Piece` takes material index `Index` (0–2) from the piece. The realizer fills it by asset kind: a panel has 0 = side A and 1 = side B; a half panel 0 = its side; a filler X, Y, Z as now; a seam its two sides.
- `ThmVariant`: `Weight`, `Tags`, and `Materials` (slot → material) overriding the fixed slots. The piece's `Variant` is an index into `Variants` (0 = defaults when there are none). Tags let the context prefer a variant, e.g. a `worn` sofa cover in a `cheap` subtheme.
- `ThmLight`: `Kind` (`Point`, `Spot`), `Color`, `Intensity`, `Range`, `Offset` (local position), `Direction` (spot only).
  - Engine-neutral units: `Color` as `"#RRGGBB"`, `Range` in metres (the radius the lamp meaningfully lights, which the generator may reason with), `Intensity` on one agreed neutral scale. Each consumer maps them to its engine.
  - The consumer may add visual details the generator doesn't use: shadows, falloff curves, flicker effects, volumetrics.
  - Not in the catalog: the light state of one lamp (on, off, broken, flickering) belongs to its entity and comes later with degeneration; ambient light per theme or zone may later become a theme default.

### `ThmTheme` (`<theme>.json`)

| Field | Type | Meaning |
|---|---|---|
| `CatalogVersion` | int | as above |
| `Key`, `Name`, `Description` | string | `Key` is stored in `LilMapArea.Theme` |
| `StructuralRank` | int | border dominance (castle above home) |
| `Context` | `ThmContext` | theme-wide tag preferences |
| `Defaults` | `ThmDefaults` | see Defaults |
| `Assets` | `ThmInclude[]` | the theme's asset set |
| `Subthemes` | key → `ThmSubtheme` | `Name`, `Weight` (chance when style leaves it open), `Context`, `Defaults` (partial), `Zones` (allowed zone keys; empty = all) |
| `Zones` | key → `ThmZone` | `Name`, `Context`, `Defaults` (partial), `Graph` (`ThmZoneGraph`, for 05) |
| `Knobs` | key → `ThmKnob` | style knobs: `Values` (value → `ThmContext`), `Default` |

- `ThmContext`:
  - `Prefer` (tag → factor > 0; below 1 means avoid);
  - `Require` (tags every candidate must have; rarely used, e.g. a `clinical` hospital);
  - `Exclude` (tags no candidate may have, e.g. `toy` in a prison).
- `ThmInclude`:
  - `Keys` or `Tags` (all assets having every listed tag);
  - `Weight` (default 1);
  - `Subthemes` and `Zones` (filters; empty = all);
  - `MinDegeneration` and `MaxDegeneration` (0–1; e.g. a toilet in a kitchen only from 0.3, or hospital furniture in a home only from 0.5).

  An asset matched by several includes takes the highest weight.
- `ThmZoneGraph` (data only, read by 05): `RelSizeMin`, `RelSizeMax`, `Hub` and `DeadEnd` suitability (0–1), `PoiKinds` it can host, `Secret` (may be a secret node).

### Defaults

`ThmDefaults` gives the look a builder doesn't choose. Every field is optional, and the resolution order is theme → subtheme → zone (later wins per entry), the same as the area theme path:

- `Finishes`: surface role → material key. This resolves finish 0 on a visible side and a solid cell's `Material` 0 (`Mass`).
- `BoundaryTypes`: boundary role (`wall.interior`, `wall.exterior`, `slab.floor`, `slab.roof`, `railing`) → boundary type key. Builders use it when they don't care which wall to build.
- `Panels`: a two-sided panel key and a half panel key, given per boundary type key (`ByType`, e.g. `wall.glass` → glass panels) and per boundary kind as a fallback (`ByKind`, e.g. `Wall` → plaster panels). A face looks up its boundary type key first, then its kind, so a glass wall never gets a plaster panel. Each level of the theme path (theme → subtheme → zone) may override single entries.
- `Openings`: opening kind → opening asset key (an ordinary door or window).
- `Filler`, `Seams`: the filler asset and the seam assets (floor, wall, ceiling).

Decided against for now: pools of default finishes. A default is a single finish, so finish 0 resolves without any random draw. Builders who want variety pick finishes explicitly through selection.

### Map changes

- `LilOpening.Asset: int` (an interned asset key; 0 = the theme default for its kind). Builders choose a door or window like any other asset, e.g. a front door unlike the bathroom door. The validator checks it is 0 or names an `Opening` asset whose `Fits` accept the opening's kind and size (catalog stage).
  - Builders set `Asset` whenever they cut an opening, to their own pick or to the resolved theme default, and place the clear area inside the rect: centred, or off-centre (a door near a corner). They write `Inset` as now, so it keeps meaning the clear area. Each `Inset` margin must be at least the asset's frame width on that side, and the clear size must lie within the asset's `Clear` range. The frame's outline is derived (`Inset − Frame` per side) and never stored, so the map format doesn't change. `Asset` 0 stays allowed (hand-made maps); the realizer then uses the dominant theme's default.
  - Example: a 2×2 doorway with a 1.4 × 1.85 m door whose frame is 0.1 m wide on the left, right and top (none at the bottom), centred: `Inset` (MinU 0.3, MinV 0, MaxU 0.3, MaxV 0.15). The frame's outline is 1.6 × 1.95 m, leaving 0.2 m of wall on the left and on the right and 0.05 m above.

    ![A 2×2 doorway with a narrower door: elevation with the map rect, frame outline, clear area and wall fill; section with two-sided panels, wall fill per side and the frame](img/door-frame.svg)
- `LilPieceFinishes(X, Y, Z)` becomes `LilPieceMaterials(M0, M1, M2)`: up to three finish ids that the asset's `From = Piece` slots read. Fillers keep their per-axis meaning. Finish 0 never reaches a piece: the realizer resolves defaults and adds the finish entries it needs (table additions stamp nothing).
- `LilPiece.Variant` is now used (an index into the asset's `Variants`).
- `LilWorld.Meta: LilWorldMeta` with `Catalog: ThmCatalog?` (null only for worlds built by hand without one), serialized in its own section (decision 10).

### Example (sketch only, not 05's content)

```json
// assets.json (excerpt)
{
  "catalogVersion": 1,
  "boundaryTypes": {
    "wall.partition": { "kind": "Wall", "flags": "BlocksMovement, BlocksSight, Mountable", "thickness": 0.12 }
  },
  "materials": {
    "wallpaper.floral.green": { "tags": ["wallpaper", "floral", "cheap"], "params": { "texture": "wp_floral_green", "tiling": "1" } }
  },
  "assets": {
    "home.tv.crt": {
      "kind": "Entity", "tags": ["furniture", "electronics", "tv", "cheap", "old"],
      "boxMin": [-0.3, 0, 0], "boxMax": [0.3, 0.45, 0.5], "occupancy": "Body", "mount": "Floor",
      "materialSlots": [ { "slot": "body", "from": "Fixed", "material": "plastic.beige" } ],
      "variants": [ { "weight": 1, "tags": ["worn"], "materials": { "body": "plastic.beige.dirty" } } ],
      "model": "props/home/tv_crt"
    }
  }
}
```

```json
// home.json (excerpt)
{
  "catalogVersion": 1, "key": "home", "structuralRank": 10,
  "subthemes": {
    "studio":  { "weight": 3, "context": { "prefer": { "cheap": 3, "luxury": 0.1 } } },
    "mansion": { "weight": 1, "context": { "prefer": { "luxury": 5, "cheap": 0.05 } } }
  },
  "zones": {
    "bathroom": { "context": { "prefer": { "bathroom": 4 } }, "defaults": { "finishes": { "WallInterior": "tile.white.small" } } }
  },
  "assets": [
    { "tags": ["home", "furniture"] },
    { "keys": ["shared.toilet.basic"], "zones": ["bathroom"] },
    { "tags": ["hospital", "furniture"], "minDegeneration": 0.5, "weight": 0.2 }
  ],
  "knobs": { "era": { "default": "modern", "values": { "soviet": { "prefer": { "soviet": 4, "modern": 0.2 } } } } }
}
```

## Selection

`ThemeSelector` (internal; exposed through `ThmCatalog` methods if the editor app needs it):

- **Query** `ThmQuery`:
  - `Path` (resolved theme, subtheme, zone);
  - `Knobs` (from style);
  - `AreaTags` (added to the context as soft preferences);
  - `Degeneration` (0–1);
  - `Require` and `Exclude` tags;
  - `Kind`;
  - `MaxBox` (the largest box that fits, in the asset's local frame; null = any).
- **Candidates:** the theme's includes, filtered by subtheme, zone and degeneration range, then by kind, tags and box. The result is sorted by asset key, so the order never depends on the JSON.
- **Weight:** `include weight × Π prefer(tag)^(1 − d)` over the asset's tags. `prefer` multiplies the factors from theme, subtheme, zone and knob values (missing = 1). `d` is the degeneration, so preferences fade as it rises. Required tags (query, and the merged context) are hard. The context's exclusions are hard below `ExcludeSoftFrom` (a named constant, e.g. 0.6); above it they become a small factor.
- **Pick** `Pick(query, SeededRandom)` draws one weighted candidate with the builder's random; it returns null when there are none (not an error: the builder falls back or skips). `Candidates(query)` returns the whole weighted list for builders that try several spots.
- **Variants** use the same weighting on variant tags, but they are picked at realization with a seed derived from the world's map seed and the piece's source. They never use a shared random stream, so incremental realization gives the same variant whichever chunks are redone.
- **Helpers for builders:**
  - `ResolveDefaults(path)` gives the merged defaults;
  - `BorderBoundaryType(pathA, pathB, role)` gives the dominant theme's default boundary type;
  - `AddToMap(editor, assetKey)` copies an asset into `EntityTypes`, and its boundary type or material into the map tables when needed.

## Theme borders

The aim is that mixed themes look deliberate and never collide. Every rule below needs assets from one theme only, so the number of assets grows with the number of themes, not with pairs of themes.

| Situation | Rule |
|---|---|
| Wall or slab between two themes | **Structure:** one boundary type, written by the builder that builds the face; at a theme border it is the dominant theme's default for that role (`BorderBoundaryType`). **Look:** each visible side is realized by its own side's theme path (finish per side as already stored; 0 = that side's default for its surface role). |
| Panel pieces (decided) | If both sides resolve to the same two-sided panel, the face gets one piece (materials A, B). Otherwise it gets two half panels, each from its own side's theme. So a plain plaster wall stays one piece, and a castle relief wall against a home flat becomes castle relief on one side and plaster on the other. Pictured in `img/wall-panels.svg`. |
| Side facing free void or an outdoor area | That side uses its own theme if owned (exterior roles: `WallExterior`, `Roof`, `Underside`); if unowned, the owned side's theme with the exterior role. |
| Theme or look changes along a surface (no boundary between: an open passage, a wall run continuing into another theme) | A seam piece on the shared edge, from the dominant of the two sides. Inside one theme (a zone border, such as a hall floor meeting bathroom tiles) a seam is placed wherever the resolved floor or wall material changes, from that theme. |
| Opening between two themes (decided) | One opening asset (frame and leaf as one unit) from the dominant theme: its default for the kind, or, when the builder sets `Asset`, an asset the builder selected in the dominant theme's context. No casing per side: a castle door and a home door are too different for two halves to ever match. The wall fill around a frame smaller than its rect follows each side's own theme (half panels), like the faces around it. |
| Notch filler at a mixed corner | Finishes per axis as now (MAP-NOTES D7); the filler asset comes from the dominant theme of the cells it closes. |
| Entity | The anchor's area decides (already the rule); a wall item hung on the castle side of a border wall belongs to the castle. |
| Degenerated intrusion (castle room cut into a flat) | The same rules apply; morphers (07+) may add transition dressing later. Cross-theme assets come from ordinary includes, so no rule changes. |

- **Optional pair overrides** (`ThmTheme.BorderOverrides[otherTheme]`): not proposed. The rules above never need a pair. If a specific pair looks bad, a later revision can add overrides without changing anything else.

## Realization with the catalog

`MapRealizerCatalog` replaces `MapRealizerPlaceholder`. It keeps the incremental rules of `UNDERTAKING_02.md` Part C (dirty chunks, sources redone, appended pieces, `MarkRealized`, keys interned at the root step) and keeps the same piece transforms where a panel frame is involved.

- **Theme per cell:** one pass caches the resolved theme path and merged defaults per leaf area (D4: "consumers that read a lot cache the resolved value per leaf"). Lookups by cell are owner → leaf → cached entry.
- **Faces** with a boundary and no opening: panel or half panels as in Theme borders, each side's panel looked up in that side's `Defaults.Panels` by the face's boundary type key, then by its kind. Pieces are scaled in local Y to the boundary thickness (or half of it), and carry materials (side A and side B, resolved).
- **Openings:** `Asset`, or the dominant default. Joined openings use the asset's `Parts`.
  - **Frame:** the outline is the rect shrunk by `Inset − Frame` on each side. The frame model is placed on the outline, scaled in depth to the boundary thickness, and in width or height only within its `Clear` range.
  - **Wall fill:** the band between the rect's edge and the outline is filled on each side with that side's half panel (looked up as for faces: boundary type key, then kind; each side's own theme), cut to the strip and carrying that side's face finish. So wallpaper on one side and tiles on the other continue through the rect. Consumers should map wall textures by world position, so cut strips don't stretch them.
  - Accepted limit: the fill is plain panel surface. A castle door that wants relief around it uses a frame reaching the rect's edges.
  - Notch fillers treat a rect edge covered by wall fill as a wall edge.
- **Entities:** key = type key (an asset), variant as in Selection. Reservations are skipped as now.
- **Notch fillers:** unchanged geometry (`NotchFillers`), with the filler asset from the dominant theme and resolved materials.
- **Seams:** found on the edges between faces whose resolved side look differs (see Theme borders); the source is `Faces` or `Cells`, so incremental redo stays correct.
- **Without a catalog** (a world built by hand with none, in data-layer tests only), realization is skipped. A missing asset or default never throws during generation: the realizer emits a key the consumer shows as an error box (`debug.missing`), and the map catalog check reports it.

## Validation

- **Catalog checks** (`ThemeCatalogValidation.Validate(catalog)`, public), with a new `EnIssueCode` range 500–599:
  - keys: empty, duplicate across files, or not lowercase dotted;
  - references to a missing asset, material, boundary type, theme, subtheme, zone or knob value;
  - an asset whose `Kind` doesn't match its fields (an entity without occupancy, a panel without `Fits`, a `From = Piece` slot index out of range);
  - an invalid box (the D10 rules);
  - weights and factors not positive, and degeneration ranges outside 0–1;
  - a default panel that doesn't fit the boundary type key or kind it is listed under, or a default opening asset that doesn't fit its opening kind;
  - an `Opening` asset without `Fits`, `Clear` or `Frame`, a `Clear` range with min above max or a non-positive value, or `Fits` on an `Entity`, `Filler` or `Seam` asset;
  - a theme without defaults for any role a builder may leave 0 (a warning);
  - an include matching nothing (a warning).

  Building a `ThmCatalog` runs these checks and throws when there are errors.
- **Map against catalog** (a new stage of `LevelMapValidation.Validate`, run when a catalog is given; the generator passes the world's snapshot):
  - every playable leaf resolves to a non-zero theme, and every resolved theme, subtheme and zone exists in the catalog (from MAP-NOTES);
  - every non-reservation entity type is an `Entity` asset with the same box and occupancy;
  - every piece key is an asset;
  - every opening `Asset` fits its opening's kind, each `Inset` margin is at least the asset's frame width on that side, and the clear size lies within its `Clear` range (errors); with `Asset` 0, the same checks against the resolved default asset give warnings;
  - every finish is a material.

## Config

`CnfStyle`:
- `Themes: CnfStyleTheme[]`, each with `Theme`, `Weight`, `Subtheme?` and `Knobs` (knob → value). An empty list means every theme in the catalog with equal weight.
- `CnfStyle.Validate()` checks only its shape. `LevelGenSession.Start` checks it against the catalog (unknown theme or knob → `ArgumentException`).

`LevelGenConfig.Execute(PropMain, catalog)` resolves the style: with `ManyThemes` off it picks one theme entry, and with it on it lists several, which 05's root builder assigns to graph style groups.

## Phases

Stop after each. Names are provisional.

- **T1. Data and JSON:**
  - the `Data/Theme` records and enums;
  - serializer methods (`SerializeAssets`/`DeserializeAssets`, `SerializeTheme`/`DeserializeTheme`) with the shared options and a `Vector3` converter;
  - `ThmCatalog.Create(assets, themes)` (indexes only).
  - Tests: round trip, unknown members rejected, enums by name, a version mismatch rejected, sorted indexes independent of JSON order.
- **T2. Catalog checks:** `ThemeCatalogValidation` and the 500–599 codes; `Create` throws on errors. Tests: one per code, plus a clean catalog.
- **T3. Selection:**
  - `ThmQuery`, `ThemeSelector` (candidates, weights, degeneration, box limit);
  - merged contexts and defaults;
  - `BorderBoundaryType`, `AddToMap`.
  - Tests: determinism, filters, preference math, exclusions turning soft, degeneration ranges of includes, ties sorted by key, empty results.
- **T4. Debug catalog and placeholder:**
  - `ThmDebugCatalog.Create()` (public, built in code), holding today's `debug.*` look as assets, materials and boundary types (its door and window frames equal their insets, so no wall fill appears);
  - the placeholder sets theme `debug` on `outside`;
  - the placeholder's entity types come from assets, and its tables from the catalog;
  - `LilOpening.Asset`, `MapBuildContext.Catalog`;
  - `LilWorld.Meta` with the catalog snapshot: its world-format section, and sharing in `WorldCopy`.
  - Tests: the placeholder output equals today's apart from keys; the map validates clean; the snapshot round-trips and gives identical bytes for the same seed and catalog; a resumed or loaded world keeps generating from its snapshot even when a different catalog is at hand; the snapshot holds the whole catalog, including themes the style doesn't use.
- **T5. Realizer:** `MapRealizerCatalog` (theme cache, panels and half panels, materials on pieces, openings and parts, wall fill around frames smaller than their rect, entities and variants, fillers); `LilPieceMaterials`; the placeholder realizer removed. Tests: hand-made maps with one theme and with two themes across a wall; a 2×2 doorway with a narrower door gets its frame plus wall fill on each side with the right finishes, and a 1×2 door whose frame equals its inset gets no fill; incremental equals full; variants are stable when realized in a different order.
- **T6. Borders and map checks:** seams; the catalog stage of map validation. Tests: hand-made border cases from the Theme borders table.
- **T7. Public API, sweep and docs:**
  - `LevelGenSession.Start(…, catalog)`, `LevelGenConfig.Execute(…, catalog)`, `CnfStyle`;
  - the seed sweep runs with the debug catalog;
  - `GENERATOR.md`, `MAP.md`, MAP-NOTES D7 and D10 revised (and the stale "07" references in D10 and `UNDERTAKING_02.md` corrected);
  - editor follow-up (separate repository, planned with the user): read the new keys, lights from `ThmLight`, and materials from the pieces.

## Done when

- `dotnet build` and `dotnet test` pass.
- The placeholder room is generated and realized through the debug catalog, validates clean against it (map and catalog stages), and the same seed gives the same world.
- A hand-made two-theme map realizes its borders by the rules above without any pair-specific data.

## Open questions

1. ~~**Panels.**~~ Decided 2026-12-12: option B, one two-sided panel when both sides resolve to the same panel asset, two half panels otherwise (see Theme borders, "Panel pieces"). Option A (always two half panels) was rejected because it doubles the wall pieces everywhere.

   ![Wall panels at theme borders: a home flat with two castle rooms, and three walls in section under options A and B](img/wall-panels.svg)
2. ~~**Openings.**~~ Decided 2026-12-13: one asset per opening, from the dominant theme. Casings per side were rejected because they would almost never match (a castle door and a home door are very different).
3. ~~**Boundary types.**~~ Decided 2026-12-13: global, in `assets.json` (decision 3); themes refer to them by key in their defaults. Per-theme definitions were rejected: duplicate entries for the same structure, key clashes between themes, thicknesses drifting between themes, and no real gain, since a new theme edits `assets.json` for its assets anyway.
4. ~~**The catalog and resume.**~~ Decided 2026-12-12: the world keeps its own copy of the whole catalog (decision 10; pruning to the used themes, decided first, was dropped on 2026-12-13).
5. ~~**Style.**~~ Decided 2026-12-13: typed knobs declared by each theme (decision 6); the config names knob values, checked at `Start`. Free context tags in the config were rejected: typos and unused tags fail silently, the meaning and strength of a tag would live in the config instead of with the assets, and the editor could offer no list of choices.
6. ~~**Graph.**~~ Decided 2026-12-13: the hook as proposed (decision 9): one theme path per style group, chosen at map time by 05's root builder; zones carry the listed graph hints; themes repeat when there are more groups than themes. Details in 05.
7. ~~**Multi-cell panels.**~~ Decided 2026-12-13: 1 × 1 panels only in 04; multi-cell panels stay planned for a later undertaking (see Non-goals). Deferring is cheap: the span is an added field with a 1 × 1 default, and only the realizer's panel step changes.
8. ~~**Light data.**~~ Decided 2026-12-13: in the catalog (`ThmAsset.Light`, engine-neutral units), so every engine lights a level the same way and the generator can reason about light and darkness. Leaving it to the consumer was rejected: the generator would be blind to light, engines could differ, and each consumer would keep its own table.

No questions are open at the moment. Designing `UNDERTAKING_05.md` may raise new ones.

## History

- 2026-12-12: first draft. Scope includes the realizer; an asset is an entity type (both confirmed by the user).
- 2026-12-12: question 4 decided: the world keeps a copy of the catalog in `LilWorld.Meta` (decision 10); later changes to the files don't affect an existing world. The copy holds only the used themes (style themes plus their direct borrows; borrowed themes counting as used was confirmed by the user) and the assets, materials and boundary types they use.
- 2026-12-12: question 1 decided: option B (one two-sided panel when the sides agree, two half panels otherwise); picture `img/wall-panels.svg`.
- 2026-12-13: question 2 decided: an opening between two themes is one asset from the dominant theme; no casing per side.
- 2026-12-13: question 3 decided: boundary types are global, in `assets.json`; themes only refer to them.
- 2026-12-13: question 5 decided: style is typed knobs declared by each theme; no free tags in the config.
- 2026-12-13: question 6 decided: graph hook confirmed as proposed (one theme path per style group at map time, zone graph hints as listed, themes repeat across groups when needed).
- 2026-12-13: question 7 decided: 1 × 1 panels in 04; multi-cell panels kept as planned later work (Non-goals).
- 2026-12-13: question 8 decided: light data lives in the catalog, in engine-neutral units; the consumer maps it and may add visual details. All open questions of the first draft decided.
- 2026-12-13: decision 10 changed: the world keeps the whole catalog, not only the used themes and their assets; `ThmCatalog.Prune` dropped. Decisions 9 and 10 put back in order.
- 2026-12-13: `ThmTheme.Borrow` dropped: objects of another theme are ordinary includes of the receiving theme with a degeneration range; bigger intrusions are left to morphers.
- 2026-12-13: `Fits` revised: panels fit boundary type keys as well as kinds (defaults `Panels.ByType` before `ByKind`, so a glass wall never gets a plaster panel); `Fits` dropped for fillers and seams; opening assets carry their `Inset`, which builders copy when they cut the opening (checked by the map validation).
- 2026-12-13: opening frames may be smaller than their rect: opening assets declare `Clear` and `Frame` instead of an inset to copy; builders place the clear area in the rect; the realizer fills the rest of the rect with each side's half panels. No map format change.
