# UNDERTAKING_04: Theme catalog and realization

The theme catalog is the generator's knowledge of the game's assets and of how themes use them. It is loaded from JSON: one file with every asset, one with what degeneration does to every theme, plus one file per theme. Builders ask it which assets fit a place: which TV goes in a living room, in which theme, subtheme and zone, at what degeneration. The realization pass uses it to turn geometry into asset keys, in place of the hardcoded `debug.*` keys of the placeholder realizer.

Design background: `MAP-NOTES.md` (D1, D4, D7, D8, D10). The builders that use the catalog for the `home` theme are `UNDERTAKING_05.md`. What 05 finds out will refine this document before any phase starts.

## Status

- **T1 to T7 done 2026-12-24:** the library is finished.
- **T8 done 2026-12-24:** the editor app works with the new library (Editor app (T8), Phases). With it, the undertaking is finished.
- Draft 2026-12-12.
- All open questions of the first draft decided 2026-12-13. The design may still change after `UNDERTAKING_05.md` is designed.
- Reviewed 2026-12-13: errors fixed in place; gaps added as proposed rules, six of them as open questions 9–14, all decided 2026-12-13.
- 2026-12-13: `UNDERTAKING_05.md` drafted. Its section "Feedback for UNDERTAKING_04" (F1–F14) proposes refinements to this document, to be decided one by one; nothing here has changed yet.
- 2026-12-14: stacking moved to `UNDERTAKING_03a.md`, to be built before 04. So 05's F6 (`ThmAsset.Surfaces` and `RestFaces`, the `AddToMap` copy, the catalog check) is required here, and T4's debug catalog must carry the debug table's surface, 03a's debug bookcase with its compartments, and its debug items (`debug.ent.book`, `debug.ent.vase`), and from 03a's S3 the book's cover surface.
- 2026-12-14: 03a's R1 (stair shapes) puts placeholder stairs or a ladder onto the roof and realizes them before 04. So 05's F5 (`Feature` assets fitting by kind, shape and box; the realizer placing stairs and ladders) is required here too, T4's debug catalog must carry `debug.feat.stairs.straight` and `debug.feat.ladder`, and T5 must realize the ladder's `Hole` opening (no asset).
- Reviewed 2026-12-22 against the code and 05: text made stale by the code of 2026-12-21 and 2026-12-22 (props and config in the world, `Restore`) and errors fixed in place; gaps added as proposed rules, six of them as open questions 15–20, all decided 2026-12-22. Text only.
- 2026-12-20: `StartDegeneration` added to `degeneration.json` (user's decision): the fade and the decay ramp start there instead of at 0 (Data model, Selection, T2 check). Text only.
- 2026-12-20: 05's F14 decided: the `g.poi.*` and marker conventions are in place (F11); lock families wait for 05's open question 5 (Non-goals). The lock marker's tag is `g.marker.lock`. All of 05's feedback is decided.
- 2026-12-20: 05's F12 decided: the `home.json` example follows 05 (`block`, `house`, `mansion` with `builder` and `graph`; the theme's `builder`; bathroom rank 2), and 05 is authoritative for it.
- 2026-12-20: 05's F11 decided (user's decision): every tag has an obligatory namespace (`t. c. f. m. w. g. o. s.`), one meaning per tag; areas carry `f.`, `m.`, `s.`; only `f.` and `m.` area tags weigh selection. Built in the map now (`TagNamespaces`, `AddArea`, `MapAreaTagInvalid`); examples here namespaced. The decided open questions and the History keep their bare tags as written.
- 2026-12-20: 05's F9 decided, widened: four margins per opening slot (`OpeningMargins`, from `OpeningTrims` and the threshold), the inset check as trim + frame, wall fill only inside the margins. Text only.
- 2026-12-20: 05's F8 decided: its boundary types are home content (05's P1); here, faces without `BlocksSight` are dressed by the dominant path on both sides, as railings were (Glossary, Dressing path).
- 2026-12-20: 05's F7 decided: opening dressing is built here (asset kind `Dressing`, `LilOpening.DressingFront` and `DressingBack`, realization, checks, two debug dressings). Text only.
- 2026-12-20: 05's F6 decided: `ThmAsset.Surfaces`, nullable `RestFaces` (the `t.tabletop` rule), and the inner box (`InnerMin`, `InnerMax`, missing so far); the `AddToMap` copy; T2's stacking checks and T4's debug stacking data. Text only.
- 2026-12-20: 05's F5 decided: feature `Fits` (kinds, shapes, box derived from `Stretch`), `Defaults.Features` (by shape, then kind), the base cell's dressing path, `debug.missing` when nothing fits, all three stair shapes in the debug catalog. Text only.
- 2026-12-20: 05's F4 decided: zone size hints are relative to the graph's smallest `RelSize`, as floats (decision 9, `ThmZoneGraph`, T2). Text only.
- 2026-12-20: 05's F3 decided: `ThmTheme.Builder` (required) and `ThmSubtheme.Builder` (optional) name a group's builder (decision 9); `Start` checks every name. Text only; the check comes with 05's P1, the use with P8.
- 2026-12-20: 05's F2 decided: `ThmSubtheme.Graph` (`ThmSubthemeGraph`, a node-count range) and the subtheme rule in decision 9. Text only; the picking is built in 05.
- 2026-12-20: 05's F1 decided: every builder reads the graph through `MapBuildContext.Graph` (decision 7). Text only; the code comes with 05's P1.
- Open question 21 (depth of opening frames) added 2026-12-22, decided 2026-12-23: lining and faces for doors, a frame of fixed depth with a reveal for windows. Details decided 2026-12-24: `Place`, `Depth` and `Components` (Data model). Text only.
- Open questions 22–24 (panel rims, hidden sides, relief panels) added 2026-12-23, from `UNDERTAKING_03b.md`'s feedback (B1–B3). All decided 2026-12-24 (Realization, Rims and Hidden sides; `Relief`). Text only.
- Stop after every phase.

## Goals

- **Theme data as plain records** in `Data.Theme` (prefix `Thm`), read from and written to JSON: `_assets.json` holds every asset, material and boundary type; one `<theme>.json` per theme.
- **Asset selection by tags.** Builders describe what they need: required tags, a size limit, and the context (theme path, style, degeneration). The catalog returns weighted candidates. No table per combination of theme, subtheme and zone.
- **Rules for borders between themes** that grow linearly with the number of themes, never with the number of theme pairs.
- **Realization driven by the catalog:** faces, openings and their dressing, solid surfaces, features, entities, notch fillers, visible rims and seams become asset keys, materials and variants, deterministically and incrementally (the rules of `UNDERTAKING_02.md` Part C, with dependencies widened to both sides of a face; see Realization).
- **Catalog checks:** the catalog validates itself, and map validation checks maps against a catalog.
- **A `debug` catalog built in code.** The placeholder builder runs on it, so the whole path is tested without files.

## Non-goals

- The real `home` theme content and its builders (05).
- Assets and themes other than `debug`. A `home` sketch appears only as an example.
- Features: 03a's R1 creates stairs and ladders, so `Feature` assets are part of 04 (F5); themes need not carry ramps or ropes yet, and builders don't pick feature assets themselves (the realizer uses the defaults).
- Multi-cell panels (planned for a later undertaking, not dropped): panels cover exactly one face (1 × 1) in 04. Later, a panel asset declares a span in cells (`Fits.Span`, default 1 × 1, so existing catalogs and maps stay valid), and the realizer fills runs of faces with the largest fitting panels: run detection across chunks, openings, corners and theme borders; a tiling rule with end and corner pieces; incremental redo of whole runs. A possible step before that: 1 × 1 panels that know their neighbours (run start, middle, end, corner), like joined windows.
- Morphers and degeneration effects (07+). 04 only reads degeneration, for selection and variants: the map-wide value from the config, overridable per area (see Glossary). The builder that creates an area sets its override at creation (see Map changes); how builders choose the value (from graph or zone hints, say) is 05's design.
- Lock families (`g.solves.<family>`, `g.lock.<family>`, `g.lock.multi`) and their catalog warning for a family supported on one side only: with 05's open question 5 (real POI assets), not here *(05's feedback F14, decided 2026-12-20)*.
- In the editor app, editing the style (`CnfStyle`) and opening catalog files. The debug catalog has one theme without subthemes and knobs, so there is nothing to choose yet; both wait for 05's real theme *(2026-12-24, user's decision)*. *(2026-12-26: the editor can choose among several catalogs since the day before; the style form waits beyond 05, see its Non-goals.)*

## Glossary

- **Asset:** one placeable thing: a 3D model and/or texture use, plus the data builders and realization need (tags, box, material slots, light). It is identified by its **asset key**, e.g. `home.tv.crt`. The generator never parses keys; the dotted form is only a naming convention. Keys may hold capitals for readability (`home.sideTable`), but upper and lower case make no difference *(2026-12-25)*: see Dictionaries.
- **Material:** a named surface look (`wallpaper.floral.green`, `tile.white.small`), with parameters that only the consumer reads. A map finish is a material (decision 2).
- **Theme / subtheme / zone:** as in `TODO.md` and D4. For example, `home` / `mansion` / `bathroom`. Areas store this path, and `LevelMapQueries.ResolveTheme` resolves it.
- **Style:** settings chosen in the config that change how a theme looks, given as values of the theme's **knobs**, e.g. `era = soviet`.
- **Tags** *(decided 2026-12-20, 05's feedback F11)*: lowercase strings on assets, materials, variants and areas, each with an obligatory **namespace**: one letter and a dot, then a lowercase dotted name (`f.kitchen`, `g.poi.start`). Every tag means exactly one thing; tags match by exact string, so `t.storage` (a storage piece) and `f.storage` (it belongs in a storage room) never meet. The letters are a closed set in the library (`TagNamespaces`); an unknown letter or a tag without one is an error:

  | Namespace | Meaning | Examples | Carried by |
  |---|---|---|---|
  | `t.` | type: what the thing is | `t.furniture`, `t.seat`, `t.tv`, `t.tabletop` | assets, materials |
  | `c.` | character: its style | `c.luxury`, `c.cheap`, `c.modern`, `c.soviet` | assets, materials, variants |
  | `f.` | function: where it belongs | `f.kitchen`, `f.bathroom` | assets, materials, **areas** |
  | `m.` | modifier: a variety of a room or unit | `m.salon`, `m.wine` | assets, materials, **areas** |
  | `w.` | wear: its condition | `w.clean`, `w.worn`, `w.broken` | assets, materials, variants |
  | `g.` | game conventions the generator or game reads | `g.poi.start`, `g.marker.lock`, `g.secret`, `g.oneway`, `g.sealed` | assets |
  | `o.` | origin: the theme it comes from | `o.home`, `o.hospital` | assets, materials |
  | `s.` | structural: what an area is for the builders | `s.storey`, `s.unit`, `s.outside` | **areas only** |

  Areas carry `f.`, `m.` and `s.` tags only; theme data carries any namespace but `s.`. Within that, the catalog treats every tag the same way; namespaces let code tell the sorts apart (structural tags never weigh selection, see Selection).
- **Context:** tag preferences coming from theme, subtheme, zone, style and the area. They scale the weights of candidate assets.
- **Degeneration** *(decided 2026-12-13)*: how far a place has drifted from normal, in config units: 0 = none, open-ended. `CnfGeneral.Degeneration` is drawn from the difficulty, about 10 per step ± 20, so up to about 220.
  - It is chosen with the map's other options and never changes during play: the game plays one map, then generates the next with a new seed and new options. So everything degeneration affects is decided at generation and baked into the map and its pieces; the game never selects again.
  - The map holds a map-wide value (`LilMap.Degeneration`), and any area may override it for its subtree with an absolute value (`LilMapArea.Degeneration`, null = inherit), e.g. a single pristine room in a completely degraded flat. The builder creating the area sets it then, and it never changes afterwards (see Map changes).
  - Each choice uses the degeneration of its scope area (see Selection, Scope area).
  - Its data: what it does to every theme is in `_degeneration.json` (`ThmDegeneration`); what it does to one theme is in that theme's includes (degeneration ranges).
- **Enclosure** *(decided 2026-12-13, question 10)*: how closed a space is, `EnEnclosure`:
  - `Open`: land that belongs to no structure (a street, a field, a forest);
  - `Attached`: the outdoor parts of a structure (a balcony, terrace, porch, garden or courtyard);
  - `Enclosed`: inside (a room, a corridor, a cave).

  Set on the theme (default `Enclosed`) and optionally on subthemes and zones, resolved theme → subtheme → zone, later winning. Free void ranks below `Open`. Enclosure decides surface roles (`Enclosed` is indoors), boundary roles and, first of all, the dominant path.
- **Surface role:** where a visible surface is, as seen from the side being realized: `WallInterior`, `WallExterior`, `Floor`, `Ceiling`, `Roof`, `Underside`, `Railing` and `Mass` (a solid cell's surface). Theme defaults are given per role. A side's role follows from the face and the side's cell:
  - a wall side is `WallInterior` when its cell is `Enclosed`, `WallExterior` when the cell is `Attached`, `Open` or free void;
  - a slab's top side is `Floor` when the cell above is owned (at any enclosure, such as a terrace), `Roof` when it is free void;
  - a slab's bottom side is `Ceiling` when the cell below is `Enclosed`, `Underside` when it is `Attached`, `Open` or free void;
  - a railing's sides are `Railing`; a solid cell's bare surface is `Mass`.

  Free void here also means a cell owned by a `Reserved` leaf that resolves to no theme (a light well seen through a window). `WallInterior`, `Floor` and `Ceiling` are the interior roles; `WallExterior`, `Roof` and `Underside` the exterior ones.
- **Boundary role:** what a face is for the building, as theme defaults name it (`EnBoundaryRole`): `InteriorWall`, `ExteriorWall`, `FloorSlab`, `RoofSlab`, `Railing`. The names are neither surface roles (`WallInterior`) nor boundary type keys (`wall.exterior`), so none can be mistaken for another *(renamed 2026-12-22; they were dotted strings like the type keys)*. It follows from the face's two sides:
  - a wall is `InteriorWall` when both sides are `Enclosed`, otherwise `ExteriorWall`;
  - a slab is `RoofSlab` when the cell below is `Enclosed` and the cell above isn't (a roof, a terrace over a room), otherwise `FloorSlab`;
  - a railing is `Railing`.
- **Panel:** the asset realizing a face's boundary. A **two-sided panel** covers the whole thickness, with one material per side. A **half panel** covers one side, from the grid plane to that surface; its model stands on the surface, and only it may have relief. Assets name their sides in model terms (local −Y and +Y); the realizer maps them to the face's sides A and B per axis (see Realization, Panel sides).
- **Component** *(decided 2026-12-24, question 21)*: a further piece of an opening besides its own model: a back face, a lining, a sill, a leaf. Not a **part**, which is a whole opening in a joined row.
- **Rim** *(decided 2026-12-24, question 22)*: a narrow edge of a wall or slab, as wide as it is thick. It shows at free ends, around holes, at roof edges and at steps in thickness. The visible rim around an opening is its **reveal**.
- **Dominant path** *(decided 2026-12-13, questions 9 and 10)*: of two theme paths meeting at a face, the one that comes first in this order:
  1. the higher enclosure (so a facade, a front door and a balcony's railing belong to the structure, not to the street);
  2. the theme with the higher `StructuralRank`, then the theme key that comes first in key order;
  3. within one theme, the higher subtheme `Rank`, then the subtheme key first in key order;
  4. with the same subtheme, the higher zone `Rank`, then the zone key first in key order.

  An unset level has rank 0 and sorts before any key. A side without a theme (free void) never dominates. A face's `Dominant` override, when set, names the dominant side instead (see Map changes). "Dominant theme" below means the theme of the dominant path.
- **Dressing path:** the path that realizes one visible side of a face: its panel, its default finish, its wall fill and its variant.
  - Interior roles: the side's own path. Each room dresses its own walls, floor and ceiling.
  - `WallExterior` and `Roof`: the face's dominant path.
  - `Underside`: the path of the cell above when that cell is owned, because the slab is that space's floor; otherwise the dominant path. This applies whatever the two enclosures are. Where the space above is more enclosed, it is the dominant path anyway; the rule matters where both sides are equally enclosed (a balcony over a neighbour's garden, a bridge over a forest path) and for an `Open` deck over an `Attached` space.
  - **See-through faces** *(decided 2026-12-20, 05's feedback F8)*: a face whose boundary type lacks `BlocksSight` (a railing, a mesh or glass wall) is dressed by the dominant path on both sides, so it is one object: always one two-sided piece, never two half panels, and the wall fill around an opening in it comes from that path on both sides too. Both sides of a see-through pane are seen at once, so a split look would show. The rule reads the flag, not the kind (rules read `EnBoundaryFlags`, never `EnBoundaryKind`); surface roles are unchanged.
  - With a `Dominant` override set, the side it names dresses every exterior side and see-through side of that face, undersides included.
- **Seam:** a trim piece where the look changes along a surface: a door-threshold strip on the floor, or a vertical trim where one wall run passes from one theme into another.

## Decisions (proposed, for review)

1. **An asset is an entity type** *(confirmed 2026-12-12)*. This revises D10, which planned one global table of semantic keys with a fixed box and themes mapping keys to assets.
   - Now the entity type key *is* the asset key. The type's box and occupancy come from the asset, and builders copy them into `LilMap.EntityTypes` with `AddEntityType`, exactly as they do now.
   - Reason: a mansion TV and a studio TV differ in size, and collision must use the real box.
   - Cost: re-theming a furnished room means placing its furniture again. Morphers rebuild in any case.
   - Exception: reservation types (`reserve.*`, kind `Reserve`) are not assets. Builders define them, as the placeholder does today, or take them from an asset's `Clearance` or `OpeningClearance` (see `ThmClearance` and `ThmOpeningClearance`). Realization never sees them.
   - The same asset may appear in any number of themes (`TODO.md`).
2. **A finish is a material.**
   - `LilFinish` keys are material keys from `ThmAssets.Materials`.
   - On a visible side, finish 0 still means "theme default". Realization resolves it from the side's theme path and surface role (see Defaults).
   - Builders that care write a real finish, such as bathroom tiles. Builders that don't leave 0.
3. **Global tables, theme files select** *(boundary types confirmed global 2026-12-13)*.
   - `_assets.json` holds everything the themes share: assets, materials and boundary types. Boundary types are structure (thickness, flags), not look, so they don't depend on the theme, just as entity types don't.
   - *(2027-01-01)* It may be split into several files, see Data model, `ThmAssets`.
   - Each theme file says which of them the theme uses, with what weight, and in which subthemes and zones.
   - `_degeneration.json` *(decided 2026-12-13)* holds what degeneration does to every theme: decay preferences, intrusions into all themes, the degeneration curve, and later 07's effects. What degeneration does to one theme stays in that theme's file (see Data model, `ThmDegeneration`).
   - In memory, `ThmCatalog` combines one `ThmAssets`, one `ThmDegeneration` and any number of `ThmTheme`s. It is not a file.
4. **Selection by tags and weights, not by combinations.**
   - A theme lists its assets through includes: explicit keys or tag queries, each with a weight and optional filters for subtheme, zone and degeneration. It lists its materials the same way (`ThmTheme.Materials`), so builders can pick a finish (a wallpaper for one bedroom) by selection as well.
   - Builders ask with required and excluded tags plus a size limit.
   - The context (theme → subtheme → zone → style → area tags) multiplies the weights of candidates whose tags it prefers or avoids. How the levels merge is in Selection.
   - Degeneration flattens the theme's preferences and adds its own decay preferences (`w.worn`, `w.broken`). It is fixed per map, and an area may override it for its subtree. Hard rules of a theme, subtheme or zone are its includes, not its context. A knob value's exclusions never soften, and includes with a degeneration range are exempt from them (open question 11).
   - Objects of another theme appear only through includes with a degeneration range:
     - the receiving theme's own, e.g. `{ "tags": ["o.hospital", "t.furniture"], "minDegeneration": 100, "weight": 0.2 }` in `home.json` for a hospital bed in a degenerated home;
     - or a degeneration include in `_degeneration.json` that applies to every theme (or to the themes it names), e.g. rubble anywhere from 150.
     - The rule: an intrusion that belongs to one theme (it names that theme's subthemes or zones, or is about that theme's character) goes in that theme's file; one that applies to every theme goes in `_degeneration.json`.
   - *Dropped 2026-12-13:* `ThmTheme.Borrow` (a theme pulling in another theme's assets above a degeneration). Assets are global, so it only duplicated includes; the lending theme's subtheme and zone filters had no meaning for the receiving theme's zones; and a list naming other themes grows toward data per pair of themes. Bigger intrusions (whole rooms) are left to morphers (07+).
   - Data grows linearly with themes and tags, and needs no per-role or per-combination tables.
5. **Theme borders: interior surfaces belong to their own side; structure, openings and exterior surfaces belong to the dominant path.** The dominant path ranks enclosure first, so a facade belongs to its building whatever lies outside. Every rule is either "own side" or "dominant path" (an underside: the space above), so each theme only provides assets for itself (see Theme borders). A builder may override the dominant side of a single face.
6. **Style is theme knobs** *(confirmed 2026-12-13)*.
   - A theme declares knobs (`era`, `wealth`, `cleanliness`). Each knob value contributes a context, for example `era = soviet` prefers `c.soviet` and avoids `c.modern`.
   - A knob value may also carry partial defaults (soviet wallpaper, soviet doors). Defaults are mostly what builders leave to the theme, so without them a knob would change the furniture but never the walls, floors or doors.
   - `CnfStyle` names the themes a level may use: one entry per theme, with a weight, the allowed subthemes (weighted) and the theme's knob values. `LevelGenConfig.Execute` fills it from the catalog (see Config).
   - Style is level-wide for now. A per-area override could later use the same prefix inheritance as the theme path.
7. **The consumer loads the catalog.**
   - JSON crosses the library boundary only as strings, as with `LevelGenSerializer`: same options, camelCase, unknown members rejected, enums by name.
   - The caller hands the built `ThmCatalog` to `LevelGenSession.Start(runKind, config, catalog, cancellationToken = default, props = null)`. `LevelGenConfig.Execute` takes it too, to fill `CnfStyle` *(decided 2026-12-13, open question 14)*.
   - Builders and the realizer reach it through `MapBuildContext.Catalog`. The context holds the map, its editor, the config, the stats, the random and the builder lookup today; the map generator adds the world's snapshot (decision 10) and the world's graph.
   - Every builder reads the graph (nodes, POIs, edges), not only 05's root builder (decision 9) *(decided 2026-12-20, 05's feedback F1)*. It comes as `MapBuildContext.Graph`, a read-only index built once per map generator: nodes by id, and the edges of each node, all returned sorted by id. It is never null but may be empty (hand-made or editor maps, areas without `GraphNodeIds`); a builder must then work without nodes. It is built in 05's P1, where it is first used.
   - This is a breaking public API change, accepted only together with this design.
   - The catalog is immutable after it is built, so one instance can serve any number of sessions and threads.
8. **The map stays self-contained** (as D10).
   - Builders copy what they use into the map tables: boundary types, materials as finishes, and assets as entity types.
   - Pieces carry asset keys, plus resolved material ids where the asset takes them from the piece.
   - The map's validator and serializer, and the editor app's piece drawing, still work from the map alone. The catalog checks and realization read the world's snapshot.
9. **The hook for the graph** *(confirmed 2026-12-13; the details are built in 05, the data is reserved here)*.
   - The graph already splits nodes into style groups (`LilNode.Style.Group`, `ProcNodeStyle`; `PropMain.ManyThemes` gives two or more groups).
   - Each group gets one theme path (theme plus subtheme), picked with `CnfStyle` weights and the build's seeded random, at the start of the map phase (05's root builder). One path per group, not per node: so each theme forms one recognisable part of the level, a building or several; mixing inside a group stays a degeneration effect (includes with degeneration ranges, morphers).
   - Groups often fall into several parts that don't hang together *(corrected 2026-12-27 from 05's review; it isn't a rare last resort)*. All parts take the group's path and share one building, without a way between them inside it: the player gets from one to the other through another building.
   - A node without a group (`LilStyle.Group` null, possible in hand-made graphs) is treated as a member of one extra group that holds all such nodes.
   - The subtheme is picked from the entry's `Subthemes` at the same time, since whether a group suits a mansion or a block depends on its size in the graph *(rule decided 2026-12-20, 05's feedback F2)*:
     - a group's size is its node count, island nodes included; an empty graph counts as one node;
     - the candidates are the subthemes `CnfStyle` allows (the entry's `Subthemes`, or all of the theme's); those whose `ThmSubthemeGraph` range holds the size stay, and one is drawn by weight (overlapping ranges are fine);
     - when none fits, the subtheme whose range is nearest to the size is taken (higher weight, then key order, breaks ties), and the fallback is counted in `LilStats.GraphFallbacks`. Generation never fails here;
     - *(added 2026-12-27, from 05's review)* a second check compares sizes: a subtheme is drawn only if the group fits into its largest building; when none passes, the one with the largest buildings is taken (05, The home theme, Subthemes).
   - The group's area is built by the builder its path names *(decided 2026-12-20, 05's feedback F3)*: `ThmSubtheme.Builder`, or `ThmTheme.Builder` when the subtheme names none. Only this one builder per path comes from data: the root above it is theme-neutral, and every builder below it is chosen by its parent in code. Any registered builder may be named; one that can't hold its group fails the run with `BuildFailed`, as a standalone start too low for the graph does (no capability flag for now).
   - When there are at least as many groups as listed themes, every listed theme gets a group first, and the remaining groups are picked by weight. So a generated config never lists a theme the level doesn't use.
   - When `CnfStyle` lists fewer themes than there are groups, themes repeat across groups (possibly with different subthemes); groups are never merged.
   - Edges between groups are theme borders, so the Theme borders rules apply there (a door between groups is the dominant path's door).
   - Inside a group, a node isn't a room but a stage of the playthrough, which may cover part of a flat or half a building *(changed 2026-12-27, from 05's review)*. So rooms come from the building's program, and the zones' graph hints (`ThmZoneGraph`) say only which room of a node suits a POI (`PoiKinds`) and which rooms suit a secret (`Secret`). They are preferences, never filters. The size range, `Hub` and `DeadEnd`, which matched nodes with zones, go in 05's P1.
   - If a later graph phase becomes theme-aware (06), the group-to-theme choice can move into a graph processor without any change to the catalog data.
10. **The world keeps its own copy of the catalog** *(decided 2026-12-12)*.
   - `LilWorld.Meta` (`LilWorldMeta`) gains `Catalog` (`ThmCatalog?`): the catalog the run started with, beside `Props` and `Config`, which are there already *(confirmed 2026-12-22, question 15)*.
   - `Start` copies the whole given catalog into the new world: every theme, asset, material and boundary type, not only those the run uses *(changed 2026-12-13; pruning to the used themes was dropped)*. Every later step, `Resume`, and a world continued with `Restore` use only that copy. Changing the JSON files afterwards never changes an existing world's generation.
   - So a later extension of a saved world may use any theme the catalog had when the world was started, not only the themes of its style.
   - The editor app gets the catalog from the world it shows (materials, lights, validation), so it needs no separate catalog for a loaded world.
   - Serialized in the world binary format's `Meta` section, after the properties and the config, as the catalog's canonical JSON: the assets, the degeneration data and each theme, in key order, on one line like the other two (indented JSON would use the system's line endings). So the same seed and the same catalog still give the same bytes.
   - Loading builds the snapshot's indexes without running the catalog checks: malformed data fails with `InvalidDataException` like any corrupt section, but a catalog that only fails a check (perhaps one added to the library later) still loads, as MAP-NOTES requires ("loading is hardened, not validated"). `ThemeCatalogValidation` checks it separately.
   - The world holds its config too (`LilWorld.Meta.Config`), so a loaded world needs nothing from the caller: `LevelGenSession.Restore(world)` takes the config and the catalog from it.
   - `Restore` is stricter than loading *(decided 2026-12-22, question 19)*. `WorldRestoreCheck`, which `CanRestore` shares, also refuses, with the reason:
     - a world without a catalog, or whose catalog has errors (warnings don't refuse it);
     - a config whose `Style` doesn't match the catalog (the checks `Start` makes);
     - a catalog without the entries the root builder can't do without *(decided 2026-12-24)*, also only until the map phase is over (see Config);
     - an unknown builder name in the catalog, from 05's P1 on (see Config; *changed 2026-12-26: only when the root builder is 05's `level`, from P8 on*), but only until the map phase is over: no builder runs after it, and the check of pending areas stops there too. The other rules hold in every phase, since the final map validation reads the catalog.
   - The world's own config may have been edited before `Restore`, its style included. Pieces realized earlier keep their look until something redoes them; the snapshot's keys are all interned at the root step, so no table changes.
   - The catalog is immutable, so `WorldCopy` and `LevelGenSession.World()` share the instance instead of copying it.
   - Cost (accepted): every saved world carries the whole catalog.

## Data model

Namespace and directory `LostInLimbo.LevelGen.Data.Theme`: `ThmCatalog` itself, and below it `Assets` (`ThmAssets` and its parts), `Themes` (`ThmTheme` and its parts, `ThmContext` included), `Degeneration` (`ThmDegeneration`, `ThmDegenerationInclude`) and `En` (enums). All types but `ThmCatalog` are sealed records with read-only collections, built once.

- **Immutable:** `ThmCatalog.Create` copies every collection it is given, so a caller changing its own lists later never reaches a catalog that sessions and worlds share. `CnfStyle`'s collections are read-only and copied on creation for the same reason: `WorldCopy` shares the config *(proposed 2026-12-22)*.
- **Nulls** *(decided 2026-12-24, T1)*: lists and dictionaries are never null, empty means none. Optional nested objects (`Context`, `Defaults`, `Fits`, `Light`, `Graph`, …) are null when absent. `Create` and the serializer reject a null anywhere else, naming its place (`Assets[home.tv].Tags`).
- **Required fields** *(decided 2026-12-24, T1)*: `Clear`, `Frame`, `Depth` and `Box` are nullable, so T2's checks can tell a missing value from 0. `EnThmAssetKind` has `None` = 0 for an asset without `Kind`.
- **Dictionaries** are keyed by string key in JSON (an object per map), or by enum name where the key is a kind, shape or role. Generation never reads dictionary order: `ThmCatalog` builds sorted indexes when it is created.
  - **Key order and spelling** *(2026-12-25)*: keys are compared by their lower-case forms, everywhere: in the catalog's tables, in references between entries, in the style of a config, in a map's tables of boundary types, finishes and entity types, and where a key seeds a draw. So the way a key is written never changes a level. Two keys of one table that differ only in case are refused, also when a saved world is read. The spelling of the entry itself is kept; the catalog gives it to every reference to that entry too, and builders and the realizer write it into the map. Tags, material slots, `Params` and builder names are no keys: they match exactly.
- **Duplicate keys** in one JSON object are rejected: the shared serializer options get `AllowDuplicateProperties = false`. Without it, System.Text.Json silently keeps the last of two equal keys, so an asset pasted twice in `_assets.json` would lose one copy unnoticed. Config and properties files share the options, so they reject duplicates too. Two themes with the same `Key` can't be indexed, so they are an error of the catalog checks: `Validate` reports it, `Create` throws.
- **What is written** *(decided 2026-12-24, T1)*: catalog JSON leaves out nulls and empty collections, and writes every other value even when it is the default, so changing a default later never changes a saved catalog. Config JSON is unchanged. An undefined enum value can't be written, not even as a dictionary key.
- **Vectors** are written as arrays, `[x, y, z]` or `[x, y]` (`Anchor`), through converters in the serializer: `System.Numerics` vectors have fields, not properties. Another count or a number that isn't finite is rejected.
- **Colours** are `"#RRGGBB"` strings (checked in T2).
- **Versioning:** `CatalogVersion` exists, but it stays 1 until Early Access (AGENTS.md).

### `ThmAssets` (`_assets.json`)

**Several files** *(2027-01-01, user's decision)*: beside `_assets.json`, which every catalog has, there may be any number of files `_assets-<name>.json`. All have the format below, every field may be left out, and the result is as if they were one file. So the tables are joined, and a key in two files is an error that names both, as a repeated key in one file is; `Id`, `Description` and `Meta` may be in one file only. `CatalogVersion` may be in each. References may go into other files. `AssetsParts` (`Api/Theme/`) has the rules, so that everybody who reads files follows the same ones: `IsPart` tells the files by name, `Join` puts them together. A saved world holds the joined catalog and knows nothing of files.

| Field | Type | Meaning |
|---|---|---|
| `CatalogVersion` | int | format version, must match the library's |
| `Id` | string | *(2026-12-25)* name of the whole catalog, written like a key, e.g. `placeholder`. Required. A saved world keeps it with the catalog, so a consumer with several catalogs knows which one a level was made from (the editor picks what draws it by that). Generation never reads it |
| `Description` | string? | *(2026-12-25)* what holds for all assets and materials, for whoever makes them: style and level of detail; numbers are in `Meta`. Missing or empty is allowed. Generation never reads it |
| `Meta` | `ThmCatalogMeta?` | *(2026-12-28, user's decision)* technical facts for whoever makes and checks the models; more will follow. See `ThmCatalogMeta` below. Generation never reads it |
| `BoundaryTypes` | key → `ThmBoundaryType` | structure only; mirrors `LilBoundaryTypeSpec` (`Kind`, `Flags`, `Thickness`) |
| `ColorSets` | key → `ThmColor[]` | *(2027-01-01)* colors of which each room or thing gets one; materials name them, see `ThmColor` below. Optional |
| `TextureSets` | key → `ThmTextureSet` | *(2027-01-02)* pictures in one image, such as labels, of which each room or thing gets one; materials name them, see `ThmTextureSet` below. Optional |
| `WearSets` | key → `ThmWearSet` | *(2027-01-02)* ways in which surfaces wear out; materials name them, see `ThmWearSet` below. Optional; generation never reads them |
| `Materials` | key → `ThmMaterial` | surface looks; finish keys in maps |
| `Assets` | key → `ThmAsset` | everything placeable |

`ThmMaterial`:

| Field | Type | Meaning |
|---|---|---|
| `Description` | string? | *(2026-12-25)* for whoever makes the material; may name references (links or paths). Missing or empty is allowed. Generation never reads it |
| `Tags` | string[] | e.g. `t.wallpaper`, `c.floral`, `c.cheap` |
| `Params` | string → string | opaque to the generator (shader, texture, tint, tiling); the consumer interprets it. Only `color` is read *(2027-01-01)*: `#rrggbb`, or without a `#` the key of a color set; and `textureSet` *(2027-01-02)*: the key of a texture set. `wear` *(2027-01-02)*, the key of a wear set, is only checked |

`ThmColor` *(2027-01-01, user's decision)*: an entry of a color set, such as `"colorSets": { "bathmat": [ { "color": "#9DB9CC", "weight": 3 }, … ] }`.

| Field | Type | Meaning |
|---|---|---|
| `Color` | string | `#rrggbb` |
| `Weight` | double | default 1, above 0; only the ratios within a set count |

- **Use a set when only the color differs.** Variants are for looks that differ in their materials; with them, each color would need a material and an entry in every asset.
- **Who shares a color** is the asset's `VariantScope`, as for looks: `Area` gives everything in a room the same color of a set, also things of different assets; `Piece` lets each thing draw its own.
- **Not for walls, floors, fillers and seams**: their pieces are large surfaces, and a wall panel has sides in two rooms. The checks refuse it.
- Style and degeneration don't change the weights.

`ThmTextureSet` *(2027-01-02, user's decision)*: pictures in one image, of which a level shows one on each thing, such as `"textureSets": { "label.soap": { "image": [1024, 1024], "size": [0.046, 0.0604], "textures": [ { "rect": [776, 354, 240, 315], "weight": 2, "description": "…" }, … ] } }`.

| Field | Type | Meaning |
|---|---|---|
| `Image` | `ThmPixelSize` | width and height of the image in pixels; which image it is says the material in parameters of its own, which the library doesn't read |
| `Size` | `Vector2` | width and height of a picture on the thing, in meters |
| `Textures` | `ThmTexture[]` | the pictures: `Rect` (left, top, width, height in pixels, from the upper left corner), `Weight` (1 when it is missing) and a `Description` |

- **Who shares a picture** and where a set may not be used: as for colors. A piece draws color and picture independently.
- **On the model** the picture begins at 0, 0 of the texture coordinates with its lower left corner; coordinates are in meters.

`ThmWearSet` *(2027-01-02, user's decision)*: how a surface looks when it is worn, for consumers that draw it, such as `"wearSets": { "soap": { "description": "…", "textureSize": 512, "repeat": 0.25, "loss": { "start": 0.05, "share": 0.42, "depth": 0.0001, "color": "#998E75", "ownColor": 0.68 }, "deposit": { … }, "age": { … } } }`. The images belong to the consumer and have the name of the set.

| Field | Type | Meaning |
|---|---|---|
| `Description` | string? | what the images show |
| `TextureSize` | int | pixels along each side of the images; above 0 |
| `Repeat` | float | meters they cover before they repeat; above 0 |
| `Loss` | `ThmWearLoss` | what is lost; required. `Start` (how worn it has to be, 0 to below 1), `Share` (of the surface in the end), `Depth` (meters, below 0 it stands out), `Color` (average of what is beneath) and `OwnColor` (how much of that is the color of the surface itself) |
| `Deposit` | `ThmWearDeposit?` | what settles on it: `Start`, `Share`, `Softness` (of its edges, above 0), `Opacity`, `Color`, `Roughness` |
| `Age` | `ThmWearAge?` | how the surface itself changes: `Color` (it is multiplied by that), `Roughness` (added) |
| `CorruptionFollowsImage` | bool | whether corruption follows the texture coordinates of models, as wear does |

`ThmCatalogMeta` and `ThmAssetMeta` *(2026-12-28, user's decision)*: fields that only the making of models needs, apart from those that generation uses. All are optional, `Meta` itself too, and numbers are above 0. The asset tool of the editor only warns about them.

| Field | Where | Meaning |
|---|---|---|
| `TriangleBudget` | catalog: tag → int | most triangles a model should have, by tag of its asset, e.g. `"t.lamp": 300`. Tags match exactly, namespace included; of several that match, the highest number counts. No match = no budget |
| `Triangles` | asset: int? | the same for this asset only, up or down; comes before the tags |
| `TextureRes` | catalog: int? | resolution of textures in pixels per meter of surface, along each side, so one number suits assets of any size |
| `TextureSize` | asset: `ThmPixelSize?` | size of its color images in pixels, `[width, height]`, or one number for a square *(2027-01-02, user's decision; before, one number for the longest side)*. For all slots and variants, except images of texture sets, which have a size of their own. Then `TextureRes` doesn't count for it. Not pixels per meter too, because that number is only known when the model is finished |

When assets share a model, each gets its numbers by these rules, and the highest counts for the model; of sizes, the one with the most pixels. A `TextureSize` of any of them comes before `TextureRes`.

`ThmAsset`:

| Field | Type | Meaning |
|---|---|---|
| `Kind` | `EnThmAssetKind` | `Entity`, `Panel`, `HalfPanel`, `Opening`, `Filler`, `Seam`, `Feature`, `Dressing` (*(decided 2026-12-20, 05's feedback F7)*: look-only things that belong to an opening, such as curtains, blinds, shutters and number plates; see Realization), `OpeningPart` (*(decided 2026-12-24, question 21)*: a piece an `Opening` asset is made of besides its own model; see `Components`), `EntityPart` (*(2026-12-31)*: a part of an entity that the game may move; see `MovingParts`) |
| `Description` | string? | *(2026-12-25)* for whoever makes the model; may name references (links or paths). Missing or empty is allowed. Generation never reads it |
| `TopDown` | string? | *(2026-12-27)* how it looks from above, for drawn plans: rectangles and ellipses in meters (format in the README, Pictures). Null: a plain box. Generation never reads it |
| `Tags` | string[] | namespaced (Glossary, Tags): what it is (`t.`), its character (`c.`), where it belongs (`f.`, `m.`), its condition (`w.`), game conventions (`g.`), its theme (`o.`); never `s.` |
| `Box` | LilLocalBox? | local box (`Min`, `Max`; both required in JSON; *one field since 2026-12-27*) in metres, D8 frame (Z up, +Y forward), relative to the pivot. Required for `Entity`, where it becomes the entity type box, and for `Feature`, whose fit reads it (see `Fits`); optional for other kinds (previews and error boxes). Always the model's size at scale 1. Selection reads it for `Entity` only |
| `Occupancy` | `EnOccupancy` | `Entity` only; copied into the entity type (D10) |
| `InnerBox` | LilLocalBox? | `Entity` only *(decided 2026-12-20, 05's feedback F6)*: the inner box, same frame as the box and within it: how far the drawn box may clip into walls and slabs (03a's C1, e.g. a carpet's edges). Null = the box itself, so nothing clips. Copied into the entity type |
| `MapCollisions` | LilMapCollision[] | `Entity` only *(2026-12-27)*: the boxes (`Min`, `Max`, `Clear`) it collides by while a map is generated and checked, at most 1 m past the asset's own on each side. Empty = the box itself; otherwise only the list counts, so it names the body too. `Clear` (default false) = space to keep clear, e.g. room to open a lid or for a person: two clear boxes may overlap. Not the collision of the asset itself: a game must not use it |
| `Surfaces` | `ThmSurface[]` | `Entity` only, `Body` occupancy only *(decided 2026-12-20, 05's feedback F6)*: where carried entities may stand, each `Min`, `Max` and `Face` (one face, default `Bottom`), mirroring `LilEntitySurface` (03a): flat along the face's axis = open above (a table top), deeper = a compartment (a shelf). Empty = nothing stands on it. Copied as they are, except for `AllowPoi` *(2027-01-02)*: false keeps points of interest off a surface where `PoiPlacer` would put them otherwise. It is read from the catalog only and never permits more than that |
| `RestFaces` | `EnRestFaces?` | `Entity` only *(decided 2026-12-20, 05's feedback F6)*: faces it may rest on when carried (flags, by name: `"Bottom, XMinus"`). Null = not set: `Bottom` when the asset is tagged `t.tabletop`, otherwise `None` (carrying is opt-in, decided 2026-12-14), so a wardrobe never ends up on a table. Nullable so that unset and an explicit `None` differ |
| `Mount` | `EnThmMount` | `Entity` only: its natural mount, `None` (default), `Floor`, `Wall` or `Ceiling` (the map's `EnMount` names one of four wall directions, which an asset can't know), a hint for builders that isn't enforced (degeneration mounts anything anywhere, D10) |
| `Clearance` | `ThmClearance[]` | `Entity` only *(decided 2026-12-13, open question 13)*: space the item needs kept clear (a wardrobe's front, the sides of a bed), as local boxes. Empty = none. A builder places each as a `Reserve` entity bound to the item (D11, D12); see below |
| `OpeningClearance` | `ThmOpeningClearance?` | `Opening` only *(decided 2026-12-13, open question 13)*: how deep the space in front of and behind the opening is kept clear (a door's swing, room to step through, the space before a window). Missing = none. A builder places it as `Reserve` entities bound to the opening; see below |
| `Fits` | `ThmFits?` | `Panel`/`HalfPanel`: the boundary type keys it covers (`wall.glass`) and/or boundary kinds as a catch-all (`Wall`); one face each in 04, a span comes later (see Non-goals). `Opening`: opening kinds, each with the boundary kinds it may sit in (a wall `Window` in `Wall`, a skylight `Window` in `Slab`); it fits any rect large enough for its clear area plus frame (see `Clear` and `Frame`). `Feature` *(decided 2026-12-20, 05's feedback F5)*: feature kinds (`EnFeatureKind[]`) and stair shapes (`EnFeatureShape[]`), each empty = any; the box fit is derived, not declared: along a local axis the asset doesn't `Stretch`, its box must match the drawn size within a small tolerance (a fixed 2 × 2 spiral fits only 2 × 2). `Dressing` *(decided 2026-12-20, 05's feedback F7)*: the opening kinds it dresses. Not used by `Entity`, `Filler` and `Seam`: entities fit through their box and collision, any filler fits any notch (it is stretched), and seams are chosen by the theme's `Defaults.Seams` slots |
| `Clear` | `ThmClear?` (`Width`, `Height`) | `Opening` only, required: the clear (passable) width and height in metres. One fixed size per asset, never a range *(decided 2026-12-22, question 16)*: a frame, arch or door leaf looks right only at the size it was modelled for. Another size is another asset |
| `Frame` | `LilInset?` | `Opening` only, required: the frame's width in metres on each side, measured outward from the clear area. Clear area plus frame is the frame's outline, which the model covers; the pivot is the outline's min corner, in the panel frame as for faces. The rest of the opening's rect is wall, filled by the realizer (see Realization). A door usually has no frame at the bottom (`MinV` 0): its clear area starts on the threshold (see Map changes). The threshold only fills the wall itself, so where the frame stands out of the wall, the sides of such a model reach below the outline and the pivot, down to the floor: 1.5 cm between equal floors. A higher threshold or floor then just cuts into them, which can't be seen. `Frame` doesn't count that part *(decided 2026-12-25)* |
| `FrameProtrusion` | number | `Opening` only: how far the frame stands out of the wall on each side, in metres (0 ≤ x < 0.5, default 0). Builders copy it into `LilOpening.FrameProtrusion`, from which `DrawnFit` keeps things beside the opening clear of the frame |
| `Parts` | `ThmOpeningParts?` | `Opening` and `Dressing` only (a dressing's parts follow the opening's, so a curtain spans a joined row): keys of the left, middle and right parts of a joined (wide) opening (D12); missing = the asset can't be joined. Each part is an `Opening` asset of the same kind with its own `Frame` (the inner sides of a part carry a mullion, not a full frame) |
| `Place` | `EnOpeningPlace` | `Opening` only *(2026-12-24, question 21)*: where in the wall's depth the asset's own model stands: `Middle` (default, a usual window frame), `Front` (a door's front face, a shop window flush with the facade) or `Back` (a window with a deep outer reveal). Never `Through`, since the own model isn't scaled in depth; see `ThmOpeningComponent` |
| `Depth` | number? | `Opening` and `OpeningPart` *(decided 2026-12-24, question 21)*: the model's fixed depth in metres (> 0), the part that sticks out of the wall included. Required, except for a part used as `Through`, which takes the wall's thickness. Decides which walls the opening fits (Selection, Candidates) |
| `Components` | `ThmOpeningComponent[]` | `Opening` only *(2026-12-24, question 21)*: the further pieces the opening is made of: a back face, a lining, one or more leaves; later also things like a portcullis or elevator doors. Empty = the asset's own model is all there is. Not to be confused with `Parts`, which are whole openings joined in a row |
| `Mirror` | string? | `Opening` and `Dressing` only: key of its mirrored twin (hinges on the other side), used for an opening with `Mirrored` set; missing = the asset looks the same mirrored. Pieces can't mirror by negative scale (scale is always > 0) |
| `Holds` | `ThmHold[]` | `Entity` only *(2027-01-01)*: places at which it holds another entity, such as the bar of a paper holder, a hook or a rail. Each has the place of the held one's pivot in this asset's frame (`Position`) and the tag of what may be there (`Takes`); the held one is turned like its holder. Needs no `Body`, so flat things on walls can hold. The positions are copied into the entity type. Unlike a moving part, what is held is an entity of its own, which may be missing or be taken away |
| `MovingParts` | `ThmMovingPart[]` | `Entity` only *(2026-12-31)*: parts that the game may move, such as the sliding door of a shower, drawers and cabinet doors. Each names an `EntityPart` asset (`Asset`), its pivot while closed (`Position`), and how it opens: `Slide` (a vector), `Axis` with `OpenAngle`, or both. Whoever draws the entity draws them, with the entity's look. They are no pieces of the map, and generation never reads them, so levels are the same with and without |
| `VersionOf`, `NeedsWalls` | `string?`, `EnThmSides` | `Entity` only *(2026-12-31)*: this asset is a version of another one, its base, for places with walls at these sides (`XMinus`, `XPlus`, `YMinus` = back, `YPlus` = front, in the asset's own frame). There it may be open or be fixed to the wall; the base needs no wall and fits anywhere. A version has the same box and tags as its base, so it can take its place; its `MapCollisions` may leave more free, e.g. at the walls, but never less *(2027-01-02)*. It is a stand-in, like a mirrored twin: never drawn on its own. Whoever places the base takes the version for the walls that it touches (`WallContact`, `WallVersions`): the one that needs most of them, none that isn't there |
| `Threshold` | string? | `Opening` only *(decided 2026-12-24, after T6)*: key of the `Seam` asset that fills the gap under its frame when that has no lower edge; missing = the theme's default (`Seams.Threshold`), and `none` = no threshold even when the theme has one *(2026-12-30)*. So a front door brings its stone step along, and a builder changes a threshold by choosing another door. In a joined row or a mirrored opening, that of the opening's own asset counts, not of the part or twin drawn |
| `Relief` | number | `HalfPanel` only *(decided 2026-12-24, question 24)*: how far the model stands out of the wall's surface, in metres (≥ 0, default 0 = flat). Keep it shallow, about 0.02: things on the wall are placed against its surface, not against the relief |
| `Stretch` | `EnThmAxes` | local axes the realizer may scale (two-sided panels: Y to the thickness; half panels: none, or X and Z for a fill panel; fillers: all; features: the axes they adapt to, which also decides which boxes they fit; dressing: X and/or Z, scaled to the opening's clear width and height; an `OpeningPart` used as `Through`: Y only). Not used by `Opening`, whose size is fixed (see `Clear` and `Depth`) |
| `Anchor` | Vector2? | `Dressing` only *(decided 2026-12-20, 05's feedback F7)*: where the pivot sits in the clear area, as fractions of its width and height (null = 0.5, 0.5); ignored along stretched axes. A number plate uses (0.5, 1) with its box above the pivot, so it sits over any door |
| `MaterialSlots` | `ThmMaterialSlot[]` | one per material slot of the model, see below |
| `Variants` | `ThmVariant[]` | look-only alternatives (material sets); empty = the base look only |
| `VariantScope` | `EnVariantScope` | which pieces share a drawn look: `Area` (default; one look per room, or per building for exterior sides) or `Piece` (each piece its own: books, bottles, plates); see Selection, Variants |
| `Light` | `ThmLight?` | light the consumer adds (lamps); replaces the editor's hardcoded light constants |
| `Model` | string? | logical model id (e.g. `props/home/tv_crt`), which each consumer maps to its own engine's asset (D7); not an engine path. Null = a logical asset the consumer handles by key (spawn marker) |
| `Meta` | `ThmAssetMeta?` | *(2026-12-28)* technical facts about its model that differ from the catalog's; see `ThmAssetMeta` below. Generation never reads it |

- Exact types *(proposed 2026-12-22)*; unset lists are empty:
  - `ThmFits`: `BoundaryTypes` (string[]) and `BoundaryKinds` (`EnBoundaryKind[]`) for panels; `Openings` (`EnOpeningKind` → `EnBoundaryKind[]`) for openings; `FeatureKinds` (`EnFeatureKind[]`) and `Shapes` (`EnFeatureShape[]`) for features; `Dresses` (`EnOpeningKind[]`) for dressing. A field of another asset kind is an error;
  - `ThmOpeningParts`: `Left`, `Middle`, `Right` (asset keys, all required). Left is the model's −X end;
  - `ThmOpeningComponent` *(decided 2026-12-24, question 21)*, one general form, so that openings other than doors and windows need no fields of their own:
    - `Asset`: key of an `OpeningPart` asset. Such an asset has no `Clear`, `Frame` or `Fits`, is never a candidate in selection, and may be shared by several openings;
    - `Place` (`EnOpeningPlace`): `Front` and `Back` stand on that surface of the wall, facing away from it; `Middle` is centred in the wall; `Through` reaches from surface to surface and is the only one scaled in depth (a lining);
    - Pivot in depth *(2026-12-24, T5)*: for `Middle` and `Through`, local Y = 0 is the middle of the wall. For `Front` and `Back` it is the wall's surface: the model starts `FrameProtrusion` in front of it and reaches back by its `Depth`. What stands at the `Back` is turned round, an asset's own model too, and a component's `Anchor` counts as seen from its own front there. `Frame`, `Parts` and `Closes` always count as seen from the opening's front;
    - `Closes` (`EnOpeningEdges`: flags `None`, `MinU`, `MaxU`, `MinV`, `MaxV` of the outline, default `None`): the sides of the hole a `Through` component covers, so no reveal is drawn there. A door's lining closes left, right and top;
    - `Anchor` (Vector2?, null = the outline's min corner, as for the asset's own model): where in the clear area the pivot sits, as fractions of its width and height. A leaf's pivot is its hinge, e.g. (0, 0) or (1, 0), so rotating the piece swings it;
    - `Moves` (bool, default false): the game may move it. The realizer always places it closed, and it never hides anything behind it. Whether it slides or lifts is the game's business; how it turns is said by `Hinge`;
    - `Hinge` (`ThmHinge?`, default null) *(2026-12-29)*: how a part turns. Needs `Moves` and an `Anchor`, not for `Through`. Without it nothing is said about the way a part moves, and the pivot is at the anchor:
      - `Offset` (Vector3, default 0): from the anchor to the hinge, meters, in the part's own axes. The part's pivot lies there, so the game still only rotates the piece about its own origin. An offset needs a `Box`, because a size derived from the clear area would no longer fit;
      - `Axis` (`EnDimension`, default `Z`): the axis through the pivot, in the part's own axes. Z swings, X tilts;
      - `OpenAngle` (number, −180 to 180, not 0): degrees from closed to fully open, right-handed about the axis;
    - `Alternatives` (`ThmAlternative[]`, default empty) *(2026-12-29)*: other `OpeningPart` assets that may be drawn instead of `Asset`: `Asset` and `Weight` (above 0, default 1; the component's own asset has 1). Everything else about the component stays the same, hinge and place too. First use: leaves with frosted glass in the doors of 05's home theme;
    - `AlternativeScope` (`EnAlternativeScope`, default `Opening`) *(2026-12-29)*: who shares the choice. With `Opening`, every opening draws for itself, as for leaves. With `Unit`, all openings of a flat or of a house's storey draw the same, as for handles;
    - `GetAssets()` lists `Asset` and its alternatives, for whoever needs all assets a component may have;
    - joined and mirrored openings *(decided 2026-12-24)*: each asset named in `Parts` lists its own components (in a wide doorway the left one's lining closes left and top, the middle one's top, the right one's right and top), and so does a `Mirror` twin, with its leaves hinged on the other side. Symmetric components may be shared. A component has no components, `Parts` or `Mirror` of its own;
  - `ThmSurface`: `Min`, `Max` (Vector3), `Face` (`EnRestFaces`, default `Bottom`), `AllowPoi` (bool, default true);
  - `EnThmAxes`: flags `None`, `X`, `Y`, `Z`, written like `"X, Z"`;
  - `ThmZoneGraph.PoiKinds`: `EnPoiType[]`, empty = none.
- Variants are look-only: they never change an asset's box, inner box, surfaces or rest faces.
- `ThmClearance`: `Box` and `Occupancy` (default `Body`).
  - The box is in the asset's own frame, like the asset's box (D8, relative to the pivot), so it turns with the item. `Occupancy` has the D11 meanings: `Body` keeps volume free, `Surface` keeps the faces it touches bare, both keep everything out.
  - Collision is per cell (D10), so a clearance usually covers the cells next to the item, inset 0.15 m as D11 describes: it claims their volumes and no faces. The placeholder's wardrobe (1 × 0.6 m, pivot at its bottom centre, back against the wall) keeps the next cell clear with `{ "box": { "min": [-0.35, 0.85, 0.15], "max": [0.35, 1.55, 1.85] } }`.
  - Each box becomes the reservation type `reserve.clearance.<asset key>.<n>` (`n` from 0 in list order), turned like the item. It isn't placed at the item's position: an entity's position and anchor must lie within its own footprint, and a clearance covers other cells. So its type is measured from a pivot of its own, the middle of its box, and stands where that is *(decided 2026-12-24, T3)*.
  - A `Surface` clearance also takes the item's mount. Its pivot then has to lie on the mount's plane, so it is moved there, and the key ends with the box's local axis across the mount (`reserve.clearance.<asset key>.<n>.z`), since that depends on how the item hangs *(decided 2026-12-24, T3)*.
  - An item's clearance is all or nothing: if a box can't be held (it runs into a wall or void), the item doesn't fit there either. A wardrobe whose front would be a wall is a wrong spot. With an owned room behind that wall the editor would accept the reservation there, so `Clearances` checks for a movement-blocking face between the item's cells and the box's itself, and returns null *(decided 2026-12-24, T3)*.
- `ThmOpeningClearance`: `Front` and `Back`, depths in metres (default 0 = none). `Front` is kept clear on the side `LilOpening.Front` names, `Back` on the other side. Examples: a door with 0.9 on both sides (room to step through, its swing included), a double door swinging out with `Front` 1.2, a window with `Back` 0.6 only (its front looks outside).
  - Depths, not boxes: an opening's clear area may sit anywhere in its rect, and a depth always covers it as placed, whatever the asset's size.
  - On each side, the reservation covers the cells next to the rect whose columns and rows overlap the clear area, as many cells deep as the depth reaches (0.9 m is one cell, 1.2 m two), inset 0.15 m on every side (D11), so it claims their volumes and no faces. For a hatch in a slab the sides are above and below.
  - Unlike an item's, it shrinks instead of failing on geometry: the opening's place is fixed by the layout. It stops before the first layer of cells it can't hold under D10's placement rules (outside the space, free void, solid, or across a movement-blocking face); when even the first layer can't be held, that side gets none. So a window to free void keeps only its inside clear.
  - The box is cell-aligned, so it is placed unrotated, with the type `reserve.clearance.cells.<x>x<y>x<z>` (its size in cells along X, Y and Z), shared by every opening that needs the same box.
  - Read from the opening's `Asset`, never from a part or a `Mirror` twin: each opening of a joined row clears in front of its own clear area, and the hinge side doesn't change the depths. An opening with `Asset` 0 (hand-made maps) gets none.
  - Not covered: the wall beside a door where its leaf rests when fully open. Collision is per cell, and a swing lies mostly in the cells in front.
- **Placing clearances** (both kinds): the `Clearances` helper (Selection) returns the reservation specs for an asset at a given item or opening and adds their types to the map.
  - As D11 requires, the builder checks the reservations first, then the item, and adds everything only when all fit. For an opening it checks the reservations before cutting it; builders normally cut openings before furnishing, so they fit.
  - It binds each reservation to its owner (`Bound`, the owner first), so removing either removes both.
  - Reservations may overlap other reservations (a door's and a wardrobe's), never a non-reservation entity, the item itself included.
  - Builders place clearances as a rule. A builder may leave one out on purpose (a degenerated room with a wardrobe facing the wall, 07), so the map checks don't require them.
- `ThmMaterialSlot`: `Slot` (the model's slot name), `From`, `Material`, `Index`.
  - `From = Fixed` uses `Material`.
  - `From = Piece` takes the piece's material number `Index` (0–2). The realizer fills it by asset kind: a two-sided panel has 0 = its −Y side and 1 = its +Y side (the realizer maps face sides onto them, see Realization); a half, fill or mass panel 0 = its surface; a filler X, Y, Z as now; a seam its two sides.
  - Only `Panel`, `HalfPanel`, `Filler` and `Seam` assets may read from the piece. An `Entity` or `Opening` has no per-piece materials, so a `From = Piece` slot there is a catalog error. The same holds for `Feature` and `Dressing`.
- `ThmVariant`: `Weight`, `Tags`, and `Materials` (slot → material) overriding the fixed slots. The piece's `Variant` is 0 for the base look (the fixed slots as listed) and `i` ≥ 1 for `Variants[i − 1]`, so the base look stays available when variants exist. The base look takes part in the draw with weight 1 and no tags of its own; a variant is weighted by its own `Tags` only (see Selection, Variants). Tags let the context prefer a variant, e.g. a `w.worn` sofa cover in a subtheme that prefers `w.worn`.
- `ThmLight`: `Kind` (`Point`, `Spot`), `Color`, `Intensity`, `Range`, `Offset` (local position), `Direction` and `Angle` (spot only: the full cone angle in degrees, as Stride counts it).
  - Engine-neutral units: `Color` as `"#RRGGBB"`, `Range` in metres (the radius the lamp meaningfully lights, which the generator may reason with), `Intensity` relative to a reference household bulb (1 = about 800 lm; proposed). Each consumer maps them to its engine.
  - The consumer may add visual details the generator doesn't use: shadows, falloff curves, flicker effects, volumetrics.
  - Not in the catalog: the light state of one lamp (on, off, broken, flickering) belongs to its entity and comes later with degeneration; ambient light per theme or zone may later become a theme default.

### `ThmTheme` (`<theme>.json`)

| Field | Type | Meaning |
|---|---|---|
| `CatalogVersion` | int | as above |
| `Key`, `Name`, `Description` | string | `Key` is stored in `LilMapArea.Theme` |
| `Weight` | number | chance that `LevelGenConfig.Execute` picks the theme for a generated config (default 1); 0 = only when a config names it (special or test themes) |
| `Enclosure` | `EnEnclosure` | default `Enclosed`; a forest theme sets `Open` once here (see Glossary) |
| `StructuralRank` | int | border dominance between equally enclosed sides (castle above home) |
| `Builder` | string | required, non-empty: the registered map builder that builds a style group of this theme (decision 9), unless its subtheme names another; case-sensitive ordinal |
| `Context` | `ThmContext` | theme-wide tag preferences |
| `Defaults` | `ThmDefaults` | see Defaults |
| `Assets` | `ThmInclude[]` | the theme's asset set |
| `Materials` | `ThmInclude[]` | the theme's material set, for builders that pick finishes by selection (same includes, matched against material keys and tags) |
| `Subthemes` | key → `ThmSubtheme` | `Name`, `Enclosure` (optional), `Rank` (int, default 0: border dominance within the theme, e.g. a mansion above a block), `Weight` (chance when style leaves it open), `Context`, `Defaults` (partial), `Zones` (allowed zone keys; empty = all), `Graph` (`ThmSubthemeGraph`, optional, for 05), `Builder` (string?, optional: overrides `ThmTheme.Builder`) |
| `Zones` | key → `ThmZone` | `Name`, `Rank` (int, default 0: border dominance within the subtheme, e.g. a bathroom above a hall, so the bathroom decides its door), `Enclosure` (optional: `Attached` for a balcony or garden, `Open` for a street), `Context`, `Defaults` (partial), `Graph` (`ThmZoneGraph`, for 05) |
| `Knobs` | key → `ThmKnob` | style knobs: `Values` (value → `ThmKnobValue`: `Weight`, the chance that `Execute` picks it, default 1; `Context`, partial `Defaults` and `Exclude`, the tags it forbids in the theme's normal content), `Default` (one of the values, used when a config doesn't name the knob) |

- `ThmContext`: `Prefer` (tag → factor > 0; below 1 means avoid). Soft only *(decided 2026-12-13, open question 11 point 2)*. A theme's, subtheme's or zone's hard rules are its includes, and a knob value's are its `Exclude` (point 3). How the levels' contexts merge, and which queries they apply to, is in Selection.
- `ThmInclude`:
  - `Keys` or `Tags` (all assets having every listed tag);
  - `Exclude` (with `Tags`: tags a matched asset must not have, e.g. `{ "tags": ["t.furniture"], "exclude": ["t.toy"] }` in a prison);
  - `Weight` (default 1);
  - `Subthemes` and `Zones` (filters; empty = all);
  - `MinDegeneration` (≥ 0, default 0) and `MaxDegeneration` (null = no upper bound), in config units (see Glossary); e.g. a toilet in a kitchen only from 60, or hospital furniture in a home only from 100.

  An asset matched by several includes takes the highest weight. So a narrower include (a zone's toys) adds what a broader one excludes.
- `ThmSubthemeGraph` (data only, read by 05): `NodesMin` (int, default 1) and `NodesMax` (int?, null = no upper limit), the range of a style group's node count the subtheme suits (decision 9). Missing means any size.
- `ThmZoneGraph` (data only, read by 05) *(changed 2026-12-27: only `PoiKinds` and `Secret` stay, see decision 9; the other fields, with their checks, are removed in 05's P1)*: `RelSizeMin` (float, default 0) and `RelSizeMax` (float?, null = no upper limit), an inclusive range of relative size: a node's `RelSize` divided by the smallest `RelSize` in the whole graph, so 2 means twice the smallest node under any graph config (decision 9); `Hub` and `DeadEnd` suitability (0–1, default 0.5 = neutral), `PoiKinds` it can host, `Secret` (may be a secret node).

### Defaults

`ThmDefaults` gives the look a builder doesn't choose. Every field is optional. The resolution order is theme → subtheme → knob values (in knob key order) → zone, later winning per entry. Knob values come after the subtheme because they restyle it, and the zone comes last because it is the most specific (bathroom tiles win over soviet wallpaper):

- `Finishes`: surface role → material key. This resolves finish 0 on a visible side and a solid cell's `Material` 0 (`Mass`).
  - Exterior roles are resolved through the dressing path, zone included. A zone of an `Enclosed` room that sets an exterior default therefore changes the facade at that room only, which is rarely wanted. Such zones should leave exterior roles to the subtheme. An `Attached` zone, such as a balcony's underside, may set them.
- `BoundaryTypes`: boundary role (`EnBoundaryRole`, see Glossary) → boundary type key. Builders use it when they don't care which wall to build.
- `Panels` (`ThmPanelDefaults`, its entries `ThmPanelSet`: `TwoSided`, `Half`, `Fill`): a two-sided panel key, a half panel key and a fill panel key, given per boundary type key (`ByType`, e.g. `wall.glass` → glass panels) and per boundary kind as a fallback (`ByKind`, e.g. `Wall` → plaster panels). A face looks up its boundary type key first, then its kind, so a glass wall never gets a plaster panel. Each level may override single entries.
  - An entry is one boundary type key or kind with its three panel keys, and is overridden as a whole *(decided 2026-12-24)*. The two-sided key may be missing: such walls always get half panels, which is how a theme uses relief. See-through boundary types need it.
  - The fill panel is a flat `HalfPanel` that stretches in X and Z. It fills the strips between an opening's rect and its frame, and draws visible rims (see Realization). A relief half panel squeezed into a 0.2 m strip would look distorted, so the fill uses its own panel.
- `Mass`: the `HalfPanel` for a solid cell's bare surface: a flat 1 × 1 surface on the grid plane (depth 0).
- `Openings`: opening kind and boundary role → opening asset key: an interior door in `InteriorWall`, a front door in `ExteriorWall`, a window in `ExteriorWall`, a hatch in `FloorSlab`, a skylight in `RoofSlab`. Keyed by role, not by boundary kind, so a front door differs from a bathroom door. In JSON, two nested objects: `"openings": { "Doorway": { "InteriorWall": "home.door.interior", "ExteriorWall": "home.door.entrance" } }`. Levels override single kind and role entries.
- `SecretOpenings`: opening kind and boundary role → a disguised opening asset (a bookcase door, a panel door flush with the wall), tagged `g.secret`. Same shape as `Openings`.
- `Filler`, `Seams`: the filler asset (one asset with three `From = Piece` slots, one per axis, whether or not the finishes are equal; equal finishes fill all three; *decided 2026-12-22, question 18*) and the seam assets (`ThmSeamDefaults`: `Floor`, `Wall`, `Ceiling`, and `Threshold` under doorways whose asset names none of its own; missing or `none` = no threshold there *(2026-12-30)*).
- `Features` (`ThmFeatureDefaults`) *(decided 2026-12-20, 05's feedback F5)*: `ByShape` (`EnFeatureShape` → feature asset key, stairs) looked up first, then `ByKind` (`EnFeatureKind` → feature asset key). Keys are enum names, as the serializer writes enums.

Decided against for now: pools of default finishes. A default is a single finish, so finish 0 resolves without any random draw. Builders who want variety pick finishes explicitly through selection.

### `ThmDegeneration` (`_degeneration.json`)

*(Decided 2026-12-13.)* What degeneration does to every theme. What it does to one theme stays in that theme's includes (decision 4 gives the rule).

| Field | Type | Meaning |
|---|---|---|
| `CatalogVersion` | int | as above |
| `StartDegeneration` | number | the degeneration up to which theme preferences are unchanged and the decay context has no effect (≥ 0 and below `FullDegeneration`; default 0). Lets easy levels keep their themes whole while still drawing some degeneration. Tuning data, like `FullDegeneration` |
| `FullDegeneration` | number | the degeneration at which theme preferences are fully flat and the decay context fully applies (> 0 and above `StartDegeneration`; default 200, the centre of the config's range at the highest difficulty). Data rather than a constant, since it is tuning |
| `Context` | `ThmContext` | decay preferences that grow with degeneration, e.g. `w.worn: 4`, `w.broken: 3`, `w.clean: 0.25`. They have no effect up to `StartDegeneration` and their full factor from `FullDegeneration` on (see Selection, Weight) |
| `ComponentMismatch` | number | chance (0–1, default 0 = never) that a component of an opening draws its own look instead of matching the opening, reached at `FullDegeneration` (see Selection, Variants) *(decided 2026-12-24)* |
| `StartCorruption`, `FullCorruption` | number | the degeneration up to which surfaces show nothing unnatural, and from which they are fully corrupted (≥ 0 and start below full; default 60 and 200). Only for consumers, through `SurfaceCorruption.At` *(decided 2026-12-29)* |
| `Assets` | `ThmDegenerationInclude[]` | intrusions into every theme, e.g. rubble or "limbo" props |
| `Materials` | `ThmDegenerationInclude[]` | the same for materials (stains, peeling paint) |

- `ThmDegenerationInclude`: the `ThmInclude` fields without `Subthemes` and `Zones` (those are one theme's internals), plus `Themes` (theme keys; empty = every theme). `MinDegeneration` must be above 0: content for normal levels belongs in the themes.
- 07 adds its sections here (morphers, effects, lamp states), so a later format change touches this file only.
- Why a separate file (rather than all degeneration data in the themes, or all of it here):
  - cross-cutting rules are written once instead of being copied into every theme, and a new theme gets them without edits;
  - it mirrors decision 3: global data in global files, per-theme data in theme files;
  - theme-specific degenerated content (a toilet in the kitchen from 60, a zone's own intrusions) stays next to the subthemes and zones it names, which a separate file could only reach through cross-file keys;
  - cost: one more file, class set, serializer pair and set of checks, and two places that can express an intrusion, settled by decision 4's rule.

### Map changes

These change the map and world formats, which is fine: nothing is released (AGENTS.md).

- `LilOpening.Asset: int` (an interned asset key; 0 = the theme default for its kind). Builders choose a door or window like any other asset, e.g. a front door unlike the bathroom door. In `LilOpeningSpec`, `Asset`, `DressingFront` and `DressingBack` are keys, interned like an area's theme *(decided 2026-12-24, T4)*. The validator checks it is 0 or names an `Opening` asset whose `Fits` accept the opening's kind, boundary kind and size (catalog stage).
  - Builders set `Asset` whenever they cut an opening, to their own pick or to the resolved theme default, and place the clear area inside the rect: centred, or off-centre (a door near a corner). They write `Inset` as now, so it keeps meaning the clear area. They write the asset's `FrameProtrusion` too. Each `Inset` margin must be at least the asset's frame width on that side, and the clear size must equal the asset's `Clear`. The frame's outline is derived (`Inset − Frame` per side) and never stored, so it needs no field of its own. `Asset` 0 stays allowed (hand-made maps); the realizer then uses the dominant path's default.
  - A doorway's `Inset.MinV` is the floor top plus the threshold, not 0: slabs are centred on their plane (MAP-NOTES D1), so the floor top lies half a slab above the rect's bottom edge. `OpeningMargins.Threshold` computes it. The fixed clear height of a door asset then has to fit between that and the frame's top. Over a 0.2 m slab, two rows hold at most 2 − 0.115 − 0.1 = 1.785 m of clear height under a 0.1 m frame. Most real doors are about 2.0 m, so 05's doorways will usually be three rows high.
  - For joined openings, the margins are checked against the part the links select (left, middle or right; see `Parts`). An opening left alone by an unjoin is checked as a lone opening again, so whoever unjoins also fixes its inset.
  - Example: a 2×2 doorway over a 0.2 m slab, with a 1.4 × 1.75 m door whose frame is 0.1 m wide on the left, right and top (none at the bottom), centred: `Inset` (MinU 0.3, MinV 0.115 = floor top 0.1 + threshold 0.015, MaxU 0.3, MaxV 0.135). The frame's outline is 1.6 × 1.85 m, leaving 0.2 m of wall on the left and on the right and 0.035 m above. The 0.115 m below the clear area is floor slab and threshold, not wall.
  - **Margins on all four edges** *(decided 2026-12-20, 05's feedback F9)*: perpendicular boundaries reach half their thickness into a rect at any edge, not only the floor at the bottom: the ceiling slab over a 3-row doorway, a wall beside a door in a room's corner. `OpeningTrims` (03a) already gives these cuts per edge, and the placeholder already insets by them. So a slot carries four margins (`OpeningSlot.Margins`, a `LilInset`): the trims, plus at a doorway's bottom the floor top and threshold. One shared helper, `OpeningMargins.Of(map, space, rect, kind)`, computes them for every builder (built in T3, with the threshold moved out of the placeholder). A doorway's bottom margin is the threshold rule alone, even where uneven floors put it below the higher floor's top; every other kind, an arch included, gets only the trims *(decided 2026-12-24, T3)*. Mind the order: `OpeningTrim` is (MinU, MaxU, MinV, MaxV), `LilInset` is (MinU, MinV, MaxU, MaxV). Example: a 1 × 3 doorway over and under 0.25 m slabs holds at most 3 − (0.125 + 0.015) − 0.125 − 0.1 = 2.635 m of clear height under a 0.1 m frame, so 2.0 m doors fit.

    ![A 2×2 doorway with a narrower door: elevation with the map rect, frame outline, clear area, floor slab, threshold and wall fill; section with two-sided panels, wall fill per side and the frame](img/door-frame.svg)
- `LilOpening.Front: EnFaceSide` and `LilOpening.Mirrored: bool`. `Front` is the face side the asset's front (its model +Y side) looks towards: the street side of a front door, the outside of a window. The asset's model encodes the swing direction relative to its front. `Mirrored` puts the hinges on the other side, through the asset's `Mirror` twin. Builders set both; the defaults (side A, not mirrored) suit symmetric openings.
- `LilFace.Dominant: EnFaceSide?` *(decided 2026-12-13, question 10)*: the side whose path is the face's dominant path, set by a builder that knows better than the rule. It is null (by the rule) on almost every face. Example: a fence between two neighbours' gardens is decided by theme rank, since both are `Attached`; the builder that put the fence up for one garden can name that garden's side.
  - It replaces the dominant path for everything the face decides: the dressing of its exterior and see-through sides (undersides included) and the default asset of an opening in it. It doesn't change the stored boundary type, which the builder writes anyway, nor seams and notch fillers, which have no face of their own.
  - An opening takes the override of the face at its rect's min corner; builders set the same value on every face of the rect.
  - It is a property (`new LilFace(…) { Dominant = … }`), not a constructor parameter, held as one byte *(decided 2026-12-24, T4)*: the many places that make faces stay as they are, faces still compare fast, and an undefined side can't be stored (it throws).
  - `LilFace` stays 12 bytes: the byte is declared after `FinishB` and before `Opening`, so it takes the 2 padding bytes in front of the int (`GridStructTests.StructSizes_MatchBudget` pins the size). The binary format stores it as one byte (0 = null, 1 = A, 2 = B).
- `LilPieceFinishes(X, Y, Z)` becomes `LilPieceMaterials(M0, M1, M2)`: up to three finish ids that the asset's `From = Piece` slots read. Fillers keep their per-axis meaning. Finish 0 never reaches a piece: the realizer resolves defaults to finishes that were added to the table at the root step (see Realization, Keys and finishes).
- `LilPiece.Variant` is now used: 0 = the asset's base look, `i` ≥ 1 = `Variants[i − 1]`.
- `LilPiece.SetSeed: int` (and `LilPieceSpec.SetSeed`) *(2027-01-01, called `ColorSeed` until 2027-01-02)*: decides which color a piece gets from a color set, and which picture from a texture set; 0 if none of its materials names one. A consumer asks `MaterialColorSets.ColorOf(assets, material, setSeed)` for the color and `MaterialTextureSets.TextureOf(assets, material, setSeed)` for the picture and never draws itself. 0 gives the first one of the set.
- `LilEntity.Variant: int?` (and `LilEntitySpec.Variant`) *(decided 2026-12-13, open question 12)*: null = drawn at realization (the usual case), otherwise the look to use, indexed like `LilPiece.Variant` (0 = base look). Null, not 0, means "drawn", so a builder can also force the base look. Builders set it for a deliberate look, such as the broken TV of a story POI, or for two different sets in one room. A `Reserve` entity has none. The editor refuses a negative one and one on a `Reserve`, and the validator reports them *(T4)*.
- Degeneration *(decided 2026-12-13)*:
  - `LilMap.Degeneration: float` is the map-wide value. The map generator copies `CnfGeneral.Degeneration` into it at the root step, before anything is realized. It is never written again: a restored world keeps its value even when its own `Config` was edited since, so the map stays self-contained (decision 8).
  - `LilMapArea.Degeneration: float?` (and `LilAreaSpec.Degeneration`): null = inherit; a value is absolute and applies to the area's subtree, so a pristine room is 0 whatever its flat's value.
  - The builder that creates an area sets its value then, through `LilAreaSpec` in `AddArea`. The editor API has no setter, so neither value changes once written. The value is known before the area claims any cells, so nothing realized ever depends on an older value, and the builders of its subtree read it when they furnish or create child areas.
  - `LevelMapQueries.ResolveDegeneration(map, areaId)` gives the effective value: the nearest area up the tree that sets one, otherwise `LilMap.Degeneration`. Consumers that read a lot cache it per leaf, like the theme (D4).
  - The game can read it too, for local effects such as ambience, post-processing or lighting (MAP-NOTES keeps the area tree for that).
- `LilWorldMeta.Catalog: ThmCatalog?` (null only for worlds built by hand without one), serialized in the `Meta` section (decision 10).
- What the editor refuses, the validator reports, both without a catalog *(T4)*: a dressing on a secret opening (`MapOpeningDressingInvalid`), a bad `Variant` (`MapEntityVariantInvalid`), a negative or non-finite degeneration (`MapDegenerationInvalid`; the map's own only by the validator).
- The new string ids (`LilOpening.Asset`, `DressingFront`, `DressingBack`) and fields join what guards the format: `MapIntegrity` (an id out of range breaks the map), the sizes in `WorldBinaryFormat` (a face grows from 10 to 11 bytes) and `WorldCopy`.

### Example (an excerpt of 05's home theme; 05 and the real `home.json` are authoritative)

The `//` lines only name the files; real files hold no comments, since the serializer rejects them.

```json
// _assets.json (excerpt)
{
  "catalogVersion": 1,
  "id": "home",
  "boundaryTypes": {
    "wall.partition": { "kind": "Wall", "flags": "BlocksMovement, BlocksSight, Mountable", "thickness": 0.12 }
  },
  "materials": {
    "wallpaper.floral.green": { "tags": ["t.wallpaper", "c.floral", "c.cheap"], "params": { "texture": "wp_floral_green", "tiling": "1" } }
  },
  "assets": {
    "home.tv.crt": {
      "kind": "Entity", "tags": ["o.home", "t.furniture", "t.electronics", "t.tv", "t.tabletop", "c.cheap", "c.old"],
      "box": { "min": [-0.3, 0, 0], "max": [0.3, 0.45, 0.5] }, "occupancy": "Body", "mount": "Floor",
      "materialSlots": [ { "slot": "body", "from": "Fixed", "material": "plastic.beige" } ],
      "variants": [ { "weight": 1, "tags": ["w.worn"], "materials": { "body": "plastic.beige.dirty" } } ],
      "model": "props/home/tv_crt"
    }
  }
}
```

```json
// home.json (excerpt)
{
  "catalogVersion": 1, "key": "home", "name": "Home", "structuralRank": 10, "builder": "home.block",
  "subthemes": {
    "block":   { "weight": 3, "builder": "home.block", "context": { "prefer": { "c.cheap": 2, "c.luxury": 0.3 } } },
    "house":   { "rank": 1, "weight": 2, "builder": "home.house", "graph": { "nodesMax": 12 } },
    "mansion": { "rank": 2, "weight": 1, "builder": "home.mansion", "graph": { "nodesMin": 6 }, "context": { "prefer": { "c.luxury": 4, "c.cheap": 0.1 } } }
  },
  "zones": {
    "bathroom": { "rank": 2, "context": { "prefer": { "f.bathroom": 4 } }, "defaults": { "finishes": { "WallInterior": "tile.white.small" } } },
    "balcony":  { "enclosure": "Attached" }
  },
  "assets": [
    { "tags": ["o.home", "t.furniture"] },
    { "keys": ["shared.toilet.basic"], "zones": ["bathroom"] },
    { "tags": ["o.hospital", "t.furniture"], "minDegeneration": 100, "weight": 0.2 }
  ],
  "materials": [
    { "tags": ["t.wallpaper"] }
  ],
  "knobs": {
    "era": {
      "default": "modern",
      "values": {
        "modern": {},
        "soviet": {
          "weight": 0.5,
          "context": { "prefer": { "c.soviet": 4, "c.modern": 0.2 } },
          "defaults": { "finishes": { "WallInterior": "wallpaper.soviet.brown" } }
        }
      }
    }
  }
}
```

A generated config picks `soviet` a third of the time (weight 0.5 against 1). With `era = soviet`, a home room's walls default to the soviet wallpaper, but a bathroom keeps its tiles (the zone resolves last). At a wall between a mansion and a block, the mansion is the dominant path (rank 2 above 0). A house has no context of its own, so it is neutral. A block has no `graph` range, so it suits any size: a group of 6–12 nodes draws between all three by weight (3 : 2 : 1), a smaller one between block and house, a larger one between block and mansion (F2). Within one subtheme, a bathroom dominates any zone of rank 0, so its defaults pick the wall's boundary type, the door and the threshold seam. A balcony is `Attached`: over a street (`Open`) it dresses its own underside and railing, while the wall behind it is the facade of the `Enclosed` room. The TV above has two looks: variant 0 is its base look (`plastic.beige`), variant 1 the worn one.

## Selection

`ThemeSelector` (internal; exposed through `ThmCatalog` methods if the editor app needs it):

- **Query** `ThmQuery`:
  - `Path` (resolved theme, subtheme, zone). A path without a theme, or with one the catalog doesn't know, has no candidates; an unknown subtheme or zone counts as unset. Nothing throws, since maps can be edited by hand; reporting unknown names is the map check's job (T6) *(decided 2026-12-24, T3)*;
  - no knob values: those of all themes are given once, when the resolver is created, because `BorderBoundaryType` needs them before the dominant theme is known, and they are level-wide anyway (decision 6). They come from `CnfStyle`; a knob it doesn't name takes its `Default`, and so do all knobs of a theme it doesn't list or of a map without a config *(decided 2026-12-24, T3)*;
  - `AreaTags` (the leaf's `f.` and `m.` tags, added to the context as soft preferences; `s.` tags are left out);
  - `Degeneration` (config units, see Glossary): `ResolveDegeneration` of the choice's scope area (see Scope area below);
  - `Require` and `Exclude` tags;
  - `Kind`: never none or `OpeningPart`. Asking for either throws, as does setting a field below that belongs to another kind *(decided 2026-12-24, T3)*;
  - `MaxBox` (entities only: the size (X, Y, Z) of the largest box that fits, along the asset's own axes; null = any);
  - `Dresses` (dressings only: the kind of the opening to dress; null = any) *(decided 2026-12-24, T3)*;
  - `OpeningSlot` (openings only; null = any: the opening's kind, the rect's size, its boundary kind and thickness, and its four `Margins`, from `OpeningMargins`: what perpendicular boundaries cover of each edge, plus a doorway's floor top and threshold at the bottom).
- **Candidates:** the theme's includes plus the degeneration includes of `_degeneration.json` whose `Themes` admit the theme, each without the assets its `Exclude` tags name, and without those the knob values exclude unless its `MinDegeneration` is above 0 (see Context; every degeneration include is above 0, so they are all exempt). They are then filtered by subtheme and zone (theme includes only; an include limited to some doesn't apply where that level is unset) and by degeneration range (both ends belong to it) *(decided 2026-12-24, T3)*, then by kind, tags and fit. Entities fit when their box fits `MaxBox`. Openings fit when `Fits` accepts the kind and boundary kind, and their smallest clear area plus frame fits in the rect inside the slot's four margins (F9), and they fit the wall's thickness. Nothing may stick out of the wall by more than `FrameProtrusion` on either side *(decided 2026-12-24, question 21)*, so:
  - the asset's own model and each component other than `Through` may be at most as deep as the thickness plus twice `FrameProtrusion`;
  - those that stand on the outline (no `Anchor`) may not overlap in depth: a door's front and back face together stay within the same limit. `Front` and `Back` models start `FrameProtrusion` in front of their surface. Leaves don't count here, since they sit inside the clear area.

  Assets that another asset names in its `Parts` or `Mirror` are never candidates: they only stand in for that asset, and a broad include would otherwise offer half a window *(proposed 2026-12-22)*. When two assets name each other as `Mirror`, the first in ordinal key order stays a candidate, or neither would ever be offered; an asset naming itself is not affected *(decided 2026-12-24, T3)*. An asset admitted by several includes takes the highest weight of those that apply. The result is sorted by asset key, so the order never depends on the JSON.
- **Materials** are queried the same way (`PickMaterial`, `MaterialCandidates`) over the theme's `Materials` includes; `Kind`, `MaxBox` and `OpeningSlot` don't apply.
- **Context** *(decided 2026-12-13, open question 11)*:
  - the path levels (theme → subtheme → zone) give only `Prefer` factors, and they override per tag: the most specific level that names a tag sets its factor, so a servants' room's `c.cheap: 3` means 3 in a mansion that avoids `c.cheap`;
  - knob values then multiply in their `Prefer` factors. Area tags add a `Prefer` factor of `AreaTagFactor` (a named constant, e.g. 2) each; tags don't inherit (D4), so only the leaf's tags count. Area tags share the asset tag vocabulary on purpose: a kitchen leaf's `f.kitchen` favours assets tagged `f.kitchen`, a wine cellar's `m.wine` the wine racks. Only `f.` and `m.` area tags weigh; `s.` tags never do (F11);
  - the decay context of `_degeneration.json` multiplies in last. Unlike the others it grows with degeneration instead of fading (see Weight), and it reaches the same choices as `Prefer` (see the scope table below);
  - hard rules are not part of a path's context. What a theme, subtheme or zone may contain is what its includes admit, minus each include's `Exclude` tags. A zone include adds what a broader include leaves out (toys in a pediatric ward), and a degenerated include appears from its `MinDegeneration` with its own weight. So objects of another theme come only through includes (decision 4), never because a rule went soft;
  - knob values may also `Exclude` tags, for anachronisms such as a flat-screen TV with `era = soviet` (decided 2026-12-13, point 3):
    - an exclusion removes the assets that the theme's normal includes (`MinDegeneration` 0) admit, at every degeneration, so it never softens;
    - includes with `MinDegeneration` above 0 are deliberate intrusions and are exempt: a degenerated soviet flat shows a smartphone exactly where such an include admits one. An asset admitted by both kinds of include still comes through the exempt one;
    - the `Exclude` lists of several knobs are joined; a zone can't lift a knob's exclusion;
    - knob values have no `Require`: `era = medieval` requiring `medieval` would also remove every plain chair;
  - scope (decided 2026-12-13, point 4):

    | Choice | Made by | `Prefer` | Knob `Exclude` | Context of |
    |---|---|---|---|---|
    | Entities | builder, by selection | yes | yes | the entity's area |
    | Openings a builder picks | builder, by selection | yes | yes | the dominant path (Theme borders) |
    | Materials a builder picks | builder, by selection | yes | yes | the dressing path of the side it is for |
    | Variants | realizer, seeded draw | yes | no | the piece's scope area (see Scope area) |
    | Defaults (panels, fillers, seams, default openings and finishes) | fixed data | no | no | none |

    Variants get no knob `Exclude` because they are mostly condition and colour looks (`w.worn`, `w.broken`), and wearing things down is what degeneration should do: `Prefer` fades with degeneration and the decay context raises worn looks in every theme, while a knob `Exclude` would never let them in. Defaults stay fixed so finish 0 resolves without a draw; knob values change them through their own partial `Defaults`, and a catalog check warns when a default carries a tag its knob value excludes;
  - the query's own `Require` and `Exclude` (the builder's) are always hard.
- **Scope area** of each choice *(decided 2026-12-13)*: the area whose resolved degeneration the choice uses, and whose seed a variant is drawn from (see Variants):

    | Choice or piece | Scope area |
    |---|---|
    | Entity | the leaf owning its anchor cell |
    | Interior side (panel, wall fill), floor, ceiling, and a material a builder picks for one | the leaf owning the side's cell |
    | Exterior side, underside, see-through side (railing, mesh, glass), and a material a builder picks for one | the area that sets the dressing path's subtheme: the nearest area, the leaf or an ancestor, whose `Subtheme` isn't 0, or the one setting the theme when the path has no subtheme. That is the building or style group, so a facade doesn't change look at every room |
    | Opening | the leaf of the dominant side |
    | Notch filler, seam | the leaf of the dominant cell |

  So at a border each side keeps its own degeneration where it dresses its own surfaces. A pristine room's side of a wall stays clean while the degraded flat's side of the same wall wears; the door between them follows the dominant side, and the facade follows the building.
- **Weight:** `include weight × Π fade(prefer(tag), d) × Π ramp(decay(tag), d)` over the asset's tags in ordinal order, where `d` is the degeneration, `t = clamp((d − StartDegeneration) / (FullDegeneration − StartDegeneration), 0, 1)`, and:
  - `fade(f, d) = 1 + (f − 1)(1 − t)` leaves each theme preference unchanged up to `StartDegeneration`, then moves it linearly towards 1 as `d` rises; it is fully flat from `FullDegeneration` on, so a preference never inverts;
  - `ramp(f, d) = 1 + (f − 1)t` does the opposite for the decay context: no effect up to `StartDegeneration`, the full factor from `FullDegeneration` on. So `w.worn: 4` makes worn things four times as likely in a fully degenerated level of any theme.

  The factors of one tag (path, knob values, area tag) are multiplied first and then faded together. Everything is calculated in `double`, and rounding is half away from zero *(decided 2026-12-24, T3)*.

  The product is then scaled by `WeightScale` (100) and rounded to an integer, held between 1 and `MaxWeight` (1 000 000), so stacked factors can't overflow. The weights are summed as a `long`, and the draw is one roll over that sum (`SeededRandom.NextLong`) *(values proposed 2026-12-22)*.
  - `FullDegeneration` comes from `_degeneration.json` (200 by default: the centre of the config's range at the highest difficulty, `PropMain.MaxDifficulty` × 10 per step). It could later be set per theme, if themes should lose their character at different rates.
  - `StartDegeneration` comes from `_degeneration.json` too (0 by default, so the curves start at once). It moves only these two curves: includes with a degeneration range keep their own absolute `MinDegeneration` and `MaxDegeneration`, so degenerated content can still appear below it.
  - No `Math.Pow`: its last bits differ between runtimes (CoreCLR, Unity), and the project already avoids it (`GraphResolver`) or rounds weights before the roll (`ObstaclePassMain`).
- **Pick** `Pick(query, SeededRandom)` draws one weighted candidate with the builder's random; it returns null when there are none (not an error: the builder falls back or skips). With one candidate or none it uses no draw, as `SeededRandom.Pick` does *(decided 2026-12-24, T3)*. `Candidates(query)` returns the whole weighted list for builders that try several spots.
- **Variants** *(T3 built the weights and the choice for a given number, `VariantLooks`; T5 the seeds, `VariantScope` and `ComponentMismatch`, `PieceVariants`)* are weighted with the context's `Prefer` factors only, without area tags *(decided 2026-12-24, T3)*, so a variant is never filtered out. A look's weight is its `Weight` (1 for the base look, variant 0) times the faded `Prefer` factors and the ramped decay factors of its own `Tags` only. The base look has no tags of its own, so it is neutral. The asset's tags are the same for every look and must not skew the draw: counted in, a mansion's `c.cheap: 0.05` would make a cheap sofa it does pick worn 95% of the time. An entity whose `Variant` is set keeps that look (see Map changes). Every other piece draws its look at realization *(decided 2026-12-13, open question 12)*:
  - **Seed:** `Derive(area.Seed, VariantChannel, FromText(assetKey))` from the scope area's `LilMapArea.Seed` (derived from its parent's seed and its child index, so it stays stable) and the asset key, with `SeedDerivation`. Never `string.GetHashCode`, which is randomized per process. So every chair of one room and every wallpaper panel of one room share a look. The look's weights use the same scope area's degeneration.
  - **`VariantScope: Piece`** assets (books, bottles, plates, rubble) add their own source to that seed: the entity id, the face and side, the opening id and part (fill strips add their strip index), or where a filler or a rim strip's panel lies. Every piece then has its own look. The area's seed stays in it, or entity 7 would look the same in every level *(2026-12-24, T5)*.
  - **Draw:** one uniform value u in [0, 1) from the seed (its top 53 bits, exact in a double). The look is picked by cumulative weight in variant order, base look first. Degeneration never changes during play, but the same seed may be generated again at another degeneration (editor previews, tuning, sweeps). With the cumulative draw, a higher degeneration wears rooms one by one and never back; a modulo draw would reshuffle every room at each small weight change.
  - **Looks of an opening's pieces** *(decided 2026-12-24)*:
    - the look is drawn once, for the opening's asset. Its components, and the `Parts` and `Mirror` twins standing in for it, take the look with the same number, so a brown door has a brown leaf and a joined window one colour. A piece whose asset lacks that look keeps its base look (a plain shared lining);
    - a component may instead draw a look of its own, as mild degeneration: a brown door with a white replacement leaf. The chance is `ComponentMismatch × t`, with `t` as under Weight, so it is 0 up to `StartDegeneration` and full from `FullDegeneration` on. One uniform value per component, seeded by the scope area's seed, the opening id and the component's index, decides it; a second one draws the look, with the component's own variants and weights;
    - so a higher degeneration mismatches more components, and never restores one;
    - swapping a component for a foreign asset (a hospital leaf in a home door frame) is a degeneration effect for 07, noted in `MAP-NOTES.md`. Ordinary choice between parts that belong together is the next point.
  - **Alternatives of a component** *(2026-12-29, user's decision; `PartAlternatives`)*: the choice between the assets of a component whose opening is already chosen. So choice, size and mirroring of openings, and with them the layout, don't depend on it.
    - A weight is that of the list times the context's `Prefer` factors for the tags of the part's asset, so here the asset's tags do count, unlike for looks. An alternative with a tag that the knobs exclude is left out; the component's own asset always stays possible.
    - The draw uses a seed channel of its own (`SeedChannels.Alternative`): the scope area's seed, the opening id and the component's index. For `Unit` it is the seed of the area above the scope area and the index only. A room started alone is its own unit.
    - The choice is a place in the list, not a key. So a mirrored twin gets the twin of the same part, and with `Unit` the doors of bathrooms and other rooms agree if their lists have the same order.
    - With `Unit`, a component that `ComponentMismatch` lets differ draws for itself, too. So worn flats have odd handles, and intact ones don't.
    - The look is still drawn once for the opening and applied by number, whichever part stands there.
    - `OpeningLayout` draws once per opening and keeps the parts; pieces and boxes read them from there. Keys and depths are those of all alternatives: a new map lists every key from the start (`DefaultKeys`), and an opening fits a wall only if the deepest alternative does.
  - The seed never uses a shared random stream, so incremental realization gives the same variant whichever chunks are redone.
  - Accepted: condition looks (`w.worn`, `w.broken`) change per room, not per piece. A more degenerated level has more worn rooms, and an area with its own degeneration keeps its own looks. Damage to single pieces is a degeneration effect for 07 (decals, morphers), not a second variant axis.
- **Helpers for builders:**
  - `ThemeResolver.Resolve(path)` gives a path's merged defaults, enclosure, preferences and knob exclusions (`ResolvedPath`), and remembers them;
  - `ThemeBorders` gives the dominant side, a face's boundary role, and with `BorderBoundaryType(pathA, pathB, role)` the dominant path's default boundary type;
  - `FitOpening(assetKey, slot, alignU, alignV, turned)` gives the `Inset` for an opening asset in a slot, leaving exactly its `Clear`, with the frame's outline inside the margins. It uses the same fit rule as the candidates, and returns null when the asset is too large for the slot or too deep for the wall; the builder then tries a smaller one *(decided 2026-12-24, T3)*.
    - Sideways it is centred, or pushed to either end. Vertically a doorway or arch stands on the bottom margin and everything else is centred, unless the caller says otherwise.
    - `turned` says that the model's −X end lies at the rect's maximum-U end, as when its front looks the other way, so a frame that differs left and right goes the right way round;
  - `OpeningMargins.Of(map, space, rect, kind)` gives a rect's four margins (`OpeningTrims`, plus a doorway's floor top and threshold);
  - `CatalogEntries` copies catalog entries into the map's tables *(decided 2026-12-24, T3)*:
    - `AddEntityType(editor, catalog, key)` for an entity asset: box, inner box, occupancy, surfaces, and the resolved rest faces, always passed explicitly so `LilEntityTypeSpec`'s own default `Bottom` never applies by accident;
    - `AddAsset(editor, catalog, key)` for an opening or dressing: interns its key and all that the realizer may emit for it: its `Parts`, its `Mirror` twin, its `Threshold` and the `Components`, and theirs in turn;
    - `AddBoundaryType(editor, catalog, key)` and `AddFinish(editor, catalog, materialKey)`;
  - `Clearances.Of(editor, catalog, spec, assetKey)`, for an entity spec (whose type is in the map already) or an opening spec (with its front side), returns the reservation specs of the asset's `Clearance` or `OpeningClearance` there (see `ThmClearance` and `ThmOpeningClearance`) and adds their types to the map; empty when the asset has none, null when a wall lies between an item and its clearance.

## Theme borders

Built in T3 (`ThemeBorders`): the dominance order, boundary roles and `BorderBoundaryType`. The `Dominant` override and `Front` are parameters; the map fields exist since T4, and the realizer passes them in since T5, which added `SurfaceRoleOf` and `DressingSide`. An override naming a side without a theme is ignored, since free void never dominates *(decided 2026-12-24, T3)*.

The aim is that mixed themes look deliberate and never collide. Every rule below needs assets from one theme only, so the number of assets grows with the number of themes, not with pairs of themes.

| Situation | Rule |
|---|---|
| Wall or slab between two themes | **Structure:** one boundary type, written by the builder that builds the face; at a theme border it is the dominant path's default for the face's boundary role (`BorderBoundaryType`). **Look:** each visible side is realized by its dressing path (Glossary): its own path for interior roles, the dominant path for exterior roles and see-through faces (railings, mesh and glass walls), the space above for an underside. Finishes per side are stored as now; 0 = the dressing path's default for the side's surface role. |
| Panel pieces (decided) | If both sides resolve to the same two-sided panel, the face gets one piece (materials A, B). Otherwise it gets two half panels, each from its side's dressing path. So a plain plaster wall stays one piece, and a castle relief wall against a home flat becomes castle relief on one side and plaster on the other. A facade is usually one piece too, since the room's path dresses both of its sides. Pictured in `img/wall-panels.svg`, where wall ③ is out of date for castle stone: since question 24 a two-sided panel has no relief, so relief on both sides is two half panels. A hidden side (against a solid cell, finish 0 by D1) takes the visible side's panel and material, so the face stays one piece. A see-through face is always one piece, from the dominant path (Glossary, Dressing path). |
| Exterior surfaces *(decided 2026-12-13, question 10)* | An exterior side belongs to the dominant path, which ranks enclosure first. A facade belongs to the room behind it, whether a street, a garden or free void lies outside. A balcony's railing belongs to the balcony, not to the street it overhangs, and a garden fence to the garden. Between equally enclosed sides (two streets, two neighbours' gardens), theme strength decides, and one path dresses both sides. An underside belongs to the space above it, because the slab is that space's floor. A builder that knows better sets the face's `Dominant` override. |
| Theme or look changes along a surface (no boundary between: an open passage, a wall run continuing into another theme) | A seam piece on the shared edge, from the dominant of the two sides' paths. This also covers a change inside one theme (a zone border, such as a hall floor meeting bathroom tiles): a seam goes wherever the resolved floor or wall look changes (rules below). |
| Opening between two themes (decided) | One opening asset (frame and leaf as one unit) from the dominant path: its default for the kind and boundary role, or, when the builder sets `Asset`, an asset the builder selected in the dominant path's context. No casing per side: a castle door and a home door are too different for two halves to ever match. A door between a street and a hall is the house's `ExteriorWall` door, whatever the street's theme. The wall fill around a frame smaller than its rect follows each side's dressing path (fill panels), like the faces around it. |
| Notch filler at a mixed corner | Finishes per axis as now (MAP-NOTES D7); the filler asset comes from the dominant path among the owned cells around its edge or vertex. |
| Entity | The anchor's area decides (already the rule); a wall item hung on the castle side of a border wall belongs to the castle. |
| Degenerated intrusion (castle room cut into a flat) | The same rules apply; morphers (07+) may add transition dressing later. Cross-theme assets come from ordinary includes, so no rule changes. Enclosure ranks first, so an outdoor castle courtyard cut into a flat shows the flat's facade and exterior door, while castle rooms still dominate home rooms. |

Examples of dominance and dressing (also the cases for T6's tests):

| Case | Enclosure (first side / second side) | Result |
|---|---|---|
| Facade on a street or on free void | `Enclosed` / `Open` or void | The room's path dresses both sides: one two-sided panel. A door is the room path's `ExteriorWall` door. |
| Balcony over a street | `Attached` above / `Open` below | The balcony dresses its underside (it is the space above and dominant) and both sides of its railing. |
| Balcony over a neighbour's garden | `Attached` above / `Attached` below | The balcony dresses its underside (the space above). |
| Wall between a balcony and a room | `Attached` / `Enclosed` | The room's path dresses the balcony side: it is the facade. |
| Porch under a room | `Enclosed` above / `Attached` below | The room's path dresses the porch's `Underside`. |
| Terrace on a room | `Attached` above / `Enclosed` below | The terrace dresses its floor, the room its ceiling (interior roles). The slab's role is `RoofSlab`. |
| Garden fence on a street | `Attached` / `Open` | The garden's path dresses both sides. |
| Wall between two streets of different themes | `Open` / `Open` | The stronger theme dresses both sides: one piece. |
| Wall between two rooms of different themes | `Enclosed` / `Enclosed` | Each side its own path; boundary type and door from the stronger theme. |
| Bridge over a forest path | `Open` above / `Open` below | The bridge dresses its underside (the space above), whichever theme is stronger. |

![Exterior surfaces: a house with a balcony over a street and the next house's garden, dressed by the review draft's rule and by option B, plus the slab rule for equally enclosed sides](img/enclosure-borders.svg)

**Where seams go** *(decided 2026-12-24, T6)*. A seam lies on a grid edge between two faces in one plane, on each side of that plane by itself, when the resolved material or the panels of the two sides differ. Drawn variants don't count, or looks drawn per piece would put seams everywhere.

- None where a wall, slab or railing stands on the edge on that side, where the two surfaces aren't level (the step divides them already), where either side is buried in solid mass, or where a face is see-through or a railing. Bare solid ground (`Mass`) has no seams.
- Openings: wall fill that reaches the rect's edge counts as wall, so two facades keep their seam beside a window. A plain hole hides nothing, so the floor below it gets its seam, and so does the floor under an arch or door without a threshold, whether it starts right on the floor or a little above *(2026-12-30)*.
- The asset is `Floor` on a slab's top, `Ceiling` on its bottom and `Wall` on a wall, inside and outside alike. It comes from the dominant of the two dressing paths; when that names none, there is no seam. A face's `Dominant` has no say in it.

- **On a threshold** *(decided 2026-12-24, after T6)*: a threshold is either a transition of its own (stone, metal) or continues the floors. Its asset decides: with material slots for both floors (`From = Piece`, `Index` 0 and 1) it continues them. Then, when the two floors' materials differ, their ordinary floor seam lies across it, in the middle of the wall and on its top, one piece per column of the opening it reaches into; the asset is the `Floor` seam of the dominant floor, as without a door. A threshold with a material of its own gets none, nor does one with a floor on one side only or with bare solid ground. Uneven floors don't matter, since the threshold's top is level.
  - Accepted limits: with the door's leaf near one surface, the seam is visible from the other side even when the door is closed. Its ends run into the frame, which hides them while the seam is narrower than the wall. The threshold's two outer edges get no seams.

![Seams between two floors and two facades, and two thresholds: one in a material of its own, one that continues both floors with their seam across it](img/seams.svg)

- **Optional pair overrides** (`ThmTheme.BorderOverrides[otherTheme]`): not proposed. The rules above never need a pair. If a specific pair looks bad, a later revision can add overrides without changing anything else.
- **Note for 05:** the dominance rule holds only if whoever writes a shared face knows both sides: the common parent's builder, or the dominant side's builder. If two sibling builders each wrote their own default, the first writer would win. The same builder sets `Dominant` where the rule picks the wrong side.

## Realization with the catalog

Built in T5: `MapRealizer` *(named by the user's decision; `MapRealizerCatalog` in earlier drafts)*, with its parts in `Realizers/Pieces/`, replaces `MapRealizerPlaceholder`. Seams and door thresholds came with T6. It keeps the incremental scheme of `UNDERTAKING_02.md` Part C (dirty chunks, sources redone, appended pieces, `MarkRealized`) and Part C's panel frame. Three things change: pieces now depend on the theme of the cells around them, the realizer emits keys and finishes from an open set, and models have sides.

- **Dependencies.** Part C redoes a face when the chunk of its side-B cell is dirty, and an opening when a chunk of its side-B cells is. That was enough while pieces ignored ownership. Openings, features and entities have since got wider boxes (03a). Now a face's look depends on the paths of both sides, and for a face on a chunk plane the side-A cell lies in another chunk, so an ownership change there would never redo it. So:
  - a face's dependency box is the cells on both of its sides. So the face pass also visits the neighbouring chunks' faces whose side-A cell lies in a dirty chunk;
  - an opening keeps `OpeningTrims.DependencyCells`, which holds the cells on both sides of its rect and those along its edges, in a wall also the row below, which may be solid ground (`DoorFloors.DependencyCells`; T5 missed that row, *corrected 2026-12-24, T6*), and a feature `DrawnFit.DependencyCells` of its box;
  - a seam's source is `Cells`: the cells on both sides of the two faces it joins, and those of every opening on its edge. A threshold's source is its opening, on whose cells it depends and with which it goes *(decided 2026-12-24, T6)*. The seams across a threshold have `Cells` too: all that the opening depends on, so they are redone with it;
  - notch fillers and entities keep their boxes (they already hold the cells around them); a carried entity depends on its root's box too, as now;
  - a write that changes what cells resolve to without touching the cells (an area's theme, subtheme, zone or tags) must stamp the chunks of every cell the area's subtree owns. Today only `AddArea` sets these fields, but the editor API (MAP-NOTES, Undecided) and morphers will change them. Degeneration needs no stamping: an area's value is written only by `AddArea`, before the area owns cells, and `LilMap.Degeneration` only at the root step, before anything is realized (see Map changes).
- **Keys and finishes.** The placeholder realizer interns its 11 keys (door, four windows, two fillers, three stair shapes, ladder) at the root step, so the string table doesn't depend on where generation stops (Part C). The catalog realizer emits keys and finishes from an open set; interning them while realizing would order the string and finish tables differently in a stepped and a full run. So at the root step the generator interns, in ordinal order, every key the realizer can emit with the world's catalog, and adds every default material to `Finishes`:
  - every default panel (two-sided, half, fill, mass), filler, seam, feature, opening and secret opening, with their `Parts`, `Mirror` twins, `Threshold` and all `Components`, of every theme, subtheme, zone and knob value;
  - `debug.missing`.

  Builders add what they pick (`CatalogEntries`). The realizer only looks keys up.

  Built in T4 (`RealizerEntries`, with `DefaultKeys` shared by `CatalogEntries.AddAsset` and the catalog checks).
- **Theme per cell:** one pass caches the resolved theme path, the merged defaults, the resolved degeneration, and the area that sets the subtheme (the scope area of exterior sides) with its degeneration, per leaf area (D4: "consumers that read a lot cache the resolved value per leaf"). Lookups by cell are owner → leaf → cached entry.
  Cells without a theme count as free void, whether or not their area is `Reserved` *(2026-12-24, T5)*.
- **Panel sides.** Pieces keep Part C's panel frame: local X = U, local Z = V, local Y = the face normal. That rotation sends local +Y to side B on Y faces, but to side A on X and Z faces, because U × V points to minus there (`UNDERTAKING_03.md` already reads side B from the rotated local Y). So assets name their sides in model terms, and the realizer maps them per axis:
  - a two-sided panel: material 0 is its −Y side, 1 its +Y side; the realizer writes each face side's material to the model side facing it;
  - half, fill and mass panels are modelled with their surface towards +Y. Local Y = 0 is the surface of the wall (of the solid cell for a mass panel), where the realizer places them; relief stands out from there and nothing reaches below it. They are never scaled in depth *(decided 2026-12-24, question 24)*. For a side at local −Y, the realizer turns the piece 180° about local Z and moves its pivot to the rect's max-U corner, so the surface faces that side without mirroring;
  - an opening's front is its model +Y side, turned the same way when `LilOpening.Front` lies at local −Y; a `Mirrored` opening uses the asset's `Mirror` twin;
  - a joined row follows its model *(proposed 2026-12-22)*: `Left` is the model's −X end, so the row's minimum-U end takes `Left`, or `Right` when the opening is turned. A `Mirrored` row is the mirror image of the whole row: each end takes the `Mirror` twin of the opposite part, the middle its own twin, and a row whose parts lack twins stays unmirrored. The openings of one row carry the same `Asset`, `Front` and `Mirrored`.
- **Faces** with a boundary and no opening: panel or half panels as in Theme borders, each side's panel looked up in its dressing path's `Defaults.Panels` by the face's boundary type key, then by its kind. The dressing paths depend only on the two sides' cells (for a slab, the cell above is one of them) and on the face's `Dominant`, so the dependency boxes above need no widening. A two-sided panel is scaled in local Y to the boundary thickness; a half panel is placed on its side's surface and not scaled *(decided 2026-12-24)*. A relief half panel facing away from a solid cell is the face's only piece. Pieces carry each side's resolved material. A face without a theme on either side gives `debug.missing`, one between two solid cells nothing *(2026-12-24, T5)*.
  - Two rooms may draw different looks for the same two-sided panel. The face then gets two half panels, one per look; when a side has no half panel, it stays one piece in the dominant side's look *(2026-12-24, T5)*.
- **Rims** *(decided 2026-12-24, question 22)*: panel models are flat, so the realizer draws the thickness of a wall or slab where it shows: at free ends, around holes, at roof edges and at steps between two thicknesses.
  - Each visible rim of a panel or of wall fill gets one strip per side of the boundary: that side's fill panel, turned to face out of the rim, half the thickness wide, with that side's material. When only one side has a finish, both strips take it.
  - A see-through wall may lack a fill panel, since only its two-sided one is required. Then it gets no strips, and that is no error. Wall fill around an opening in it still gives `debug.missing` *(2026-12-24, T5)*.
  - A rim is drawn whole unless it is completely covered, as `HiddenSides` decides. A strip that is only partly buried does no harm.
  - A strip has the same source as the panel or fill it belongs to. A change beside a panel may cover or uncover its rim although the panel itself isn't redone, so the hidden-side step, which already looks at those neighbours, also adds and removes strips. Partial and full realization must give the same strips. Strips come last in the piece list; only those that change are removed or added, so an unchanged chunk isn't stamped *(2026-12-24, T5)*.
- **Hidden sides** *(decided 2026-12-24, question 23)*: the last step computes what is covered, with the key-free `HiddenSides` helper, creates the rim strips from it and writes `LilPiece.HiddenSides`.
  - What covers:
    - panels, half panels and wall fill: the boundary's thickness, or their side's half of it. Relief in front of that covers nothing; since no model reaches below the surface, that leaves no holes *(question 24)*;
    - notch fillers and solid cells: their whole box, as before;
    - an opening's own model and its fixed components on the outline: from the outline to the clear area, as deep as the model (`Depth`, `Place`). The model must be solid along its whole outer edge, or a missing rim shows behind the gap;
    - `Through` components: the edges in `Closes`, through the whole wall;
    - nothing: components with `Moves`, entities, features, seams, dressing, `debug.missing`;
    - see-through walls and railings: only what is see-through too, so panes in a row have no rims between them *(2026-12-24, T5)*.
  - What the marks mean: any side of a notch filler may be marked. On panels, half panels and wall fill the four rims are always marked, since visible rims are pieces of their own, so a consumer that draws unmarked rims never draws one twice. Their large sides are marked when covered. All other pieces, rim strips included, have no marks.
- **Solid surfaces:** a face without a boundary between a solid cell and an open cell gets the `Defaults.Mass` panel on the grid plane, facing the open cell. Its material is the face's finish on the open side when set (cladding, D1), otherwise the solid cell's `Material`, otherwise the `Mass` default finish. The panel comes from the solid cell's path when that cell is owned, otherwise from the open side's.
- **Openings:** `Asset`, or the dominant path's default for the kind and boundary role. The dominant path and the boundary role are those of the face at the rect's min corner, with that face's `Dominant`. Joined openings use the asset's `Parts`.
  - **Frame:** the outline is the rect shrunk by `Inset − Frame` on each side. The frame model is placed on the outline and never scaled in width or height.
  - **Depth** *(decided 2026-12-23, question 21)*: no model with a profile is scaled in depth. There is no field for the kind of opening: `Place` and `Components` (Data model) describe any of them. The two usual cases:
    - *faces and lining* (doors): a front and a back face of fixed depth on the wall's two surfaces, and a plain lining between them that is scaled to the boundary thickness. Each door leaf is a piece of its own *(decided 2026-12-24)*, so the game can swing it without splitting a model: none for an archway, one for a normal door, two for a double door;
    - *fixed frame* (windows): a frame of fixed depth at its `Place`, by default in the middle of the wall *(any place decided 2026-12-24)*. What neither it nor a `Through` component covers of the hole's sides is a reveal. It needs no rule of its own: it is the visible rim of the hole (see Rims), whose strips run through the whole wall behind the frame. So an off-centre frame leaves a deeper reveal on one side. At a joint between two joined openings there is no reveal, though nothing closes that edge. Out of a thinner wall it sticks out, by at most `FrameProtrusion` on each side; a wall too thin for that doesn't get the asset (Selection, Candidates).
  - **Fixed sizes** *(decided 2026-12-22, question 16)*: an opening's piece has scale 1 in width and height, so any shape works, a round arch or a carved frame included, and consumers just place it. What the outline leaves of the rect is wall fill.
  - With `Asset` 0 on a hand-made map, the clear area may differ from the default asset's `Clear` (the map check warns). The model is then placed unscaled, centred in the clear area's width and standing on its lower edge, and wall fill follows the model's outline *(proposed 2026-12-22)*.
  - **Wall fill** *(one rule for the whole rect, decided 2026-12-22, question 17)*: on each side of the boundary's plane, every part of the rect that isn't the frame's outline and isn't covered by a perpendicular slab or wall standing on that side is filled with that side's fill panel (looked up as for faces: boundary type key, then kind, in the side's dressing path), cut to the strip, lying on that side's surface, and carrying that side's face finish. A ceiling over a wall's opening doesn't count as covering *(2026-12-28)*: there the fill goes on behind the slab up to the rect's top, where wall panels end too, so the wall is whole also where a consumer hides the ceiling. So wallpaper on one side and tiles on the other continue through the rect. Consumers should map wall textures by world position, so cut strips don't stretch them.
    - The sides are worked out separately because a margin isn't: a trim is the thickest perpendicular panel over both sides. Under a ceiling slab that ends at a facade, the slab covers the strip above a window inside, and outside the fill closes it. Where the slab or wall does stand, there is no fill, so a 3-row door gets no wallpaper inside the ceiling slab.
    - `OpeningFillers` works this out, with the geometry it had in 03a (coverage per side, splits on grid lines and finishes, the lower id filling a square two openings share), around the outline.
  - Under a frame without a bottom part (`Frame.MinV` 0, a door), the band below the outline is floor slab and threshold, not wall. On a side with a floor it gets no fill. On a side without one (a door to free void) it is filled up to the floor top of the other side, so the facade goes on below the door. This goes column by column: one without a floor is filled up to the lowest floor top of both sides, where the threshold starts (T5 took the highest, which would overlap it; *corrected 2026-12-24, T6*), and solid ground below counts as a floor. With no floor on either side the band is ordinary wall fill *(2026-12-24, T5)*. A threshold seam covers the rest: it spans the outline's width and the boundary's whole thickness, reaches from the lower floor top up to the clear area (about 1.5 cm between equal floors, more between uneven ones), and is there whether or not the floors differ. There is none when that height is 0 or no side has a floor.
    - Its asset is the one the door's asset names (`ThmAsset.Threshold`), otherwise the `Threshold` of the door's dominant path, `Dominant` included. When neither names one, or the one that decides says `none`, there is no threshold: the gap stays open and the floors meet in the middle of the wall as if no door stood there *(2026-12-30; a stand-in before)*. It is scaled along all three axes, so the asset must stretch along them (a catalog error otherwise). It stands and turns like the door's model; material 0 is that of the floor behind the door, 1 that of the floor before it, and when one side has no floor both are the other's *(decided 2026-12-24, T6)*.
    - Without either it is `debug.missing`, since the gap would be a hole through the wall *(decided 2026-12-24, T6)*. So is one the asset names wrongly: the theme's doesn't replace it, so the mistake shows.
  - Accepted limit: the fill is a plain panel surface. A castle door that wants relief around it uses a frame reaching the rect's edges.
  - Notch fillers treat a rect edge covered by wall fill as a wall edge.
  - **Secret openings** (`Secret` set) with `Asset` 0 take the dominant path's `SecretOpenings` default; a builder choosing one itself picks an asset tagged `g.secret`. Frame and fill rules are unchanged.
  - **Holes:** a `Hole` with an `Asset` (05's forced elevator door) is realized like any opening. With `Asset` 0 it gives no piece, frame or fill, even when the theme has a default for holes, and is not an error: the missing face is the hole. Trims and notch fillers must know whether a hole is drawn, and builders use them without knowing the theme; a ladder's hole would get a frame too. The catalog checks warn about a default of the kind `Hole` *(2026-12-24, T5 and T6)*. The wall fill's geometry (`OpeningFillers`), `NotchFillers` and `OpeningTrims` skip such holes; one with an `Asset` counts as a panel there. Any other kind without a default gives `debug.missing`.
- **Opening dressing** *(decided 2026-12-20, 05's feedback F7)*: `LilOpening.DressingFront` and `DressingBack` (interned asset keys, 0 = none; front is the side `Front` names) each give one piece, whose source is the opening, so it is redone and removed with it.
  - The piece's frame is the clear area's: along stretched axes it is scaled to the clear width or height; along the others its pivot sits at `Anchor`. In depth the pivot lies on the boundary's surface on its side (half the thickness from the plane), local +Y away from the wall; the back side is turned 180° about local Z, as half panels are, so no model is mirrored.
  - Joined openings: each opening keeps its own dressing; a dressing with `Parts` uses the part the opening's links select, otherwise each opening is dressed alone. A `Mirrored` opening uses the dressing's `Mirror` twin when it has one.
  - Look only: dressing never changes what passes. Builders pick it (05), so it isn't a default; `CatalogEntries.AddAsset` interns it with its `Parts` and `Mirror`. A key that isn't a fitting `Dressing` asset gives `debug.missing`.
- **Entities:** key = type key (an asset); variant = the entity's `Variant` when set, otherwise drawn as in Selection. Every drawn variant uses its scope area's degeneration; defaults don't depend on degeneration. Reservations are skipped as now. A type the catalog lacks keeps its own key with the base look, which says more than `debug.missing`; the map checks report it. A `Variant` the asset lacks gives the base look *(2026-12-24, T5)*.
- **Features** *(decided 2026-12-20, 05's feedback F5)*: the asset is the dressing path's `Defaults.Features` entry, by shape, then by kind; defaults bypass selection, so the key set stays known at the root step. The dressing path is that of the area owning the feature's base cell (where one steps on: for stairs the minimum cell of `StairRules.Ends(…).Lower`, since stairs climbing towards −X or −Y start at the far side of their box; otherwise the box's minimum corner). Size and position are computed as the placeholder does today (`StairRules`, the outer and inner boxes, `DrawnFit`); the asset gives the key and model, scaled along its `Stretch` axes. No default, or one that doesn't fit the kind, shape or box, gives `debug.missing` (below), never an exception. A ladder's `Hole` opening has no asset, so it gives no piece (see Openings, Holes). *(To be extended in 05's P6, decided 2026-12-26: `LilFeature.Asset`, a key a builder may set; 0 keeps this default.)*
- **Notch fillers:** unchanged geometry (`NotchFillers`), with the filler asset from the dominant path and resolved materials. `NotchFillers` reads raw face finishes and takes 0 for "no finish" when it chooses a box's finishes, so resolving 0 afterwards would be too late: it takes a lookup that gives a face side's resolved finish. The gaps it follows can read a face just beyond the boxes it searched before, so those boxes are one cell wider towards −X and −Y *(2026-12-24, T5)*.
- **Seams:** found on the edges between faces whose resolved side look differs (where: Theme borders), plus the threshold under every doorway (its size: Openings, frames without a bottom part) and the floors' seam across it when it continues them.
  - Model *(decided 2026-12-24, T6)*: one piece per edge, 1 m long and never scaled. Local X runs along the edge, +Y away from the surface, and the pivot lies on the surface at the edge's lower end. Material 0 is that of the surface toward −Z, 1 that toward +Z.
  - An edge with openings around it belongs to the one with the lowest id, so partial and full realization give the same seams.
  - A piece whose position would lie outside the coordinate limits is left out: seams, doors and rim strips on the outermost planes used to throw *(2026-12-24, T6)*.
- **Textures** *(decided 2026-12-24, 03b's feedback B4)*: the library never reads them (`ThmMaterial.Params` are opaque), but the editor app and the game must agree on what they mean. The conventions are 03b's:
  - green points up in normal maps; maps made for DirectX or Unreal need it inverted;
  - only the colour image is sRGB. Normals, roughness (0 = mirror, 1 = matt), ambient occlusion and the others hold plain values;
  - stretching a panel distorts its normal map: Stride multiplies the relief by 1/width, so it is 10 times too strong on a 0.1 m strip. Fill panels and rim strips have any size, so a consumer with normal maps needs a shader that divides the scale out, as 03b's does, or flat maps on them.
- **Without a catalog** (a world built by hand with none, in data-layer tests only), realization is skipped. Whoever wants pieces from a hand-made map passes a catalog, usually the debug one: realizer tests and the Pictures tool. A missing asset or default never throws during generation: the realizer emits a key the consumer shows as an error box (`debug.missing`), and the map catalog check reports it. The box stands where the missing piece would, with its rotation, and has the size as its scale; it covers nothing *(2026-12-24, T5)*.

## Validation

- **Catalog checks** (`ThemeCatalogValidation`, public), with a new `EnIssueCode` range 500–599 (added to the ranges in the enum's remarks).
  - `Validate(assets, degeneration, themes)` takes the parts, so an editor can list the problems of a catalog that can't be built; `Validate(catalog)` checks a built one, such as a loaded world's snapshot *(proposed 2026-12-22)*.
  - Issues need a subject: `LilIssueSubject` holds only graph and map ids today. It gains the kind `Catalog` with a string `Key`, the path of the entry (`assets/home.tv.crt`, `home/zones/bathroom`).
  - **Paths** *(decided 2026-12-24, T2)*: `assets/<key>`, `materials/<key>`, `boundaryTypes/<key>`; `degeneration` and `degeneration/assets/0`; `<theme>`, `<theme>/subthemes/<key>`, `<theme>/zones/<key>`, `<theme>/knobs/<key>/<value>`, `<theme>/assets/2` (an include by its place in the list, from 0), `<theme>/defaults` and the same under a subtheme, zone or knob value. So `assets`, `materials` and `degeneration` can't be theme keys. A theme without a key is `(no key)`.
  - **No stages** *(decided 2026-12-24, T2)*: every check always runs, over copies sorted by key, so the order of issues doesn't depend on the input's. A check skips what another already reports: a missing key isn't also "doesn't fit".
  - **No cap** *(decided 2026-12-24, T2)*: `Validate` lists everything. A null inside the data throws, as in `Create` (T1).

  The checks:
  - tags (on assets, materials, variants, includes, `Prefer` and `Exclude`): not valid under `TagNamespaces`, or in `s.`, which only areas carry (errors, F11);
  - keys (of assets, materials, boundary types, themes, subthemes, zones, knobs and knob values): not in the grammar of a tag's name, which is lowercase letters, digits and `_` in segments separated by dots; keys, unlike tags, may also hold `#`, for colours, and capitals, for readability *(2026-12-25)*; material slot names come from the model, so they only mustn't be empty; two theme files with the same `Key`, in any mix of upper and lower case (duplicates within one file are already rejected when parsing). Each table has its own keys, so a boundary type and an asset may share one (`debug.geo.wall`);
  - references to a missing asset, material, boundary type, theme, subtheme, zone or knob value, including a knob `Default` that isn't one of its values;
  - an asset without a `Kind` (`None`), or whose `Kind` doesn't match its fields (an entity without a box, or with one that has a size but without occupancy (a marker, whose box is a point, may claim nothing), a panel without `Fits`, a `From = Piece` slot index out of range or on an `Entity` or `Opening`, `Parts` or `Mirror` naming anything but an `Opening` asset of the same kinds, `Clearance` on anything but an `Entity`, `OpeningClearance` on anything but an `Opening`);
  - an invalid box (the D10 rules), clearance boxes included; a `Feature` without a box; a clearance without occupancy (it would claim nothing, D11), or one whose box overlaps the asset's own box (the item would collide with its own reservation); an opening clearance depth that is negative or not finite;
  - weights and factors not positive (only a theme's `Weight` may be 0); a degeneration bound negative or not finite, or `MinDegeneration` above `MaxDegeneration`;
  - every theme with `Weight` 0 (a warning: `Execute` can't generate a config from such a catalog);
  - a `ComponentMismatch` outside 0–1 (an error); a component, part or mirror twin with variants, but not as many as its opening asset, since looks are matched by number (a warning) *(decided 2026-12-24)*;
  - an alternative of a component *(2026-12-29)*: everything that is checked for the component's own asset (it exists, is an `OpeningPart`, has a `Depth`, stretches if it is `Through`, has a `Box` if its hinge is off the anchor, has as many looks). Errors besides: a `Weight` that isn't above 0, the same asset twice in a component, an unknown scope. A mirror twin needs as many alternatives as its counterpart, with the same weights, tags and scope, or a mirrored door would get another part;
  - a `Relief` that is negative or not finite, or on anything but a `HalfPanel`; a fill or mass panel with relief (errors); a default half panel whose `Relief` is deeper than the `FrameProtrusion` of a default opening of the same theme, since it would stand in front of the frame (a warning) *(decided 2026-12-24)*;
  - a default threshold that doesn't stretch along X, Y and Z (an error), and a default opening of the kind `Hole`, which is never used (a warning) *(decided 2026-12-24, T6)*;
  - an opening's `Threshold` that isn't a `Seam` asset or doesn't stretch along X, Y and Z (errors), or that is never used because the frame has a lower edge (a warning) *(2026-12-24, after T6)*;
  - a default panel that doesn't fit the boundary type key or kind it is listed under, a default fill panel that doesn't stretch in X and Z, a default opening asset that doesn't fit its opening kind and the boundary kind of its boundary role, or a default secret opening without the `g.secret` tag;
  - a `Dressing` asset without `Fits`, with `Fits` other than opening kinds, with an `Anchor` outside 0–1, or with `Parts` or `Mirror` naming anything but a `Dressing` asset; `Anchor` on any other kind *(decided 2026-12-20, 05's feedback F7)*;
  - an entity's moving part that neither slides nor turns, turns by more than 180 degrees, has numbers that aren't finite, names anything but an `EntityPart`, or sticks out of the entity's box while closed (`CatalogMovingPartInvalid`) *(2026-12-31)*;
  - a place at which an entity holds something (`CatalogHoldInvalid`) outside its box, without a tag, or whose tag belongs to an asset that isn't an `Entity` with `Body` occupancy; a tag that no asset has (`CatalogHoldUnused`, a warning) *(2027-01-01)*;
  - a color set *(2027-01-01)* without colors, with one that isn't `#rrggbb`, or used by a material of a wall, floor, filler or seam, as a default finish or by an asset (`CatalogColorSetInvalid`); a weight that isn't above 0; a `color` that names no set, which also finds a forgotten `#` (`CatalogReferenceMissing`); a set that no material names (`CatalogColorSetUnused`, a warning). The check of a map against its catalog refuses such a finish too (`MapFinishColorSet`);
  - a texture set *(2027-01-02)* without pictures, without a size, with a picture that lies outside the image or has no size, or used where a color set may not be (`CatalogTextureSetInvalid`); a weight that isn't above 0; a `textureSet` that names no set (`CatalogReferenceMissing`); a set that no material names (`CatalogTextureSetUnused`, a warning). As a finish in a map: `MapFinishTextureSet`;
  - a wear set *(2027-01-02)* without a loss, with a number out of range or a text that is no color (`CatalogWearSetInvalid`); a `wear` that names no set (`CatalogReferenceMissing`); a set that no material names (`CatalogWearSetUnused`, a warning);
  - a version for walls (`CatalogWallVersionInvalid`) with only one of `VersionOf` and `NeedsWalls`, of an asset that is a version itself, for the same walls as another version of the same base, or that differs from its base in `Tags`, `Box`, `InnerBox`, `Occupancy`, `RestFaces`, `Mount` or `Clearance` *(2026-12-31)*, or with a box it collides by that isn't within one of its base, a solid one within a solid one *(2027-01-02; before, `MapCollisions` had to be equal)*;
  - an `Opening` asset without `Depth`, or an `OpeningPart` without one that is used other than as `Through`; a `Depth` that isn't positive and finite, or on any other kind; `Place` `Through` on the asset itself; a component naming anything but an `OpeningPart`; `Closes` on a component that isn't `Through`; an `Anchor` outside 0–1; `Components`, `Parts` or `Mirror` on an `OpeningPart` *(decided 2026-12-24, question 21)*;
  - the assets of one `Parts` differing in `Place` or `Depth`, since the frame would jump at the joint (a warning) *(decided 2026-12-24)*;
  - an `Opening` asset without `Fits`, `Clear` or `Frame`, a `Clear` with a non-positive value, or `Fits` on an `Entity`, `Filler` or `Seam` asset;
  - an `Opening` asset whose `Clear` doesn't reach the default minimum for its kinds (`CnfValidMapOpt`: 0.6 × 1.7 m to walk, 0.5 m to crawl, 0.1 m of glass), since every use would fail with `MapOpeningTooSmall` (a warning). A doorway or arch is measured to crawl when its outline fits in one row (1 m), otherwise to walk; assets named in another's `Parts` are exempt, since only the whole row counts *(decided 2026-12-24, T2)*; a `FrameProtrusion` outside 0 ≤ x < 0.5, or on any other kind (an error);
  - stacking data: a surface outside the asset's box; a surface with more or less than one face; surfaces on an asset without `Body` occupancy; surfaces, rest faces or an inner box on anything but an `Entity`; an inner box outside the box (errors); a surface whose `Face` is neither `Bottom` nor among the asset's resolved rest faces, since it can never be offered (a warning);
  - a `Defaults.Features` key that is missing, not a `Feature` asset, or not fitting its kind or shape (an error). A theme needn't cover every kind: one without stairs is valid;
  - a `ThmSubthemeGraph` with `NodesMin` < 1 or `NodesMax` < `NodesMin`; a `ThmZoneGraph` with a negative or non-finite size, or `RelSizeMax` < `RelSizeMin` (errors);
  - a spot light without `Direction` or with an `Angle` outside (0°, 360°); a light `Color` that isn't `#RRGGBB`;
  - a theme without defaults for any role a builder may leave 0 (a warning). One warning per subtheme (or for a theme without subthemes) lists everything missing with the default knob values *(decided 2026-12-24, T2)*:
    - a finish for every surface role, `Mass` and `Filler`;
    - a boundary type for every boundary role, and panels for each of those types: a half panel and a fill panel, or a two-sided panel where the type is see-through;
    - not expected where neither the subtheme nor any of its zones is `Enclosed`: the finishes `WallInterior` and `Ceiling`, and the boundary types `InteriorWall` and `RoofSlab`. Openings, seams and features are never expected, thresholds neither *(2026-12-30; they were since T6)*;
  - an include with neither `Keys` nor `Tags`, or with `Exclude` but no `Tags` (errors), or whose tags match nothing (a warning). `Keys` and `Tags` may be used together: either admits an entry, and `Exclude` limits only the `Tags` part *(decided 2026-12-24, T2)*;
  - in `_degeneration.json`: a degeneration include whose `MinDegeneration` isn't above 0, or whose `Themes` names an unknown theme (errors); a `FullDegeneration` that isn't positive, or a `StartDegeneration` that is negative or not below `FullDegeneration` (errors); decay factors fall under the factor check above;
  - a knob value whose `Exclude` empties a normal include, e.g. the include `o.home, t.tv` matching nothing with `era = soviet` (a warning);
  - a default, resolved with a knob value, that carries a tag the knob value excludes. Example: home's default `Door` in `InteriorWall` is tagged `c.modern`, which `era = soviet` excludes, so the knob value should override that default (a warning). It is checked per subtheme, zone and knob value, with the other knobs at their default values. These checks of merged defaults, and the one of `Relief` against `FrameProtrusion`, report each problem once, with the first place it occurs *(decided 2026-12-24, T2)*.

  Added with T2 *(decided 2026-12-24)*, errors unless noted:
  - an undefined enum value or flag, and a `CatalogVersion` other than the library's. JSON can't contain either; data built in code can;
  - a boundary type `AddBoundaryType` would refuse: kind `None`, or a thickness not above 0 and below 1 m;
  - a theme without `Builder`, or a subtheme with an empty one. Whether the name exists is 05's check;
  - `Fits` that fit nothing: a `Panel` without boundary types and kinds, a `Dressing` without opening kinds, an opening kind with an empty list of boundary kinds. A `HalfPanel` may lack `Fits`: it covers no boundary and serves only as the `Mass` panel. A `Feature` that names no kinds or shapes fits any;
  - material slots: without a name, two with one name, `Fixed` without a material, `Piece` with one; a variant naming a slot the asset lacks, or a `Piece` slot;
  - a `Stretch` the kind doesn't allow: panels `Y`; half panels none, or `X` and `Z`; fillers all; dressings `X` and `Z` at most; `OpeningPart` `Y` at most; entities and openings none. Seams and features are free. A component used as `Through` has to stretch along `Y`;
  - a `Mirror` twin that differs in `Clear`, `Frame` (left and right swapped), `FrameProtrusion`, `Depth`, `Place` or `Fits`, since it stands in the same hole;
  - a `Mirror` twin whose own `Mirror` names a third asset (`CatalogMirrorDiffers`) *(decided 2026-12-24, T3)*;
  - two pieces of an opening on its outline at the same `Place`: its own model and the components without an `Anchor`, `Through` aside. They always overlap, so the asset would fit no wall (`CatalogComponentInvalid`) *(decided 2026-12-24, T3)*;
  - a default boundary type whose kind doesn't match its role (`InteriorWall` needs a `Wall`), and a see-through type listed in `ByType` without a two-sided panel;
  - `Hub` or `DeadEnd` outside 0–1; a light's `Intensity` or `Range` negative or not finite, or an offset that isn't finite.

  Building a `ThmCatalog` runs these checks: `Create` throws an `ArgumentException` with the first 20 errors and the count of the rest; warnings pass. The world reader is the exception: it builds indexes only (decision 10), with the internal `ThmCatalog.CreateUnchecked` *(decided 2026-12-24, T2)*.
- **Map against catalog** (stage 4 of `LevelMapValidation.Validate`, built in T6 (`MapCatalogChecks`); it runs when the world has a catalog, `LilWorld.Meta.Catalog`, and the stages before found no error), with its own map issue codes 370–399. It only reads the map, and a catalog loaded with errors gives issues, not exceptions. Errors unless noted *(severities decided 2026-12-24, T6)*:
  - every playable leaf resolves to a non-zero theme, every resolved theme, subtheme and zone exists in the catalog (from MAP-NOTES), and the zone is allowed by its subtheme's `Zones`;
  - a zone with no subtheme applying, when its theme has subthemes (an error) *(decided 2026-12-24, T4)*. Without a catalog, `MapAreaThemePathInvalid` only requires a theme: zones belong to the theme, and a theme may have no subthemes, as `debug` has none;
  - every entity type used by a live non-`Reserve` entity is an `Entity` asset with the same box and occupancy. Reserve is a kind of the entity, not of its type (D11), so the check goes through the entities. One issue per type;
  - every piece key is an asset, one issue per key. Pieces with `debug.missing` are a warning, because the level can still be played. The type of an entity reported above isn't reported again;
  - every opening `Asset` fits its opening's kind and boundary kind, each `Inset` margin is at least the trim (`OpeningTrims`) plus the frame width on that side, so no frame reaches into a perpendicular slab or wall (F9; a doorway's bottom, without a frame, keeps the threshold rule; for joined openings, the frame of the part the links select), the clear size equals its `Clear`, within rounding, and the asset isn't too deep for the boundary's thickness (Selection, Candidates) (errors). With `Asset` 0, the same checks against the resolved default asset give warnings, and so does a theme without a default for the opening. The existing warning `MapOpeningInsetCovered` compares the inset with the trims alone and needs no catalog, so it stays, and both may report one opening;
  - an opening whose `FrameProtrusion` differs from its asset's, or a joined row whose openings differ in `Asset`, `Front` or `Mirrored` (warnings);
  - a secret opening whose asset lacks the `g.secret` tag (a warning);
  - a dressing key that isn't a `Dressing` asset fitting its opening's kind (an error) *(decided 2026-12-20, 05's feedback F7)*. A dressing on a secret opening is an error too (the disguise is the opening asset); that check needs no catalog (built in T4);
  - an entity `Variant` beyond its type asset's variants (an error). A `Reserve` entity with a `Variant` and a negative one are errors too; that check needs no catalog (built in T4);
  - a face `Dominant` set on a face without a boundary (an error, like finishes there; it belongs to the geometry checks, which run without a catalog: `MapFaceOpenDominant`), or naming a side whose cell resolves to no theme (a warning; the realizer ignores it); the faces of one opening's rect with different `Dominant` values (a warning);
  - every finish is a material.
- **Degeneration** (a map check that needs no catalog, `MapDegenerationInvalid`, built in T4): `LilMap.Degeneration` and every area's `Degeneration` must be finite and at least 0 (errors).

## Config

*(Decided 2026-12-13, open question 14.)* The config step decides what kind of level it is (which themes, which knob values); the map step decides where each part goes (decision 9).

`CnfStyle`:
- `Themes: CnfStyleTheme[]`, one entry per theme, each with:
  - `Theme` (key; a theme appears at most once);
  - `Weight` (> 0): its chance when the root builder picks a group's theme;
  - `Subthemes` (subtheme key → weight > 0): the subthemes the root builder may pick; empty = all of the theme's subthemes, by their own `Weight`;
  - `Knobs` (knob → value). A knob not named takes its `Default`: knob values are never drawn after the config step.
- Knob values are per theme, so level-wide (decision 6). An area stores its theme and subtheme, not a config entry, so the realizer and builders find the knob values by the theme key. Two entries of one theme with different knob values couldn't be told apart.
- An empty list means every theme in the catalog whose `Weight` is above 0, by its `Weight`, each with default knob values (for hand-written configs).
- `CnfStyle.Validate()` checks only its shape (a duplicate theme, a weight not positive). `LevelGenSession.Start` checks it against the catalog (unknown theme, subtheme, knob or knob value → `ArgumentException`). `Start` also checks the builder names of every theme and subtheme in the catalog, not only those the style lists (the world keeps the whole catalog, decision 10), against the builder registry; an unknown name → `ArgumentException` naming the theme, subtheme and builder. The catalog checks can't do this, since the registry is library code. The builder-name check comes with 05's P1, which reworks the registry. *(Changed 2026-12-26 in 05's review: the check belongs to the root builder, through `FindCatalogProblem`. Only `level` makes it, from 05's P8 on, for the themes the style can draw. Otherwise home's catalog, written in H3, would block every start until its last builder exists.)* Loading checks neither, but `Restore` checks both, as `Start` does; the builder names only until the map phase is over (decision 10). In a context built by hand, an unknown name fails the map step with `BuildFailed` naming the builder, never a silent fallback.
- Settled with T7 *(2026-12-24)*: `Subthemes` and `Knobs` are kept in key order, so the same style always gives the same saved bytes; the order of `Themes` stays as given. Two styles with the same content are equal. The check against the catalog reports one problem at a time, naming the place and the known values.

**What a builder needs from the catalog** *(decided 2026-12-24, found in T4)*. The placeholder asks for fixed names: theme `debug`, zone `outdoors`, and its own boundary types, finishes and assets. A catalog without them (only `home`, say) would fail in the middle of the map phase. So:
- A builder names the entries it can't do without; none by default. A builder that picks by tags and theme defaults needs none.
- `LevelGenSession.Start` checks the root builder's entries against the catalog. A missing one → `ArgumentException` naming the builder and the entry. `Restore` refuses the same way, until the map phase is over.
- Only presence and kind are checked (an asset of the right kind). An entry changed so that it no longer works, such as a door too big for its place, still fails the map step.
- Whoever wants the placeholder passes `DebugThemeCatalog.Create()`.
- Rejected: adding the debug entries to every catalog (the world wouldn't hold the catalog it was given, saves would grow, and `debug` could be drawn as a theme); falling back to the built-in catalog (the map would have keys its own catalog doesn't know, against decision 10); a placeholder that picks from any theme (a small home builder, no longer fixed and predictable).

`LevelGenConfig.Execute(PropMain, ThmCatalog)` fills `CnfStyle` (`StyleResolver`, with its own sub-seed as now):
- **Themes:** one theme with `ManyThemes` off; with it on, up to `GroupCount` different themes. They are drawn by `ThmTheme.Weight` without replacement, from the themes in key order; a theme with `Weight` 0 is never drawn. Each listed theme gets entry weight 1, since the draw already used the theme weights. Fewer themes than groups is fine: themes repeat across groups (decision 9).
- **Subthemes:** left empty. The root builder picks them at map time, because whether a group suits a mansion or a block depends on its size in the graph.
- **Knob values:** every knob of every listed theme, drawn by `ThmKnobValue.Weight` in knob key order and written out explicitly.
- `StyleResolver` needs the group count, so `ConfigGenerator` resolves the graph's `CnfProcNodeStyleOpt.GroupCount` first. Each resolver has its own sub-seed, so the order changes no result.
- Deterministic for the same `PropMain` (with a text seed) and the same catalog. A catalog without any theme whose `Weight` is above 0 → `ArgumentException`, and so is one with errors.
- Theme and knob weights become whole numbers for the draw as asset weights do (× 100, rounded, 1 to 1,000,000) *(2026-12-24, T7)*.

Why in the config step:
- Knob variety: without it, every generated level would use each theme's default knob values.
- The realizer and every builder read knob values from the config anyway. Picking them at map time would need them stored in the world or re-derived everywhere.
- The config shows the level's style ("home, era = soviet"), and the editor can change it and generate again ("the same level, but modern").
- It follows the existing pattern: resolvers turn properties into concrete values, as `GraphResolver` already draws the group count. Theme fields in `PropMain` (a preferred theme) can come later without an API change.

## Editor app (T8)

What must change in the editor app (`lil-level-editor`) so that it works with the library as T7 left it. Checked 2026-12-24 against both code bases, before T8.1. Paths starting with `Services/`, `Ui/` or `Extra/` are in `LostInLimbo.LevelEditor.Game`; `Conversion/` and `Realizers/` are in `Services/LevelReal/` there. How the two realizers work is in `UNDERTAKING_03.md` and `UNDERTAKING_03b.md`.

Decisions *(2026-12-24, user's decision)*:

- **Door leaves are drawn closed**, as the library places them, without a switch. One can no longer look through a doorway.
- **What a piece looks like follows from the kind and sizes of its asset** in the world's catalog, not from its key. Keys stay only for shapes of their own (spawn marker, stairs, ladder) and for textures. So a real theme shows up as boxes of the right size and colour without an editor change, not as error boxes.
- **Only the built-in debug catalog.** Editing the style and opening catalog files wait for 05's real theme (Non-goals).

### Package and API

- Library 0.0.42, with T1–T7, is packed and the editor refers to it already. Until T8.1 the editor didn't compile with it: six errors in three files.
- `Services/LevelGen/LevelGenService` keeps one catalog, `DebugThemeCatalog.Create()`, shows it as `Catalog`, and passes it to `LevelGenConfig.Execute` and `LevelGenSession.Start`. A continued import keeps the catalog of its own world. `Start` throws `ArgumentException` for an unusable catalog or style; the service catches and logs that already.
- `Ui/Gum/App/LevelGen/Helpers/ImportedFormSettings` calls `Execute` twice to find out whether the form can reproduce an imported map. The question is whether a new run gives the same map, and a new run uses the service's catalog, so `Execute` gets that one and not the map's. If the map's `Meta.Catalog` has other content or is missing, the map counts as not reproducible, too *(corrected with T8.1's plan, 2026-12-24)*. Catalogs only compare by reference, so `CatalogContent` compares their JSON.
- `Conversion/FillerPieceReader` reads `LilPiece.Finishes`, which is `LilPiece.Materials` now.
- `.lilmap` files saved before T1 no longer load. They aren't converted: the format doesn't matter before Early Access.

### The catalog in the realizers

- The catalog is that of the world drawn, `world.Meta.Catalog`, never the service's: a loaded world may have another one. `LevelRealService` has the world at hand wherever it draws and passes the catalog on in `RealizerContext`.
- **Error box:** `debug.missing`, a key the catalog lacks, and every piece of a world without a catalog. A piece whose asset is of a kind that doesn't suit its source is reported as broken, as today. An entity type the catalog lacks keeps its own key; its box is in the map, so it is drawn as that box in the error colour.
- **Pivot of `debug.missing`:** its scale is its size. `UnknownPieceLayout` has it right for faces, openings and fillers. For features the pivot is the middle of the lower −Y edge, not the centre. A seam's stand-in can't be told from a filler's; it is about 1 cm thin, so that doesn't matter.
- **Material of a slot** (`ThmMaterialSlot`): `Fixed` names a material key; `Piece` takes number `Index` of `LilPiece.Materials`, an index into `map.Finishes`, 0 = none; `Wall` *(2027-01-01)*, for entities only, takes number 0, the finish of the wall it touches, and the slot's `Material` when that is 0. If the piece's `Variant` is i ≥ 1, `Variants[i − 1].Materials` replaces the slot's key when it names that slot (for `Wall`, only the one it names itself).
- **Slot of a side** *(T8.2)*: the side of a panel, half panel or filler with material number n takes the slot that reads number n from the piece. Without one it takes the first `Fixed` slot, so a panel with one material of its own has it on both sides. An asset without slots gets the colour for "no finish".
- **Colour:** the material's `Params["color"]`, `#RRGGBB`, or a color set *(2027-01-01)*, from which `MaterialColorSets` takes the color by `LilPiece.SetSeed`. The debug catalog has today's colours, so nothing changes by this. A material without it gets the colour for "no finish", one the catalog lacks the error colour, as unknown finishes do today. Hand-made finishes (`debug.fin.custom.#rrggbb`) are materials too: the Pictures tool saves them in the map's catalog, and nobody else parses the key *(2026-12-25)*.
- **Textures** are the editor's own: `SurfacePatterns` chooses them by the pattern name in the material's `Params["pattern"]`, with an optional repeat size in metres in `Params["patternSize"]` *(2026-12-25)*; the editor's catalog files name one for each of `debug.fin.*` and `debug.mat.*` that has an image. The extra surfaces of stairs and ladders (step edges, rungs) stay. A material without a name gets the plain pattern in its colour; no key stands for a pattern *(2026-12-25)*.

### Pieces by kind

Local axes, +Y forward and Z up. "Scale" is the piece's, already applied to the sizes given.

| Kind | Pivot | Shape | Materials |
|---|---|---|---|
| `Panel` | the face's minimum corner, on the plane | 1 × scale Y × 1, centred in Y | M0 on −Y, M1 on +Y |
| `HalfPanel`: half panels, wall fill, rim strips, surfaces of solid cells | the lower corner at its −X end, on the surface it covers | one surface at Y = 0 facing +Y, scale X × scale Z; `Relief` isn't drawn | M0 |
| `Filler` | the minimum corner; never rotated | scale X × Y × Z | M0, M1, M2 for the sides across X, Y, Z |
| `Seam`, thresholds included | on the edge, at its lower end; a threshold's at the lower corner at its −X end, in the middle of the wall | the asset's box times the scale | as its slots say: M0 toward −Z and M1 toward +Z; for a threshold the floor behind the door and the one before it |
| `Opening`, `OpeningPart` | see Doors and windows | | its slots |
| `Dressing` | in the clear area, on the wall's surface | the asset's box times the scale. Without a box: along stretched axes from 0 to the scale, along others a 10 cm marker around the pivot; from the surface to 2 cm beyond the `FrameProtrusion` of the opening's own model *(T8.4)* | its slots |
| `Feature` | as the asset's box says | straight stairs and the ladder by key, as today; any other as the asset's box times the scale (U-turn and spiral stairs too, until they get shapes) | its slots |
| `Entity` | its own | as today: the box from the map's entity types, shelves, spawn marker, facing tab | its slots |

- **The materials on the piece are resolved.** The face may have finish 0 (the theme's default) while the piece has the material to draw, so nothing is read from the face any more. That includes whether it is open: the surface of a solid cell has no boundary there either. Broken are a source that doesn't suit the kind, a size that isn't positive, and a material or variant number out of range *(T8.2)*. The thickness is the piece's scale along Y.
- **Wall fill and rim strips are half panels like any other,** so they need no code of their own. A rim strip has the source of the wall or opening it belongs to, but stands across it.
- **Fillers:** `debug.geo.filler3` is gone. The placeholder realizer compares the three materials to choose between the plain cube and the one with three.
- **As cubes** (placeholder realizer), a one-sided surface is a thin box behind it, 1 cm deep. It also stands out by 1 mm, so a rim strip doesn't flicker against the wall's cube, which ends in the same plane.
- **Settled with T8.4:**
  - A seam is made for cells or, as a threshold, for an opening. Without a box it is a strip 6 cm wide and 1 cm high along the edge. With two materials it is split at the edge; when its slots only read one side, it has that material on both.
  - A dressing without a box stands out beyond the frame because a door's closed leaf may reach as far out as its frame and would hide it. A plain hole has no model, so there it is 2 cm deep.
  - Stairs and the ladder take their place and size from their asset's box, so its pivot may be anywhere. Step edges and rungs follow the material of their piece.
  - An entity, feature or dressing has the colour of its first slot, the variant's if it has one. An entity's facing tab is the same colour, darker; things lower than 2 cm, like a carpet, have none.
  - The error box of an entity is its box in the map, also when the catalog lacks its asset or the world has no catalog.
- **Reservations** have no pieces. Their keys in the debug overlay are new, `reserve.clearance.cells.1x1x2` and `reserve.clearance.<asset key>.<number>`; `ReservedBoxes` reads any key, only the example in its comment is old.

### Doors and windows

The biggest change, and the one that fails quietly: the code compiles and draws nonsense.

- **An opening's piece has scale 1** and its pivot at the lower corner of its frame's outline. `Conversion/OpeningPieceReader` takes the size from the scale, so every door and window would be drawn 1 m wide and high, or not at all when that doesn't fit its rect. Clear size, frame and depth now come from the asset (`Clear`, `Frame`, `Depth`, `FrameProtrusion`).
- **A door is several pieces**, all with the opening as their source: its own model (the front face), the back face, the lining, the leaf, the threshold, then wall fill and rim strips. Each is drawn by itself.
- **Finding what a part belongs to:** an `OpeningPart` piece only has its key. Its place, its anchor and the size of its opening are with the asset of the opening's own model:
  1. of all pieces in the map with the same opening as their source, take the one of the kind `Opening`;
  2. take the entry of its asset's `Components` that may have the part's key, as its own asset or as an alternative *(2026-12-29)*. The pieces of an opening are in the order of its components, so each takes the next free entry that fits; when none follows, any free one, because a map made by hand can have another order.
  - `LilOpening.Asset` won't do instead: 0 means the theme's default, and a joined or mirrored opening is drawn with another asset than it names.
  - All pieces of the map, not only the chunk's: pieces are grouped by the chunk of their pivot, and those of one door may lie in two. The library redoes all of an opening's pieces together, so all their chunks are redrawn.
- **Depth**, along local Y:

  | `Place` | From | To |
  |---|---|---|
  | `Front`, `Back` | protrusion − depth | protrusion |
  | `Middle` | −depth/2 | depth/2 |
  | `Through` | −scale Y/2 | scale Y/2 |

  The protrusion is always that of the opening's own model.
- **Shape:** the box of the asset (`Box`) when it has one. It is optional for these kinds; in the debug catalog only the door's leaf has one. Without a box:
  - the opening's own model, and a part without `Anchor`: the frame, that is the outline without the clear area. On a part turned to the back, the frame's left and right swap;
  - where such a frame has no lower edge, stands out of the wall and has a threshold below it, its sides go on down to the threshold's lower edge, which is the floor. Without a threshold they go down to the lowest floor beside the door *(2026-12-30)*. The lining ends at the outline *(2026-12-25)*;
  - a `Through` part: the frame's strips on the edges it `Closes`;
  - a part with an `Anchor`: the whole clear area, its pivot at that point of it. A double door's leaves need boxes, since the catalog doesn't say how they share the area;
  - a slot named `glass` on the opening's own model: a pane in the clear area, in the middle of the frame's depth, drawn as glass is today.
- **Settled with T8.3:**
  - Nothing is read from the faces or the opening's rect. A model that reaches outside its rect is drawn as it is. Broken are a source that isn't an opening, a part whose opening has no own model or whose model doesn't list it, and a size, material or variant number that makes no sense.
  - The frame takes the first slot not named `glass`, a part its first slot. A model with a box and a `glass` slot is drawn as the box and the pane.
  - A closed edge is as wide as the frame there, but at least 1 cm, as `HiddenSides` counts it. A `Through` part that closes nothing and has neither box nor anchor is the whole frame.
  - A threshold without a box fills the gap it is scaled to. With two materials it is split in the middle of the wall; when its slots only read the floor of one side, it has that one on both.
  - The glass's colour is that of its material, its transparency the editor's.
- **What goes:** the editor's own reveal, sill, lining and threshold (`Realizers/AdvPlaceholder/OpeningParts` and `OpeningRectangles`, `Realizers/Placeholder/OpeningLayout`, `Conversion/OpeningFinishes`). The reveal is made of rim strips now, and there is no sill.
- **How the debug door looks** *(decided 2026-12-25)*:
  - Where the leaf is, only the data says: its asset has a box, 1.5 cm behind the front of the frame. The editor never moves it.
  - The advanced placeholder draws the leaf of any doorway, that is a part that `Moves` and fills a box, with panels, a little lighter than its material, and with a brass handle on both faces. The handle is opposite the hinges, which are at the end nearer to the pivot. The plain placeholder draws the box only.
- **Left for later** *(user's decision, 2026-12-24)*: how the debug catalog's window looks.
- **What will look different:** door leaves; windows without a sill, with a frame 7 cm deep in the middle of the wall. *(Until 2026-12-25 also a post at each joint of joined windows, as every part had a full frame.)*

### No longer the editor's job

- **Rims.** They are pieces, and `HiddenSides` always marks the four narrow sides of panels. Drawing them goes from `Realizers/AdvPlaceholder/PieceRectangles` for panels. Large sides of panels and half panels, and all sides of fillers, still follow `HiddenSides`.
- **Colours and lamp data** in `Realizers/Placeholder/DebugAssetCatalog`. A light comes from the asset's `Light` (kind, colour, range, offset in the asset's frame; direction and angle for a spot light), for any kind of asset, and an entity with a light is drawn as glowing. An `Intensity` of 1 is today's brightness, 3.0 in Stride's units; that factor stays in the editor. The debug lamps have today's colour, range and positions. *Settled with T8.4:*
  - The offset is stretched and turned with the piece, a spot light's direction only turned.
  - A spot light fades over the outer fifth of its cone. No light casts shadows.
  - A light with range or intensity 0 isn't made. One that makes no sense (its colour, a direction or angle missing or out of range) makes the piece broken, since nobody has checked the catalog of a loaded world.
  - Only three keys are left, for shapes of their own: the spawn marker, the straight stairs and the ladder. Textures are chosen by material key.

### Inspection and MCP

- `Extra/Inspect/WorldInspector` copies some objects field by field and drops what is new: an issue subject's `Key` (kind `Catalog`: which entry), a face's `Dominant`. The summary lacks the map's degeneration, and an area should show the value it inherits (`LevelMapQueries.ResolveDegeneration`) beside its own. Openings and pieces are passed on whole, but their asset, dressings and materials are numbers; they need names, as a piece's asset key has one.
- A new read-only tool lists the catalog of the world shown (assets, materials, boundary types, themes) and gives one entry by key, with the same limits as the tools for map objects. Without it, an issue about the catalog can't be looked up.
- `run_inputs` shows the style without a change.
- **Settled with T8.5:**
  - Nothing in the editor checked a catalog, so there were no issues about one to look up. Reading a map file now validates its catalog too. A finished map whose catalog has errors is shown as a validation error, and is still drawn.
  - Two tools: `catalog_entries` lists the entries of a kind in short form, `catalog_entry` gives one in the catalog's JSON format. Entries are named by the paths that issues use (`assets/home.tv.crt`, `home/zones/bathroom`), so an issue's key can be looked up as it is.
  - Openings and entities are wrapped like areas and pieces (`{ assetName, …, opening }`, `{ typeName, entity }`). Entities weren't asked for here, but their type is a number too.
  - Cells and faces keep their numbers for finishes and boundary types, since a query returns thousands of them.

### Tests

- To change: the readers of faces, fillers and openings; both realizers and their layouts (`OpeningLayout`, `OpeningRectangles`, `PieceRectangles`, `HiddenSidesCoverageTests`, `SurfacePatterns`, `DebugAssetCatalog`); `LevelGenService`, `ImportedFormSettings`, `WorldInspector`. Hand-made worlds need a catalog to be drawn, and also to be continued, since `CanRestore` refuses one without.
- New, on hand-made maps and catalogs, never only the debug one:
  - every kind of the table: box, side of each material, rotation on X, Y and Z planes;
  - a door on a chunk border, turned round, mirrored, in a thin and a thick wall; two leaves of one asset; an opening with `Asset` 0; a joined window;
  - a material from the slot, from the piece and from a variant; a material the catalog lacks;
  - `debug.missing` for every source; a world without a catalog;
  - a generated level has no error box and no broken piece.

## Phases

Stop after each. Names are provisional.

- **T1. Data and JSON** *(done 2026-12-24)*:
  - the `Data/Theme` records and enums, with the exact types listed under `ThmAsset` (`ThmFits`, `ThmOpeningParts`, `ThmOpeningComponent`, `ThmSurface`, `EnThmAxes`, `EnOpeningPlace`, `EnOpeningEdges`), `EnThmMount` and `EnBoundaryRole`;
  - serializer methods (`SerializeAssets`/`DeserializeAssets`, `SerializeDegeneration`/`DeserializeDegeneration`, `SerializeTheme`/`DeserializeTheme`) with the shared options (now with `AllowDuplicateProperties = false`) and converters for `Vector3` and `Vector2`;
  - `ThmCatalog.Create(assets, degeneration, themes)` (copies and sorts by key only; tag indexes come with T3, which knows what it needs).
  - Tests: a caller changing its collections afterwards doesn't change the catalog; round trip, unknown members and duplicate keys rejected, enums by name, a version mismatch rejected, sorted indexes independent of JSON order.
- **T2. Catalog checks** *(done 2026-12-24)*: `ThemeCatalogValidation` and the 500–599 codes (every catalog check in Validation), the `Catalog` issue subject, both `Validate` overloads; `Create` runs them and throws on errors, with the issue list in the message. Tests: at least one per code, plus a clean catalog, and a broken one whose issues `Validate` lists without throwing.
  - T3 reuses `IncludeMatcher` (what an include admits), `DefaultsResolver` (merged defaults of a path, panel lookup) and `AssetRules` (what an asset fits, resolved rest faces), all in `Internal/Theme`.
- **T3. Selection** *(done 2026-12-24)*:
  - `ThmQuery`, `ThemeSelector` (candidates, integer weights, degeneration, box limit, opening slots with four margins), `OpeningMargins` (with the threshold moved out of the placeholder), material queries;
  - merged contexts and defaults (knob values included), resolved enclosure;
  - the dominance order, boundary roles, `BorderBoundaryType`, `FitOpening`, `AddEntityType`, `AddAsset`, `AddBoundaryType`, `AddFinish`, `Clearances`; `SeededRandom.NextLong`.
  - Where it is: `Internal/Theme` (`ThmPath`, `ThemeResolver`, `ResolvedPath`, `ThemeBorders`), `Internal/Theme/Selection` (`ThemeSelector` and what it uses), `Internal/Generator/Map/OpeningMargins`, `Internal/Generator/Map/Builders/Parts` (`CatalogEntries`, `Clearances`). Nothing in generation uses the catalog before T4; the placeholder only calls `OpeningMargins`, and 400 seeds gave the same bytes as before.
  - Tests: determinism, filters, preference math (fade, rounding, no change up to `StartDegeneration`, linear between it and `FullDegeneration`, flat above, context override per tag, knob values and area tags multiplying on top), include exclusions and a narrower include adding what a broader one excludes, knob exclusions removing what normal includes admit at every degeneration but not what includes with a degeneration range admit (an asset admitted by both still comes through), joined knob exclusions, the scope (`Prefer` reaching openings and materials, knob exclusions not reaching variants), variant weights from a look's own tags only (asset tags don't skew the draw), degeneration ranges of includes, ties sorted by key, empty results, parts and mirror twins never offered, weights held at `MaxWeight`, `FitOpening` giving exactly the asset's `Clear` as clear area and failing when the outline doesn't fit inside the margins, openings fitting by kind, boundary kind, slot and the wall's thickness (own model and components alone, front and back face together, leaves only alone), components never offered; enclosure resolved theme → subtheme → zone; the dominance order (enclosure before `StructuralRank`, then ranks and keys); boundary roles from the two sides; `Clearances`: an item's boxes turned with it, and none across a wall, an opening's reservations over the cells of its clear area on the side `Front` names and on the other, depths rounded up to whole cells, stopping at free void, solid cells and blocking faces (none when the first layer can't be held), equal boxes sharing one type; fade at degeneration 0, half of `FullDegeneration`, `FullDegeneration` and above it (flat, never inverted); include ranges in config units, with an open `MaxDegeneration`; a query at a pristine room's degeneration not admitting what the degraded flat's admits; degeneration includes joining the candidates of every theme their `Themes` admit, exempt from knob exclusions; the decay ramp having no effect at 0 and its full factor at `FullDegeneration` and above, on entities and variants alike.
- **T4. Debug catalog and placeholder** *(done 2026-12-24)*:
  - `DebugThemeCatalog.Create()` (public, built in code; no `Thm` prefix, which is for data; its theme's `Builder` is `placeholder`; two dressings, one per fitting mode: `debug.dress.curtain` (stretched) and `debug.dress.lock` (fixed, a sphere over the opening, 05's temporary lock marker); the placeholder dresses nothing; its stacking data as the placeholder has it today: the table's surface, the bookcase's four compartments and its open top, the book with explicit rest faces `Bottom, XMinus` and its cover surface, the vase tagged `t.tabletop` (so the default rule runs on real data), the carpet's inner box, every other item not carried; its features `debug.feat.stairs.straight`, `.uturn`, `.spiral` and `debug.feat.ladder`, as `Defaults.Features` by shape and kind, stretching the axes the placeholder scales today; no ramp or rope), holding today's `debug.*` look as assets, materials and boundary types, and empty degeneration data (default `FullDegeneration`, no decay context, no degeneration includes). It has both wall types (`debug.geo.wall`, `debug.geo.wall.thick`) and every item, the picture included. Its door and window frames equal their insets less the margins (trims, and a door's threshold), so wall fill appears only where a slab or wall stands on one side of an opening's edge; the door has no bottom frame. Sizes are fixed (question 16): the door is 0.8 × 1.785 m clear, which fits every door slot, since doors keep one column away from the corners; the window and its parts keep today's size without a wall beside them (0.9 × 0.9 m alone). A window in a corner column has a wall beside it that takes 0.075 or 0.25 m, so it uses a narrower one, `debug.geo.window.narrow` (0.65 × 0.9 m), which is never joined; wall fill closes the rest *(proposed 2026-12-22)*. Both kinds have `FrameProtrusion` 0.02. Made of *(decided 2026-12-24)*:
    - the door: its own model as the front face (`Front`), `debug.geo.door.back` (`Back`), `debug.geo.door.lining` (`Through`, closing left, right and top) and one `debug.geo.door.leaf` (`Front`, hinged at `Anchor` (0, 0), `Moves`). Both faces are 0.02 m deep, so they only lie on the wall; the leaf is 0.04 m and has a box, 1.5 cm behind the front of the frame (since 2026-12-25), with its hinge level with that front, 2 cm in front of the wall (since 2026-12-29);
    - every window, the narrow one and the joined parts included: a frame 0.07 m deep in the `Middle`, without components, so its reveal shows. The placeholder's thinnest wall is thick enough;
    - the parts of a joined window have no frame on their joined sides, and their glass reaches the joint, so a row looks like one wide window *(since 2026-12-25)*. A joined window's clear area is therefore that of its part, and the placeholder rolls the joins before it adds the windows;
    - the placeholder's narrow window stands in the middle of what the corner leaves, but beside the window in the next column if there is one *(since 2026-12-25)*. Neighbours that aren't joined therefore always meet frame to frame, without a strip of wall between them;
  - the placeholder sets theme `debug` on `outside`, and on `outside.rest` the zone `outdoors` with enclosure `Open` and nothing else, so the room's outer walls are `ExteriorWall` with a real facade and its top slab is a `RoofSlab` *(decided 2026-12-22, question 20)*. The slab's upper side stays a `Floor` (the cells above are owned, and stairs or a ladder may lead there); its roof look is the finish the builder writes;
  - the placeholder's entity types come from assets, and its tables from the catalog; the wardrobe's, the bookcase's and the doors' clearances come from their assets through `Clearances` (`FrontClearance`, `DoorClearance` and the placeholder's own door reservation step dropped); its stairs and ladder clearances and its kept paths stay its own. Door reservations are now bound to their doors, and a door also clears its outer side where that can be held;
  - `LilOpening.Asset`, `Front`, `Mirrored`, `DressingFront`, `DressingBack` (with `LilOpeningSpec`; a setter for the editor API can wait); `LilFace.Dominant`; `LilEntity.Variant` (map format and editor); `MapBuildContext.Catalog`;
  - `LilMap.Degeneration` and `LilMapArea.Degeneration` (with `LilAreaSpec`; map format, serializer and editor), `LevelMapQueries.ResolveDegeneration`, the degeneration map check; the root step copies `CnfGeneral.Degeneration` into the map;
  - the root step interns the catalog's realizer keys and default finishes (Realization, Keys and finishes);
  - `LilWorldMeta.Catalog` with the snapshot: its place in the `Meta` section, loading without checks, sharing in `WorldCopy`, and the new `WorldRestoreCheck` rules (decision 10; the style rule comes with `CnfStyle` in T7);
  - `MapIntegrity`, `WorldBinaryFormat` and `WorldCopy` for the new ids and fields;
  - until T7, the generator gets the debug catalog internally. A map generator without a catalog throws `InvalidOperationException`.
  - Decided with the plan and while building *(2026-12-24)*:
    - the placeholder names its assets itself: the door, and the window or, where that doesn't fit the slot, the narrow one. `Front` is the outer side for both. Two windows are joined only when both assets have `Parts`; other pairs make no roll;
    - door reservations are made together with the door, before the stairs or ladder are chosen; both sides are 0.9 m deep in the asset, so one cell each;
    - placement kinds, pick weights and the stairs, ladder and path reservations stay in the builder; boxes, slots, surfaces, rest faces, clearances and thicknesses come from the catalog;
    - materials have one parameter, `color` (`#RRGGBB`), the editor app's current colours. Lamps have a point light, `#FFD6AA`, 4 m, intensity 1. No asset has a `Model`: consumers go by key. `debug.missing` is a key only, not an asset;
    - two-sided panels have the keys of their boundary types (`debug.geo.wall`, `debug.geo.wall.thick`, `debug.geo.slab`). New are the half, fill and mass panels and four seams, which nothing draws before T5 and T6;
    - a boundary type `debug.geo.railing` with its panel, and the finishes `debug.fin.railing` and `debug.fin.mass`, which nothing uses yet: without them the catalog checks warn about roles without a default, and the debug catalog should be clean.
  - Where it is: `DebugThemeCatalog` and what it consists of in the project `LostInLimbo.LevelGen.Support`, `DebugCatalog/` (until 2026-12-26 in the library: `Api/Theme` and `Internal/Theme/Debug`), its keys in `Internal/Theme/Debug/DebugKeys`, `Internal/Theme/DefaultKeys`, `Internal/Generator/Map/Realizers/RealizerEntries`.
  - Checked once: 400 seeds against the version before T4. Cells, owners, faces, features, passages, items and all other pieces are equal. Different are the outer door reservations and the links of doors, the insets of windows beside a corner, and joins (with their pieces) in rooms that have such a window. The seed sweep (10000 runs) has no errors and no warnings. Every world now holds the catalog: about 44 KB and 1.5 ms per save; generation takes about 5 % longer (3.0 to 3.15 ms).
  - Tests: the map validates clean; the room's outer walls have the role `ExteriorWall` and its top slab `RoofSlab`; doors and the wardrobe carry their reservations, bound to them; the snapshot (degeneration data included) round-trips and gives identical bytes for the same seed and catalog; a resumed or restored world keeps generating from its snapshot; the snapshot holds the whole catalog, including themes the style doesn't use; a world whose catalog fails a check still loads, but `CanRestore` refuses it with the reason, as it does one without a catalog, while one with catalog warnings only is accepted; a string id out of range is refused; a stepped and a full run give identical string and finish tables. That the placeholder output equals today's is checked once during T4, apart from keys, the door clearances and the windows in corner columns, not kept as a test (no full-pipeline regression tests, AGENTS.md). Degeneration: an area inherits its parent's value, an override applies to its subtree, a root falls back to the map's value; the fields round-trip; a negative or non-finite value is an error; a restored world keeps its value after its own config was edited; `AddArea` stores the spec's value.
- **T5. Realizer** *(done 2026-12-24)*: `MapRealizer` (dependency boxes on both sides, theme cache, dressing paths, panel sides, panels and half panels, rims, solid surfaces, materials on pieces, openings, components, parts, mirror twins and secret openings, wall fill worked out per side (`OpeningFillers` adapted), opening dressing, features, holes, entities and variants, carried ones included, notch fillers with resolved finishes, hidden sides); `LilPieceMaterials`; the placeholder realizer removed. Its other users follow: the Pictures tool (`Scenes/Scene.cs` calls it and tells fillers by their keys, `Scenes/PanelType.cs` uses `PlaceholderRoom`'s keys) realizes through the debug catalog, and so do the tests that call it. After T5 a one-time comparison with the placeholder's pieces may differ in keys, materials, panels per side, wall fill in place of strip fillers, the strips under doors, door and window components, rim strips, and hidden sides only.
  - Tests: hand-made maps with one theme and with two themes across a wall; half panels and two-sided panels on X, Y and Z faces show each side's material on that side; a 2×2 doorway with a narrower door gets its frame plus fill on each side with the right finishes and none below the door, and a 1×2 door whose frame reaches the slabs and walls around it, equal on both sides, gets no fill; a solid surface with and without cladding; a slab under free void takes the `Roof` default on its upper side, and one under an owned `Open` cell the `Floor` default (the placeholder has no `Roof` side); a secret door with `Asset` 0 gets the secret default; incremental equals full, including an ownership change on side A of a face on a chunk plane; variants are stable when realized in a different order; one look per room and asset, one facade look per building across several rooms, `Piece`-scoped props varying within a room; a rising variant weight switching rooms one way only; an entity's own `Variant` kept, including a forced base look; a pristine room in a degraded flat drawing its looks with its own degeneration while the facade uses the building's; with a test catalog holding a see-through wall type (no `BlocksSight`), a face of it between two differently resolved sides is one two-sided piece from the dominant path, and so is the fill around a door in it; stairs climbing in all four directions take their base cell's path, and a ladder its default by kind; a feature without a fitting default gives `debug.missing`; a `Hole` without an asset gives no piece, one with an asset a frame; dressing on both sides, stretched and at its `Anchor`, turned and on a joined row; a turned and a mirrored joined row have the right part at each end; an entity on a table redone with the table; a window under a ceiling slab that ends at the facade is filled above it outside only, and one beside a corner wall likewise; the strip takes the wall type's fill panel (a test catalog's see-through one included); fill overlaps no panel, frame or notch filler, and trimmed band and strip make one piece; a door to free void is filled below on its outer side up to the inner floor top, one with floors on both sides isn't; an opening's piece has scale 1 in width and height and covers exactly its outline, also with `Asset` 0 and a clear area that differs from the default's, where wall fill follows the model; fillers between sides of finish 0 take the resolved defaults; a filler with equal finishes and one with different finishes have the same asset key, and each carries its three materials; the frame keeps its depth in every wall, only a `Through` part takes the wall's thickness, and what neither covers is reveal; an asset too deep for the wall is refused; rims: a free wall end, a hole, a roof edge and a step between two thicknesses get one strip per side with that side's material, a covered rim gets none, and a new wall beside an unchanged panel removes its strips, also across a chunk border; hidden sides: a frame thinner than the wall leaves the hole's rim visible, a lining hides it, a leaf hides nothing, and every panel has its rims marked; an opening's components, parts and mirror twins have its look, without that look their base look, and with `ComponentMismatch` 1 at `FullDegeneration` a look of their own, in any order of realization; a relief half panel has scale 1 in depth and stands on the surface of a thin and a thick wall alike.
  - Decided with the plan and while building *(2026-12-24)*: everything marked "T5" above. The knob values of an area are the defaults until T7 brings `CnfStyle`.
  - Where it is: `Internal/Generator/Map/Realizers/MapRealizer`, `Realizers/Pieces/`, `Internal/Theme/Selection/PieceVariants`. The Pictures tool draws the same pictures as before.
  - Checked once: 400 seeds against the version before T5. Only the pieces of faces and openings differ; notch fillers with their materials, entities, features and the string and finish tables are equal, and nothing is `debug.missing`. On 100 of those maps, 2 million points on visible surfaces of the old pieces and of the new walls are all drawn, except the gap under doors (17 points). The seed sweep (10000 runs) has no errors and no warnings. A map has about 30 % more pieces (226 to 295), a full realization takes 1.1 ms instead of 0.7 ms, and a saved world is 1.3 % larger (432 to 438 KB).
- **T6. Borders and map checks** *(done 2026-12-24)*: seams (with `Cells` sources) and door thresholds (until T6 a gap of 1.5 cm showed under each door); a catalog warning for a default of the kind `Hole`; an entity type the catalog lacks reported; the catalog stage of map validation (codes 370–399), and the `Dominant` checks. Tests: hand-made border cases from the Theme borders tables, including its examples; dominance by enclosure before `StructuralRank`, within one theme by subtheme and zone `Rank`, and by key order when the ranks are equal; a door between a street and a hall gets the house's `ExteriorWall` default; a door's threshold reaches through the whole wall and from the lower floor top to the clear area, over equal and uneven floors and with a floor on one side only; a `Dominant` override changes a face's dressing and its opening's default; undersides dressed by the space above.
  - Decided with the plan and while building *(2026-12-24)*: everything marked "T6" above. Two corrections of T5 among them: the ground below a door was missing from the cells the door depends on, and fill below a door on a side without a floor stops at the lowest floor top.
  - Where it is: `Realizers/DoorFloors`, `Realizers/Pieces/SeamPieces` and `SeamEdge`, thresholds in `OpeningLayout` and `OpeningPieces`; `Validator/MapCatalogChecks` (`.Openings`); the catalog checks in `DefaultsChecks`. The Pictures tool draws seams where a scene asks for them (`Scene.ShowsSeams`, `Scene.Paint`; the picture `seams`); its other pictures are unchanged.
  - Checked once: 400 seeds against the version before T6. Nothing differs but the 411 added thresholds, one per door; a placeholder room has one look, so it has no seams, and nothing is `debug.missing`. The 17 points that showed the gap under doors are now covered (2 million points on 100 maps). The seed sweep (10000 runs, stage 4 included) has no errors and no warnings. A full realization takes 1.16 ms instead of 1.07 ms, validating a map about 0.06 ms more, and a saved world is 0.2 KB larger.
  - Added after T6 *(2026-12-24, user's decision)*: `ThmAsset.Threshold` with its checks (new code `CatalogThresholdUnused`), and the floors' seam across a threshold that continues them (`AssetRules.ContinuesFloors`, `Pieces/FloorLook`). The debug theme's threshold keeps its own brown, so generated levels stay the same, byte for byte (400 seeds). In the Pictures tool, `SceneCatalog` adds a door with a threshold that continues the floors; the picture `seams` shows both kinds.
- **T7. Public API, sweep and docs** *(done 2026-12-24)*:
  - `LevelGenSession.Start(…, catalog)`, refusing a catalog without what the root builder needs, as does `Restore` until the map phase is over (Config, What a builder needs from the catalog); `CnfStyle` and its checks; `LevelGenConfig.Execute(PropMain, catalog)` with `StyleResolver`, the group count resolved before style;
  - the `WorldRestoreCheck` rule for the style;
  - the seed sweep runs with the debug catalog (`Runner/SweepRunner.cs` calls `Execute` and `Start`), and the tests that call either follow;
  - `GENERATOR.md` (degeneration is map-wide with per-area overrides, fixed during play), `MAP.md` (transitions between themes are now partly realization's: seams), MAP-NOTES D4 (area degeneration inherits; the game can read it for local effects), D7, D10, D11 (clearances come from asset data) and the 04 entry of its undertaking list revised (and the stale "07" references in D10 and `UNDERTAKING_02.md` corrected, with D10's table of semantic keys, which decision 1 replaces); `README.md` (the new `Start` and `Execute`); the outdated `g.lock` example in `TagNamespaces`' comment (now `g.marker.lock`); in `GENERATOR.md` also what hidden sides mean now (rims are pieces, consumers close off no bands any more) and the texture conventions (Realization, Textures);
  - the editor app's update is a phase of its own, T8;
  - Tests: the placeholder with a catalog lacking its theme, its zone, or one of its boundary types, finishes or assets, or with an asset of another kind under such a key: refused by `Start` and by `CanRestore` in the map phase and before, with the builder and the entry in the message, and accepted by `CanRestore` after it; a builder that needs nothing accepted with any sound catalog; `Execute` gives the same config for the same properties and catalog; one theme with `ManyThemes` off, up to `GroupCount` different themes with it on, never a theme of `Weight` 0, and an `ArgumentException` when no theme can be drawn; every knob of every listed theme named, drawn by weight; `CnfStyle.Validate` rejecting a duplicate theme and weights not positive; `Start` and `CanRestore` rejecting unknown themes, subthemes, knobs and knob values (unknown builder names: 05's P1, refused by `CanRestore` in the map phase and before, accepted after it).
  - Decided with the plan *(2026-12-24, user's approval)*:
    - `Start` and `Execute` refuse a catalog with errors, as `Restore` does. One made by `ThmCatalog.Create` isn't checked again, so only a catalog taken from a loaded world costs a check;
    - `CnfStyle` compares by content, as configs always did;
    - subthemes and knobs in key order, themes in the given order;
    - a style problem is reported one at a time, with its place and the known values;
    - an empty `Themes` with a catalog whose themes all have weight 0: `Execute` refuses, `Start` doesn't, since the placeholder draws no theme. 05's root builder must handle it (its P8);
    - theme and knob weights become whole numbers as asset weights do.
  - Where it is: `Data/Config/Style`, `Internal/Theme/StyleCheck` and `CatalogCheck`, `Internal/Generator/Map/Builders/CatalogNeeds` with `AMapBuilder.CatalogNeeds`, `Internal/Prop/Resolvers/StyleResolver`. The realizer and the map checks take the knob values from the world's config; without one, the defaults.
  - Checked once: 400 seeds against the version before T7. Worlds are equal, byte for byte, apart from the config's new `style`. The seed sweep (10000 runs, `ManyThemes` on and off) has no errors and no warnings. `Start` and generation take as long as before; `Execute` takes 0.03 ms instead of 0.01 ms.
- **T8. Editor app** *(done 2026-12-24)*, in `lil-level-editor`; details in Editor app (T8). Stop after each step. Each ends with a build without new warnings, all editor tests, and a look at a generated level in the running app with both realizers.
  - **T8.1. API and catalog** *(done 2026-12-24)*. The catalog in `LevelGenService` and `ImportedFormSettings`; the catalog in `RealizerContext`; fillers read `Materials`, and the placeholder realizer compares them instead of asking for `debug.geo.filler3` (first planned for T8.2). The editor compiles, generates, saves and loads. Doors and windows are still drawn wrong or not at all, and wall fill, rim strips, parts, thresholds and narrow windows are error boxes.
    - `HiddenSidesCoverageTests` is skipped until T8.3: it compares generated rooms with what is drawn, and half of that is missing.
    - Checked in the running app with both realizers: whole and stepped runs, export, import of a finished and a paused map, the paused one continued. The only unknown keys are those named above, and nothing is reported about maps the forms can't reproduce.
  - **T8.2. Surfaces** *(done 2026-12-24)*. Materials and colours from the catalog; panels, half panels and fillers by kind; the rims go from `PieceRectangles`.
    - New in `Conversion/`: `SlotMaterials` (material of a slot or side, also for T8.3 and T8.4), `MaterialColors`, and `SurfacePieceReader` in place of `FacePieceReader` and `FillerPieceReader`. A `color` that isn't `#RRGGBB` gets the error colour; the library doesn't check this parameter.
    - A world without a catalog is all error boxes already, whatever the kind.
    - Checked in the running app with both realizers: wall fill, reveals and roof edges are drawn, colours are as before, and a map whose own catalog has another facade colour is drawn in that. Left as error boxes: door parts, thresholds and narrow windows. Doors and some windows are still reported as broken.
  - **T8.3. Doors and windows** *(done 2026-12-24)*. Openings and their parts by kind, leaves and thresholds included; the editor's own reveal, sill, lining and threshold go. `HiddenSidesCoverageTests` runs again, over all pieces. Afterwards a generated level has no error box.
    - New in `Conversion/`: `OpeningPieceIndex` (what a part belongs to; one for all chunks of a draw) and `ThresholdPieceReader`; `OpeningPieceReader`, `OpeningLayout` and `OpeningRectangles` are rewritten. Seams made for anything but an opening stay error boxes until T8.4.
    - `HiddenSidesCoverageTests` also checks that the wall's edges around every door and window are closed. Doors need their lining and threshold for that; around windows the wall has rim strips.
    - Checked in the running app: seven rooms, two of them with both realizers, a stepped run, export and import, joined rows of two and three windows. No unknown key, no broken piece.
  - **T8.4. The rest** *(done 2026-12-24)*. Seams, dressings, other features, entities and lights by kind; `DebugAssetCatalog` is gone. The placeholder makes no seams and dressings, so they were looked at on a prepared map.
    - New in `Conversion/`: `SeamPieceReader` (in place of `ThresholdPieceReader`), `DressingPieceReader`, `LightReader` and `PieceBoxReader`. In `Realizers/Placeholder/`: `BoxLayout` and `PieceShape` for everything made of boxes, and `EntityLook`. `OpeningRectangles` is now `ShapeRectangles`.
    - Checked in the running app: a level looks as after T8.3 with both realizers; eight more seeds and a stepped run without an unknown key or broken piece.
    - The prepared map is a paused run with part of its floor, walls and ceiling in other finishes, curtains and locks. Continued by the library, it had 31 seams and 12 dressings, all drawn and without flicker. Another map with a changed catalog showed spot lights, the ladder under another key as its box, and error boxes in place of the tables, whose asset was removed.
  - **T8.5. Inspection, MCP and docs** *(done 2026-12-24)*. The inspector's new fields and the catalog tool; the editor's `README.md`, `AGENTS.md` and the MCP project's `README.md`; in `UNDERTAKING_03.md` a note that Pieces by key is replaced. In the library, the comment on `LilPieceMaterials` said that seams have no materials of the piece; it names them now, without a new package.
    - New in `Extra/Inspect/`: `CatalogInspector`. The catalog of a map file is validated in `Services/Maps/MapFileService`.
    - Checked in the running app: the assets and materials of every opening, entity and piece of a generated and of an imported level are found in the catalog. A map file with a faulty default in its catalog is shown as a validation error and still drawn, and the issue's key leads to the entry, also through the MCP server.
  - A change to the library that turns out to be needed is asked for first, and so are the new version and package it takes.

## Done when

- `dotnet build` and `dotnet test` pass.
- The placeholder room is generated and realized through the debug catalog, validates clean against it (map and catalog stages), and the same seed gives the same world. A stepped and a full run give the same tables and the same pieces up to order.
- A hand-made two-theme map realizes its borders by the rules above without any pair-specific data.
- The editor app draws generated and loaded worlds by their catalog, with both realizers and without error boxes (T8).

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
9. ~~**Dominant path within one theme.**~~ Decided 2026-12-13: an optional `Rank` on subthemes and zones (default 0), higher wins; on equal ranks, ordinal key order (see Glossary, Dominant path). Needed because two groups `home/studio` and `home/mansion`, or a hall and a bathroom, tie on the theme while their defaults differ (boundary types, doors, seams, fillers). Key order alone was rejected: it would pick arbitrarily, e.g. a bathroom's door decided by the hall.
10. ~~**Exterior surfaces.**~~ Decided 2026-12-13: an enclosure order for every border, plus a per-face override.
    - The decision:
      - `ThmZone.Outdoor` became `Enclosure` (`Open`, `Attached`, `Enclosed`) on theme, subtheme and zone;
      - the dominant path ranks enclosure first, before `StructuralRank` (Glossary);
      - interior sides are dressed by their own path, exterior sides and railings by the dominant path, and an underside by the space above it (Glossary, Dressing path);
      - default openings are keyed by boundary role, so a front door differs from an interior door;
      - `LilFace.Dominant`, null on almost every face, lets a builder name the dominant side of one face (Map changes).
    - Why: the first draft had no order among outdoor spaces, and the review's indoor-first patch kept that gap. A street dressed a balcony's underside and railing, and a garden's fence. Theme strength also decided envelope questions: a street theme ranked above a house would have picked the house's front door, and with kind-keyed defaults that door was the bathroom door anyway. Enclosure belongs to the space, not to the theme, so theme designers don't have to rank outdoor themes below building themes.
    - Rejected:
      - patching only the underside (railings, fences and front doors stay wrong);
      - marking structures in the area tree, with exterior sides belonging to the building that contains the face. It depends on how 05 cuts the tree, needs walks up the tree for every face, and still needs an order for ties.
    - The override is the escape for what the order can't know: which building an `Attached` space belongs to.
    - Pictured in `img/enclosure-borders.svg` (under Theme borders): the review draft against option B on one street, and the slab rule.
11. ~~**Context merge and scope.**~~ Analysed and decided 2026-12-13, all four points (below); the result is in Selection, Context and Variants.
    - **What the context is.** At selection time, a merged bag of `Prefer` factors (tag → weight factor), `Require` tags (every candidate must have them) and `Exclude` tags (no candidate may have them). It comes from five sources: the theme, subtheme and zone (the path), the knob values (style) and the leaf area's tags. The first draft defined only:
      - `Prefer` factors from all levels multiply;
      - `Require` and `Exclude` lists are joined;
      - `Require` is always hard;
      - `Exclude` is hard until degeneration reaches `ExcludeSoftFrom`, then a small factor.
    - **Problems.**
      1. *A more specific level can't contradict a general one.* This only matters for a tag named at two or more levels: different tags combine the same way under any rule.
         - A hospital theme excludes `toy`; its `pediatric_ward` zone has an include `{ "tags": ["toy"], "zones": ["pediatric_ward"] }`. The joined exclusion blocks the toys anyway, so the include is dead data.
         - A mansion subtheme prefers `cheap: 0.05`; a `servants_room` zone says `cheap: 3`. Multiplied, that gives 0.15, so cheap things stay strongly avoided, and the zone can't say "cheap is normal here".
         - Stacking runs the other way too: theme `cozy: 2`, zone `cozy: 3` and an area tag `cozy` (× 2) give 12. To predict a weight, an author multiplies factors spread over several files.
      2. *`Require` ignores degeneration while `Exclude` doesn't.* A hospital has `Require: [clinical]` and an include `{ "tags": ["home", "furniture"], "minDegeneration": 100 }` (a sofa in a degenerated hospital). Home furniture lacks `clinical`, so it never appears at any degeneration. The check "an include matching nothing" doesn't catch it, because the include itself matches assets. `Exclude` was softened for exactly this case; `Require` was forgotten.
      3. *It is undefined which selections the context applies to.* The first draft spoke of "candidate assets", meaning furniture. Openings, materials and variants are selected too now.
         - If the hospital's `Require: [clinical]` applies to doors and materials, every hospital door, wallpaper and floor needs that tag, or those queries return nothing.
         - If it doesn't, a mansion's `luxury` preference doesn't reach its doors and wallpapers either.
         - Defaults (panels, fillers, seams, default openings and finishes) must stay untouched: they are fixed data, and finish 0 resolves without a random draw.
      4. *Where style and area tags enter.* With multiplication the order doesn't matter; with overrides it does. A zone that names `modern` shouldn't cancel `era = soviet`: style is a separate dimension that tints every zone. This is the reverse of Defaults, where the zone beats the knob (bathroom tiles over soviet wallpaper). The asymmetry is deliberate: a default is a single pick that must fit the room's function, while the context only shifts weights.
    - **Proposal A** (the review's; rejected for point 2):
      - path levels override per tag; knob values and area tags multiply and add on top;
      - the context applies to every selection query, never to defaults;
      - `Require` turns soft with degeneration, like `Exclude`.

      It fixes problems 1, 2 and 4. What remains of 3: a theme-wide `Require` reaches doors and materials, so authors must tag every asset kind. Two mechanisms also still say yes or no about the same assets: includes admit them, context rules reject them.
    - **Proposal B** (recommended; chosen for point 2 and now written in Selection, Context): no hard rules in path contexts. Includes already do hard selection per theme, subtheme, zone and degeneration. Several includes matching one asset are effectively unioned (the highest weight wins), so a zone include re-allows what a broader include left out, and a degenerated include is just another include.
      - Path contexts (theme, subtheme, zone) hold `Prefer` only, overriding per tag (problem 1).
      - `ThmInclude` gains `Exclude` (tags), e.g. `{ "tags": ["furniture"], "exclude": ["toy"] }` for a prison. A "clinical hospital" is simply what the hospital includes. Problem 2 can't arise.
      - Knob values keep `Prefer`, multiplied on top, and a hard `Exclude` for anachronisms (no flat-screen TV with `era = soviet`). Knob values have no includes, and a low `Prefer` isn't enough: weights are rounded to at least 1, so the TV would still turn up now and then. The knob's `Exclude` turns soft above `ExcludeSoftFrom`; a smartphone in a degenerated soviet flat suits Limbo. Knob values get no `Require`. (Point 3 replaced the softening with an exemption for includes with a degeneration range.)
      - Area tags stay a soft `Prefer` factor (`AreaTagFactor`) on top.
      - Scope (problem 3): `Prefer` applies to every selection (entities, openings, materials) and to variants. A knob's `Exclude` applies to entities, openings and materials, but not to variants, since a variant can't be taken away from its asset. Defaults are never affected. (Point 4 kept this scope but corrected the reason for variants: see there.)
      - The builder's own query `Require` and `Exclude` stay hard, as now.
      - Cost: theme-wide hard rules can't be written once in the context. They go into the includes, which is where a theme states what it contains anyway.
    - **To decide:**
      1. ~~When a theme, subtheme or zone names the same `Prefer` tag, does the most specific level override, or do the factors multiply?~~ Decided 2026-12-13: **override**. The most specific path level that names a tag sets its factor, so a servants' room's `cheap: 3` means 3. Knob values and area tags still multiply on top (problem 4). Accepted cost: a level states an absolute factor and can't scale its parent's, so changing a theme's factor doesn't reach a zone that names the same tag.
      2. ~~Do `Require` and `Exclude` leave path contexts, with hard rules moved into includes (B)? Or do they stay, with `Require` softened like `Exclude` (A)?~~ Decided 2026-12-13: **B**.
         - Path contexts are `Prefer` only, and `ThmInclude` gains `Exclude`.
         - Why: under A, two layers decide whether an asset may appear and can disagree. An include says yes, a context rule says no, and the outcome depends on per-tag overrides, the degeneration threshold and a penalty factor. A pediatric ward would have to name both `toy` and `clinical` in its `Prefer` just to undo its theme's rules. A degenerated include would be throttled by `ExcludeSoftFrom`. A broad include plus a softened `Require` would let other themes' objects leak in, against decision 4. And dead includes would need a new cross-check.
         - Under B, the includes admit, the context only weighs, and the existing checks see everything.
         - Accepted cost: a theme-wide "never X" is written as `exclude` on each broad include that could match X.
      3. ~~Do knob values keep a hard `Exclude` for anachronisms, softened by degeneration?~~ Decided 2026-12-13: **a hard `Exclude`, with includes that have a degeneration range exempt** (option C).
         - The rule: a knob value's `Exclude` removes what the theme's normal includes (`MinDegeneration` 0) admit, at every degeneration. Includes with `MinDegeneration` above 0 are deliberate intrusions and are exempt, so degenerated content appears exactly as its include says. Several knobs' lists are joined, and knob values get no `Require`.
         - Why a hard rule at all: knob values have no includes, and `Prefer` can't say "never". Weights are rounded to at least 1, so with `WeightScale` 100, five soviet TVs at 400 each and five modern ones at 1, about 1 TV pick in 400 would be modern at degeneration 0.
         - Rejected:
           - `Prefer` only (option A): anachronisms in levels that should look clean;
           - an exclusion that softens above `ExcludeSoftFrom` (option B): two constants (the threshold and a penalty factor), excluded items leaking in implicitly, and an explicit intrusion include throttled by a rule, which is point 2's conflict in small;
           - a `Prefer` factor of 0 as "never" (it would fade smoothly, `fade(0, d) = t`): a hard rule disguised as a preference, available again in path contexts, and it would block an intrusion include at degeneration 0.
         - Accepted:
           - a degenerated soviet flat shows modern things only where an include says so;
           - a zone can't lift a knob's exclusion.
         - `ExcludeSoftFrom` and the penalty factor are gone from the design.
      4. ~~Scope: `Prefer` for all selections including variants; `Exclude` for all selections except variants; nothing for defaults?~~ Decided 2026-12-13: **yes, with two corrections** (Selection, Context and Variants).
         - Scope: `Prefer` reaches entities, openings, materials and variants. A knob's `Exclude` reaches entities, openings and materials. Defaults are untouched. Each choice uses the context of its own path: the entity's area, an opening's dominant path, the dressing path of a material's side, the leaf area of a variant.
         - Variants get no knob `Exclude` because of degeneration, not because "a variant can't be taken away" (any variant could be, as long as the base look remains). Variants are mostly condition looks, and `Prefer` fades while a knob `Exclude` never does. With `cleanliness = clean` preferring `worn: 0.1`, worn looks rise from 9% at degeneration 0 to 35% at 100 and 50% at 200 (`FullDegeneration`), and further with the decay context added later; an exclusion would keep a "clean" level spotless even when fully degenerated.
         - Correction 1, variant weights: a look counts only its own tags, and the base look is neutral. The first rule weighted the base look by the asset's tags. That made a studio's `cheap: 3` favour the clean look 3 : 1, and made a mansion's `cheap: 0.05` turn a cheap sofa worn 95% of the time.
         - Correction 2, defaults: they bypass selection, so a knob's `Exclude` doesn't filter them. A new catalog warning flags a default, resolved with a knob value, that carries a tag the knob value excludes; the knob value should override it with its own partial `Defaults`.
12. ~~**Variant seeding.**~~ Decided 2026-12-13 (Selection, Variants; Map changes).
    - The problem: the first draft seeded each piece by its source, so every metre of wall and every chair drew its own look: patchwork walls, mismatched dining chairs. The seed decides what matches what, and variants hold two kinds of looks. Style looks (colour, fabric, wallpaper tint) should match within a set or room; condition looks (`worn`, `broken`) are individual in reality.
    - The decision:
      1. The default seed is the scope area plus the asset key: `Derive(area.Seed, VariantChannel, FromText(assetKey))`, from stable data only.
      2. Exterior sides, undersides and railings use the area that sets the dressing path's subtheme (the building), so a facade doesn't change look at every room. Interior sides and entities use their leaf.
      3. `ThmAsset.VariantScope` (`Area` by default, or `Piece`) lets props that should vary individually (books, bottles, plates) seed by their own source.
      4. The draw is one uniform value per seed, picked by cumulative weight in variant order. When the same seed is generated at a higher degeneration, rooms switch one by one and never back.
      5. `LilEntity.Variant: int?` is included now: null = drawn, otherwise the look to use (0 = base). It serves deliberate looks (a story POI's broken TV) and two different sets in one room.
    - Rejected:
      - per piece for everything: patchwork walls and mismatched sets;
      - two variant axes (style per area, condition per piece): each piece would need a combined material set and a second map field, and consumers would have to merge overrides.
    - Accepted: condition looks change per room. Damage to single pieces is left to degeneration effects in 07.
13. ~~**Asset clearance.**~~ Decided 2026-12-13: in the asset data, for entities and openings.
    - `Entity` assets have `Clearance`: `ThmClearance` boxes in the asset's frame.
    - `Opening` assets have `OpeningClearance`: a depth for the front and the back side (`ThmOpeningClearance`). Depths, not boxes, because an opening's clear area moves within its rect.
    - Why: D7 lists placement rules among the data an asset needs, and 05's builders need keep-clear space for most furniture and every door. The space belongs to the model (how far its doors swing, which sides a bed is used from). So a mansion wardrobe gets a deeper clearance than a studio one, a double door more than a toilet door, and every builder uses the same rule with no table of its own.
    - Mechanism unchanged: each reservation is a D11 entity, placed with its owner and bound to it (D12). The asset supplies the shape; the `Clearances` helper turns it into reservation specs and adds their types.
    - Rejected: builders keeping their own clearance rules, as the placeholder does. Every builder would need a table keyed by asset, kept in step with the catalog by hand.
    - Not covered: path reservations between doors, which are routing, not asset data.
14. ~~**Config and catalog.**~~ Decided 2026-12-13: option B, `LevelGenConfig.Execute(PropMain, ThmCatalog)` fills `CnfStyle` (see Config).
    - The review proposed option A: `Execute` takes no catalog, the generated `CnfStyle` stays empty, and themes are picked only at map time. It argued there was nothing to resolve while `PropMain` has no theme fields. That missed knob values: nothing would draw them, so every generated level would use each theme's default knob values.
    - Rejected:
      - A: no knob variety, and the config doesn't show the level's style;
      - A′ (no catalog in `Execute`, knob values drawn at map time): the realizer and builders read knob values from the config, so map-time values would need storing in the world or re-deriving everywhere, and they would be invisible in the config.
    - Points decided with it:
      1. `CnfStyle` holds one entry per theme, with knob values per theme and subthemes as a weighted list. Needed under any option: an area doesn't record which config entry it came from, so two entries of one theme with different knob values couldn't be told apart.
      2. `ThmKnobValue.Weight` (default 1) and `ThmTheme.Weight` (default 1; 0 = only when a config names it) weight the draws.
      3. Subthemes are picked at map time, by the root builder, to fit the group.
      4. With `ManyThemes`, up to `GroupCount` different themes are listed, and the root builder gives each listed theme a group first (decision 9). So a generated config never lists a theme the level doesn't use.
15. ~~**Where the world keeps its catalog.**~~ Decided 2026-12-22: in `LilWorld.Meta`, as decision 10 says. `Props` and `Config`, added directly to `LilWorld` on 2026-12-22, moved into `LilWorldMeta` too (built at once), so all three things a run starts from are in one place. The binary section `Inputs` is now `Meta`. Rejected: `LilWorld.Catalog` beside flat `Props` and `Config`.
16. ~~**Frames of stretched openings.**~~ Decided 2026-12-22: option C, no stretching: one size per asset (Data model, `Clear`; Realization, Fixed sizes). This replaces option D, decided earlier the same day. The question arose because a `Clear` range let the realizer scale the model, and scaling widens its frame too: `home.arch` went from 0.8 to 2.6 m clear, so its 0.05 m frame became 0.16 m.
    - The decision (C): no ranges. Another size is another asset, and wall fill covers what an opening leaves of its rect.
    - Why: stretching looks right only on a plain straight frame. A round arch becomes an ellipse, and ornaments, handles and bars widen or drift apart. In home only `home.arch` had a range, so the feature served one asset. Consumers now need no resize function, and the piece's transform is the full instruction again.
    - Accepted: three arches instead of one (05), each free to have a proper shape of its own; a narrower asset, or none, for a slot beside a wall. 05's `OpeningCutter` already picks by fit.
    - Rejected:
      - A: the frame scales with the model. Uneven (0.16 m at the sides, 0.055 m on top);
      - B: the realizer places bars and corners as separate pieces. Up to eight models and more pieces per opening;
      - D: `Frame` is constant, and the consumer moves the model's vertices around it. It keeps the frame's width but distorts everything between, and every engine needs a resize function.
17. ~~**Strips trimmed from an opening.**~~ Decided 2026-12-22: option B, worked out per side (Realization, Wall fill). An opening's margins hold for the wall's whole thickness, but the slab or wall behind a margin may stand on one side only; the other side then shows a gap. The first text called these strips "already drawn". They are common: above every outside window or door that reaches a ceiling, beside corner windows, under a door to free void.
    - The decision (B): one rule for frame margins and trimmed strips alike: fill what neither the frame nor a perpendicular panel on that side covers. The strip looks like the wall around it, and in a mesh or glass wall it is mesh or glass, since fill panels are chosen by boundary type.
    - Accepted: `OpeningFillers` is adapted in T5, not reused unchanged; the placeholder's strips become fill panels, whose key the editor app must draw.
    - Rejected: A, keeping filler boxes for the strips. `Defaults.Filler` isn't chosen by boundary type, so a strip in a mesh wall would be a solid lump, and above a facade window two different pieces would lie side by side. (The review had recommended A, claiming B overlaps the slab; per side it doesn't.)
18. ~~**One filler asset or two.**~~ Decided 2026-12-22: option A, one asset (Data model, `Defaults`). The placeholder uses `debug.geo.filler` for equal finishes and `debug.geo.filler3` for different ones, but the second key only repeats what the piece's three finishes already say; box, pivot and scale are the same.
    - The decision (A): one asset with three material slots; equal finishes fill all three. A consumer may still draw equal materials with a plain one-material box, to save draw calls: its own choice, unknown to the library.
    - Accepted: the debug key `filler3` disappears in T5, and the editor app must compare the materials instead (T8). A theme can't use another model where the finishes differ; if one ever needs it, an optional second default can be added.
    - Rejected: B, two defaults. Every theme would have to define two assets that look alike, and every consumer supply both, for a shortcut A allows too.
19. ~~**Restoring a world whose catalog is missing or fails a check.**~~ Decided 2026-12-22: option A, refuse with a reason (decision 10). Loading never checks, but `Restore` already refuses an invalid config, a bad graph and pending areas with unknown builders. `Start` accepts only a checked catalog, so a bad snapshot comes from an edited file, or from a newer library with a new check or without an old builder.
    - The decision (A): `Restore` also refuses a missing catalog, one with errors, a style that doesn't match it, and, until the map phase is over, an unknown builder name in it. So the generator can trust its catalog.
    - Accepted: a check added to the library later can stop an old world from being continued, though not from being loaded and shown; so can an error in a theme the level doesn't use, since the whole catalog is checked, as in `Start`.
    - Rejected: B, refusing only a missing catalog. Selection and realization would have to guard against every bad reference, box and weight, and an unknown builder would end the run in an error without publishing its partial world.
20. ~~**Enclosure of the placeholder's outside.**~~ Decided 2026-12-22: option A (T4). With theme `debug` on `outside` and nothing else, every owned cell is `Enclosed`: the room's outer walls count as `InteriorWall`, its top slab as a `FloorSlab`, and the facade rules never run on it.
    - The decision (A): a debug zone `outdoors` with enclosure `Open` on `outside.rest`. The placeholder is the default builder until 05's P8, so the editor app and the seed sweep run the facade and enclosure rules until then, and it stays the only generated map with an `Open` space (05 has void and balconies). The drawn pieces should stay the same.
    - Corrected with it: the first text also promised a real roof and underside. The underside is there under both options (free void below the room), and the slab's upper side is a `Floor` under both, since the cells above are owned. So the `Roof` role needs a hand-made map (T5's tests).
    - Rejected: B, leaving it and testing facades on hand-made maps only.
21. ~~**Depth of opening frames.**~~ Decided 2026-12-23: options C and D side by side, chosen per asset (Realization, Depth). An opening's model has a fixed width and height (question 16), but was still scaled in depth to the wall's thickness plus the frame's protrusion. A frame made for a 0.15 m wall got more than three times as deep in a 0.5 m one, which distorts carved profiles, and handles too if the door leaf is part of the model.
    - The decision:
      - C for doors: a front and a back face of fixed depth, set on the wall's two surfaces, and a plain lining between them that stretches to the wall's thickness;
      - D for windows: a frame of fixed depth in the wall, and a reveal: the sides of the hole that the frame leaves free, drawn like wall fill in the finish of each side. In a wall thinner than the frame there is no reveal, and the frame sticks out on both sides, as far as `FrameProtrusion` allows.
    - Why: tried in 03b's P9 (feedback B5) with rectangles, in walls of 0.05, 0.15 and 0.5 m. The user looked at the result and approved it; a frame flush with a thin wall looked unnatural.
    - Accepted: more pieces per opening, and lining or reveal must close off the wall's hidden rims.
    - Worked out since, all decided 2026-12-24:
      - ~~the catalog field that says which of the two an asset is, and the keys of C's faces and lining.~~ Decided 2026-12-24: the back face, the lining and any number of leaves are assets of their own, of the new kind `OpeningPart`; a leaf's pivot is its hinge, and it never hides anything. Other kinds of opening will follow, so they are entries of one general list, `Components`, not door fields (Data model). Rejected: a kind enum with fixed key endings (`.back`, `.lining`), a hidden naming rule under which two doors can't share a lining;
      - ~~for D, whether an asset may stand elsewhere than in the middle of the wall (at the inner or outer surface).~~ Decided 2026-12-24: yes, `Front`, `Middle` or `Back`, with `Middle` as the default. Doors need `Front` anyway, and the reveal rule is the same for every place. Accepted: with an off-centre frame, a window's `Front` side matters, so builders must set it;
      - ~~for D, very thin walls: a model can't get shallower as 03b's rectangles do.~~ Decided 2026-12-24: assets declare their `Depth`, and one that would stick out by more than `FrameProtrusion` doesn't fit; selection, `FitOpening` and the map check refuse it. With 2 cm of protrusion, a 7 cm window frame needs a wall of 3 cm or more. Rejected: letting a deep frame stick out further, since furniture is kept clear of the frame by exactly `FrameProtrusion`;
      - ~~the door leaf.~~ Decided 2026-12-24: a separate piece, with an asset of its own, so the game can swing it. Rejected: making it part of the face on the side it opens to, since a game would have to move part of a model.
    - Rejected:
      - A, scaling in depth: every asset would have to be designed for it, and it looks wrong in thick walls;
      - B, wall thicknesses declared per asset, never scaled: more assets, and another reason for "nothing fits".
22. ~~**Panel rims.**~~ Decided 2026-12-24: the realizer adds a piece for each visible rim, made of fill panels (Realization, Rims). Raised by 03b's feedback B1: a two-sided panel covers the wall's whole thickness and a half panel its side, but nothing said who draws the thickness where it can be seen. The panel's own mesh can't, since the same panel has a hidden rim in one place and a visible one in another.
    - Why: every engine only places pieces, a glass wall gets a glass rim, themes need no extra assets, and the reveal of an opening is the same thing.
    - Accepted: more pieces, and strips to add and remove on neighbours that didn't change themselves.
    - Rejected:
      - the consumer draws rims from `HiddenSides`, as the editor app does in 03b: the editor and the game would each write it, and a piece doesn't say which fill panel to use;
      - panel meshes with rims, and a second mesh without them: twice the panel assets, and one visible rim draws all four;
      - trim assets for every theme. An optional rim panel that falls back to the fill panel can be added later without changing existing data.
23. ~~**Hidden sides from the catalog realizer.**~~ Decided 2026-12-24: `MapRealizer` computes `LilPiece.HiddenSides` with the same helper as the placeholder (Realization, Hidden sides). Raised by 03b's feedback B2.
    - Why: the rims of question 22 need the coverage anyway, so storing it costs next to nothing.
    - Changed against the placeholder: a frame covers only as deep as its model, not the whole band through the wall, so a consumer no longer has to close the band off.
    - Rejected: computing it for the rims only and leaving the byte 0. Buried filler sides would be drawn again.
24. ~~**What relief panels cover.**~~ Decided 2026-12-24: only the solid part, up to the wall's surface; the relief covers nothing (Realization, Hidden sides). Raised by 03b's feedback B3: castle stone sticks out of its box, and if its whole depth counted as covering, sides behind its hollows would be hidden and leave holes.
    - Decided with it: half panels stand on the wall's surface and are never scaled in depth, relief only goes outwards, and only half panels may have it (`Relief`). Before, every panel was scaled to the wall's thickness, so stones would have stuck out 2.5 times as far in a 0.5 m wall as in a 0.2 m one, which question 21 had ruled out for openings.
    - Accepted: a wall with relief on both sides takes two pieces per face; things on a wall may sit slightly inside its relief, so it must stay shallow (deeper relief would need the map to know about it); rims stay flat, so relief must close its own edges at a free wall end.
    - Rejected: relief panels cover nothing at all. Safe, but the sides behind them would always be drawn, and it fixes neither the scaling nor relief in front of frames.

Questions 9–14 come from the review of 2026-12-13; all are decided. Questions 15–20 come from the review of 2026-12-22; all are decided too. Question 21 is decided since 2026-12-23, its details and questions 22–24, from 03b's feedback, since 2026-12-24. Designing `UNDERTAKING_05.md` may raise new ones.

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
- 2026-12-13: review against the code and earlier undertakings.
  - Errors fixed:
    - realization dependencies now cover both sides of faces and openings;
    - realizer keys and default finishes are interned at the root step, so tables don't depend on where generation stops;
    - panel sides are named in model terms, with a per-axis mapping;
    - piece variant 0 is the base look;
    - the knob example lists its default value;
    - the door example accounts for the centred floor slab and threshold, with the picture updated;
    - weights use no `Math.Pow` and are rounded before the roll;
    - decision 9 covers groups that aren't contiguous and nodes without a group.
  - Added:
    - dominant *path* (dominance within one theme);
    - material includes and queries; knob values with defaults; `ThmZone.Outdoor` and the surface-role rules;
    - solid-surface and secret-opening realization; fill panels;
    - openings keyed by kind and boundary kind, with `Front`, `Mirrored` and `Mirror` twins; part frames for joined openings; `FitOpening`;
    - context merge and scope; `AreaTagFactor`; degeneration 0 until 07;
    - spot angle and an intensity scale for lights; `From = Piece` limited to panels, fillers and seams;
    - check fixes; loading without checks; duplicate JSON keys rejected;
    - `DebugThemeCatalog` naming; T4 to T7 adjusted.
  - New open questions 9–14.
- 2026-12-13: question 9 decided: subthemes and zones get an optional `Rank` (default 0) for dominance within one theme; ordinal key order breaks ties.
- 2026-12-13: question 10 decided: the borders model is generalized.
  - `Enclosure` (`Open`, `Attached`, `Enclosed`) replaces `ThmZone.Outdoor` and ranks first in the dominant path.
  - Dressing paths: interior sides own; exterior sides and railings dominant; undersides from the space above.
  - Boundary roles are derived from the two sides, and default openings are keyed by them.
  - `LilFace.Dominant` added as a per-face override; theme border examples added, pictured in `img/enclosure-borders.svg`.
- 2026-12-13: question 11 analysed.
  - The four problems are spelled out: levels can't contradict each other, `Require` ignores degeneration, the scope is undefined, and the place of style and area tags is unclear.
  - Proposal B (no hard rules in path contexts; includes gain `Exclude`; knob values keep a hard `Exclude`) is recommended over the review's proposal A.
  - Four points are left to decide.
- 2026-12-13: question 11, point 1 decided: the same `Prefer` tag at several path levels is overridden by the most specific level; knob values and area tags multiply on top.
- 2026-12-13: question 11, point 2 decided: proposal B.
  - Path contexts are `Prefer` only (`ThmContext` lost `Require` and `Exclude`), and `ThmInclude` gained `Exclude`.
  - Selection, Context rewritten accordingly, with points 3 (knob `Exclude`) and 4 (scope) marked as proposed.
  - Decision 4, the include check and the T3 tests adjusted.
- 2026-12-13: question 11, point 3 decided (option C).
  - Knob values keep a hard `Exclude`. It removes what the theme's normal includes admit, at every degeneration; includes with a degeneration range are exempt.
  - `ExcludeSoftFrom` dropped.
  - New warning for a knob value that empties a normal include; Selection, decision 4, `ThmKnobValue` and the T3 tests adjusted.
- 2026-12-13: question 11, point 4 decided; question 11 closed.
  - Scope as proposed, written as a table in Selection, Context: `Prefer` for every selection and variants, a knob's `Exclude` for every selection but not variants, nothing for defaults.
  - The reason for variants corrected: `Prefer` fades with degeneration, so worn looks can return.
  - Variant weights now count only a look's own tags (the base look is neutral).
  - New warning for a default that carries a tag its knob value excludes.
- 2026-12-13: question 12 decided.
  - Variants are seeded by scope area plus asset key, from `LilMapArea.Seed` and `SeedDerivation.FromText`.
  - Exterior sides, undersides and railings use the area that sets the subtheme (one facade look per building).
  - `ThmAsset.VariantScope` (`Area` or `Piece`) added.
  - One uniform draw per seed by cumulative weight, so rooms switch looks one way only as weights rise.
  - `LilEntity.Variant: int?` added now (null = drawn), with its map checks and tests in T4 and T5.
- 2026-12-13: question 13 decided: clearance is asset data.
  - `ThmAsset.Clearance` (`ThmClearance`: box in the asset's frame and occupancy), `Entity` assets only.
  - Each box becomes the reservation type `reserve.clearance.<asset key>.<n>`, added by `AddToMap` and placed and bound by the builder as D11 and D12 say.
  - Catalog checks for clearance boxes; the placeholder's wardrobe clearance moves to its asset in T4.
- 2026-12-13: openings get clearances too (user's request).
  - `ThmAsset.OpeningClearance` (`ThmOpeningClearance`: `Front` and `Back` depths in metres).
  - Each side's reservation covers the cells of the clear area, rounded up to whole cells deep, and shrinks at void, solid cells and blocking faces instead of failing. It is placed unrotated as `reserve.clearance.cells.<x>x<y>x<z>`.
  - One `Clearances` helper for items and openings returns the reservation specs and adds their types (no longer `AddToMap`). Reservations are bound to their opening as to an item.
  - In T4 the placeholder's door clearance moves to the debug door asset; door reservations become bound and also clear the outer side.
- 2026-12-13: question 14 decided: option B; all open questions decided.
  - `LevelGenConfig.Execute(PropMain, ThmCatalog)`: `StyleResolver` lists one theme, or up to `GroupCount` with `ManyThemes`, and draws every knob value; subthemes are left to map time.
  - `CnfStyle` reshaped: one entry per theme, weighted subthemes, knob values per theme.
  - `ThmTheme.Weight` and `ThmKnobValue.Weight` added; the root builder gives every listed theme a group first (decision 9).
  - Config section rewritten; catalog check, query `Knobs`, example and T7 adjusted.
- 2026-12-13: degeneration defined (user's clarification): fixed per map, never changing during play, with per-area overrides.
  - Error fixed: Non-goals claimed no config field held a degeneration, but `CnfGeneral.Degeneration` exists.
  - Scale: config units (0 = none, open-ended, about 0–220 from the difficulty), in include ranges (`MaxDegeneration` null = no upper bound) and queries too. The fade divides by `FullDegeneration` (200) and is flat above it. Examples and question 11's numbers rescaled.
  - Map: `LilMap.Degeneration` (copied from the config at the root step) and `LilMapArea.Degeneration` (absolute, null = inherit), resolved by `LevelMapQueries.ResolveDegeneration`; a map check for invalid values.
  - Selection: the scope-area table now gives every choice its degeneration as well as a variant its seed.
  - Realization: degeneration cached per leaf, and area degeneration writes stamp their subtree.
  - The variant draw's reasons reworded for degeneration fixed per map.
  - Phases T3, T4, T5 and T7 adjusted.
- 2026-12-13: area degeneration is set by the builder that creates the area, through `LilAreaSpec` in `AddArea` (user's decision).
  - No setter: neither the area's value nor `LilMap.Degeneration` changes once written, and the area's value is written before the area owns cells.
  - So degeneration needs no realization stamping (withdrawing that part of the previous entry), and the T5 test for it was dropped; T4 tests that `AddArea` stores the value.
- 2026-12-13: degeneration data split (option C of three weighed).
  - `degeneration.json` (`ThmDegeneration`) holds what degeneration does to every theme:
    - `FullDegeneration`, now data rather than a constant;
    - a decay context that grows with degeneration (`ramp`);
    - degeneration includes for assets and materials, with a `Themes` filter and `MinDegeneration` above 0;
    - room for 07's sections.
  - What it does to one theme stays in that theme's includes. Decision 4 gives the rule for where an intrusion belongs.
  - Rejected:
    - everything in the themes: cross-cutting rules copied into every theme, and no home for 07;
    - everything in the new file: theme-specific flavour would have to name other files' subthemes and zones, and content that vanishes would need a new mechanism.
  - The decay context fixes a gap: degeneration only flattened preferences, so worn looks rose only in themes that avoid `worn`.
  - Decisions 3, 4 and 10, Glossary, Selection (candidates, context, weight), catalog checks, T1, T3 and T4 adjusted; `ThmCatalog.Create` takes the degeneration data.
- 2026-12-20: feedback F1 from `UNDERTAKING_05.md` decided: every builder reads the graph, through a read-only index sorted by id, never null, possibly empty (decision 7).
- 2026-12-20: feedback F2 decided: `ThmSubthemeGraph` (`NodesMin`, `NodesMax`) on subthemes; decision 9 picks a group's subtheme by node count, a hard filter then a weighted draw, with the nearest range as a fallback counted in `GraphFallbacks`; an empty graph counts as one node. A catalog check for the range added to T2.
- 2026-12-20: feedback F3 decided: `ThmTheme.Builder` (required) and `ThmSubtheme.Builder` (optional override) name the builder of a style group; `Start` checks every theme and subtheme in the catalog against the registry (`ArgumentException`); an unknown name in a loaded world or a hand-built context fails with `BuildFailed`; no capability flag; the debug theme names `placeholder`.
- 2026-12-20: feedback F4 decided: `ThmZoneGraph.RelSizeMin` and `RelSizeMax` are floats, an inclusive range of `RelSize` divided by the smallest `RelSize` in the whole graph; catalog checks for the range added to T2.
- 2026-12-20: feedback F5 decided: `Feature` no longer reserved. `Fits` lists feature kinds and stair shapes, and the box fit is derived from the asset's box and `Stretch`; `Defaults.Features` by shape, then kind; the realizer uses defaults only (no selection), styled by the area at the feature's base cell, geometry as today; nothing fitting gives `debug.missing`; T2 checks the feature defaults; T4's debug catalog carries all three stair shapes and the ladder.
- 2026-12-20: feedback F6 decided: `ThmAsset.Surfaces` (`ThmSurface`, mirroring `LilEntitySurface`), `RestFaces` nullable so unset falls to the `tabletop` rule, and `InnerMin`/`InnerMax`, which 03a's C1 added to entity types but 04 lacked; `AddToMap` copies them all and passes resolved rest faces explicitly; T2 checks them, with a warning for a surface that can never be offered; variants never change them; T4's debug catalog carries today's stacking data, the vase through `tabletop`.
- 2026-12-20: feedback F7 decided: opening dressing is built in 04, not 05's H6. `Dressing` assets fit by opening kind, stretch along X and Z to the clear area or sit at an `Anchor` (fractions of the clear area), lie on the boundary's surface on their side, follow the opening's `Parts` and `Mirror`; the piece's source is the opening; catalog and map checks; T4 adds the opening fields and `debug.dress.curtain` and `debug.dress.lock`, T5 the realization. 05's H6 only picks dressing.
- 2026-12-20: feedback F8 decided: `wall.party`, `wall.mesh` and `wall.glass` are content, added by home's `assets.json`. It showed a gap: a see-through wall was dressed per side and could split into two half panels. The railing rule is generalized by flag: a face whose boundary type lacks `BlocksSight` is dressed by the dominant path on both sides, as one piece, fill included; T5 tests it with a test catalog.
- 2026-12-20: feedback F9 decided, widened from a top margin to all four edges: `OpeningSlot.Margins` (a `LilInset`) replaces the bottom margin, computed by a shared `OpeningMargins` helper from 03a's `OpeningTrims` plus a doorway's floor top and threshold; `FitOpening` takes the margins; the map check requires trim + frame on each framed side; wall fill covers only the band between the margins and the frame's outline; a 3-row doorway example added.
- 2026-12-20: feedback F10 decided: content only (home's `Clear` ranges); nothing changes here. Placing openings by fit is 05's `OpeningCutter` rule.
- 2026-12-20: feedback F11 decided, beyond its proposal (user's decision): tags get obligatory namespaces, one letter and a dot (`t.` type, `c.` character, `f.` function, `m.` modifier, `w.` wear, `g.` game conventions, `o.` origin, `s.` structural), so no tag has two meanings (`storage` was both a type and a function). Glossary table, Selection (`AreaTagFactor` for `f.` and `m.` only), a catalog check (valid tags, no `s.` in theme data), examples namespaced. The map layer enforces area tags now: `TagNamespaces`, `AddArea` rejects others, validator issue `MapAreaTagInvalid`, placeholder tags `s.outside`, `s.inside`, `s.outside.rest`.
- 2026-12-20: feedback F12 decided: the `home.json` excerpt follows 05: subthemes `block`, `house`, `mansion` with 05's ranks, weights and contexts, their `builder` (F3) and `graph` ranges (F2), the theme's required `builder`, bathroom rank 2; the heading says 05 and the real `home.json` are authoritative; "studio" as a subtheme replaced by "block" in the prose. Records of past decisions keep `studio`.
- 2026-12-20: feedback F13 decided: `LilMapArea.Degeneration` stays as designed, although 05 sets no overrides; selection, its tests and later writers (the editor, 07's morphers) use it, and dropping it now would mean adding it back through the same code. Nothing changes here.
- 2026-12-20: feedback F14 decided: nothing new to build here. The conventions needed now (`g.poi.*`, the marker) came with F11; lock families and their one-sided warning wait for 05's open question 5 (a Non-goals line). The lock marker dressing's tag becomes `g.marker.lock`, so it doesn't look like the parent of `g.lock.<family>`; `multi` is reserved, not a family. All feedback F1–F14 from `UNDERTAKING_05.md` is decided.
- 2026-12-20: `StartDegeneration` added to `ThmDegeneration` (user's decision): `t = clamp((d − StartDegeneration) / (FullDegeneration − StartDegeneration), 0, 1)`, shared by the fade of theme preferences and the decay ramp, so a level below it keeps its theme whole; default 0 keeps the old curve; includes with a degeneration range are unaffected; a catalog check requires 0 ≤ start < full.
- 2026-12-22: reviewed against the code, 05, 03a and the main docs. No code changed.
  - Stale text fixed: the world holds its props and config, and `Restore` continues a loaded one (decision 10, Map changes, Config, T4); `Start`'s signature; what `MapBuildContext` holds; the realizer's 11 keys; the dependency boxes 03a widened; T4's list of what the placeholder has.
  - Errors fixed: boundary roles are an enum with names of their own (`InteriorWall`, …), no longer equal to boundary type keys; `Mount` has its own enum; a feature's base cell is at its lower end; `Feature` needs a box; T5 and Goals include features and dressing; T2's checks moved into Validation; keys are unique per table; the builder-name check belongs to 05's H1; the example's 6–12 node group can also be a block.
  - Rules added as proposals: `FrameProtrusion`; exact types for T1; immutable collections; parts and mirror twins out of selection; `WeightScale` 100 and `MaxWeight`; joined rows turned and mirrored; holes with an asset; resolved finishes in the fillers; catalog validation from its parts, with a `Catalog` issue subject; map codes 370–399; knob defaults without a config.
  - New open questions 15–20.
- 2026-12-22: question 15 decided (user's decision): `LilWorld.Meta` stays. `LilWorldMeta` built now with `Props` and `Config`; the binary section `Inputs` renamed `Meta` (same bytes); `Restore` refuses a world without meta data. T4 only adds `Catalog`.
- 2026-12-22: question 16 decided (user's decision): option D. `Frame` keeps its width at every size of a `Clear` range, and the consumer resizes the model around it; the proposed `Frame` × scale is gone. T4's debug windows keep today's insets.
- 2026-12-22: question 17 decided (user's decision): option B, per side. One wall fill rule covers frame margins and trimmed strips; `OpeningFillers` keeps its geometry and emits fill panels; under a door, fill only on a side without a floor, and a threshold seam through the whole wall covers the rest.
- 2026-12-22: question 18 decided (user's decision): option A, one filler asset with three material slots. `debug.geo.filler3` goes in T5; drawing equal materials with a plain box is the consumer's own choice.
- 2026-12-22: question 19 decided (user's decision): option A. `Restore` refuses, with the reason, a world whose catalog is missing or has errors, or whose style doesn't match it; changed from the proposal: unknown builder names in the catalog refuse it only until the map phase is over.
- 2026-12-22: question 20 decided (user's decision): option A, a debug zone `outdoors` (`Open`) on the placeholder's `outside.rest`. Its reasoning corrected: it brings the facade and the `RoofSlab` role, not a `Roof` side, which T5 tests on a hand-made map. All questions from the review of 2026-12-22 are decided.
- 2026-12-22: question 16 changed (user's decision, while reviewing 03b): option C instead of D. `Clear` is one fixed size, no ranges; openings are never scaled in width or height, and the consumer's resize function is gone. T4's debug catalog gets a narrower window for corner columns, so the placeholder's windows there will differ from today's. Dressing and features keep their `Stretch`.
- 2026-12-22: open question 21 added: whether opening models are scaled in depth to the wall's thickness.
- 2026-12-23: open questions 22–24 added from 03b's feedback: who draws visible panel rims, whether the catalog realizer computes hidden sides, and what relief panels cover.
- 2026-12-23: question 21 got the result of 03b's P9 (feedback B5), an option D (frame of fixed depth with a reveal around it) and a proposal. It stays open.
- 2026-12-23: question 21 decided (user's decision): options C and D, chosen per asset. Doors get faces of fixed depth and a lining that stretches, windows a frame of fixed depth with a reveal. Nothing with a profile is scaled in depth any more. Four details are left to work out before T1: the catalog fields, where in the wall a frame may stand, very thin walls, and the door leaf.
- 2026-12-24: question 21, door leaf decided (user's decision): a separate piece, not part of a face.
- 2026-12-24: question 21, catalog fields decided (user's decision): parts are assets of the kind `OpeningPart`, leaves are a list, and the design must leave room for openings other than doors and windows. Written as `Place` and `Components`, a form the user accepted the same day.
- 2026-12-24: question 21, place of the frame decided (user's decision): `Front`, `Middle` or `Back`, default `Middle`.
- 2026-12-24: question 21, thin walls decided (user's decision): new field `Depth`; an asset too deep for the wall doesn't fit. All four details are decided.
- 2026-12-24: question 21, joined and mirrored openings decided (user's decision): every part and twin lists its own components, no reveal at joints. Question 21 is closed.
- 2026-12-24: question 22 decided (user's decision): the realizer adds fill panel strips for visible rims; an opening's reveal is one of them.
- 2026-12-24: question 23 decided (user's decision): the catalog realizer computes hidden sides; frames cover as deep as their model, moving parts nothing, panel rims are always marked.
- 2026-12-24: question 24 decided (user's decision): relief covers nothing, stands on the wall's surface and is never scaled in depth; new field `Relief`. All open questions are decided.
- 2026-12-24: the beginning of question 15, lost in an edit on 2026-12-22, restored from git.
- 2026-12-24: follow-ups of questions 21–24 decided (user's decision): a panel entry may lack its two-sided panel; the debug door gets a back face, a lining and a leaf, the debug windows a 7 cm frame in the middle; 03b's texture conventions (B4) written down for consumers. Glossary, T1, T3, T4, T5, T7 and `img/door-frame.svg` adjusted.
- 2026-12-24: looks of an opening's pieces (user's decision): components match their opening by default, but may differ, as a mild degeneration effect, with the chance `ComponentMismatch` in `degeneration.json`. Parts and mirror twins match too.
- 2026-12-24: swapping a component for another asset left to 07 (user's decision); noted in `MAP-NOTES.md`.
- 2026-12-24: T1 built: `Data/Theme`, `ThmCatalog.Create`, the serializer methods. Decided with its plan (user's approval): `EnThmAssetKind.None`; nullable required fields; `ThmClear`; where nulls are allowed; what catalog JSON leaves out; duplicate keys rejected in config and properties files too; `Create` throws for two themes with one key; `Hub` and `DeadEnd` 0.5. A colour check added to T2.
- 2026-12-24: T2 built: `ThemeCatalogValidation`, the codes 500–599, the `Catalog` issue subject; `Create` checks. Decided with its plan (user's approval): issue paths and reserved theme keys, no stages and no cap, the key grammar, what includes may combine, when a doorway is measured to crawl, which defaults are expected, and the checks listed as "Added with T2". Settled while building: markers may lack occupancy; which interior roles an open theme may lack; which panels each boundary type needs.
- 2026-12-24: T3 built: selection, theme borders, opening margins, catalog entries and clearances. Decided with its plan (user's approval): everything marked "T3" above. Two corrections among them: a clearance has a pivot of its own (at the item's position the editor would always refuse it), and of two twins naming each other the first stays a candidate. Settled while building: `Clearances` returns null for an item with a wall right before its clearance, and `FitOpening` takes `turned`.
- 2026-12-24: T4 built: the debug catalog, the new map fields, the catalog in the world, the realizer's table entries, and the placeholder on the catalog. Decided with its plan (user's approval): everything marked "T4" above. One correction among them: a zone may lie directly under a theme without subthemes, which the map check refused. Settled while building: the debug railing and mass finishes.
- 2026-12-24: decided for T7 (user's decision): `Start` and `Restore` refuse a catalog without what the root builder needs; the placeholder stays fixed (Config, decision 10, T7). A related gap for 05's H10 noted there.
- 2026-12-24: T5 built: `MapRealizer`, `LilPieceMaterials`, `PieceVariants`; the placeholder realizer and `debug.geo.filler3` removed; the Pictures tool on the debug catalog. Decided with its plan (user's approval): everything marked "T5" above, and the name. Three corrections among them: a hole without an asset never gives a piece, a see-through wall without a fill panel is no error, and looks per piece and mismatches use the area's seed too. Settled while building: rooms with different looks get half panels, see-through panes hide each other's rims, and wider search boxes for notch fillers.
- 2026-12-24: T6 built: seams, thresholds, the map checks against the catalog, three catalog checks. Decided with its plan (user's approval): everything marked "T6" above. Settled while building: pieces outside the coordinate limits are left out, which also fixes a crash of T5 on the outermost planes.
- 2026-12-24: thresholds, after T6 (user's decision): an opening asset may name its own (`Threshold`), and one that continues both floors has their seam across it. The picture `seams` corrected: it drew the debug theme's brown threshold in the floors' materials.
- 2026-12-24: T7 built: the catalog as a parameter of `Execute` and `Start`, `CnfStyle` and its checks, what a builder needs from the catalog, knob values in the realizer and the map checks; `GENERATOR.md`, `MAP.md`, `MAP-NOTES.md` and `README.md` revised. Decided with its plan (user's approval): the six points listed under T7. The undertaking is done, except for the editor app.
- 2026-12-24: T8 written up, the update of the editor app, from a comparison of both code bases. Decided for it (user's decision): door leaves are drawn closed; pieces are drawn by the kind and sizes of their assets, not by key; editing the style and opening catalog files wait for 05. New against the bullet it replaces: openings have scale 1, so the editor must take their size from the catalog, and parts of a door must be matched to their opening. Text only.
- 2026-12-24: T8.1 done: the editor works with library 0.0.42 and hands the drawn world's catalog to its realizers. Decided with its plan (user's approval): whether the forms can reproduce an imported map is asked of the editor's catalog, not the map's, which the write-up had wrong; one test is skipped until T8.3; the comparison of a filler's materials moved here from T8.2.
- 2026-12-24: T8.2 done: the editor draws panels, half panels and fillers by the kind of their asset, with materials and colours from the drawn world's catalog. Decided with its plan (user's approval): the face is no longer read; which slot a side takes; a malformed colour is an error; a world without a catalog is all error boxes at once.
- 2026-12-24: T8.3 done: the editor draws doors, windows and thresholds by the kind and sizes of their assets; a generated level has no error box any more. Decided with its plan (user's approval): what is listed under Doors and windows as settled with T8.3.
- 2026-12-24: T8.4 done: the editor draws seams, dressings, features, entities and lights by the kind of their asset, and its table of debug keys is gone. Decided with its plan (user's approval): what is listed as settled with T8.4 under Pieces by kind and No longer the editor's job. How the debug door and window look is left for later (user's decision).
- 2026-12-24: T8.5 done, and with it T8 and the undertaking: the inspection and the MCP tools know the catalog and name assets, dressings, entity types and materials. Decided with its plan (user's approval): what is listed under Inspection and MCP as settled with T8.5.
- 2026-12-25: the debug door looks like a door (user request): the leaf's asset got a box, set back behind the frame, and the editor's advanced placeholder draws leaves with panels and handles. What was decided is under Doors and windows.
- 2026-12-25: keys may hold capitals and are compared without regard to case (user request), so that they are easier to read, e.g. `something.longerText.other`. The rules are under Dictionaries. Levels of catalogs without capitals stay the same.
- 2026-12-25: wide windows look like one again (user request): the debug catalog's joined windows have no frame where they meet. The random draws are the same as before; only the `Inset` of joined windows differs.
- 2026-12-25: no strip of wall between neighbouring windows any more (user report): a narrow window beside a corner moves up to its neighbour.
- 2026-12-25: no gap between a door's frame and the floor any more (user report): in front of the wall the sides of the frame reach the floor, not the threshold (user's decision; rejected: a threshold as deep as the frame). Models are to be made that way, and the editor draws frames so. The library's output is unchanged.
- 2026-12-25: the files that all themes share are now `_assets.json` and `_degeneration.json` (user's decision), so that they are told from files of themes at a glance: only they begin with `_`. Text only; the library doesn't read files.
- 2026-12-25: the editor no longer knows patterns by the keys of the debug catalog's materials (user's decision). They are named in its catalog files only, so a level with the catalog built in code, also one in an older map file, is drawn with plain patterns. Text only here.
- 2026-12-25: a catalog has an id (user's decision), so that the editor can have several and draw each level in the way made for its catalog. Rejected: naming the way of drawing in the catalog, which the library and the game know nothing about. The debug catalog has the id `debug`. Worlds saved before have none, so they show an error and can't be continued.
- 2026-12-26: 05 was reviewed against what is built here (user's approval). It changes two decisions, noted at their places: builder names in the catalog are checked by 05's root builder `level` alone (was: by every `Start`), and features get an `Asset` field in 05's H7. The depth of dressings, unknown to placement so far, comes with 05's H3. Text only.
- 2026-12-27: 05's general review changed two rules here (user's approval), noted at their places: zones lose their size, hub and dead-end hints, since a node isn't a room, and the choice of a group's subtheme also looks at the group's size. 05's phases have new numbers (P1–P11; its Phases translate the old H1–H10, which this History still uses). Text only; the code changes with 05's P1.
- 2026-12-27: boxes are a class (user's decision): `Box`, `InnerBox` and the box of a clearance each have `Min` and `Max`, in the catalog and in the map's entity types, and `MapCollisions` is a list. Before, each corner was a field of its own. A box without one of its corners can't be read. Levels stay the same.
- 2026-12-27: `MapCollisions` may hold several boxes, and one may be `Clear` (user's decisions). When there is a list, only it counts, not the box. Before, it was one box around the asset's own, which could not leave the wall over a cistern free and keep the space of who sits in front of it.
- 2026-12-28: wall fill goes on behind a ceiling, up to the top of the opening's rect (user's decision). Before, it ended at the slab's underside, unlike wall panels; when the editor hid the ceiling, a notch as high as half the slab showed above every door and window that reached it. Rejected: stretching the pieces in the editor, which every other consumer that hides ceilings would have to repeat.
- 2026-12-29: alternatives for the parts of openings (user's decision), version 0.0.58. A second door asset for another leaf would hardly ever be picked, because the default door of a zone always wins, so the choice belongs to the component. Shared choices are per flat and not per room, because a flat usually has one style of handles. Existing seeds keep their layout: 800 bathrooms and toilets generated with 0.0.57 and 0.0.58 differ only in their leaves.
- 2026-12-30: doors without a threshold (user's decision), version 0.0.62. When neither the door nor its theme names a threshold there is none, and `none` (`ThmSeamDefaults.NoThreshold`) says so for one door or a level of a theme whose earlier levels name one. The floors then follow the usual rules for seams. Before, a missing one showed as `debug.missing`, and the catalog check warned about it.
- 2026-12-31: moving parts of entities (user's decision), version 0.0.65: `MovingParts` and the kind `EntityPart`. First used by the sliding doors of Home's glass showers; meant for drawers, cabinet doors and lids, too.
- 2026-12-31: versions of entities for walls (user's decision), version 0.0.66: `VersionOf` and `NeedsWalls`. Before, only `ShowerSet` knew versions, by tags such as `t.shower.wall.back`, which nothing checked. Now `PlacementPlanner.Add` picks them for all furniture, and the map check warns when an entity lacks a wall it needs (`MapEntityWallMissing`). Existing seeds keep their layout: 2,880 bathrooms and toilets differ from 0.0.65 only in the versions of the tub and the high cistern. Rejected: "left" and "right" in the field, since they depend on who looks. Radiators and other things on walls have no versions for now, as they are only ever put on a wall.
- 2027-01-01: entities that take the finish of a wall (user's decision), version 0.0.67: the source `Wall` of a material slot. First used by the box of Home's modern toilet, which is tiled like the wall behind it. The realizer writes the finish into `LilPiece.Materials`, so a consumer needs no search for walls. Only a wall that the thing touches all along counts, as for versions; otherwise the slot has the material it names.
- 2027-01-01: entities that hold others (user's decision), in the same version 0.0.67: `Holds`, and `LilEntity.Hold` in the map. First used by Home's paper holder and the roll on it, which were one model before, so the roll could neither be taken nor be left out without a second model. The rules are under Holding in `MAP-NOTES.md`. Files of maps saved before can't be read any more.
- 2027-01-01: color sets (user's decision), in the same version 0.0.67: the table `ColorSets` and `LilPiece.ColorSeed` (`SetSeed` since 0.0.69). First used by Home's bathroom mats, which needed one material per color and a list of variants in each of six assets. Decided with the user: things in one room share their color, and the style doesn't change the weights. The seed comes from that of the room with a channel of its own (`SeedChannels.Color`), and the set's key is mixed in, so two sets in one room are drawn independently and nothing else in a level changes. Files of maps saved before can't be read any more.
- 2027-01-01: `_assets.json` may be split into several files (user's decision), in the same version 0.0.67: `AssetsParts`. Home's had grown to 2,152 lines. Only for easier editing: the joined catalog of Home and the levels from it are the same as before, byte for byte. Rejected: letting a later file overwrite entries of an earlier one, since a key pasted twice would go unnoticed.
- 2027-01-02: texture sets (user's decision), version 0.0.69: the table `TextureSets` and `MaterialTextureSets`. First used by the labels of Home's detergent and liquid soap. One number of a piece decides both its colors and its pictures, so `ColorSeed` became `SetSeed`; a salt of its own (`SeedChannels.Texture`) keeps them independent, also for sets with the same key. Catalog and map files have the same layout as before. The codes of issues about themes moved from 550 to 560, because those about assets had filled their range. That a material with a texture set also names an image is checked by the editor's asset tool, since only consumers know that parameter.
- 2027-01-02: wear sets (user's decision), version 0.0.70: the table `WearSets` and `MaterialWearSets`. Before, the editor had the 21 ways to wear out in its code, so the catalog couldn't say how large their images have to be, and a wrong name was only noticed when a level was drawn. Generation doesn't read them, and levels are the same as before. Files of maps saved before have no wear sets in their catalog, so their materials name unknown ones. Corruption isn't part of it: it is no property of a material.
- 2027-01-02: versions for walls may collide by less space than their base (user's decision), version 0.0.72. Before, `MapCollisions` had to be equal, so a shower screen that is open at a wall still took its whole box, and nothing could stand on the rim of the tray there. The place is still found with the base, which takes the most space, so the search didn't change.
