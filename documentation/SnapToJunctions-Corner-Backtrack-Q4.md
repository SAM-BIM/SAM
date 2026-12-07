# SnapToJunctions corner backtrack (Softhouse C109/C203) — Q4 (2026-12-07)

Status: local branch `fix/snap-to-junctions-orientation-q4` from `sow/2026-Q4` `f8f8eb64`, **not pushed, no PR yet**.
**Tested content `012ff88a`** (code and tests); later commits change this record only. Not merged; no merge is authorised.
Investigation and bounded task: SAM-BIM parent `.issue233/softhouse-c109-c203-20261206/REVIEW.md` (machine-local).

## Problem

In Softhouse, reversing the face order of solid `#85` makes `SnapToJunctions` drop the 13.42 m2 slab between Carpark 2
C109 and Bed 4 C203, and the two rooms close as one 109.453 m3 cell. Three junction lines meet at one snapped corner
(the unmoved skew edge, the x 2.4226 return and the y 6.0126 step). Their two intersections land within the 1 µm distance
tolerance of each other: 3.737 µm forward in stored order, 0.229 µm **backwards** in reverse order. The collapse guard
read the winding with `Polygon2D.GetOrientation()`, which returns the first non-collinear turn of the convex-hull-filtered
outline. With the backtrack on the hull, that turn depends on the start vertex and frame. The loop's signed area is
+13.42 m2 in both orders.

## Change (`SAM/SAM.Analytical/Query/SnapToJunctions.cs`, private `Snap` only)

1. `MergeCoincident`: after the moved lines are intersected, each run of consecutive vertices no more than
   `tolerance_Distance` apart becomes its first vertex. The runs are found cyclically, so they do not depend on the
   start vertex. An edge longer than the tolerance is kept, however short (the 3.737 µm stored-order edge stays).
2. Collapse guard: fewer than 3 vertices, signed (shoelace) area `<= 0`, or mean width `2A/P <= tolerance` drops the
   panel. Before: `|area|` for the width and `GetOrientation() != CounterClockwise` for inside-out.

Unchanged: target selection, extension/trim rules, dropped-set settlement, holes (re-attached as before), Guids, source
evidence rebinding, diagnostics text and codes, tolerances, public API, `Polygon2D.GetOrientation` / `Query.Orientation`.
A self-crossing outline is not dropped for the crossing alone (as before; see "Decisions").

## Tests (`SAM/SAM.Tests/SnapToJunctionsCornerBacktrackTests.cs`, new; xUnit, SPDX)

A synthetic concave floor (with a 0.5 x 0.5 m hole) reproduces the #85 corner. Its skew edge meets nothing. Its east edge,
north step and south edge snap to three walls (x 2.05, y 2.55, y -0.05). The skew line reaches the corner at y 2.55 +
`offset`. Every test runs all 7 start vertices in both windings (14 variants: different planes and frames).

- Offsets +0.229 µm (Softhouse reverse), +0.9, +0.05, 0 and -0.5 µm: one valid floor, the expected area and all six
  corners on the wall mid-planes, 6 vertices, hole kept, no collapse warning.
- -3.737 µm (Softhouse stored): kept with 7 vertices (an intentional short edge is preserved).
- +10 mm (material crossing): not repaired (7 vertices) and decided the same for every variant.
- 0.1 m strip trimmed onto one wall mid-plane: dropped with `SnapCollapsed` in every variant.

Fail-first, new tests on the `f8f8eb64` source: 6 of 8 fail. With a backtrack the floor is dropped for 5 of 14
variants. The 10 mm case is kept in 9 and dropped in 5, and every sub-tolerance case keeps the extra vertex. With the fix
8 of 8 pass. The existing `SnapToJunctionsDroppedTargetTests` settlement coverage is unchanged and passes.

## Validation (local, machine `michal`, 2026-12-06/07)

| Check | Result |
| --- | --- |
| Focused `~SnapToJunctions` (Release) at `012ff88a` | 32 / 32 |
| Full `SAM.Tests` (Release) at `012ff88a` | **4047 / 4047** (2 m 47 s) |
| Fail-first on `f8f8eb64` source | 6 of 8 new tests fail (above) |
| `SAM.sln` Release, base `f8f8eb64` export and fix `012ff88a`, isolated profile | 0 errors each |
| `%APPDATA%\SAM` | unchanged (newest 2026-11-23) |

### Managed replay (saved Softhouse extraction, no Rhino)

Same 392 shells / 201 apertures and probe as the investigation. Six counterfactuals on the fix build: slab #85 is kept in
all six (stored, reversed, ±strip #5, #85 swapped either way), area 13.421656 / 13.421655 m2. Per-panel diff of the snapped
output, base vs fix, over the saved F (384) and R (383) extractions:

- F: identical panel set (371).
- R: 369 → 370, the only addition `#85`.
- Geometry otherwise identical except `#59` (F) and `#164` (F and R), each losing one sub-tolerance duplicate
  vertex. Their areas and bounds are unchanged to 1e-6.

### Native replay (pinned native `438089F8`, stock adapter `SAM_OCCT_bvfinal4`, one process at a time)

Harness as for SAM#231 revalidation: control Q rebuilt from `solids_panels_392.3dm` in stored (F) and reversed (R)
order. A adds three stair openings, B adds openings plus Air. All 12 runs load the intended `SAM.*` build first and native
`438089F8`, with 0 `FALLBACK`.

| Run | Base spaces (G1/G2/G3a) | Fix spaces (G1/G2/G3a) |
| --- | --- | --- |
| Q-F | 58 cells, 47/47, 48/48, 18/18 | identical partition |
| A-F | 56, same gates | 56, same |
| B-F | 59, 47/47, 48/48, 18/18 | 59, same |
| Q-R | 57 cells, **45/47, 46/48**, 18/18 | 58 cells, **47/47, 48/48**, 18/18 |
| A-R | 55, 45/47, 46/48 | 56, 47/47, 48/48 |
| B-R | 58, 45/47, 46/48 | **59**, 47/47, 48/48 |

- **C109 / C203, reverse (Q-R and B-R):** base has one closed 109.453 m3 cell. Fix has Carpark 2 C109 = 68.623 m3 and
  Bed 4 C203 = 40.831 m3, both closed with 0 naked edges: exactly the stored-order cells. They share one `FloorInternal`
  panel of 13.610265 m2 at z 3.475, bounds (-0.9024, 3.8626)..(2.4234, 8.5229), owners exactly [C109 cell, C203 cell].
  Area and bounds are identical to the forward control on both builds. Each cell has 12 panels in both orders.
- **70-room deltas, Q-R base → fix:** C109 and C203 split as above, and C205/C206 133.89 → 133.889 m3 (now equal to
  forward). No other room changes cell, closure, volume or naked count.
- **Forward:** Q-F, A-F and B-F partitions are identical between base and fix.
- **Order independence, fix:** F and R partitions now differ only by house-D ground 216.913 / 217.02 m3 and Toilet 1 D102
  9.6 / 9.493 m3. Both differences are identical in base, so they predate this change.
- **Stair Air (B):** `stairs.txt` is identical between base and fix in both orders apart from Guids and the B-R space
  count. All Air areas are complete: 5.9072 (reverse 5.7739 + 0.1333), 5.7423 and 5.7141 m2. Each is shared by the same
  two closed cells: 738 79.389 / 217.02 (reverse), 779 152.762 / 207.519, 780 132.711 / 207.295.

Reproduce (Git Bash): evidence root `C:\Users\michal\Documents\SAM_daily\2026-10-25-Softthouse\handover\evidence\2026-12-06-snap-corner-backtrack\`
(`scripts/build.sh`, `scripts/run.sh base|fix`, `scripts/compare.sh`; `runs/`, `compare.txt`, `provenance/hashes.txt`).
Managed probe and diffs: SAM-BIM parent `.issue233/softhouse-c109-c203-20261206/fix/` (`probe/`, `snapdump-*/`,
`snapdump-diff.txt`, `shared-slab.txt`, `inspect-87-F-base.txt`, `failfirst-original-source.txt`, `full-tests/full.trx`).
Both are machine-local; copy before switching machines. Prerequisites as for the SAM#231 revalidation
(`_kink_build/{SAM_OCCT_bvfinal4/build,native-frozen,profile}`, `tools-2026-10-27-combined`, `handover/inputs`, the
2026-11-19 probe and `gbxml-air.tsv`).

## Decisions and assumptions

- **No crossing rejection.** The task asked that materially self-crossing outcomes be rejected. A non-neighbour crossing
  check (commit `d964474f`) did that, but on Softhouse it newly dropped floor `#87` (12.33 m2, both orders). Its outline
  crosses itself because a near-parallel neighbouring edge overshoots about 2.15 m past the real corner
  (`inspect-87-F-base.txt`). That is a separate, pre-existing snapping defect, and base keeps the panel. Dropping it would
  change the room set, so commit `012ff88a` removed the check. Crossed outlines keep their earlier treatment, now decided
  start-independently by signed area. An earlier fold-back rule was also removed before commit, because it dropped a
  `GF_Wall_Internal` panel in the complex-house golden.
- The repair is tolerance-scale only (1 µm). The first vertex of a run is kept, so a merged corner moves by less than the
  tolerance.
- Grasshopper: no component, parameter or GUID change. Outputs of `CreatePanelsBySolids` / snapping change only where a
  panel was dropped by start order or carried a sub-tolerance duplicate vertex. Whether this warrants a version bump
  under GH-H2 is the owner's decision. Deployed Grasshopper needs a coherent `SAM.Analytical.dll` redeploy to see it.

## Unresolved / separate

- Floor `#87`: near-parallel neighbouring lines give a far intersection, and the snapped outline overshoots and crosses
  itself. Pre-existing, not touched here; it needs its own bounded task.
- The house-D ground and D102 order differences remain, as before.
- No Tas, deployment or hosted CI yet.

## Next step

Owner decision on pushing the branch and opening a draft PR into `sow/2026-Q4` for independent review and hosted CI. Merge
only on owner approval, then the `PROJECT_PROGRESS.md` closeout with the merge SHA. Recommended: Claude Opus 5.5, medium
effort, this session, Build mode.
