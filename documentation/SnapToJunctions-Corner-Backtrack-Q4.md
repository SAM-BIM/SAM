# SnapToJunctions corner backtrack (Softhouse C109/C203) — Q4 (2026-12-07)

Status: **draft PR SAM-BIM/SAM#234** (branch `fix/snap-to-junctions-orientation-q4` into `sow/2026-Q4`, from `f8f8eb64`).
It contains two fixes, each separately tested:
- **`012ff88a`**: corner backtrack.
- **`be843c6b`**: near-parallel step for floors `#87`/`#59`, owner-approved 2026-12-07 (section "Near-parallel step" below).

Later commits change documentation and evidence only. Hosted CI at `2f389fc7` passed (build, SPDX, test 4049/4049).
The owner approved the push and the draft PR on 2026-12-07. The PR stays draft: no merge or deployment until the
remaining evidence has been independently reviewed (section "Owner conditions").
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
- It is decided once, on the closed outline, so it does not depend on the start vertex or the winding.

Unchanged: target selection, the parallel limit, tolerances, settlement, holes, diagnostics, public API. The public
summary gains one sentence. Rejected rules, measured on the same probe: a corner passing its projected far vertex
(7 panels in F and 9 in R, order-dependent); a corner moving more than 2 × the snap distance (8 panels); a backwards run
longer than the tolerance alone (6 panels in F and 5 in R); the same with a corner moving more than the snap distance
(order-dependent).

**Tests (`SAM/SAM.Tests/SnapToJunctionsNearParallelTests.cs`, new).** A miniature of `#87`: the west boundary is S-M (slope
0.0065) and M-N (slope 0.047). A skew wall covers y 3.8..5 only. All 5 start vertices are run in both windings.
- A 0.2 m move: kept with 6 vertices, the step at M, the exact area, no crossing and no collapse. **Fail-first on
  `012ff88a`: fails in 10/10 variants** (5 vertices, crossing).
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

**Why "backwards run longer than the step" (geometric justification).** The two edges are near-parallel lines j and k at
angle θ. Line k moves by d_k onto its target, and line j moves by d_j (d_j = 0 for `#87` and `#59`).
- Their miter corner slides about (d_k − d_j)/tan θ along line k. When that exceeds the edge length L, the corner is past
  the far end of the edge. The snapped edge then has negative length: it runs backwards by r = (d_k − d_j)/tan θ − L.
  This is `-along` in the code.
- There are two outlines to choose from:
  - **Keep the miter.** The outline folds back over itself by r, and can cross a neighbouring edge (`#87`) or leave a
    spike (`#59`).
  - **Step at the vertex.** The moved line j ends at the vertex's foot on it, and the moved line k starts at the vertex's
    foot on it. The inserted segment has length h, the distance between the two moved lines at the vertex
    (≈ |d_k − d_j|).
- Each outline departs from the target lines by one length: the miter by r, the step by h. The rule keeps the smaller
  departure: it steps if and only if r > h.

Consequences:
- **No new tolerance.** r and h both come from the snapping itself and scale with the move. The comparison has no
  threshold, and `tolerance_Distance` still only decides whether an edge runs backwards at all, as before.
- **Degenerate miters always step.** As θ → 0, r grows like d/θ while h stays about d. For `#87`, d = 0.1998, θ = 2.34°
  and L = 2.747, so r = 2.155 against h = 0.1998. For `#59`, r = 0.75 against h = 0.175.
- **Short backtracks are kept.** These are rounding where three lines nearly meet (r of µm) and short edges taken up by a
  neighbour's 50 mm move (r = 13–41 mm < h = 50 mm). Their outcomes stay as before, confirmed by the per-panel snapdump
  diff.
- **The step is bounded.** The outline keeps the original vertex and departs from the target lines by at most h.
- **Order-independent.** The runaway corner is the one that moved farther from its own vertex, decided per edge on the
  closed outline, so the result does not depend on the start vertex or the winding.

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

**Pre-existing F/R limitations, recorded and not fixed in this PR.** Each is identical in `012ff88a` and `be843c6b`. The
first two are also present in `f8f8eb64` (2026-12-06 compare).
- House-D ground cell: 216.913 m3 (F) vs 217.02 m3 (R). Its stair slab differs to match: 23.6313 / 23.6623 m2 in Q,
  17.9172 / 17.9482 in B.
- Toilet 1 D102: 9.6 m3 (F) vs 9.493 m3 (R).
- Variant B, house A stair Air: one 5.9072 m2 panel in F, split 5.7739 + 0.1333 in R (same total and cells).
- Native panel counts differ between orders (for example Q 344 F vs 347 R) through a different split of the same areas.

Reproduce:
- Committed evidence: `documentation/evidence/snap-to-junctions-q4/`. Its README has the commands, the run and file
  index, and `provenance.sha256` (inputs, pinned native and adapter, driver, the three SAM builds).
- Machine-local roots: `SAM_daily/2026-10-25-Softthouse/handover/evidence/2026-12-07-snap-near-parallel/` (with
  `runs/base-*` copied from `2026-12-06-snap-corner-backtrack`) and SAM-BIM parent
  `.issue233/softhouse-c109-c203-20261206/snap87/`.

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
- The repair is tolerance-scale only (1 µm). The first vertex of a run is kept, so a merged corner moves by less than the
  tolerance.
- Grasshopper: no component, parameter or GUID change. Outputs of `CreatePanelsBySolids` / snapping change only where a
  panel was dropped by start order or carried a sub-tolerance duplicate vertex. Whether this warrants a version bump
  under GH-H2 is the owner's decision. Deployed Grasshopper needs a coherent `SAM.Analytical.dll` redeploy to see it.

## Owner conditions before final merge approval (2026-12-07)

The owner approved the push and draft PR, and set these conditions. The PR stays draft; no merge or deployment until
the evidence has been independently reviewed. No edge splitting, additional tolerances or unrelated corrections.

| # | Condition | Status |
| --- | --- | --- |
| 1 | House-D stair slab area and adjacency reconciliation, 23.6313 vs 17.9172 m2 | done: "Stair slab reconciliation" |
| 2 | Account for all 6–7 fewer panels per native run | done: "every removed panel accounted for" (7 merges, area conserved) |
| 3 | Exact `#87`/`#75` overlap, unsnapped and both builds | done: 0 / 0 / 0.214488 m2, **introduced by `be843c6b`**, no native effect |
| 4 | Geometric justification of reversal length vs step length | done: "Why backwards run longer than the step" |
| 5 | F/R differences recorded as pre-existing limitations, not fixed | done: "Pre-existing F/R limitations" |
| 6 | Reproducible, accessible evidence without binaries or large data | done: `documentation/evidence/snap-to-junctions-q4/` (text only, about 0.3 MB; hashes, commands, gates, reports, probe source) |
| 7 | Hosted CI and independent review | CI passed at `2f389fc7`; rerun at the final head; independent review requested (see PR) |
| 8 | Targeted Tas validation prepared | prepared, not run: `evidence/snap-to-junctions-q4/TAS-VALIDATION-PLAN.md` |

## Unresolved / separate

- The `#87`/`#75` overlap of 0.214488 m2 is introduced by the step. It comes from whole-edge snapping, where an edge is
  not split at the end of a target face. The solver absorbs it in Softhouse. Edge splitting is a separate design
  decision, excluded from this PR by the owner.
- Pre-existing F/R differences (house-D ground, D102, house-A Air split in B-R) remain, as recorded above.
- Not done: the Tas validation run (plan prepared), the independent review result and any deployment.

## Next step

1. An independent review of the code and evidence at the final PR head.
2. The owner decides whether to run the prepared Tas validation.
3. The owner reviews the findings and gives merge approval.

Merge only on owner approval, then add the `PROJECT_PROGRESS.md` closeout with the merge SHA. Recommended for the review:
Claude Opus 5.5, high effort, a fresh session with no shared context, Plan mode (read-only), so the review is
independent of this one.
