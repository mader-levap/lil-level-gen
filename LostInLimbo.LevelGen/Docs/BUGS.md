# Bug review

- Date: 2026-12-21, commit `6e8d6a9`.
- Scope: the library, then SeedSweep and Pictures. Tests were read for intent only. The review itself changed no code.
- Paths are relative to `LostInLimbo.LevelGen/` unless they start with another project's name.
- Status: *Confirmed* = reproduced with throwaway code in a copy of the solution; *By reading* = follows from the code, not run; *Suspected* = says what would settle it; *Fixed* = reproduced, then fixed with tests.
- Severity: *High* = wrong or corrupt output, crash, softlock or hang; *Medium* = wrong in a reachable edge case; *Low* = minor or unlikely.

Baseline:

- Build: 0 warnings, 0 errors.
- Tests: 4842 passed.
- Default seed sweep (10,000 runs): no errors, no warnings.
- Larger graph-only sweep (150,000 runs, prefix `big`): 1 run failed, see BUG-01.

## Summary

16 findings: 1 High, 9 Medium, 6 Low.

| Id | Severity | Status | Title |
|---|---|---|---|
| BUG-01 | High | Fixed | Graph validator rejects beatable levels that have a secret loop |
| BUG-02 | Medium | Fixed | Graph validator ignores that crossing a locked one-way passage proves the key is held |
| BUG-03 | Medium | Fixed | Partial realization leaves an entity's piece at an outdated position |
| BUG-04 | Medium | Fixed | World writer saves files its reader refuses |
| BUG-05 | Medium | Fixed | Two bodies on opposite sides of a thin wall count as overlapping |
| BUG-06 | Medium | Fixed | An `Open` passage counts as realized where the areas touch only through solid cells |
| BUG-07 | Medium | Fixed | Map validator crashes on a broken chain of carried entities |
| BUG-08 | Medium | Fixed | Large but valid config numbers overflow |
| BUG-09 | Medium | Fixed | A two-passage secret breaks its own `MaxEdges` of 1 |
| BUG-10 | Medium | Fixed | Linear builder accepts `MaxEdges = 1` but can't honour it |
| BUG-11 | Low | Fixed | Pausing just after a cancel can publish a map without up-to-date pieces |
| BUG-12 | Low | Fixed | Elapsed time drops to zero when a run is resumed |
| BUG-13 | Low | Fixed | Text seed with a broken Unicode character fails with an undocumented exception |
| BUG-14 | Low | Fixed | Pictures: `draw --out x.png` deletes the picture it just wrote |
| BUG-15 | Low | Fixed | SeedSweep: some accepted arguments crash it or break its table |
| BUG-16 | Low | Fixed | `GENERATOR.md` gives the wrong size cap |
| BUG-17 | Low | Fixed | SeedSweep: the reproduce command doesn't quote characters special to a shell |

Suggested order of fixing:

1. BUG-01 to BUG-17: done.
2. The rest whenever convenient.

## Progress

- [x] 1 Foundations
- [x] 2 Props and config
- [x] 3 Session and run control
- [x] 4 Graph builders, metadata, processors
- [x] 5 Obstacle placer and graph validator
- [x] 6 Map data and read API
- [x] 7 Serialization
- [x] 8 Map editor
- [x] 9 Placement rules
- [x] 10 Map validator
- [x] 11 Builders
- [x] 12 Realizers
- [x] 13 Tools
- [x] Cross-cutting pass

## Findings

### BUG-01: Graph validator rejects beatable levels that have a secret loop

- Severity: High (rare, but the seed yields no world). Status: Fixed.
- Where: `Internal/Generator/Graph/Validator/GraphValidator.cs:472` (`CheckStrandedSolutions`), `:658` (`CollectForcedPois`).
- What: for each one-way passage the check assumes the player holds only keys that lie on *every* route to it. If two routes need different keys, neither counts as held. The check also doesn't notice that the player can walk straight back, so a harmless `A -> S -> A` secret detour is reported as stranding keys.
- Scenario: `dump 62632 --seed-prefix big --end-at-phase graph` (difficulty 10, Simple, size 7) ends in `ValidationError: SolutionStranded`, 4 issues. Room N1 can be entered by a door needing key 2, or through the exit room by a door needing key 1. An exhaustive search over all 47 reachable (room, keys) states finds no state from which the exit or the goal is out of reach.
- Fix: skip a passage when the flood from its far side, with the held keys, gets back to `edge.From`: the crossing is then reversible. Tried in the copy: the seed above then generates without errors, and the existing validator tests pass.
- Test: hand-made graph with two differently locked routes into a room that has an `A -> S -> A` loop; expect success.

### BUG-02: Graph validator ignores that crossing a locked one-way passage proves the key is held

- Severity: Medium. Status: Fixed.
- Where: `Internal/Generator/Graph/Validator/GraphValidator.cs:478`.
- What: `held` leaves out the solutions required by the passage's own conditions.
- Scenario: Start - key room (K); Start -> A one-way, needs K; A - Exit, needs K. Nobody can reach A without K, but the result is `SolutionStranded` for K, with `AllowOneWayDeadEnds` on or off.
- Fix: a node counts as surely visited when, without entering it, nobody can cross the passage (not only: reach it). This also covers a key that leads to the passage's key, which adding only the passage's own keys would miss.
- Test: the graph above; expect success.

### BUG-03: Partial realization leaves an entity's piece at an outdated position

- Severity: Medium (the drawn map depends on the order of edits). Status: Fixed.
- Where: `Internal/Generator/Map/Realizers/Placeholder/MapRealizerPlaceholder.cs:269` (`Grown`), used at `:237-238`; the reads it misses are in `Internal/Generator/Map/DrawnFit.cs:307` (`Side`).
- What: an entity's piece is redone when a changed chunk touches its footprint grown by one cell towards +X, +Y and +Z only. Its offset also depends on the cell one step towards minus (solid or unowned), and on the plus side on faces owned by the cell two steps away. A change there, in a neighbouring chunk, goes unnoticed.
- Scenario: a 2 x 2 carpet (inner box inset 0.25) on cells X 16..17, with a 0.5 m wall on plane X = 18. Realize, make cell X = 15 (in the previous chunk) solid, realize again: the carpet stays at X = 16.75, while a full realization puts it at 17. The map is valid before and after. The same scene shifted by 4 cells, so that everything is in one chunk, is correct.
- Fix: entities and features now share one rule, `DrawnFit.DependencyCells`: one cell towards minus, two towards plus. Features had the same gap on the plus side only (stairs between a thick wall and an opening whose frame stands out).
- Test: the scenario above, comparing the partial with a full realization.

### BUG-04: World writer saves files its reader refuses

- Severity: Medium (the saved level can't be loaded). Status: Fixed.
- Where: `Internal/Serialization/MapBinaryWriter.cs:105` and `:300`; checks in `Internal/Serialization/MapBinaryReader.cs:96-99` and `:333`.
- What: the writer promises to reject what the reader can't restore, but doesn't check `Revision`, `RealizedRevision` or the chunk stamps. All but the stamps are publicly settable.
- Scenario: `Revision = 5, RealizedRevision = 7` writes 185 bytes; reading them throws `InvalidDataException`. The same happens when `Revision` is reset to 0 on a map with a chunk stamped 3.
- Also found while fixing: the editor could make such a map itself. Removing an entity outside the coordinate limits from a broken loaded map (or a link of a feature outside them) stamped a chunk outside the limits, which the reader refuses.
- Fix: the writer checks the same ranges, and the stamped chunks' keys, and throws `ArgumentException`. The editor stamps nothing outside the limits, so a repaired map can be saved.
- Test: both maps above; expect `ArgumentException` from `Write`.

### BUG-05: Two bodies on opposite sides of a thin wall count as overlapping

- Severity: Medium (valid maps are refused; the placeholder's own thin wall is 0.15 m). Status: Fixed.
- Where: `Internal/Generator/Map/DrawnOverlapRules.cs:145` and `:150` (`Grow`).
- What: a body close to a wall is grown 0.1 m into the wall, measured from the wall's surface. When half the wall is thinner than that, the box comes out past the wall's middle plane, so the boxes from both sides meet.
- Scenario: two 0.6 x 0.6 x 0.4 bodies at X = 3.7 and X = 4.3, with a wall on plane X = 4. Thickness 0.05, 0.15 and 0.19 give `MapEntityOverlap`; 0.25 gives nothing.
- Also found while fixing: with a wall thinner than 0.1 m a picture on the other side was enough; and growing could make the box smaller. A body clipping into a thick wall deeper than 0.1 m was cut back to that depth, so a real overlap with a picture on a thinner part of the same wall was missed.
- Fix: a grown box stops at the wall's plane and is never smaller than the drawn box.
- Test: the scenario above for thin and thick walls; expect no overlap.

### BUG-06: An `Open` passage counts as realized where the areas touch only through solid cells

- Severity: Medium. Status: Fixed.
- Where: `Internal/Generator/Map/Editor/PassageRealization.cs:112` (`IsOpenBetween`), used at `:47`.
- What: the check looks at the owners and at the face, but not at whether the two cells are solid. A face inside solid mass has no boundary, so it reads as open.
- Scenario: two neighbouring areas, the wall between them removed and the cells along it filled solid on both sides. `MarkPassageRealized` accepts the passage, and the map validator reports nothing.
- Fix: both cells must be non-solid. One solid cell is enough to block (rock on one side only was accepted too); a feature's cell doesn't block.
- Test: the scenario above; expect the editor to refuse and the validator to report `MapPassageRealizationMismatch`.

### BUG-07: Map validator crashes on a broken chain of carried entities

- Severity: Medium (a broken map is exactly what the validator is for). Status: Fixed.
- Where: `Internal/Generator/Map/Validator/MapObjectChecks.Areas.cs:479` (`IsCarriedCheckable`), used at `:327`; `:445` (`RootIdOf`) relies on the same assumption.
- What: only the direct support is checked, but the slots are computed from the root of the chain.
- Scenario: E3 stands on E2, which stands on E1.
  - `E2.Support` set to an invalid id (5): `ArgumentException`, "Entity 3 is carried by entity 2; its slots depend on its root...".
  - `E1.Position.X = NaN`: `ArgumentException`, "Entity 1 has a non-finite position...".
- Also found while fixing:
  - A root in another space than what it carries crashed the validator too.
  - The map editor had the same gap. Loading a map with a root in another space threw; so did placing an item on a broken chain, and adding anything near a sound table that carries an item at NaN. An item at NaN was also reported as overlapping everything else on its table.
- Fix: a carried entity takes part only with a sound root (`StackingRules.SoundRootOf`: found, in the same space, footprint computable), and in the validator only when the root's placement can be checked. Otherwise it claims nothing. The editor refuses to place things on a broken chain with `MapEntitySupportInvalid`.
- Test: both maps, and every other fault of the root; expect reported issues and no exception.

### BUG-08: Large but valid config numbers overflow

- Severity: Medium. Status: Fixed.
- Where: `Internal/Utils/Evals/EvalWeights.cs` (`Pick`, int total); `Internal/Generator/Graph/Builders/GraphBuilderLinear.cs` (`LastTarget`, `FalloffWeight`); `Internal/Generator/Graph/Processors/ProcRelSecrets.cs:292`; `Data/Config/Graph/Proc/CnfProcNodeRelSizeOpt.cs:158`.
- What: these settings have a lower bound but no upper one, and are then added or summed as `int`.
- Scenarios, all passing `Validate`:
  - `CnfProcNodeObjectivesOpt.WeightNoPoi = 1_000_000_000` on 6 nodes: `ArgumentOutOfRangeException` from `SeededRandom.NextInt`.
  - `CnfGraphBuilderLinear.MaxConditionDistance = int.MaxValue`: the same exception.
  - `CnfGraphBuilderLinear.MaxSkipDistance = int.MaxValue`: no error, but no extra passages at all (19 instead of 29 at size 20).
  - `CnfProcRelSecretsOpt.MaxExitDistance = int.MaxValue`: the same exception for every seed tried on chains of 3, 5 and 7 nodes (50 of 50 each). Chains of 4 and 6 only get away with it because the sum wraps back to a positive number.
  - `CnfProcNodeRelSizeOpt.Steps` near `int.MaxValue`: `Validate` itself allocates an array of that size (by reading).
- Also found while fixing:
  - `CnfGraphBuilderLinear.MaxEdges = int.MaxValue`: the count of free slots overflowed, so on some sizes the builder stopped adding extra passages to save room for secrets.
  - `CnfProcNodeRelSizeOpt.MinSize = int.MaxValue` with one step was accepted, although it doesn't fit once rounded through `float`.
- Fix: upper bounds in `Validate`: distances up to `CnfGraph.MaxSize`, weights up to 1,000,000, `Steps` up to 110, `MinSize` up to 2,147,483,520. `EvalWeights.Pick` sums as `long` and rejects a total that doesn't fit, and the free slots are counted as `long` (a very large `MaxEdges` stays allowed).
- Test: each setting at its maximum builds a graph or is rejected by `Validate`.

### BUG-09: A two-passage secret breaks its own `MaxEdges` of 1

- Severity: Medium. Status: Fixed.
- Where: `Internal/Generator/Graph/Processors/ProcRelSecrets.cs:128`; allowed by `Data/Config/Graph/Proc/CnfProcRelSecretsOpt.cs:105`.
- What: the two-passage layout is rolled without checking that the new secret node may have two passages.
- Scenario: `Amount = 1, MaxEdges = 1, ChanceTwoPassages = 1, ChanceReturnToHost = 0` on a 4-node chain gives a secret node with cap 1 and 2 passages. The graph validator reports that as `NodeOverMaxEdges`.
- Fix: roll the two-passage layout only when `Options.MaxEdges >= 2`.
- Test: the options above; expect one passage.

### BUG-10: Linear builder accepts `MaxEdges = 1` but can't honour it

- Severity: Medium. Status: Fixed.
- Where: `Data/Config/Graph/Builder/CnfGraphBuilderLinear.cs` (`Validate`); `Internal/Generator/Graph/Builders/GraphBuilderLinear.cs` (`CreateSkeleton`).
- What: every inner node of the chain needs two passages.
- Scenario: `MaxEdges = 1`, size 3 or 5: the builder reports success with nodes of degree 2, over their cap of 1. Size 2 is fine.
- Fix: `Validate` requires at least 2.
- Test: `Validate` with `MaxEdges = 1` throws.

### BUG-11: Pausing just after a cancel can publish a map without up-to-date pieces

- Severity: Low (tiny time window). Status: Fixed.
- Where: `Internal/Generator/LevelGenerator.cs` (`Execute`, `PublishTerminal`, `RunMap`).
- What: a cancel seen at a map step boundary skips `Realize()`. If a pause request arrives before the result is published, `Cancelled` is rewritten to `Paused` and the unrealized world is published.
- Fix: `TryPublishCancelled` decides between pause and cancel once; when the pause wins, `Execute` realizes the map before publishing it.
- Test: cancel, then request a pause, from a hook inside each step-boundary check; expect a paused world without stale chunks that resumes to the same map as an uninterrupted run.

### BUG-12: Elapsed time drops to zero when a run is resumed

- Severity: Low (until the worker's first update). Status: Fixed.
- Where: `Internal/Status/GenerationStatusStore.cs` (`TryBeginResume`).
- What: the claim copies only `Seed` and `Completion`, though `GenerationStatus.Elapsed` is documented as cumulative. `ValidationIssues` are dropped too.
- Scenario: a paused status with `Elapsed = 3 s` reads `00:00:00` right after `TryBeginResume`.
- Fix: the claim keeps the whole paused status and changes only the result (`current.Status with { Result = Running }`).
- Test: the scenario above; expect the paused status with only the result changed.

### BUG-13: Text seed with a broken Unicode character fails with an undocumented exception

- Severity: Low. Status: Fixed.
- Where: `Internal/Utils/Rng/SeedDerivation.cs` (`FromText`); not caught by `PropMain.Validate`.
- Scenario: `LevelGenConfig.Execute(new PropMain { TextSeed = "abc\uD800" })` throws `ArgumentException` ("invalid Unicode code points", parameter `strInput`).
- Fix: `PropMain.Validate` rejects such text with a clear message (`TextChecks.CanNormalize`); `FromText` does the same for internal callers.
- Test: the scenario above; expect the error to name `TextSeed`.
- Also found while fixing: a seed with U+FFFE failed the same way, and `LevelGenSerializer` saved a seed with a lone surrogate instead of refusing it.

### BUG-14: Pictures: `draw --out x.png` deletes the picture it just wrote

- Severity: Low (tool). Status: Fixed.
- Where: `LostInLimbo.LevelGen.Pictures/Program.cs` (`Write`), `LostInLimbo.LevelGen.Pictures/Drawing/BrowserPng.cs` (`TryRender`).
- What: the SVG is written to the `--out` path. The PNG path is the same path with its extension changed to `.png`, so here it is the same file, and it is deleted before the browser reads it.
- Scenario: `draw small-annex --out x.png` prints the path, then "No PNG: the browser ended with code 0 and no picture.", exits with 0 and leaves no file.
- Fix: `--out` takes a file name without extension (only `a-z`, `0-9`, `_` and `-`; the folder is free), and the tool adds the extension, so the SVG and the PNG never share a path.
- Test: parser tests for refused and accepted names; each command writes exactly the expected file.

### BUG-15: SeedSweep: some accepted arguments crash it or break its table

- Severity: Low (tool). Status: Fixed.
- Where and scenarios (first three: unhandled exception):
  - `dump 5 --text-seed ""`: the parser treats an empty seed as not given (`Validate` in `LostInLimbo.LevelGen.SeedSweep/Cli/SweepOptionsParser.cs`), but the run only checks for null (`RunDump` in `LostInLimbo.LevelGen.SeedSweep/Program.cs`).
  - `--start-index 2147483647 --runs 2`: the run index overflows (`RunAll` in `LostInLimbo.LevelGen.SeedSweep/Runner/SweepRunner.cs`).
  - `dump --text-seed <300 characters>`: the seed becomes the file name, which is too long (`RunDump`). The dump is lost, because it is printed only after the file is written. A long list of indices has the same problem.
  - `--seed-prefix a,b`: the seed is not quoted in `runs.csv`, so data rows have 70 columns under a 69-column header (`BuildCsv` in `LostInLimbo.LevelGen.SeedSweep/Export/SweepReport.cs`).
- Fix: the parser refuses a blank `--text-seed` and a last run index over `int.MaxValue`; `ResultPaths.DumpFileName` shortens long names, and the dump is printed before it is written; `runs.csv` quotes values that need it.
- Test: one per scenario.
- Also found while fixing: a line break in an error message (some .NET messages have one) broke the Markdown tables of the reports. It now becomes a space.

### BUG-16: `GENERATOR.md` gives the wrong size cap

- Severity: Low (documentation). Status: Fixed.
- Where: `Docs/GENERATOR.md:38` says 100; `Data/Config/Graph/CnfGraph.cs:31` has `MaxSize = 110`, as does `OBSTACLES.md`.
- Fix: change the document to 110.

### BUG-17: SeedSweep: the reproduce command doesn't quote characters special to a shell

- Severity: Low (tool). Status: Fixed.
- Where: `JoinArguments` in `LostInLimbo.LevelGen.SeedSweep/Cli/SweepOptionsParser.cs`.
- What: the "Reproduce" command in `options.md` quoted only arguments with white space or quotes. Others special to a shell (`|`, `&`, `;`, `$`, a backtick, `*`, `<`) stayed as they were.
- Scenario: `--seed-prefix "a|b"` gives a command that pipes into `b` when pasted.
- Fix: every argument with a character outside a safe set is quoted for bash: in double quotes where those are enough (they also work in PowerShell and cmd), else in single quotes, since double quotes still expand `$` and backticks.
- Test: every ASCII character at each place of an argument, read back the way bash does.

## Open questions

1. `LevelGenSession.Resume` that fails to launch (e.g. a disposed cancellation token) turns a paused session into `Error` and drops its world (`Api/LevelGenSession.cs:497`). Documented as a launch failure; is losing the paused world intended? That error status also reports zero completion and elapsed time and no validation issues.
   - **Decided and done:** no. The session stays `Paused` with the same status and world, `GenerationStatus.Error` holds the reason, and it can be resumed again. (On current .NET a disposed token doesn't fail; a thread that can't be started does.)
2. The editor accepts a string with a broken Unicode character (a lone surrogate) into the map, and saving that map then throws. Should the editor refuse it?
   - **Decided and done:** yes. `LevelMapEditor` throws `ArgumentException` in the call that brings the text in, and the map stays unchanged. The rule is the text seed's (`TextChecks.CanNormalize`). Area tags needed no new check: they allow only `a-z`, `0-9`, `_` and `.`.
3. An `Open` passage without a `Region` counts as realized when the only way between its areas is a doorway of another passage, even a locked one (`PassageRealization.IsOpenBetween` accepts any face that passes movement). Should faces with an opening be excluded?
   - **Decided and done:** yes. An `Open` passage needs a face without any opening, with or without a `Region`; the editor and the validator share the rule. An arch or a hole in a wall belongs to a `Door` passage.
4. An opening added to a passage that is already `Realized` leaves the state as it is, even if the passage no longer meets its rules. The validator reports it later. Should the editor re-check?
   - **Decided and done:** yes. `AddOpening` and `AddFeature` refuse an element that doesn't fit the kind of a `Realized` passage, and `FindFeatureConflicts` reports it. Fitting elements are accepted, `Planned` passages take any, and a portal never breaks a passage. Changes to walls, cells and owners are still left to the validator.
5. Two flat carpets under which the slabs have different thicknesses are not compared for overlap, because they are not in the same plane. That follows the documented rule; is it wanted?
   - **Decided and done:** no. Flat items are compared when they have the same mount on the same grid plane, whatever their drawn heights. Items thicker than 1 cm are still compared by their exact boxes.

## Without findings

- Slice 6, map data and read API.
- Slice 11, builders.
- Cross-cutting pass: every hash set or dictionary that is enumerated is sorted first or its order can't affect the result; every data field is written, read and copied (`LilWorld.RunId` is left out on purpose).

## Limits of this review

- Only Windows with .NET 8 was used. Whether floating-point results are the same on other platforms or in Unity was not checked.
- Threading in the session was checked by reading, not by stress tests.
- Tests were not reviewed themselves.
