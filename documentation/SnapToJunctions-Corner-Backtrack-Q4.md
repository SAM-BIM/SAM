# SnapToJunctions corner backtrack (Softhouse C109/C203) — Q4 (2026-12-07)

Status: **draft PR SAM-BIM/SAM#234** (branch `fix/snap-to-junctions-orientation-q4` into `sow/2026-Q4`, from `f8f8eb64`).
It contains four code changes, each separately tested:
- **`012ff88a`**: corner backtrack.
- **`be843c6b`**: near-parallel step for floors `#87`/`#59`, owner-approved 2026-12-07 (section "Near-parallel step" below).
- **`cafe6655`**: second-review correction of the step: fixed point, ties and take-up (section "Second review" below).
- **`e7c0ff54`**: ties decided within the existing distance tolerance (section "Near-tie correction"). Its tests are in
  the separate commit `8c4aa055`. **This is the tested content.** Softhouse output is byte-identical to `be843c6b`.

Other commits change documentation and evidence only. Hosted CI passed at `2f389fc7`, `7b305412`, `76d99d0c`,
`f34a4cb5` and `55e2c39d` (build, SPDX and test, all Release; `55e2c39d` carries `e7c0ff54`). The final head and its checks are given in
the PR description. The owner approved the push and the draft PR on 2026-12-07, conditionally approved the take-up
(edge removal), and approved the near-tie correction. The PR stays draft until four things are complete: focused
verification of the near-tie correction, hosted CI at the final head, wider model regression and the targeted Tas
validation (section "Owner conditions").
**State on 2026-12-08: all verification stages are run.** The owner accepted the three open recommendations on
2026-12-08 ("Yes, accept all"; see "Merge conditions"). The PR is marked ready for review once CI is green, and the
merge decision stays with the owner.
- **Focused verification** of `e7c0ff54`: done (`review-pr234-r3.md`). No important finding; two minor pre-existing
  limitations were added under "Known limitations".
- **Hosted CI:** passed at `55e2c39d`.
- **Wider regression** (section "Wider model regression"):
  - 82 inputs with panels, in two rounds. Every difference from the base is an improvement, R1 or R2.
  - R1 is pre-existing, exposed rather than introduced, with no effect on Softhouse.
  - R2 is pre-existing, except that the full fixture now settles. That part is for the owner's decision; record
    SAM-BIM/SAM#237.
- **Targeted Tas validation**, T1–T10 (section "Targeted Tas validation"): all pass. The PR's Tas footprint is one
  0.07 m² link, from the route's sliver filter. Building heating changes by -0.0011 %.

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

Partition cells (rows of `partition.tsv`), with model spaces (`stairs.txt`) in brackets: the model has one space more.

| Run | Base `f8f8eb64`: cells (spaces), G1/G2/G3a | Fix `012ff88a`: cells (spaces), G1/G2/G3a |
| --- | --- | --- |
| Q-F | 58 (59), 47/47, 48/48, 18/18 | 58 (59), identical partition, same gates |
| A-F | 55 (56), same gates | 55 (56), same |
| B-F | 58 (59), 47/47, 48/48, 18/18 | 58 (59), same |
| Q-R | 57 (58), **45/47, 46/48**, 18/18 | 58 (59), **47/47, 48/48**, 18/18 |
| A-R | 54 (55), 45/47, 46/48 | 55 (56), 47/47, 48/48 |
| B-R | 57 (58), 45/47, 46/48 | **58 (59)**, 47/47, 48/48 |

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

## Near-parallel step (floors `#87`, `#59`), tested content `be843c6b`

**Defect (pre-existing in `f8f8eb64` and `012ff88a`).** On floor `#87`, edge 8-9 (counter-clockwise order, F; 2.747 m) moves
0.1998 m onto the skewed ground-floor wall `#173`/`#116`. The edge is parallel to the wall within 1.3e-4, and the wall's
face reaches only the north end of the edge. The neighbouring edge 7-8 does not move: it is 0.37° off the first-floor wall
`#262` (x -3.381), outside the 1e-3 parallel limit, and 2.34° from edge 8-9. The corner of the two lines slides 0.1998 /
sin 2.34° = 4.90 m. That passes the far end of the moved edge, which then runs 2.155 m backwards and crosses the north
edge. The outline was a 12.41 m2 bow-tie reaching y 4.83. Floor `#59` has the same runaway without a crossing: a 0.175 m
move next to a neighbour 4.8° away. Its edge runs 0.75 m back, leaving a 0.1 m spike past wall `#263` over y 3.56..5.63.
The full diagnosis is in SAM-BIM parent `.issue233/softhouse-c109-c203-20261206/snap87/DIAGNOSIS-87.md` (machine-local).

**Change (private `Snap` only, new `StepRunawayCorners` and `FootOnLine`).** It runs after the corners are computed and
before `MergeCoincident`:
- An edge whose snapped corners run backwards along it by more than `tolerance_Distance` has a runaway corner: the one of
  its two corners that moved farther from its own vertex.
- That corner becomes a step. The moved line before it ends at the foot of the vertex, and the moved line after it starts
  at the foot of the vertex.
- The step is applied only when the backwards run is longer than the step. A shorter backtrack is the smaller
  distortion and is left as before. That covers rounding where three junction lines nearly meet (`#5` F 4.3 µm,
  `#59` R 4.5 µm), short edges taken up by a neighbour's 50 mm move (`#133`/`#135`/`#136`, 13–41 mm) and the 10 mm test.
- In `be843c6b` it was decided once, on the closed outline. That left two defects found by the first independent
  review: a reversed edge after a single step (probe A) and winding dependence at an exact tie (probe C). Both are
  corrected in `cafe6655` (section "Second review").

Unchanged: target selection, the parallel limit, tolerances, settlement, holes, diagnostics, public API. The public
summary gains one sentence. Rejected rules, measured on the same probe: a corner passing its projected far vertex
(7 panels in F and 9 in R, order-dependent); a corner moving more than 2 × the snap distance (8 panels); a backwards run
longer than the tolerance alone (6 panels in F and 5 in R); the same with a corner moving more than the snap distance
(order-dependent).

**Tests (`SAM/SAM.Tests/SnapToJunctionsNearParallelTests.cs`, new).** A miniature of `#87`: the west boundary is S-M (slope
0.0065) and M-N (slope 0.047). A skew wall covers y 3.8..5 only. All 5 start vertices are run in both windings.
- A 0.2 m move: kept with 6 vertices, the step at M, the exact area, no crossing and no collapse. **Fail-first on
  `012ff88a`: fails in 10/10 variants** ("5 vertices instead of 6"; the check stops at the first failure).
- A 0.05 m move: the corner stays on its edge (a legitimate miter) and is unchanged. It passes before and after.
- The existing 10 mm test only has its comment updated.

**Validation (local, 2026-12-07).**

| Check | Result |
| --- | --- |
| Focused `~SnapToJunctions` (Release) | 34 / 34 |
| Full `SAM.Tests` (Release) at `be843c6b` content | **4049 / 4049** (3 m 6 s) |
| `SAM.sln` Release, isolated profile | 0 errors; `%APPDATA%\SAM` unchanged (newest 2026-11-23) |
| Managed snapdump, saved F/R | only `#87` (12.410374 → 12.899659 m2, max y 4.832780 → 2.679750) and `#59` (15.148919 / 15.148928 → 14.967100 in both orders) change; F 369 and R 368 other lines byte-identical; dropped set and diagnostics identical; equals the probe prediction |
| Native Q/A/B, F and R (`438089F8`, 0 `FALLBACK`, all six fix runs load the `be843c6b` build) | gates 47/47, 48/48, 18/18 in all six; **all six room partitions identical to `012ff88a`** (cells, closure, volume, naked); C109/C203 separation kept |
| Stair Air | complete and identical (5.9072, 5.7423, 5.7141 m2) |

**Why "backwards run longer than the step": a geometric heuristic.** This is a heuristic for choosing the smaller
distortion, not a derivation. Take the edge's line k and its neighbour's line j at angle θ, with moves d_k and d_j
(d_j = 0 for `#87` and `#59`).
- **The slide.** The miter corner of the moved lines slides along line k by |d_j/sin θ − d_k/tan θ|. That is about
  |d_k − d_j|/tan θ for small θ; the two differ by d_j·tan(θ/2). When the slide exceeds the edge length L, the corner is
  past the far end of the edge, and the snapped edge runs backwards.
- **What the code measures.** It measures the backwards run r directly, as `-along` between the edge's two ends as the
  outline currently has them. r equals slide − L only when the edge's other end does not slide along it. Probe A is a
  case where it does.
- **The step.** The step joins the vertex's feet on the two moved lines. Its length is
  h = √(d_j² + d_k² − 2·d_j·d_k·cos θ), about |d_k − d_j| for small θ. It equals d_k when d_j = 0. In general neither foot
  is the original vertex.
- **The two choices.** Keeping the miter leaves a fold: the outline lies on the target lines but an edge has negative
  length r, so the outline doubles back and can cross a neighbouring edge (`#87`) or leave a spike (`#59`). Stepping
  leaves a segment of length h that is on neither target line. The rule steps when r > h, so the length that is wrong
  is the smaller one.

Consequences:
- **No new tolerance.** r and h both come from the snapping and scale with the move. `tolerance_Distance` decides only
  whether an edge counts as running backwards. That test was new in `be843c6b`.
- **No angle condition.** The rule applies at any corner whose backtrack is longer than its step, not only at nearly
  parallel ones. Probe C steps at 45°. A restriction by angle would need a threshold, which the owner excluded.
- **Degenerate miters step.** As θ → 0, r grows like d/θ while h stays about d. For `#87`, d = 0.1998, θ = 2.34° and
  L = 2.747, so r = 2.155 against h = 0.1998. For `#59`, r = 0.75 against h = 0.175.
- **Short backtracks are kept.** These are rounding where three lines nearly meet (r of µm) and short edges taken up by a
  neighbour's 50 mm move (r = 13–41 mm < h = 50 mm). Their outcomes are unchanged, confirmed by the per-panel snapdump
  diff.
- **The step is local.** It replaces one corner by two points within h of each other, at the vertex's feet on the two
  moved lines.
- **Order.** Since `cafe6655` the test is repeated to a fixed point, and ties step both corners, so the result does not
  depend on the start vertex, the winding or the order of the edges (section "Second review").

**Native effect: every removed panel accounted for** (`documentation/evidence/snap-to-junctions-q4/native/paneldiff-*`,
probe mode `modeldiff`, `012ff88a` → `be843c6b`):
- Total panel area and every per-type total (Air, FloorExposed, FloorInternal, Roof, WallExternal, WallInternal) are
  identical in all six runs.
- Only the FloorInternal count changes: −7 in Q and B, −6 in A (Q-F 351 → 344, Q-R 354 → 347, A-F 347 → 341,
  A-R 348 → 342, B-F 354 → 347, B-R 358 → 351).
- Every other panel has an identical twin: same spaces, type, construction, plane, box and area to 1e-4.
- The removed panels are seven merges at z 3.475 in house D. Each keeps the same two spaces, construction
  (`SIM_INT_SLD_FLR`) and plane, and conserves area to 1e-4:

| Below / above (F volumes, m3) | `012ff88a` panels (m2) | `be843c6b` |
| --- | --- | --- |
| 216.913 D103+D107+D105-6 / 79.389 D206 + Kitchen 1 z3.5 (stair slab) | Q 22.1437 + 1.4876; B 16.4296 + 1.4876 | Q 23.6313; B 17.9172 |
| 216.913 / 31.601 Bath 1 D202 | 1.0930 + 5.5723 | 6.6653 |
| 216.913 / 39.323 Bed 1 D204 | 4 panels, 7.3804 (0.0299 + 0.0462 merge) | 3 panels, 7.3804 |
| 12.332 Tech-Electro D110 / 39.323 | 0.2716 + 3.3029 | 3.5745 |
| 67.694 Carpark 1 D109 / 31.601 | 1.2208 + 0.8453 | 2.0661 |
| 67.694 / 39.323 | 0.3332 + 1.8197 | 2.1529 |
| 67.694 / 43.677 Bed 2 D203 | 0.7355 + 13.8224 | 14.5579 |

- **Why A has 6.** In variant A (stair openings without Air), the ground and first-floor cells merge into one 296.302 /
  296.409 m3 cell in both builds, so the stair-slab row has no panel there.
- **Where the split lines came from.** They are the old outlines' lines carried into the slab by the 3D solver. For
  example, the 0.2716/3.3029 split runs from (-3.4484, 2.1265) to (-3.4226, 2.6751). That is the extension, to within 0.2 mm,
  of the old runaway edge of `#87` (through (-3.4222, 2.6798) and (-3.3204, 4.8328)).

**Stair slab reconciliation (23.6313 vs 17.9172 m2).** Both figures are for the same slab: between the 216.913 m3
ground cell (D103/D107/D105-6) and the 79.389 m3 first-floor cell (D206 + Kitchen 1 z3.5).
- **Q (no stair opening), F:** 22.1437 + 1.4876 → 23.6313 FloorInternal.
- **B, F:** the stair Air panel takes its rectangle out of the slab. FloorInternal 16.4296 + 1.4876 → 17.9172 plus Air
  5.7141 (x -6.64..-3.381, y -2.434..-0.681, same two cells) = 23.6313, the Q slab exactly. The 1.4876 m2 fragment is
  the same panel in Q and B.
- **R:** Q 23.6623, and B 17.9482 + Air 5.7141 = 23.6623.
- **F vs R:** the slab differs by 0.0310 m2, identical before and after this change. That matches the ground cell's
  pre-existing 216.913 / 217.02 m3 (0.107 m3 over the 3.45 m storey).
- **Air:** Air totals are unchanged (17.3636 m2 in B, both orders), and each Air panel has an identical twin.

Heat-transfer surface area is conserved per zone pair, per type and in total. Only the number of panels that carry it
changes.

**`#87` / `#75` overlap, exact** (`managed/overlap-87.txt`, probe mode `overlap`). The plan intersection is computed with
NTS on the region each outline covers; a self-crossing outline is made valid with every lobe kept. F and R are identical.

| State | `#87` area (m2) | `#87` ∩ `#75` (m2) |
| --- | --- | --- |
| Unsnapped extraction | 12.330541 | 0 |
| `012ff88a` | 12.410374 shoelace; 12.599749 covered (self-crossing) | 0 |
| `be843c6b` | 12.899659 | **0.214488**, in x -3.5517..-3.3811, y -0.0671..1.5549 |

- **The overlap is introduced by `be843c6b`;** it was not there before.
- **Cause.** The step lets edge 8-9 move over its whole length (whole-edge snapping), as an edge without a runaway
  always does. Its southern part, from the original vertex 8 at (-3.352, -0.069) to y 1.55, now lies 0.2 m west of its
  original line. That puts it up to 0.17 m past `#75`'s snapped east edge at x -3.381 (wall `#262`). The stepped outline
  runs (-3.352, -0.069) → (-3.552, -0.059) → (-3.422, 2.680). In `012ff88a` that part did not move, because the edge collapsed
  into the backwards bow-tie, whose north lobe overlapped no other panel.
- **Other overlaps.** A 1e-6 m2 touch with `#69` is unchanged.
- **Native effect: none.** The solver fuses the coplanar overlap. FloorInternal totals and every per-zone-pair area are
  unchanged (above), and no room changes.
- **Not addressed in this PR.** The owner ruled out edge splitting and additional tolerances. The unmoved 0–0.03 m gap to
  wall `#262` is as before.
- **Owner acceptance (2026-12-07), conditional.** The overlap is accepted as a separate limitation of whole-edge
  snapping, on three conditions: the final correction does not increase it, it does not compromise room topology, and
  the targeted Tas validation establishes its thermal impact. At `cafe6655` it is unchanged (0.214488 m2,
  `managed/overlap-87-cafe6655.txt`), and partitions are unchanged. Tas check T8 is prepared. Wall-face extent-aware
  edge splitting is tracked separately in SAM-BIM/SAM#235 and is not implemented here.

**Pre-existing F/R limitations, recorded and not fixed in this PR.** Each is identical in `012ff88a`, `be843c6b` and
`cafe6655`. The first two are also present in `f8f8eb64` (2026-12-06 compare).
- House-D ground cell: 216.913 m3 (F) vs 217.02 m3 (R). Its stair slab differs to match: 23.6313 / 23.6623 m2 in Q,
  17.9172 / 17.9482 in B.
- Toilet 1 D102: 9.6 m3 (F) vs 9.493 m3 (R).
- Variant B, house A stair Air: one 5.9072 m2 panel in F, split 5.7739 + 0.1333 in R (same total and cells).
- Native panel counts differ between orders (for example Q 344 F vs 347 R) through a different split of the same areas.

Reproduce:
- Committed evidence: `documentation/evidence/snap-to-junctions-q4/`. Its README has the commands and the run and file
  index. `provenance.sha256` covers inputs, the pinned native and adapter, the driver and the four SAM builds.
  `provenance-builds.txt` gives each build's commit and working-tree state.
- Machine-local roots, under `SAM_daily/2026-10-25-Softthouse/handover/evidence/`:
  - `2026-12-07-snap-near-parallel/`, with `runs/base-*` copied from `2026-12-06-snap-corner-backtrack`;
  - `2026-12-07-snap-fixed-point/`, with `runs/base-*` copied from the `be843c6b` runs.
- Probe: SAM-BIM parent `.issue233/softhouse-c109-c203-20261206/snap87/`.

## Second review: fixed point, ties and take-up (content `cafe6655`)

The first independent review of `7b305412` found no blocker for Softhouse. It did find two defects in the general claims
of `be843c6b`. The owner required both to be fixed in this PR (2026-12-07), not accepted as limitations.
- **Finding 1, single pass.** The step was decided once, on the unstepped corners. Probe A is a moved edge between two
  unmoved neighbours 0.57° off it. Only its far corner was stepped, and the stepped outline then crossed itself. Before
  the step it had been a spike without a crossing.
- **Finding 2, ties.** The runaway corner was chosen with `>=` on the two corner distances. On an exact tie, forward and
  reversed winding stepped different vertices. Probe C is a symmetric 45° chamfer at a re-entrant corner.

**Investigated first: a per-corner rule** (`managed/candidate-rules.txt`, variant `pc`). It decides each corner on its
own: corner k steps when it lies past the far vertex's foot on either of its lines by more than its step. It handles
probes A and C, but was rejected for two reasons:
- **It changes Softhouse.** In R it newly steps `#5` (overshoot 0.225 against a 0.05 step), `#59` vertex 6 (0.0500044
  against 0.0500003) and `#85` vertex 2 (0.0500002 against 0.05). Two of these are decided by margins of 4 nm and
  0.2 µm, at corners where three junction lines nearly meet.
- **It can act where no edge runs backwards.** It steps a corner whose edge stays forward because the far corner slid
  further. And it misses an edge whose two corners slide towards each other, each by less than the edge but together by
  more: such an edge can be left running backwards by up to L + h_e + h_f.

**Implemented: the edge rule repeated to a fixed point** (private `StepRunawayCorners`). Each round tests every edge as
the previous round left the outline:
- **Ends of an edge.** Its start is the corner, or the step's second foot where that corner is stepped. Its end is the
  next corner, or that corner's first foot.
- **Runaway corner.** For an edge running backwards by more than `tolerance_Distance`, it is the not-yet-stepped corner
  that moved farther from its vertex. On a tie both corners are: exact equality in `cafe6655`, within `tolerance_Distance` since `e7c0ff54`. A runaway corner steps only when the backtrack
  is longer than its step (the heuristic above).
- **Termination.** Corners are only added, never removed, so the rounds stop after at most as many rounds as corners.
  An edge with both corners stepped runs from its start vertex's foot to its end vertex's foot on its own line, so its
  length is the original edge length and it cannot run backwards.
- **Order independence.** A round reads only the previous round's state, so the order in which edges are visited does
  not matter. Rotating the start vertex only renumbers the edges. Under reversal the two corners of an edge swap roles,
  and the rule treats them symmetrically: the farther corner, or both on a tie. With exact equality that held only for bit-identical distances (review finding 1); `e7c0ff54` fixes it.
- **Round 1** is exactly the `be843c6b` rule, except at ties.

**Take-up.** In probe C, stepping either or both chamfer corners still leaves the two moved arms crossing at
(2.25, 2.25). So "step both" alone does not give a valid polygon. After the fixed point, an edge with a stepped corner
is examined further:
- **Trigger.** The moved edges on either side of it (as the stepped outline has them) properly cross each other.
- **Action.** The edge and its steps form a loop that runs backwards. The edge is taken up instead: the two moved edges
  meet at their crossing, the same miter as an ordinary corner.
- **Limit.** A take-up is skipped where another one lies within two edges, because each would change the other's moved
  edges.
- **What it adds.** The take-up uses only intersections of the moved lines. It adds no tolerance, splits no edge and
  rejects no panel.
- **Effect.** It makes the asymmetric chamfer (no tie) give the same outline as the tie.
- **Owner decision (2026-12-07): conditionally approved.** Removing the intervening edge and joining the crossing edges
  is acceptable where stepping both corners would otherwise leave an invalid polygon. It is a boundary-topology
  modification, so it must receive **explicit independent review** before merge. No further algorithmic expansion is to
  be made without explicit approval.

**Tests (`SAM/SAM.Tests/SnapToJunctionsRunawayCornerTests.cs`, new).** Each case runs for every start vertex, both
windings and three placements: as given; rotated 37° and moved; mirrored, then rotated 120° and moved. That is 30–42
variants per case. Each variant checks:
- the exact outline (the same closed vertex sequence, every vertex within 1e-6 m);
- the hole unchanged and inside the outline;
- no two non-neighbouring edges of any loop within the distance tolerance (no crossing or touching);
- no edge shorter than the tolerance;
- a valid face, and no collapse reported.

| Case | Outcome | Fail-first on `be843c6b` |
| --- | --- | --- |
| Double runaway (probe A) | both corners stepped, 8 vertices | fails 36/36 (crossing outline) |
| Inward trim (probe B, `r = e` branch) | step at M | passes |
| Hole 0.1 m beside the step | outline as probe B, hole kept and clear | passes |
| Both lines moved at the runaway corner | step between M's feet on both moved lines | passes |
| Symmetric chamfer tie (probe C) | arms meet at (2.25, 2.25) | fails 42/42 (F and R step different vertices; crossing) |
| Asymmetric chamfer | same outline as the tie | fails 42/42 (crossing) |

**Validation (local, 2026-12-07).**

| Check | Result |
| --- | --- |
| Focused `~SnapToJunctions` and `~SnapGrid` (Release) at `cafe6655` | 51 / 51 (all existing tests unchanged) |
| Full `SAM.Tests` (Release) at `cafe6655` | **4055 / 4055** (3 m 49 s) |
| `SAM.sln` Release from the clean commit, isolated profile | 0 errors; `%APPDATA%\SAM` unchanged (newest 2026-11-23) |
| Managed snapdump, saved F/R, `be843c6b` vs `cafe6655` | **byte-identical**: every panel, every outline vertex to 1e-9 m, the dropped set (13 in each order; F 384 → 371, R 383 → 370) and every diagnostic |
| Probe-copy rule trace | the fixed point adds no corner after round 1, finds no tie and takes up no edge on Softhouse |
| `#87`/`#75` overlap | 0.214488 m2, unchanged |
| Native Q/A/B, F and R (`438089F8`, the `cafe6655` build loaded) | gates 47/47, 48/48, 18/18 in all six. Partitions (room sets, closure, volume, naked) identical to `be843c6b`, so C109/C203 stay separate in R |
| Native panels, `be843c6b` vs `cafe6655` (`modeldiff`) | every panel has an identical twin in all six runs: 0 changed keys, the same per-type counts and areas, the same Air coupling (`stairs.txt` differs only in Guids) |

So every Softhouse acceptance gate is met with no deviation from `be843c6b` to explain.

**Known limitations of the rule** (general, not seen in Softhouse; see also "Near-tie correction"):
- **Folds.** A backtrack shorter than its step is still left as a fold. That is the heuristic, as before. Examples are
  probe C with 3 cm walls and the 13–41 mm Softhouse cases. In a convex chamfer trimmed within the window
  0.773c < d < c, the step keeps part of the chamfer outside the walls' corner: probes D1 and D2 add 0.017–0.056 m2 (an
  "ear"). The outline is valid (review finding 5).
- **Take-up reach.** The take-up handles one edge between two crossing moved edges. Longer chains are left as they are.
  So are two candidates within two edges of each other, counted along the outline, so an extra collinear vertex changes
  it. Probe E1 is non-simple in every variant, while E2 (the same with one collinear vertex) is clean (review finding 3).
  E1 is pinned as a known-limitation test. Tracked in SAM-BIM/SAM#236.
- **Touching edges.** Only a proper crossing counts for the take-up. Where a moved edge ends exactly on the other, the
  result depends on rounding, as in probe D4 (chamfer leg equal to the trim) and fuzz seeds 1503 and 2123. These outlines
  are invalid in every build. A tolerance in the crossing test would be an algorithmic expansion and has not been
  approved (review finding 2). D4 is pinned as a test that the floor is kept. Tracked in SAM-BIM/SAM#236.
- **1 µm cliff for an asymmetric pair** (`review-pr234-r3` finding 1; pre-existing, moved by `e7c0ff54`).
  - The rule tests the farther corner, plus ties. Take a pair whose corner distances agree within `tolerance_Distance`
    only by coincidence, where the farther corner cannot step but the nearer one can.
    - Within 1 µm, the tie steps the nearer corner and the outline is valid.
    - Just beyond 1 µm, the nearer corner is never considered and the outline crosses itself. Probe COINC: 80/80
      self-crossing from 1.015 µm.
  - Before `e7c0ff54` the same cliff sat at a difference of 0, decided by rounding.
  - The change only ever turns invalid outlines valid: 0 fuzz seeds went from valid to invalid.
  - Testing the nearer corner too would be the rejected per-corner rule, an algorithmic expansion.
- **Tessellated arcs and extra collinear vertices** (`review-pr234-r3` finding 2; pre-existing, invalid in every build).
  - A corner exported as two or more short facets is not repaired. That covers convex or re-entrant corners of
    5–20 cm facets (ARC4, ARC6), 3 mm–1 cm facets (ARC1–ARC3, ARC5), and D1 with a collinear vertex at the chamfer
    midpoint.
  - It stays non-simple in every placement, start and winding. `e7c0ff54` only makes ARC1/ARC5 consistent: 3 outlines
    become 1.
  - Short facets from IFC/Revit export are likely the most common real form of the "take-up reach" limit.
  - The wider regression found no model built from Revit or IFC with curved walls. On the two tessellated duck models
    the PR leaves 0 invalid outlines, against 9 at the base.
- **A sub-strip trimmed past itself (R1)**: pre-existing target selection.
  - **The case:** part of a panel is a strip whose two sides already lie on two junction planes. Each side is trimmed
    onto the other's plane, and that part turns inside out.
  - **Outcome:** a strip that is the whole panel is dropped. A partial strip is kept self-crossing, as in
    `AdjacencyCluster-home` `b8e7baeb`.
  - **Before the PR**, the base hid this panel only by dropping it, wrongly.
  - The "pin" correction is a frozen proposal, tracked in SAM-BIM/SAM#238.
- **Holes.** They are not moved or tested against the stepped outline beyond the hole cases.
- **Overlaps.** Whole-edge snapping overlaps are tracked in SAM-BIM/SAM#235.

## Near-tie correction (tested content `e7c0ff54`)

**Finding (second review, `review-pr234-r2.md`, finding 1).** The tie between the two corner distances was exact
floating-point equality. Reversing an outline mirrors its 2D frame, and the plane origin follows the first vertex, so a
geometrically symmetric pair differs in the last bits. Probe D1 (a symmetric 35 cm convex chamfer, arms trimmed 0.28 m;
no take-up applies) gave 3 outlines in 50 variants at `cafe6655`.

**Change (owner-approved option a, commit `e7c0ff54`, separate from the tests in `8c4aa055`).**
- In `StepRunawayCorners`, a corner is a runaway candidate when its distance is at least the other's minus
  `tolerance_Distance`. Distances within the tolerance of each other therefore step both corners.
- One condition changes: `distance >= other` becomes `distance >= other - tolerance_Distance`. The existing tolerance is
  used with its existing value and meaning.
- The code comments now state that the take-up's two-edge guard counts along the outline and that only a proper
  crossing counts.

**Tests (`8c4aa055`, before the change).** Every case in `SnapToJunctionsRunawayCornerTests` now runs in five placements:
as given, rotated 37°, mirrored and rotated 120°, rotated 90° and moved about 2 km, and rotated 11.3°. The added cases:

| Case | Expected | Fail-first on `cafe6655` |
| --- | --- | --- |
| D1 symmetric convex chamfer (exact tie) | both corners stepped, one 7-vertex outline | fails 46/50 |
| Near tie within the tolerance (legs 0.5 µm apart, distances about 0.57 µm), both orders of the legs | both stepped | fails 50/50 |
| Just outside the tolerance (legs 2 µm apart, distances about 2.3 µm), both orders | only the farther corner steps | passes |
| D2 asymmetric 35/36 cm | only the farther corner steps | passes |
| G5 short convex chamfer, arms outward | chamfer kept | passes |
| E2 take-ups three edges apart | both apply, 9 vertices | passes |
| E1 take-ups two edges apart (known limitation) | its one non-simple outline in every variant | passes |
| D4 arms touching the chamfer ends (known limitation) | floor kept | passes |

**Validation (local, 2026-12-07).**

| Check | Result |
| --- | --- |
| Focused `~SnapToJunctions` and `~SnapGrid` (Release) at `e7c0ff54` | 59 / 59 |
| Full `SAM.Tests` (Release) at `e7c0ff54` | **4063 / 4063** (2 m 45 s) |
| `SAM.sln` Release from the clean commit, isolated profile | 0 errors; `%APPDATA%\SAM` unchanged |
| Managed snapdump, saved F/R, `be843c6b` vs `e7c0ff54` | **byte-identical**: panels, every vertex to 1e-9 m, dropped set (13 per order) and diagnostics |
| `#87`/`#75` overlap | 0.214488 m2, unchanged |
| Native Q/A/B, F and R (`438089F8`, `e7c0ff54` build loaded) | 47/47, 48/48 and 18/18 in all six. Partitions identical to `be843c6b`. Every panel has an identical twin (0 changed keys). Stair Air the same |
| Second reviewer's named probes, unchanged source (`managed/reviewer-probes-e7c0ff54.txt`) | D1 and I2 (D1 with a hole): 3 outlines → **1** (both stepped). D4 (touch, invalid in every build): 3 → 2 outlines, 37 → 35 invalid variants. Every other probe, including A–C and the G, H and E families, has the same outcome as `cafe6655` |
| Reviewer's 3000-seed fuzz (`managed/fuzz-3000-e7c0ff54.txt`) | Seeds with more than one outcome: 41 (`be843c6b`), 44 (`cafe6655`), **2** (`e7c0ff54`: seeds 1503 and 2123, touching cases invalid in every build). Fully valid seeds 1550 / 1648 / **1669**. **0 seeds** valid at `cafe6655` and not at `e7c0ff54` |

No Softhouse output changed, so no deviation from `be843c6b` needs explaining.

## Wider model regression (2026-12-07)

Evidence: `documentation/evidence/snap-to-junctions-q4/regression/` (`SUMMARY.md`, `matrix.txt`, `diff/`, `list.tsv`,
`hashes.txt`). Probe modes `regress` and `regdiff` (`probe/Regress.cs.txt`, `probe/RegDiff.cs.txt`).

**Method:**
- The public `SnapToJunctions(panels, diagnostics, 0.3)` runs on 42 local inputs, each in stored and reversed order.
- Builds: `f8f8eb64` (the pre-PR base) against `e7c0ff54`. The intermediate builds attribute each difference to a
  commit.
- Inputs: Tower and tilted Tower (panel input and adjacency-cluster output), the SAM_OCCT integration fixtures
  (towers, tilted, house, Revit reconstruction, controlled workflow, PR49), the `contemporary1` golden house through
  `PanelsBySolid`, and other local models.
- Written per input and order: every output panel's vertices to 1e-9 m, the dropped set and the diagnostics.
- Not run:
  - four inputs with no panels;
  - no `sam-models` collection exists on this machine;
  - solids through the native pipeline (Softhouse has its own native evidence).

**Result:**
- **66 of 84 outputs are byte-identical.** That includes `Tower-panel-input`, both tilted Tower inputs,
  `whole-level-towers` and every tilted fixture.
- **18 outputs (9 inputs, F and R alike) differ, and all 18 are identical between `cafe6655` and `e7c0ff54`.**
  - Every one changes at `012ff88a`.
  - Three change again at `be843c6b`, and one at `cafe6655`.
- The four inputs whose panels differ between F and R are the same in both builds, and unchanged by the PR.
- **Improvements (7 inputs):**
  - zero-length edges removed with an unchanged outline;
  - self-crossing outlines made simple: not simple 20 → 0 on `Tower-adjacencycluster-output`;
  - three panels that the base dropped as "closed up" are now kept as simple outlines: two FloorExposed in Tower,
    81.82 and 26.40 m², and a 0.447 m² roof;
  - a self-crossing 58,088 m² runaway floor in `Face3D-home` becomes a simple 25.17 m² outline (`be843c6b`).

**Differences for the owner's decision:**
- **R1, `AdjacencyCluster-home`.** The base drops 3 floors. The fix keeps all 3.
  - Two are simple.
  - The third (4.993 m² before snapping) is kept as a **self-crossing** 25-vertex FloorExposed outline, net 1.9719 m²,
    crossing at about (-2.865, -1.600, 3.000).
  - At `012ff88a` this panel was a 256,460 m² runaway. It is the crossing outline from `be843c6b` on, unchanged by
    `cafe6655` and `e7c0ff54`.
  - The other changes to this input improve it: not simple 6 → 1.
- **R2, `Revit-home-panels`.** In the base the dropped set never settles (`SNP003`), so all 39 panels are returned
  unsnapped. From `012ff88a` it settles and snapping applies:
  - 32 panels move, mostly by up to 0.36 m;
  - two 1.8012 m² walls are dropped as `SnapCollapsed`;
  - one 97.28 m² wall keeps a zero-width spike at x 1.6353, where snapping closed a 0.2 m slot. That is the existing
    fold behaviour, now visible because snapping applies.

No algorithm change was made. Expanding the rule to reject or repair R1 would need the owner's approval.

**Owner decision (2026-12-07, after round 1):**
- R1 is to be diagnosed without changing product code (reviewer session).
- R2 is accepted as a documented limitation, provided it is pre-existing, not worse and leaves SAM's capabilities
  intact. It is tracked separately.
- The Tas validation starts now, and the outstanding benchmarks are to be completed.
- Scope freeze: no change to `Snap`, tolerances, edge removal or public APIs.

**R1 root cause** (reviewer session, read-only, report `review-pr234-r1-diagnosis.md`, machine-local; probes and
traces in `review-pr234-r1-probe`):
- **The panel.** The R1 panel is `FloorExposed` `b8e7baeb` (4.9925 m², z 3.000). It is an L: a 0.98 m band, plus a
  0.225 m strip whose two long sides already lie on two wall planes, the lower-storey wall at x -2.8647 and the
  upper-storey wall at x -3.0897.
- **The cause is pre-existing target selection.** Each side of the strip skips the wall it sits on (|t| within the
  tolerance) and trims back 0.225 m onto the opposite wall. The two sides pass each other, and the strip turns inside
  out.
  - All 22 edge moves are bit-identical in `f8f8eb64` and `e7c0ff54`.
  - **The PR exposes R1; it does not introduce it.** The step does not create the crossing. With the step disabled
    for this panel, the head gives exactly the `012ff88a` outline. Neither the fixed point nor the take-up is
    involved.
- **The base dropped `b8e7baeb` wrongly.** The base's own snapped outline had the same strip swap, plus a corner run
  away to y 2,279,624 m. Its convex-hull orientation test read that outline as clockwise, against a signed area of
  +256,460 m², and dropped the whole panel.
  - The drop removed 3.55 m² of real floor, the band, which is not within any element's thickness.
  - `012ff88a` keeps the panel; `be843c6b` removes the runaway.
  - So the PR replaces a wrong drop (-4.99 m²) with a wrong but bounded outline: net 1.97 m², self-crossing.
- **No effect on Softhouse.**
  - With the counterfactual described next applied to every panel, the Softhouse managed output is byte-identical
    to the head, so no Softhouse edge has the R1 cause.
  - No Softhouse panel is dropped at the base and kept non-simple now.
  - R1 cannot affect the Tas validation.
- **A bounded correction exists, but is frozen. Proposal for the owner only: not implemented, no issue opened.**
  - **The rule:** "pin an edge that already sits on a junction". A target within the tolerance whose face touches
    the edge marks the edge as pinned. A pinned edge takes no trim behind it. An extension ahead still wins.
  - **What it changes:** `Snap` target selection, so it falls under the scope freeze.
  - **Measured in a scratch counterfactual:**
    - R1 becomes simple, keeping 4.9925 m², in both orders;
    - Softhouse is byte-identical;
    - 188/188 of the focused and `PanelsBySolid` tests pass;
    - but 26 of 106 panels in `AdjacencyCluster-home` change (24 by micrometres, and one wall keeps its 0.225 m
      extent).
  - **It would need:** owner approval, a regression test for this L-shaped floor, the wider regression and the six
    native Softhouse runs again.
  - **Tracking issue:** SAM-BIM/SAM#238, opened 2026-12-08 on the owner's acceptance. Not implemented. R1 is also
    recorded under "Known limitations".

**R2 pre-existence (record SAM-BIM/SAM#237; evidence `regression/r2/`).** The fixture was run without one or all of the
three walls the base oscillates between.
- **Pre-existing.** Wherever the base's dropped set settles, the base produces:
  - the same zero-width spike on the 97.28 m² wall;
  - the same drop of a 1.8012 m² wall;
  - the same snap otherwise (base vs fix differ only by zero-length edges and the one `be843c6b` wall).
- **New, for the owner's decision.** On the full fixture the dropped set now settles, from `012ff88a`. The result:
  - both small walls dropped (`8efbe3f3` and `ea0a205b`, two of the three oscillating walls);
  - instead of the base's `SNP003` Error and unsnapped return.
- **Capability.** `SnapToJunctions` is called only by `Create.PanelsBySolid(s)` in SAM. SAM_OCCT, SAM_Solver and SAM_Tas
  do not call it, and the full `SAM.Tests` suite passes. No capability is removed.

**Round 2: outstanding benchmarks** (`regression/SUMMARY.md`, "Round 2").
- **`sam-models`.** The Revit-home attribution collection was found in the workspace review folder
  `.review-occt-integration19-20261022/sam-models/` (machine-local, not in a repository). Its damaged `02`/`03` were
  replaced by their staged reconstructions.
  - 4 of 18 outputs are identical.
  - The rest differ only by zero-length edges removed, and by one 0.447 m² panel the base wrongly drops, now kept as a
    simple outline.
- **The other 45 local `.sam` models** (35 with panels): 82 of 90 outputs identical. The 4 inputs that differ only
  improve:
  - not simple goes to 0;
  - on the curved, tessellated `duck-AM` (2,930 panels), 13 panels change locally and invalid outlines go 9 → 0;
  - `duck2` (4,287 panels) is identical.
- **No real model with curved walls exists locally.** The reviewer's synthetic tessellated arcs stay the targeted
  coverage (see "Known limitations").
- **Not run:** the native solid route for other `.3dm` models. The only driver, `pipe.exe`, is specific to Softhouse.
- **Over both rounds:** 82 inputs with panels, each in two orders. Every difference from the base is one of: a
  zero-length edge removed, a self-crossing outline made simple, a wrongly dropped panel kept, a runaway fixed, R1 or
  R2.

## Decisions and assumptions

- **No crossing rejection.** The task asked that materially self-crossing outcomes be rejected. A non-neighbour crossing
  check (commit `d964474f`) did that, but on Softhouse it newly dropped floor `#87` (12.33 m2, both orders). Its outline
  crosses itself because a near-parallel neighbouring edge overshoots about 2.15 m past the real corner
  (`inspect-87-F-base.txt`). That is a separate, pre-existing snapping defect, and base keeps the panel. Dropping it would
  change the room set, so commit `012ff88a` removed the check. Crossed outlines keep their earlier treatment, now decided
  start-independently by signed area. An earlier fold-back rule was also removed before commit, because it dropped a
  `GF_Wall_Internal` panel in the complex-house golden. The `#87` overshoot is now repaired at its cause by the
  near-parallel step (`be843c6b`), still without a crossing rejection.
- Near-parallel step: chosen with the owner's constraints (no sliver suppression, no global tolerance change, other room
  outcomes preserved). The step-versus-backtrack comparison uses only lengths the snapping already produces. It adds no
  tolerance.
- Second review (`cafe6655`):
  - The per-corner rule was rejected because it changes Softhouse on nanometre margins.
  - The fixed point was chosen because its round 1 is the `be843c6b` rule.
  - The take-up was added because the owner accepted "step both" only if the polygon is valid, and in probe C it was
    not. The take-up is the one addition beyond the reviewer's suggestions.
  - The owner conditionally approved the take-up (edge removal) on 2026-12-07, subject to explicit independent review
    as a boundary-topology modification. There is to be no further algorithmic expansion without explicit approval.
- The repair is tolerance-scale only (1 µm). The first vertex of a run is kept, so a merged corner moves by less than the
  tolerance.
- Grasshopper: no component, parameter or GUID change. Outputs of `CreatePanelsBySolids` / snapping change only where a
  panel was dropped by start order or carried a sub-tolerance duplicate vertex. Whether this warrants a version bump
  under GH-H2 is the owner's decision. Deployed Grasshopper needs a coherent `SAM.Analytical.dll` redeploy to see it.

## Owner conditions before final merge approval (2026-12-07)

The owner approved the push and draft PR, and set these conditions. The PR stays draft. There is no merge or deployment
until the revised implementation and evidence have been independently reviewed. No edge splitting, additional
tolerances or unrelated corrections.

| # | Condition | Status |
| --- | --- | --- |
| 1 | House-D stair slab area and adjacency reconciliation, 23.6313 vs 17.9172 m2 | done: "Stair slab reconciliation" |
| 2 | Account for all 6–7 fewer panels per native run | done: "every removed panel accounted for" (7 merges, area conserved) |
| 3 | Exact `#87`/`#75` overlap, unsnapped and both builds | done: 0 / 0 / 0.214488 m2, **introduced by `be843c6b`**, unchanged at `cafe6655`, no native effect |
| 4 | Justification of reversal length vs step length | done, now worded as a geometric heuristic with exact formulas |
| 5 | F/R differences recorded as pre-existing limitations, not fixed | done: "Pre-existing F/R limitations" |
| 6 | Reproducible, accessible evidence without binaries or large data | done: `documentation/evidence/snap-to-junctions-q4/` (text only, about 0.5 MB) |
| 7 | Hosted CI and independent review | first and second reviews done (`review-pr234`, `review-pr234-r2.md`); CI passed at `55e2c39d`; the final head's checks are in the PR description; focused verification of `e7c0ff54` with the reviewer session |
| 8 | Targeted Tas validation prepared | prepared, not run; revised after the second review |

Second round (owner, 2026-12-07, after the first review):

| Requirement | Status |
| --- | --- |
| Fix findings 1 and 2 in this PR | done in `cafe6655` (fixed point, ties step both, take-up) |
| Fail-first tests for probes A and C before the change | done: `managed/failfirst-be843c6b-runaway.txt` |
| Per-corner solution investigated first; termination and order independence shown for the iterative one | done: "Second review" |
| Ties symmetric, the resulting polygon valid | done: stepping both was not valid for probe C, so the take-up makes the arms meet |
| Private `Snap` only; no new tolerance, public API change, edge splitting or unrelated refactoring | kept |
| Coverage: double runaway, ties, inward trim, hole, mirrored and rotated, every start and winding | done: `SnapToJunctionsRunawayCornerTests` |
| Exact outline, self-intersection, hole and degenerate-edge checks | done, in every variant |
| Gates: new and existing tests, full suite, Softhouse snapdump identical, dropped set and diagnostics, six native runs, 12 gates, partitions, adjacency, stair Air | all met; no deviation from `be843c6b` |
| Reviewer's wording corrections | done: findings 3, 5, 6 and 7 |
| Provenance: commit, clean tree, configuration, native, DLL hashes together | done: `provenance-builds.txt` (the `be843c6b` HEAD line was not kept; see there) |
| Tas plan: C109/C203, house-D stair coupling, constructions, areas by adjacency and construction, overlap region, slab reconciliation | done: `TAS-VALIDATION-PLAN.md` T1–T10 |
| Conditional acceptance of the overlap; separate issue for edge splitting | recorded; SAM-BIM/SAM#235 |
| Second independent review, rerunning the original probes and looking for further pathological cases | done: `review-pr234-r2.md`. Take-up confirmed as approved; one important finding (near ties), fixed in `e7c0ff54` (section "Near-tie correction") |

Owner decision on the take-up (2026-12-07): **conditionally approved**. Removing the intervening edge and joining the
crossing edges is acceptable where stepping both corners would otherwise leave an invalid polygon. It is a
boundary-topology modification and must receive explicit independent review. No further algorithmic expansion without
explicit approval. The 0.214488 m2 overlap remains conditionally accepted and is tracked in SAM-BIM/SAM#235.

Owner decision on the second review's finding 1 (2026-12-07): **option (a) approved.** Orientation independence is
mandatory and is not to be accepted as a limitation. Near ties are detected with the existing distance tolerance; no new
tolerance, no change to its value or its meaning elsewhere. Done in `e7c0ff54` with every listed requirement (section
"Near-tie correction").

**Owner acceptances (2026-12-08, verbatim "Yes, accept all"):**
1. **R2's new part is accepted.** `Revit-home-panels` now snaps fully where the base stopped with `SNP003`. Record:
   SAM-BIM/SAM#237.
2. **The R1 "pin" proposal is tracked** in SAM-BIM/SAM#238. It is not implemented. Implementing it needs the owner's
   approval, a rerun of the wider regression and the six native Softhouse runs.
3. **The native-coverage gap is accepted as a documented limitation.** No `.3dm` model other than Softhouse went
   through the native pipeline, because no driver exists for them.

After these acceptances the PR is marked ready for review once hosted CI is green at the final head. No merge,
reviewer request or `PROJECT_PROGRESS.md` change before the owner's merge decision.

**Merge conditions:**
1. **Focused independent verification of `e7c0ff54`: done.** Reviewer session report `review-pr234-r3.md`
   (machine-local): the tie boundary is sharp at 1 µm in all 80 variants, and there is no important finding.
2. **Hosted CI: passed at `55e2c39d`** (`e7c0ff54` content: build, SPDX, test). Later heads change docs only; their
   checks are in the PR description.
3. **Wider model regression: done** (section "Wider model regression"). R1 is pre-existing and exposed (diagnosis
   above; proposal SAM-BIM/SAM#238). R2 is pre-existing apart from the fixture now settling, which the owner accepted
   (SAM-BIM/SAM#237). The native solid route for other `.3dm` models was not run, because the only driver is specific to
   Softhouse. The owner accepted this as a documented limitation.
4. **Targeted Tas validation: done**, T1–T10 all pass (section "Targeted Tas validation").

E1 and D4 (known limitations, invalid in every build) are tracked in SAM-BIM/SAM#236.

## Targeted Tas validation (2026-12-07/08)

Evidence: `documentation/evidence/snap-to-junctions-q4/tas/` (`RESULTS.md`, `out/`, `runs/`, `models/`, `scripts/`,
`hashes.txt`). Plan: `TAS-VALIDATION-PLAN.md`, corrected for the zone count.

- **Route.** The BS2027 `B-rot20` staged-OCCT route, with the model substituted: `TasProbe prepare`, `rotate-z 20`,
  then `run` (gbXML, T3D, TBD, UpdateZones, AddIZAMs, annual simulation).
  - Before the run, `prepare` reproduced the BS2027 logs byte for byte.
  - Cells were mapped to the BS2027 assignment one-to-one by volume and extent.
- **Models.** Five: M0-R (`f8f8eb64`), M1-F/R (`012ff88a`), M2-F/R (`e7c0ff54`), plus a repeat of M1-F.
- **Isolation and safety.**
  - SAM_Tas build unchanged; isolated `APPDATA`; production untouched.
  - Every step was time-boxed. There were no timeouts and no stub TSDs.
- **Results** (T1–T10 all pass; table in `RESULTS.md`):
  - **Zones:** 49 in M1/M2 and 48 in M0-R. The plan had said 59/58, but `prepare` removes the 10 riser and sliver
    cells. Volumes are identical between M1 and M2.
  - **Surface groups:** exactly one of 487 differs between M1 and M2, in both orders: the Bed 1 D204 ↔ Kitchen 1 floor
    link, 7.29 → 7.36 m².
    - The route drops interzone panels under about 0.05 m², in every model alike.
    - M2 merged two slivers (0.046 + 0.030 m²) into one 0.076 m² panel, which Tas keeps. The SAM totals are equal.
  - **Links, constructions and stair Air:** links are reciprocal (0 unpaired), constructions are unchanged, and the
    three stair Air links are identical.
  - **Slab:** 17.92 + 5.71 = 23.63 m² (F) / 23.66 m² (R).
  - **C109/C203:** separated in R (68.623 + 40.830 m³, 13.61 m² link), against one 109.452 m³ zone in M0-R. Fix 1
    changes building heating by -0.058 % (M0-R vs M1-R).
  - **`#87`/`#75` region (T8):** the same zone pairs in M1 and M2. Kitchen 1 heating changes by 0.06 kWh (F) and
    0.58 kWh (R).
  - **Loads, M1 → M2 (T9):** -0.0011 % (F) and -0.0008 % (R); the largest zone change is 5.06 kWh (Bath 1, 61,770 kWh).
    Run-to-run noise: none. A repeat of M1-F is byte-identical, so these changes are the real effect of the one link.
  - **F vs R (T10):** the same differences in M1 and M2 (ground zone, D102).
- **Conclusion:** Tas confirms the native findings. The 0.214488 m² `#87`/`#75` overlap has no measurable thermal
  effect. Its conditional acceptance (SAM-BIM/SAM#235) is supported by T8.

## Unresolved / separate

- The `#87`/`#75` overlap of 0.214488 m2, from whole-edge snapping. It is accepted conditionally, and Tas check T8
  passed (no thermal effect beyond 0.6 kWh). Edge splitting is SAM-BIM/SAM#235.
- Pre-existing F/R differences (house-D ground, D102, house-A Air split in B-R) remain, as recorded above.
- General limitations of the step rule are listed under "Near-tie correction".
- Follow-up, not in this PR: a Detailed-level diagnostic for steps and take-ups (review finding 4). Adding it would
  change the Softhouse diagnostics, which must stay byte-identical here.
- E1 and D4: SAM-BIM/SAM#236.
- R1: pre-existing and exposed by the PR. The "pin" correction is tracked in SAM-BIM/SAM#238; it is not implemented
  and needs owner approval.
- R2: SAM-BIM/SAM#237. The full fixture now settling is new with the PR, and the owner accepted it on 2026-12-08.
- The native solid route for `.3dm` models other than Softhouse was not run; there is no driver for them. The owner
  accepted this as a documented limitation on 2026-12-08.
- The Tas route drops interzone panels under about 0.05 m². This is pre-existing and not snapping, and is recorded in
  `tas/RESULTS.md` T2.
- Not done: any deployment.

## Next step

1. Hosted CI green at the final head, then the PR is marked ready for review. Done by the session per the owner's
   2026-12-08 acceptance.
2. The owner's merge decision. Then add the `PROJECT_PROGRESS.md` closeout with the merge SHA.

Merge only on owner approval, then add the `PROJECT_PROGRESS.md` closeout with the merge SHA.
