Bigger issues found during maintenance (see `MAINTENANCE.md`) that need a decision or a wider change.
Number issues in `twodigitnumber` format, for example `01`. New issues always at end, do not reuse numbers or gaps in numbering. If no issues present, start from `01`.
Remove an entry when it is fixed.

Issue template:

## X-99: One-sentence summary of issue
- **Where:** Where it is.
- **What:** What it is.
- **Effect:** Result of bug.
- **Possible fix:** Proposed way or ways to deal with issue.
- **Solution:** Only reviewer fills it, you should leave it empty. Proceed with fix only when Solution is filled.

# Issues

## 01: Issue and exception messages depend on the system's culture

- **Where:** `Internal/Generator/Map/Validator/MapObjectChecks.cs` (`AddShortEdge`, `FrameProtrusion`), `MapObjectChecks.Areas.cs`
  (degeneration, positions, scale), `MapGeometryChecks.cs`, `Internal/Generator/Map/EntityPlacementRules.cs`, and exceptions of
  `Api/Editor/LevelMapEditor*.cs`. Also `LilInset`, whose generated `ToString` goes into messages.
- **What:** Floats in plain interpolated strings are written in the system's culture: `MaxU 0 < 0.1` on an English system is
  `MaxU 0 < 0,1` on a Polish one. The catalog checks and some map checks already use `FormattableString.Invariant`, so one report can mix both.
- **Effect:** `LilIssue` compares its `Message`, so the same map gives results that are not equal on two machines. Tests that compare such a
  message pass on one system and fail on another. Generated maps are not affected.
- **Possible fix:** Let `IssueCollector` take `FormattableString` and format it invariantly, and use a shared helper for exceptions and
  `ToString` of data types. Alternatively forbid it with analyzer rule CA1305. Many call sites, so not done on the spot.
- **Solution:** Accepted invariant format that do not depend on culture of local machine (use English formatting, like `0.1`). Also, review other tests for same problem with same solution.
