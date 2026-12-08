# OPTIMIZATIONS_01: Allocations and repeated work in the map generator

**Status: done 2026-12-07.** P0–P4 done; P5–P9 skipped (see Status).

A pass over the map generator (editor, builders, realizer, validator, step loop) for unnecessary allocations and work recomputed over and over in loops. Every change keeps the generated output identical.

Paths are relative to `LostInLimbo.LevelGen/`. Line numbers are as of 2026-12-07 and will drift.

## Status

- Written 2026-12-07 from a code review. P0 done 2026-12-07: profiled, then the phases were renumbered into the measured order (see "Order of work").
- P1 done 2026-12-07: 2.20 → 1.39 ms and 2123 → 1593 KB mean per run, output identical.
- P2 done 2026-12-07 (with P3's first item and its `Touches` rewrite): 1.39 → 1.27 ms and 1593 → 1295 KB mean per run, output identical.
- P3 done 2026-12-07: −7 % mean (−8 % median) generation time against P2 in alternating sweeps, 1295 → 1241 KB mean per run, output identical.
- P4 done 2026-12-07: −19 % mean (−19 % median) generation time against P3 in alternating sweeps, 1241 → 1180 KB mean per run, output identical.
- **Pass closed 2026-12-07.** Overall 2.20 → about 0.99 ms mean generation time and 2123 → 1180 KB mean allocation per run, output identical. P5–P9 are skipped: each is a few percent at most on today's small maps. They stay below as notes for the next pass, which comes after more advanced builders make bigger maps; re-profile first, since shares will shift.

## Goals

- **Lower generation time and fewer allocations**, measured by SeedSweep.
- **Identical output:** every phase leaves `report_map.md` and the non-timing columns of `runs.csv` byte-identical.

## Non-goals

- Changes to behaviour, generated data or the data format.
- Breaking public API changes. New internal fast paths and overloads are fine.

## Background

**Previous fix (2026-12-07, before this document).** Mean generation time on a 2000-run sweep went from 20.01 ms to 10.68 ms, with identical output. The fix had two parts:
- `BoundsTracker` lost its per-cell closures, and its rebuild now adds each cell to its owner once and merges owners into ancestors (`LayerCounts.AddAll`).
- One `MapGenerator`, and so one `LevelMapEditor`, now serves a whole `RunMap` call. Before, an editor (with `MapIntegrity`, the `BoundsTracker` rebuild and all indexes) was built about 3 times per step.

**Patterns that recur in the findings:**
- **(a) Chunk lookup per cell.** `GetCell`, `GetOwner`, `GetFace` and `WriteOwner` each do `ChunkKeyOf` plus a `Dictionary` lookup. Box loops pay this for every cell, where one lookup per chunk part would do.
- **(b) Revision stamp per cell or piece.** `Touch` → `LilSpace.MarkChunk` writes to a `SortedDictionary` whose comparer is a delegate, every time, even when the key and revision are unchanged.
- **(c) Messages built before a check fails.** Message strings, names and `LilIssueSubject`s are created before it is known whether a check fails.
- **(d) Allocations in hot loops.** LINQ, capturing lambdas, `yield` iterators (`LilBox.Cells()`, `LilFaceRect.Faces()`, `ChunkParts`) and `new[] { X, Y, Z }`.
- **(e) Full scans per call.** All pieces, areas, passages or links are scanned on each call.

**Building blocks to reuse:**
- `ChunkAddressing.ChunkParts`: splits a box per chunk, in (Z, Y, X) order.
- `LilSpace.ForEachInPart`: it is private and goes through a delegate. Make it internal and allocation-free, either with a struct visitor or a triple loop that steps the local index (+1 per x, +16 per y, +256 per z).
- `SpaceAccessor` (`space.CreateAccessor()`): caches the last chunk for repeated reads.
- `NotchFillers.Axes`: a static axis array.
- `ChunkAddressing.KeyComparer`: (Z, Y, X) order.

## Phases

Stop after each phase. Each item gives its location, how often it runs, the problem and the fix.

- **P0. Profile and baseline** *(done 2026-12-07)*
  - **Harness:** SeedSweep now measures allocations: `AllocatedKb` in `runs.csv` and an "Allocated (KB)" table in the timing section. The figure is process-wide `GC.GetTotalAllocatedBytes`, without the `World()` copy, so it is exact only with `--parallel 1`.
  - **Baseline** (`--runs 2000 --warmup 100 --determinism-every 0 --parallel 1`, current tree including the BoundsTracker/editor-reuse fix):

    | Sweep | Folder (`SeedSweep/TestResults/`) | Generation ms mean / median / p99 | Allocated KB mean / median |
    | --- | --- | --- | --- |
    | Full pipeline | `20261207-203800` | 2.20 / 2.14 / 3.46 | 2123 / 2104 |
    | Graph only (`--end-at-phase graph`) | `20261207-203828` | 0.13 / 0.09 / 0.53 | 91 / 67 |
    | Map phase + finalization (difference) | | ~2.07 (94 %) | ~2032 (96 %) |

    - Typical map in the sweep: 1 space, 3 areas, 12 chunks, 600 owned cells, ~238 cells in use, ~9 entities, ~219 pieces.
    - Even these maps allocate about 2 MB per run. The 12 chunks' grid arrays plus their publish copy probably account for a large, inherent part of that (an estimate, not measured).
    - Parallel sweeps are slower per run (10.7 ms mean with 16 threads), because runs share CPU and GC. Compare phases only with `--parallel 1`.
  - **CPU profile:** `dotnet-trace` (speedscope format) of a 5000-run sweep (`--parallel 1 --warmup 0`), trace in `SeedSweep/TestResults/Profiling/p0.*`. The table shows inclusive shares of the generator thread's time (stacks under `LevelGenerator.Execute`):

    | Where | Share |
    | --- | --- |
    | Graph phase (prepass + graph) | 0.9 % |
    | Map steps (`MapGenerator.ExecuteStep`) | 14.8 % |
    | Realize (`MapRealizerPlaceholder.Realize`) | 19.3 % |
    | Finalization validation (`MapValidator.Validate`) | 51.3 % |
    | Terminal publish (`PublishTerminal`): world copy 3.4 %, `Stopwatch.Stop` 5.6 % (likely a profiler artifact: the thread's last sample) | 9.0 % |
    | Progress (`GenerationProgress.Compute`, nearly all `Enum.IsDefined`) | 4.4 % |
    | Completion and progress queries, editor construction | 0.2 % |

    | Bucket | Share | Main contributors |
    | --- | --- | --- |
    | P1 validation and integrity | 50.5 % | `MapIntegrity.CheckGridReferences` 16.6 % (`CheckOwnerChunk` 9.8 %, `CheckGeometryChunk` 6.5 %); `MapGeometryChecks.CheckStrings` 6.9 % (dictionary growth); `CheckFaces` 4.5 %; `CheckOwnership` 4.3 %; `CheckFloats` 4.1 %; `CheckEntityCollisions` 4.0 % |
    | P2 NotchFillers | 12.4 % | `ForVertex` 6.6 %, `ForEdge` 5.8 %, `EdgeArms.Of` 4.3 %, `VertexFaces.Of` 3.7 %, `Arm.At` 3.2 %, `LilSpace.GetFace` 3.1 % |
    | P4 editor box fills | 11.3 % | `FillChildren` 7.8 %, `WriteOwnerTracked` 6.3 % |
    | P3 realizer (without NotchFillers) | 7.1 % | `AddPiece` 3.0 %, `FillerCandidates`, `AddFacePieces` |
    | P5 furniture placement | 5.7 % | `SlotOccupancy.Hold` 3.3 % (dictionary growth) |
    | BoundsTracker (already optimized) | 2.1 % | `ChangeOwner` |
    | P6 step queries | 0.1 % | |
    | P7 piece removal, dirty chunks | 0.0 % | |

    | Runtime cost, across buckets | Share | Caused by |
    | --- | --- | --- |
    | Dictionary/List growth (`Resize`, `set_Capacity`) | 15.6 % | `CheckStrings` 6.8 %, `SlotOccupancy.Hold` 3.1 %, `LilChunkGrid.GetOrCreate` 1.3 %, `FillChildren` dictionary 1.0 %, `AddPiece` list growth 1.8 % |
    | String formatting | 14.4 % | `MapIntegrity.CheckOwnerChunk` 5.3 %, `CheckFloats` 2.7 %, `CheckGeometryChunk` 2.4 %, `CheckFace` 1.6 %, `CheckPieceReferences` 0.9 %, `CheckPieces` 0.9 % |
    | `Enum.IsDefined` | 5.2 % | `GenerationProgress.Compute` 4.4 % (from `CompletePhase` and `RunMap`), `LilIssue` constructor 0.7 % |
    | Unmanaged code (GC, allocation helpers; proxy) | 3.1 % | |

  - **Findings the review missed:** these items are added to their phases:
    - `CheckStrings` dictionary growth (P1);
    - `Enum.IsDefined` in `GenerationProgress.Compute` and `LilIssue` (P6);
    - `SlotOccupancy.Hold` dictionary growth (P5).
  - **Not measurable yet:** P9. SeedSweep only starts `EnRunKind.All` runs (`SweepRunner.cs`); P9 first adds a step-by-step option (added 2026-12-08, see P9).
  - **Negligible at current map sizes:** P6's step queries (0.1 %), P7 (0.0 %) and editor construction (0.1 %). They remain future-proofing for larger maps.

- **P1. Validation** *(done 2026-12-07)*
  - **Result:**
    - SeedSweep (`--runs 2000 --warmup 100 --determinism-every 0 --parallel 1`) against the P0 baseline: `report_map.md` and the non-timing `runs.csv` columns are identical.
    - Mean generation time 2.20 → 1.39 ms (−37 %), median 2.14 → 1.35 ms. Mean allocation 2123 → 1593 KB per run (−25 %).
    - Profile (5000 runs, `TestResults/Profiling/p1.*`): finalization validation 51.3 % → 19.0 % of generator time; string formatting 14.4 % → 0.6 %. What remains is mostly the full grid scans: `CheckGeometryChunk` 3.3 %, `CheckFaces` 2.8 %, `CheckCells` 2.0 %.
  - **Done:**
    - Field names are a `FieldName` struct (`Internal/Generator/Map/Validator/FieldName.cs`), formatted only in a reported message. `CheckId`, `CheckString`, `CheckRef`, `CheckVector`, `CheckRotation`, `CheckEnum` and `CheckAscending` take it.
    - Grid scans (`CheckGeometryChunk`, `CheckOwnerChunk`) skip sound entries through an inline test (`IsBadGridId` plus table bounds) before any name or subject is built. `CheckFace` builds its name and subject only on failure.
    - Per-object `name` locals were inlined into the messages. The tuple array of piece finishes became three direct checks.
    - `CheckOwnership` caches the last owner found sound (per space). The new `MapObjects.AnyLive` (no LINQ) replaces `LiveByIds().Any()` there, in `CheckAreaBounds`, `PassageRealization` and `LevelMapEditor.HasLiveChildren` (P6's quick win).
    - `TightBounds.OfAreas` uses a per-owner array, reused across spaces, instead of a `SortedDictionary`.
    - `CheckStrings` pre-sizes its dictionary. A typical map holds only 31 strings, so the P0 share (6.9 %) was not growth cost; it vanished from the profile with this change. Most likely GC pauses were charged to whichever frame allocated, like `Stopwatch.Stop` in P0.
    - Tests: exact messages pinned in `MapValidatorMessageTests` (before the change), plus `TightBoundsTests` and `AnyLive` tests. Mutation checks on `FieldName`, `IsBadGridId`, the face guard, the owner cache scope and the `OfAreas` loop bound all fail tests.
  - **Dropped:**
    - Computing `TreeDepths` once: areas number in the dozens, it doesn't show in the profile, and passing it would break the uniform check list.
    - A last-owner cache in `TightBounds`: with the array, a cell costs one indexed add.
  - **Strings built for every passing check, per cell, face or owned cell.**
    - **Runs:** on every editor construction (`MapIntegrity`) and in finalization.
    - **Where and what:**
      - `Internal/Generator/Map/Validator/MapIntegrity.cs:414`: `$"Cell {Format(point)} of space {spaceId} Feature"` for every non-empty cell, 2 strings even when `Feature == 0`.
      - `MapIntegrity.cs:424, 431`: the face `name` plus `$"{name} Opening"`, 3 strings for every non-empty face.
      - `MapIntegrity.cs:444`: a string for every owned cell.
      - `LilIssueSubject` is created eagerly for each of these.
      - `MapGeometryChecks.cs:351` (`CheckFace`): an eager `name` for every non-empty face.
  - **Strings built for every passing check, per object.**
    - `MapIntegrity.cs:261-365`: about 10 strings per area (name, plus one per field, child and tag); per piece, `name`, field strings, a tuple array and `source`. The same holds for openings, passages, portals, entities, links and table keys.
    - `MapGeometryChecks.cs:153-163` (`CheckFloats`): 2 to 3 strings per entity and per piece.
    - `MapObjectChecks.cs:72-74, 182-186, 232-235, 396-400` and `MapObjectChecks.Areas.cs:54, 61-62, 238-240, 319-320, 395-397, 446-454`: `$"{name} Kind"` and similar per object, passed to `CheckEnum`/`CheckAscending`.
  - **Fix:** test the cheap condition inline and build the name, message and subject only on failure. Helpers take the parts (`what`, `id`, `field`, cell) or a message factory, and format only when reporting.
  - **Owner checks repeated per cell.**
    - `MapObjectChecks.Areas.cs:194-197` (`CheckOwnership`): runs `LiveByIds(area.ChildIds).Any()` (LINQ plus a closure, about 4 allocations) for every owned cell with a valid owner. An owner is added to `reported` only when it has a problem. Fix: precompute a "live leaf of this space" flag per area once, or cache the last owner's result (as `BoundsTracker.CountOwners` does).
    - `TightBounds.cs:62-72`: two `SortedDictionary` lookups per owned cell (read, modify, write back a struct). Fix: an accumulator array indexed by owner − 1 (reset per space) plus a last-owner cache; iterate owners in id order afterwards.
    - `MapObjectChecks.Areas.cs:49, 103`: `TreeDepths` is computed twice. Fix: compute it once and pass it on.
  - **Dictionary growth in `CheckStrings`** (P0: 6.9 %, nearly all `Dictionary.Resize`). `Internal/Generator/Map/Validator/MapGeometryChecks.cs:57-71`.
    - **Problem:** a new `Dictionary<string, int>` without capacity, grown while every string is added.
    - **Fix:** create it with capacity `map.Strings.Count`. Find out why growth costs this much at this table size, for example whether the string table is larger than expected.
  - **Keep:** issue codes, messages, subjects and their order must be identical. Existing validator tests compare them.

- **P2. NotchFillers rewrite.** `Internal/Generator/Map/Realizers/NotchFillers.cs`. *(done 2026-12-07)*
  - **Result:**
    - SeedSweep (P0 options, 3 sweeps each, timing noise about ±3 %): mean generation time 1.39 → 1.27 ms (−9 %), median 1.34 → 1.22 ms. Mean allocation 1593 → 1295 KB per run (−19 %).
    - `report_map.md` and the non-timing `runs.csv` columns are identical to the P1 run.
    - The sweep compares only piece counts, so identity was also proven by two temporary checks, deleted afterwards: a verbatim copy of the old `NotchFillers` as an oracle, compared exactly on 500 random face configurations (every vertex and edge of 27 vertices each); and a hash of every piece (key, transform bits, finishes, source) of 300 sweep seeds, compared before and after.
    - Profile (`TestResults/Profiling/p2.*`): NotchFillers 18.6 % → 11.5 % of generator time (about −38 % absolute). `AddFillerPieces` as a whole is 19.3 %; of the rest, `FillerCandidates` is 3.9 % (P3).
  - **Done:**
    - P3's first item, the dirty-chunk test before `ForEdge`, using the new `EdgeCells`/`VertexCells`. On its own it was no faster, because `Touches` (allocating iterator, closure and delegate) now ran for every edge, and allocation grew by 93 KB per run. So P3's `Touches` rewrite (an allocation-free loop over chunk keys) was pulled in too. Together: about −4 % allocation, with no time change measurable within noise.
    - Faces are read through a `SpaceAccessor` (one per space per realize; the `LilSpace` overloads remain for tests).
    - `VertexFaces.TryRead` stops at the first plane without a face, and `ForEdge` stops after the plane ⊥B. Most candidates end after 2 to 8 reads.
    - The six edges at a vertex are derived from its twelve faces, with no reads. `EdgeCut` is generic over a struct face source: vertex faces at a vertex, on-demand accessor reads at an edge's ends. Loading all 24 end-vertex faces would cost more reads than the cuts need.
    - Value types throughout: `EdgeArms` and `VertexFaces` are structs, and `Triple<T>`/`Quad<T>` replace the small arrays. Breakpoints and the open-cell grid use `stackalloc` (insertion sort; sorted values are identical). Result lists are allocated only when a filler exists.
    - Mutation checks (quadrant mapping, both early exits, sort bound, `EdgeCells` axis, accessor quadrant sign) all failed the tests.
  - **Dropped:** memoising cuts per (vertex, axis) across a realize: `EdgeCut` is now 1.4 %.
  - **How often:** per candidate vertex (once P3's dirty-chunk test is in, only near dirty chunks).
  - **Problem:**
    - Every face read is `space.GetFace` (`:187`), with no chunk caching. A vertex costs at least 24 lookups (`VertexFaces.Of` plus 3 × `EdgeArms.Of`). A corner vertex costs about 200: 6 more `EdgeArms.Of`, and 24 `EdgeCut` calls from `UncoveredBoxes` (`:359, :373`).
    - `EdgeCut` (`:130`) rebuilds edges already stored in `VertexContext.Edges`; its `across` face (`:125`) is `around.Faces[axis, quadrant]`. `ForEdge` (`:89-90`) recomputes the cuts `ForVertex` made for both end vertices.
    - Allocations:
      - `EdgeArms` is a class holding two `Arm[2]` arrays, 3 objects per call (`:200-238`);
      - `int[3]` (`:120, :161`), `float[3]` (`:92-93, :165-166, :357-358`) and `ushort[3]` (`:258, :313`) per call or per quadrant;
      - per corner vertex: `VertexContext`, `EdgeArms[3,2]`, breakpoint lists plus a `Sort` (`:389-407`) and `bool[,,]`;
      - `new[] { Mid… }` per sub-cell (`:382`), and 2 arrays per merged box (`:441`).
  - **Fix:**
    - Load the 3×3×3 face neighbourhood of a vertex once into a scratch buffer, or read through a `ref SpaceAccessor`.
    - Make `EdgeArms` a struct with 4 `Arm` fields.
    - Pass the vertex context into `EdgeCut`.
    - Memoise cuts per (vertex, axis) for one realize.
    - Use `stackalloc`/`Span` or reusable scratch buffers for the small arrays.
  - **Keep:** filler output must stay identical. Existing `NotchFillers` tests, plus seed-sweep identity.

- **P3. Realizer** *(done 2026-12-07)*
  - **Result:**
    - SeedSweep (P0 options). The machine drifted by about 5 % during the work, so P2 (HEAD) and P3 were built side by side and swept alternately, 4 sweeps each: mean 1.318 → 1.224 ms (−7 %), median 1.264 → 1.165 ms (−8 %). Mean allocation 1295 → 1241 KB per run (−4 %).
    - `report_map.md` and the non-timing `runs.csv` columns are identical to the P2 run. A temporary hash of every piece, in list order, of 300 sweep seeds matched before and after; it was deleted afterwards.
    - Profile (`TestResults/Profiling/p3.*`): `Realize` 24.8 % → 18.7 % of generator time. `FillerCandidates` 3.9 % → 1.9 %, `Touches` 1.2 % → 0, `AddPiece` 4.9 % → 2.8 %. NotchFillers itself (10.5 %) is the largest part left.
  - **Done:**
    - Filler candidates are per-chunk vertex bitmaps instead of a `HashSet` and a sort. They are walked in global (Z, Y, X) order by interleaving the rows of a chunk row, so piece order is unchanged.
    - Only Y and Z faces mark candidates. Every filler needs faces on two planes through its vertex, so one of them is a Y or Z face, which has the vertex as a corner.
    - Every dependency box of a vertex holds the vertex's own cell, so when that chunk is dirty, `Touches` is skipped for all four boxes.
    - Internal `LevelMapEditor.AddPiece(keyId, …)`: no spec allocation and no key string round trip. It shares validation with the public overload. Filler keys are interned lazily, so the string table grows as before.
    - `PanelRotation` reads a precomputed table. `AddPiece` checks the 3 finishes without an array.
    - `TouchPiece` skips a repeat of the last stamp (same space, chunk and revision). Piece stamps stay, because consumers redraw from them.
    - Incremental paths: `IsStale` computes no box in a space without dirty chunks, but still drops pieces of gone sources. The entity loop tests the space before computing a footprint. `EntityOffset` computes the footprint once (`EntityFootprint.WorldBoxAndCells`) and reads faces through a `SpaceAccessor`.
    - Tests:
      - fillers follow global vertex order across chunk borders;
      - a floor edit leaves the fillers of clean neighbour chunks alone;
      - the internal `AddPiece` accepts valid input and rejects bad input;
      - stamps repeat per chunk and per revision.
    - Mutation checks:
      - Caught: per-chunk emit order, wrong Z-face corners, dirty flag from a neighbour chunk, entity box not grown, stamp cache ignoring the revision.
      - Survived, with no possible effect on output: wrong X-face corners, which led to dropping X marks; wrong upper Y-face corners; an early exit before the gone-source check (removing a source always stamps its space); a redundant opening space test (`Touches` checks the space itself), which was dropped.
  - **Dropped:** reserving `Pieces` capacity up front. List growth showed 2.5 % in the profile, but reserving was no faster in the sweeps and saved only 2 KB per run.
  - ~~**Edge fillers are built before the dirty-chunk test.**~~ Done in P2 (`NotchFillers.EdgeCells`, `NotchFillers.Axes`). `Internal/Generator/Map/Realizers/Placeholder/MapRealizerPlaceholder.cs:257-268`.
    - **How often:** per realize, for each candidate vertex, for each of 3 axes.
    - **Problem:**
      - `NotchFillers.ForEdge` runs before `Touches(..., fillers[0].Cells)`, which throws most results away. Each call costs `EdgeArms.Of` (4 face lookups, 3 allocations), plus 2 `EdgeCut` calls per quadrant at corners.
      - `new[] { X, Y, Z }` is allocated per vertex.
    - **Fix:**
      - Test `Touches` first, on the edge's cell box: `vertex − 1`, size 2×2×2 grown by 1 along the axis. This is the same box as `NotchFillers.cs:83`.
      - Use `NotchFillers.Axes`.
  - **Filler candidates scan the whole 3×3×3 chunk neighbourhood.** `MapRealizerPlaceholder.cs:272-305` (`FillerCandidates`).
    - **How often:** per realize, per dirty chunk.
    - **Problem:**
      - For each dirty chunk it reads every face of up to 27 chunks, and adds 4 corners to a `HashSet` for every face with a boundary. About 26/27 of those corners lie far from the dirty chunk.
      - The final sort uses a tuple lambda.
    - **Fix:**
      - Read only the faces within 2 cells of a dirty chunk, or prefilter each vertex by its 3×3×3 cell box.
      - Sort with `ChunkAddressing.KeyComparer`.
  - **Every piece, opening and entity is re-tested on each realize, with allocating code.** `MapRealizerPlaceholder.cs:111, 119-123, 145-166`.
    - **How often:** per realize, for all pieces, openings and entities, even when one chunk changed.
    - **Problem:**
      - `Touches` = `ChunkParts(cells).Any(part => …)` allocates an iterator, a closure and a delegate for every piece.
      - `IsStale`, the opening loop and the entity loop compute source boxes before checking whether the space has dirty chunks at all. `EntityCells` alone does an input check and 8 quaternion transforms.
      - `RemovePieces` wraps the predicate in a second closure (`Api/Editor/LevelMapEditor.Pieces.cs:73`).
    - **Fix:**
      - ~~Rewrite `Touches` without allocations: loop over the keys from `ChunkKeyOf(min)` to `ChunkKeyOf(max − 1)` with `HashSet.Contains`. Most boxes lie in a single chunk.~~ Done in P2.
      - Check `dirty.ContainsKey(spaceId)` before computing any box. Clean spaces only need the removed-source checks.
      - P7 replaces the scan with an index.
  - **Per-piece costs.**
    - **How often:** per face with a boundary in a dirty chunk (up to 3072 per chunk), per filler, per opening and per entity piece.
    - **Problem and fix:**
      - `MapRealizerPlaceholder.cs:243, 380`: a key string id is turned back into a string, then `AddPiece` re-hashes it in `Intern`. Fix: an internal `AddPiece` overload that takes a key id.
      - `MapRealizerPlaceholder.cs:244`: `PanelRotation` calls `Quaternion.CreateFromAxisAngle` (sin/cos) per face, although only 3 values exist. Fix: `static readonly Quaternion[3]`.
      - `Api/Editor/LevelMapEditor.Pieces.cs:45`: `new[] { Finishes.X, Y, Z }` per piece. Fix: check the 3 finishes directly.
      - `LevelMapEditor.Pieces.cs:59`: `TouchPiece` writes a stamp per piece (pattern b), the same key for a whole chunk. `MarkRealized` makes these stamps irrelevant anyway. Fix: skip piece stamps inside a realize, or stamp once per chunk.
  - **Entity offset recomputes the footprint.** `MapRealizerPlaceholder.cs:206-226` (`EntityOffset`).
    - **How often:** per entity piece added.
    - **Problem:** `WorldBox` and `Cells` both re-validate and recompute the footprint, and `MountedLayer(...).Cells()` does a `GetFace` lookup per cell.
    - **Fix:** compute the footprint once and read faces through `SpaceAccessor`.

- **P4. Editor box fills and revision stamps** *(done 2026-12-07)*
  - **Result:**
    - SeedSweep (P0 options), P3 (HEAD) built side by side and swept alternately, 4 sweeps each: mean 1.215 → 0.987 ms (−19 %), median 1.159 → 0.938 ms (−19 %). Mean allocation 1241 → 1180 KB per run (−5 %).
    - `report_map.md` and the non-timing `runs.csv` columns are identical to the P3 run.
    - A temporary hash of the full final map state (every chunk's arrays, every chunk stamp with its revision, all `Bounds`, the pieces) for 300 sweep seeds matched before and after; it was deleted afterwards.
    - Profile (`TestResults/Profiling/p4.*`): editor box fills 26.5 % → about 15.5 % of a smaller total (`FillChildren` 7.3 %, `FillOwners` 4.2 %, `FillFaces` 4.0 %).
  - **Done:**
    - `LilSpace`: the raw fills and `ForEachCell`/`ForEachOwner` loop rows directly (`Array.Fill` where possible). No closure per part, no `Cells()` iterator.
    - `BoundsTracker` batches (`BeginBatch`/`EndBatch`). Inside a batch, owner and in-use changes update counts only. The ancestors of an owner change are collected once while (space, old, new) repeats, and `Bounds` are written once per touched area and space at the end.
    - Editor per-chunk-part writers. `WriteOwnersInPart` takes a struct decider, so the JIT specializes it with no delegate; `WriteCells`/`WriteCellsInPart` does the same for cells. Each looks its chunks up once, creates a chunk only on a change, and stamps the part's chunk once if anything changed.
    - The writers are used by `FillOwners`, `FillChildren`, `FillCells`, `AddFeature` and `RemoveSingleFeature`. `RemoveArea` runs its writes in a batch.
    - `FillChildren` has no dictionary and no sort. Claims are sorted once in winner order, and the union of the parent's bounds and the claims is walked part by part, skipping parts with no claim and no owner chunk.
    - Check passes (`FillCells`' feature cells, `FillFaces`' openings) scan by chunk. Only when they find an offender, the old scan in cell or face order runs to throw the identical exception.
    - New tests (`Tests/Api/Editor/LevelMapEditorFillTests.cs`):
      - 200 random fill sequences, after every call checking tight bounds against a recount, the stamped chunks against a grid diff, and `FillChildren`'s winner rule against a naive per-cell computation;
      - first-offender messages across chunk borders, with the face test on X and Y planes.
    - Mutation checks, all caught: run cache keyed on the space only, space bounds left unpublished, parts stamped without a change (owners and cells), ties by id descending, unclaimed parent cells kept, check fallback in chunk order, an owner row off by one, the opening scan on the wrong axis. That last one first survived; the face test became a theory over two axes.
  - **Visit order relaxed** (decided 2026-12-07). Writes inside one editor call now go chunk part by chunk part, not in global cell order. This is not observable after the call: bounds are counts, all stamps in a call carry one revision, and all checks run before the first write. Only the first offender named by a failing check must keep the old order, and it does.
  - **Dropped:**
    - Pre-sizing the chunk dictionary in `LilChunkGrid`. Maps have 8–12 chunks per grid, so the 4.6 % shown under `Dictionary.Resize` is GC time charged to that allocation, not resize work. Pre-sizing measured no gain.
    - `AddFeature`'s empty-cell check stays as it was (feature boxes are a few cells).
  - **`FillOwners` / `WriteOwnerTracked`.** `Api/Editor/LevelMapEditor.Ownership.cs:42-55`.
    - **How often:** per cell of the box (root build, area claims).
    - **Problem:**
      - For every cell it does `GetOwner`, `GetCell`, `WriteOwner` (another lookup plus a limits check), `BoundsTracker.ChangeOwner` (two ancestor walks, which repeat for the same owners across the box), `UpdateInUse` and `Touch` (pattern b).
      - It uses the `box.Cells()` iterator.
  - **`FillCells`.** `Api/Editor/LevelMapEditor.Geometry.cs:45-59`.
    - **Problem:** two passes, each calling `GetCell` per cell, then `GetOwner`, `WriteCell` (lookup plus limits check) and `Touch` per changed cell.
    - **Same pattern:** `AddFeature` (`LevelMapEditor.Features.cs:66, 95-99`) and `RemoveSingleFeature` (`:158-162`).
  - **`FillFaces` check pass.** `LevelMapEditor.Geometry.cs:110`.
    - **How often:** per face of every wall or slab, about 6 calls per room.
    - **Problem:** the `rect.Faces()` iterator, plus `GetFace` (axis check and lookup) per face. The write itself is already chunked.
  - **`FillChildren`.** `Api/Editor/LevelMapEditor.Areas.cs:187-209`.
    - **How often:** per area expansion, over the whole parent box.
    - **Problem:**
      - A `Dictionary<LilPoint, int>` of every parent cell, filled through a `ForEachOwner` closure (a closure per chunk, a delegate call per cell).
      - Per claim cell, a `TryGetValue` plus a set.
      - A `List` copy plus a `Sort`.
      - `WriteOwnerTracked` per cell, with all the costs above.
  - **Raw fills.** `Data/Result/Map/LilSpace.cs:163, 182` (`ForEachCell`/`ForEachOwner`) and `:242, 261, 276` (raw `FillCells`/`FillFaces`/`FillOwners`).
    - **Problem:** a closure per chunk part, and a delegate call plus a `Cells()` iterator per cell (`ForEachInPart`, `:293-296`).
  - **Fix:**
    - One internal per-chunk-part writer. Loop over `ChunkParts(box)`; fetch the owner and geometry chunks once per part (skip missing chunks when writing 0 or reading empty); step the local index directly; stamp the part's chunk once if anything changed.
    - Use it for `FillOwners`, `FillCells`, `AddFeature`, `RemoveSingleFeature`, the `FillFaces` check and `RemoveArea` (P8).
    - In `FillChildren`, walk the union of parent bounds and claim boxes part by part. Pick each cell's winning claim from the few claim boxes (`Contains`), with the current tie rules. No dictionary, no sort.
    - In `BoundsTracker.ChangeOwner`, reuse the counted-area list while the (old, new) owner pair stays the same.
    - Make the raw `LilSpace` fills and `ForEachCell`/`ForEachOwner` closure-free.
  - **Keep:** the stamped chunk set and its revisions must stay the same; they are observable through `ChunksChangedSince`. ~~Cell visit order~~: relaxed, see above.

- **P5. Furniture placement** *(skipped)*
  - **Each placement try repeats the footprint work and builds messages that are thrown away.**
    - **Callers:** `Internal/Generator/Map/Builders/Placeholder/PlaceholderFurnishing.cs:388-403` (`ScanForChair`) and `:447-461` (`TryPlace`).
    - **Code involved:** `Api/Editor/LevelMapEditor.Objects.cs:136-229`, `Internal/Generator/Map/EntityPlacementRules.cs:40-119`, `Internal/Generator/Map/SlotOccupancy.cs:40-51`.
    - **How often:** up to `PlacementTries` (20) per pick, up to 64 picks per room, plus one per floor cell in `ScanForChair`. Failing is the common case.
    - **Problem:**
      - Footprint and slots are computed up to 5 times per placed entity: `CheckPlacement` (Cells), `CheckOpenings` (Slots) and `CollectOverlaps` (Slots), then again in `AddEntity`, which re-runs the full check, followed by `HoldSlots` (Slots) and `TouchEntity` (Cells). Each `Slots` call allocates a `bool[]` and a `List`.
      - Every failed try allocates an `IssueCollector` (3 collections), creates the anchor `LilIssueSubject` eagerly (`Objects.cs:204`), formats `MapText.Format`/`Describe` strings, and builds `With()` arrays (`EntityPlacementRules.cs:117`, `Concat().ToArray()`). The builders only read `.Count`.
      - `EntityPlacementRules.cs:44`: `cells.Cells().All(CoordinateLimits.IsCellInLimits)` is an iterator plus a delegate over the whole footprint. It is equivalent to `cells.IsWithinLimits`, which is O(1).
      - `EntityPlacementRules.cs:67-111`: `GetCell` and `GetOwner` per footprint cell (pattern a), `new[] { X, Y, Z }` per call, and `GetFace` per inner cell and per slot.
      - `SlotOccupancy.cs:42`: allocates a new `SortedDictionary` on every `FindOverlaps`, even when nothing overlaps.
      - `SlotOccupancy.Hold` (P0: 3.3 %, mostly `Dictionary.Resize`): the occupancy dictionary grows one entry at a time while the editor is built and while entities are added. Pre-size it in the editor constructor from the live entities' slot counts, or keep a reasonable initial capacity.
    - **Fix:**
      - Add an internal, non-allocating `HasEntityConflicts(spec)` that returns at the first problem, and an internal `TryAddEntity(spec, out id)` that checks once and adds. The builders use these.
      - Compute the world box, cells and slots once and pass them to `CheckPlacement`, `CollectOverlaps`, `Hold` and `Touch`.
      - Use `IsWithinLimits`, a `SpaceAccessor` and a static axis array; create the overlap dictionary lazily.
    - **Keep:** the public `FindEntityConflicts` and its issues stay exactly as they are.

- **P6. Step loop and quick wins** *(skipped)*
  - **Step loop.** `LevelGenerator.RunMap` calls `IsComplete`, `ExecuteStep` and `EstimateProgress` each step, so these run about 3 times per step.
    - `Internal/Generator/Map/MapGenerator.cs:157-159` (`FirstPending`): `Where().OrderBy().ThenBy().FirstOrDefault()` sorts all pending areas every step, so O(steps × A log A). Fix: a single linear scan for the minimum (depth, id).
    - `Internal/Generator/Map/Builders/AMapBuilder.cs:66-72`: `IsComplete` does 3 `Any` scans and is called again inside `EstimateProgress` (`:84`). Fix: compute completeness once per step and reuse it.
    - `AMapBuilder.cs:85-97`: `Where().ToList()` plus a `Sum` with a closure, and `FindBuilder` per building area.
    - `Internal/Generator/Map/Builders/MapBuilderRegistry.cs:32`: `TryGet` is a linear `FirstOrDefault` with a closure capturing `name`. Fix: a `Dictionary<string, AMapBuilder>`.
    - `Internal/Generator/Map/Builders/Placeholder/MapBuilderPlaceholder.cs:164-165` (`HasTag`): `Tags.Any(id => Strings[id] == tag)`. Fix: `TryGetStringId(tag, out id)` plus a `BinarySearch` on the tags, which are stored sorted by id.
    - `MapGenerator.cs:171` (`NewContext`): allocates a new `GetEditor` delegate and a `SeededRandom` per context. Fix: cache the delegate in a field and create `Random` lazily.
  - **`Enum.IsDefined` per call** (P0: 5.2 %).
    - **Where:**
      - `Internal/Status/GenerationProgress.cs:51`: `Enum.IsDefined(typeof(EnPhase), phase)` on every progress computation (`CompletePhase`, every map step through `RunMap`);
      - `Data/Status/LilIssue.cs:28, 30`: severity and code checked on every issue.
    - **Problem:** `Enum.IsDefined(Type, object)` boxes and uses reflection.
    - **Fix:** a range check against the enum's defined values, or the existing `EnumBytes.IsDefined` helper where it fits. `EnIssueCode` is not a byte enum, so it needs a range check or a cached set.
  - **Quick wins.**
    - ~~`Api/Editor/LevelMapEditor.cs:332` (`HasLiveChildren`): LINQ `LiveByIds().Any()` per `SetOwner`/`FillOwners`/`AdvanceArea`/`FinalizeArea`/`ResetArea`. Fix: a `for` loop over `ChildIds` that returns early.~~ Done in P1 (`MapObjects.AnyLive`).
    - `new[] { … }` per call or per face: `LevelMapEditor.Openings.cs:171`, `LevelMapEditor.Links.cs:155, 165` (plus `ToArray`/`ToList` at `:93, :120`), `LevelMapEditor.Features.cs:122`, `Internal/Generator/Map/Editor/PassageRealization.cs:102` (per owned cell, inside a lambda). Fix: static arrays or explicit code.
    - `Internal/Generator/Map/ObjectLinkRules.cs:57`: the `name` string is built for every Joined link on every realize. Fix: build it only on failure, or add a `bool CanJoin`.
    - `Internal/Generator/Map/MapRules.cs:97` (`AreAllCellsUnder`): a closure, an ancestor walk per cell, and no early exit. Fix: memo for the last owner and an early return.
    - `PassageRealization.cs:99-108` (`HasOpenFace`): a `|=` chain with no short-circuit, ancestor walks per face, and the public `BlocksMovement`, which re-validates the space id. Fix: short-circuit, memoise `IsUnder` per owner, read through `SpaceAccessor`, and test the face flags directly.

- **P7. Piece index by chunk and chunk revisions** *(skipped)*
  - **Problem:**
    - The realizer scans all pieces each realize (P3 only makes the scan cheaper).
    - `DeletePieces` (`Api/Editor/LevelMapEditor.cs:398-404`) runs `Map.Pieces.RemoveAll` with a capturing closure for every removed opening, feature or entity. `RemoveBoundGroup` (`LevelMapEditor.Links.cs:81-89`) does it per group member, so O(members × pieces).
    - `LilSpace.ChunkRevisions` (`Data/Result/Map/LilSpace.cs:57`) is a `SortedDictionary` with a delegate comparer.
    - `ChunksChangedSince` (`:96-97`) scans every stamped chunk with LINQ on every realize.
  - **Fix:**
    - An editor-maintained index from chunk key to pieces, and from source (kind, id) to piece count. It is rebuilt in the constructor and never stored in the map. Stale pieces come from a lookup; `DeletePieces` skips objects with no pieces; a bound group removes in one pass.
    - Make `ChunkRevisions` a `Dictionary` and sort in `ChunksChangedSince`, which already returns a new list.
    - Optionally keep a dirty-chunk set since `RealizedRevision`.
  - **Keep:** piece order in `Map.Pieces` must stay the same (it is serialized and compared).

- **P8. Reverse indexes and minor items** *(skipped)*
  - `FindListingPassage` (`Api/Editor/LevelMapEditor.cs:375-382`): scans every passage with `List.Contains` per removed feature or portal. Fix: an index from feature/portal id to passage, kept by `AddFeature`/`AddPortal` and rebuilt in the constructor.
  - `RemoveArea` (`LevelMapEditor.Areas.cs:285-301`): one `SortedSet` node per freed cell, then `WriteOwnerTracked` per cell. Fix: walk each subtree area's bounds part by part with the P4 writer. If areas overlap, collect the cells in a list and sort once.
  - `LilChunkGrid.GetOrCreate` (`Data/Result/Map/LilChunkGrid.cs:70-75`): copies the whole sorted key array for each new chunk, so O(C²) per run. Fine at today's sizes; revisit if maps grow.
  - Record-struct `==` and hashing in per-cell code (`Geometry.cs:54`, `LilSpace.cs:202, 214`; `LilSlotRef`/`LilFaceSideRef` dictionary keys): fine on CoreCLR, may box on older Mono/Unity runtimes. Consider hand-written equality if Unity profiling shows it.
  - Optional: the validator scans the owner grid 4 times, faces 4 times and cells 3 times. Merge the stage-3 grid passes into one pass per chunk. This is a constant factor only.

- **P9. Step-by-step runs** *(skipped)* (`EnRunKind.Step` / `Area`: one step per `Execute`).
  - **First: make it measurable.** *(done 2026-12-08)* SeedSweep started only `EnRunKind.All` runs (`SweepRunner.Generate`).
    - **Result:** `--run-kind all|area|step` added as described below; `runs.csv` gained `Executions`.
    - `GenerationStatus.Elapsed` is cumulative across resumes, so `GenerationMs` is the final `Elapsed`. It excludes the `PublishTerminal` copy (the stopwatch stops first); that copy shows in wall time and allocations only.
    - Step and All worlds of the same seed are not byte-identical: every realize raises `Revision` (`MarkRealized` → `BeginRevision`), and incremental realization appends pieces in another order. Geometry, graph, areas, stats and the piece multiset are identical. The check therefore compares `WorldCopy.CopyWithRevisionsReset` copies (new public helper: map revisions and chunk stamps set to 0) without pieces byte for byte, and the pieces as multisets (`SweepRunner.SameContent`). It runs as the determinism rerun, which is an `All` run for `area`/`step`.
    - Clean: 2000 runs each of `step` and `area` with `--determinism-every 1`; 500 runs each of `step` with `--end-at-phase graph` and `map`.
    - Baseline (`--runs 2000 --warmup 100 --determinism-every 0 --parallel 1`, 4 executions per run today): generation 0.94 → 1.47 ms mean (`all` → `step`), wall 1.24 → 2.32 ms, allocations 1180 → 2436 KB per run.
  - **Problem:** every `Execute` still:
    - builds a new `MapGenerator` and editor (`Internal/Generator/LevelGenerator.cs:473`): `MapIntegrity`, the `BoundsTracker` rebuild, `GetStringIds`/`GetPortalIndex` (each built and then copied into a second dictionary, `LevelMapEditor.cs:101, 105`);
    - realizes (`LevelGenerator.cs:496`), scanning all pieces until P7;
    - deep-copies the world in `PublishTerminal` (`LevelGenerator.cs:245`). `LevelGenSession.World()` (`Api/LevelGenSession.cs:419`) copies it again on every consumer call.
  - **Fix:**
    - Keep the `MapGenerator` (with its editor) as a `LevelGenerator` field that lives across `Execute` calls. Drop it on a failed step and whenever anything outside its steps can change the world.
    - Build the editor's string and portal dictionaries directly.
    - Keep `World()` returning a private deep copy on every call (decided 2026-12-07, see History). Reduce copy cost instead: the publish copy in `PublishTerminal` could copy only the chunks changed since the last publish (by `ChunkRevisions`).
  - **Do not:** return the stored published world from `World()`. It is frozen only by convention (all data types are mutable), so one consumer's mutation would silently change what every later call returns.

## Order of work

Phases are numbered in the order measured in P0 (renumbered 2026-12-07, see History). Shares are of the generator thread's time in the P0 profile.

1. ~~**P1 Validation** (50.5 %): lazy messages first (string formatting is 11 % of the total), then `CheckStrings`, `CheckOwnership` and `TightBounds`.~~ Done; validation is now 19.0 %.
2. ~~**P2 NotchFillers** (12.4 %).~~ Done; 11.5 % after it. Start it with P3's first item, the dirty-chunk test before `ForEdge`: it cuts the number of NotchFillers calls, so measure P2's own gain after it.
3. ~~**P3 Realizer** (7.1 %; the realizer as a whole, with P2, is 19.3 %).~~ Done; `Realize` is 18.7 % after it, mostly NotchFillers.
4. ~~**P4 Editor box fills** (11.3 %), mostly `FillChildren` and `WriteOwnerTracked`.~~ Done; about 15.5 % after it, of a smaller total.
5. ~~**P5 Furniture placement** (5.7 %).~~ Skipped.
6. ~~**P6 Step loop and quick wins**, mainly `Enum.IsDefined` (5.2 %); the step queries themselves are 0.1 %.~~ Skipped.
7. ~~**P7, P8, P9:** future-proofing only (each under 0.1 % today; P9 first needs a step-by-step SeedSweep option to be measured). Do them when maps grow, or drop them.~~ Skipped.

## Not issues

- `PublishProgress` copies nothing: it allocates one small status object per step.
- Table lookups (`AddTables`, `AddType`, `InternKeys`) run once per room or map, never per cell.
- The validators have no inherently O(n²) checks; cross-object checks already use dictionaries and sets.
- Messages built inside `throw` statements are cold paths.

## Per-phase rules

- Where output could shift (realizer pieces, fill order, stamped chunks, conflict results, validator issues), write the tests first and run them against the current code.
- Use mutation checks for new fast paths, for example by breaking an early return and confirming that a test fails.
- `dotnet build LostInLimbo.slnx` with no new warnings; `dotnet test LostInLimbo.slnx` green.
- Run SeedSweep before and after with the P0 options: `--runs 2000 --warmup 100 --determinism-every 0 --parallel 1`.
  - `report_map.md` must be identical, except for its "Command line" line if the options differ.
  - The non-timing columns of `runs.csv` must be identical: all except `GenerationMs`, `WallMs`, `GcGeneration`, `JitMethods`, `ThreadRunOrdinal` and `AllocatedKb`.
  - Record the mean and median of generation time and of allocated KB in History.
  - Re-profile when a phase is done (P0 trace command, `--runs 5000`) to confirm its bucket shrank.
- Speed comes first; memory and churn count only where they cost time. A change that saves allocations but measures slower is not done.
- Timing noise between identical sweeps is about ±3 %: compare the means and medians of 3 sweeps per side. The machine also drifts over time, so for small gains build the previous commit next to the working tree (`git archive HEAD` into a scratch folder) and alternate the sweeps.
- The sweep compares piece *counts* only. Changes that may move pieces (realizer, fillers) also need a piece-level check, for example a temporary hash of every piece over a few hundred sweep seeds, taken before and after.

## Done when

- Every phase is done or explicitly dropped, with the reason in History.
- Generated output is identical to the P0 baseline.
- The final timing and allocation numbers are recorded next to the P0 baseline.

## Open questions

- None currently.

## History

- 2026-12-08: P9's first part done: SeedSweep `--run-kind all|area|step` (see the phase). A step run costs about +0.53 ms generation time and +1256 KB per run over `all`, at 4 executions per run. Step and All worlds differ only in revisions and piece order, so they are compared by content.
- 2026-12-07: pass closed after P4; P5–P9 skipped as not worth it at today's map sizes (P5 furniture 7.8 %, P6 mostly `Enum.IsDefined`, P7–P9 under 0.1 %). Total: 2.20 → about 0.99 ms and 2123 → 1180 KB mean per run, output identical. A new pass (OPTIMIZATIONS_02) follows once more advanced builders make bigger maps; candidates then: validation (25.5 %), realizer and NotchFillers (23.0 %), editor fills and chunk allocation, and the skipped phases here.
- 2026-12-07: P4 done (see the phase for details). Against P3, in alternating sweeps: −19 % mean and median generation time, 1241 → 1180 KB mean per run, output identical (sweep, plus a temporary full-state hash). Decided: visit order inside one editor call may change. Profile after P4: map steps 26.5 %, validation 25.5 %, realize 23.0 % (NotchFillers 12.0 %), graph 10.3 %, furniture 7.8 %, world copy 5.2 %; chunk allocation (GC) shows about 5 % under `LilChunkGrid.GetOrCreate`.
- 2026-12-07: P3 done (see the phase for details). Against P2, in alternating sweeps: −7 % mean and −8 % median generation time, 1295 → 1241 KB mean per run, output identical. Lesson: machine drift (about 5 % within an hour) can exceed a phase's gain. When the numbers look odd, compare against a build of the previous commit, swept alternately. Profile after P3: map steps 35.9 %, validation 23.6 %, realize 18.7 % (NotchFillers 10.5 %), world copy 4.7 %; editor box fills (P4) are 26.5 % inclusive.
- 2026-12-07: P2 done (see the phase for details), with P3's dirty-test item and `Touches` rewrite. 1.39 → 1.27 ms and 1593 → 1295 KB mean per run, output identical (sweep, plus a temporary oracle and piece-hash check). Decided: priority is speed over memory and churn; phase order stays as numbered (P4 outranking P2 in the P1 profile does not reorder). Profile after P2: map steps 34.3 %, validation 22.0 %, P4 editor box fills 25.4 %, P3 realizer without NotchFillers 13.7 %, P2 NotchFillers 11.5 %, P5 furniture 7.6 %, P6 `Enum.IsDefined` 6.8 %.
- 2026-12-07: P1 done (see the phase for details). 2.20 → 1.39 ms and 2123 → 1593 KB mean per run, output identical. Validation fell from 51.3 % to 19.0 % of generator time. In the new profile, map steps are 30.8 % and the realizer 31.0 %. By phase: P4 editor box fills 23.8 %, P2 NotchFillers 18.6 %, P3 realizer without NotchFillers 12.6 %, P6 `Enum.IsDefined` 7.9 %, P5 furniture 6.3 %. Shares grew because the total shrank. P4 now outranks P2; the numbering is unchanged until decided otherwise.
- 2026-12-07: phases renumbered into the measured order (old → new): P4 → P1, P6 → P2, P1 → P3, P3 → P4, P2 → P5, P5 → P6, P7 stays, P9 → P8, P8 → P9. Earlier History entries keep the old numbers.
- 2026-12-07: P0 done. SeedSweep gained `AllocatedKb` (process-wide allocations per run, exact with `--parallel 1`). Baseline with `--parallel 1`: 2.20 ms mean and 2123 KB mean per run; the graph phase takes 0.13 ms and 91 KB, so the map phase plus finalization is 94 % of time and 96 % of allocations. Profile: finalization validation 51 %, realize 19 %, map steps 15 %. Re-ranked to P4, P6+P1, P3, P2, P5, then P7, P9 and P8 as future-proofing. New items: `CheckStrings` dictionary growth (P4), `Enum.IsDefined` (P5), `SlotOccupancy.Hold` growth (P2).
- 2026-12-07: P8 question closed: `World()` keeps returning a private deep copy on every call. Returning the stored published world would break its documented promise (mutating the result has no effect on later calls) and is enforced by nothing; the saving is one copy per publish, not a quadratic cost. Revisit only if P0 profiling of Step runs shows the copy matters: then add an opt-in read-only accessor (for example `WorldShared()`, must not be mutated) next to `World()`, and keep `World()` unchanged.
- 2026-12-07: written from a code review of the editor, builders, realizer, validator and step loop, after the BoundsTracker and editor-reuse fix (20.01 ms → 10.68 ms mean on 2000 runs).
