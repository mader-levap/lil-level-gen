Issues found while reviewing undertakings that are not built yet. The review only writes them down; it changes neither the undertaking nor any code.
Number issues in `twodigitnumber` format, for example `01`. New issues always at end, do not reuse numbers or gaps in numbering. If no issues present, start from `01`.
Remove an entry when its solution is worked into the documents.

Issue template:

## X-99: One-sentence summary of issue
- **Depends on:** Issues to solve before or together with this one. Left out when there are none.
- **Where:** Where it is: document and section.
- **What:** What it is, with the evidence.
- **Effect:** What goes wrong if it is built as written.
- **Possible fix:** Proposed way or ways to deal with issue, the recommended one first.
- **Solution:** Only reviewer fills it, you should leave it empty. Proceed with fix only when Solution is filled.

Issues 01–39 came from the general review of `05/UNDERTAKING_05.md` (2026-12-26). They were worked into 05 and the documents around it on 2026-12-27 and removed here. This file in commit `27a0ce2` still has them, with their reasons and measurements. Issues 40 and 41 were found while doing that and worked in the same day; commit `2694716` has them. The next number is 43.

# Issues

## 42: It isn't said what is built when a graph passage fits no door
- **Where:** `05/UNDERTAKING_05.md`, Framework, Cutting openings, "Where".
- **What:** A door that fits nowhere is "a counted fallback" there, but not what stands in its place. Found while building P1.4: a door is 1 × 3 faces, so two rooms that share a wall only 1 or 2 cells high can't have one. The same goes for a wall that is all openings, or where something stands in every clearance.
- **Effect:** `OpeningCutter` returns nothing, and the passage stays planned. Then a node can't be reached, or the run fails without a clear reason. A room alone isn't affected: its entrance is simply left out. Needed from P4.1 on, where doors realize passages.
- **Possible fix:**
  - A plain hole without an asset, as large as the wall allows, when the edge has no lock, isn't secret and goes both ways. It is counted as a fallback.
  - Otherwise the run fails with a reason (`MapBuildContext.Fail`), because a hole can't be locked, hidden or passed from one side only.
  - Alternative: always fail. Simpler, but degenerated layouts with low rooms would fail often.
- **Solution:**
