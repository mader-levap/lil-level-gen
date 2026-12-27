Issues found while reviewing undertakings that are not built yet. The review only writes them down; it changes neither the undertaking nor any code.
Issue identifier has `capitalletter`+`twodigitnumber` format, for example `A01`. New issues always at end, do not reuse numbers or gaps in numbering if any issues are present.
If no issues present, start from `A01`, unless other identifier is specified. If numbers overflow, change letter, for example `A99` -> `B01`.
Remove an entry when its solution is worked into the documents.

Issue template:

## X99: One-sentence summary of issue
- **Depends on:** Issues to solve before or together with this one. Left out when there are none.
- **Where:** Where it is: document and section.
- **What:** What it is, with the evidence.
- **Effect:** What goes wrong if it is built as written.
- **Possible fix:** Proposed way or ways to deal with issue, the recommended one first.
- **Solution:** Only reviewer fills it, you should leave it empty. Proceed with fix only when Solution is filled.

Issues 01–39 came from the general review of `05/UNDERTAKING_05.md` (2026-12-26). They were worked into 05 and the documents around it on 2026-12-27 and removed here. This file in commit `27a0ce2` still has them, with their reasons and measurements. Issues 40 and 41 were found while doing that and worked in the same day; commit `2694716` has them. Issue A42 was found while building P1.4 and worked in the same day; the History of 05 has its reasons.

The next issue identifier is `A43`.

# Issues
