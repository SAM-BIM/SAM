# Targeted Tas validation of the SnapToJunctions fixes (prepared, not run)

Status: **prepared 2026-12-07, not run.** Running it needs the owner's go-ahead, a Tas licence and exclusive use of Tas
on the machine. It does not change SAM or SAM_Tas.

## Question

Does the near-parallel step (`be843c6b`) change anything Tas sees in house D? The scope is the floor and stair
adjacencies, construction assignments, Air coupling and heat-transfer surface areas. The native models already show
that it does not (`native/paneldiff-*`): 7 pairs of FloorInternal panels at z 3.475 each merge into one panel with the
same two spaces, construction, plane and area. This run checks that the merge carries through gbXML, T3D and TBD
without changing any link, area or load.

## Models (machine-local, SAM_daily/2026-10-25-Softthouse/handover/evidence)

| Run | Model | SHA-256 prefix |
| --- | --- | --- |
| before, stored order | `2026-12-06-snap-corner-backtrack/runs/fix-B-F/model.json` (`012ff88a`) | `fd7e9ac31906269f` |
| before, reversed order | `2026-12-06-snap-corner-backtrack/runs/fix-B-R/model.json` | `0c31f53a734d73b9` |
| after, stored order | `2026-12-07-snap-near-parallel/runs/fix-B-F/model.json` (`be843c6b`) | `922b9d1765fc0e84` |
| after, reversed order | `2026-12-07-snap-near-parallel/runs/fix-B-R/model.json` | `24f8503c38c9eb5a` |

Variant B is used because it is the only one with the stair Air panels. All four go through one identical route, so
only the snapping differs.

## Route

Use the staged-OCCT route of the BS2027 paired experiment (`IBPSA2027-SAM-OCCT/work/STAGED_ROUTE.md`, runs `B-rot20`).
That means the same `TasProbe prepare` inputs, the 20° rotation and the same SAM_Tas build. Only the model above is
substituted. The minimum form is `TasProbe run <model.json> <workdir> <name>`, which runs gbXML, then
`WorkflowCalculator` (T3D, TBD, UpdateZones, AddIZAMs), then an annual simulation. Then:

- `TasProbe tbd-surfaces <copy.tbd> <zone>` for every zone named below;
- `TasProbe results <tsd> <out.csv>` for hourly heating and cooling per zone.

Every Tas step runs under `timeout -k 10 <s>`. On a timeout, kill the harness and TBD/TSD/TAS3D, and record exit 124.
Never open a TSD of 1 KB or less (the refused-run stub raises a modal dialog). Tas COM needs absolute paths. Open
copies only.

## Zones and expected surfaces (house D, link plane z 3.475)

Zones are identified by volume, because cell names differ between runs. They are listed as below / above. F volumes are
given; R differs only in the ground cell, 217.02 m³ instead of 216.913.

| Below / above | Before (`012ff88a`) | After (`be843c6b`) |
| --- | --- | --- |
| 216.913 m³ (D103+D107+D105-6) / 79.389 m³ (D206 + Kitchen 1 z3.5) | 16.4296 + 1.4876 FloorInternal, plus Air 5.7141 | 17.9172 FloorInternal, plus Air 5.7141 |
| 216.913 / 31.601 (Bath 1 D202) | 1.0930 + 5.5723 | 6.6653 |
| 216.913 / 39.323 (Bed 1 D204) | 4 panels, 7.3804 in total | 3 panels, 7.3804 |
| 12.332 (Tech-Electro D110) / 39.323 | 0.2716 + 3.3029 | 3.5745 |
| 67.694 (Carpark 1 D109) / 31.601 | 1.2208 + 0.8453 | 2.0661 |
| 67.694 / 39.323 | 0.3332 + 1.8197 | 2.1529 |
| 67.694 / 43.677 (Bed 2 D203) | 0.7355 + 13.8224 | 14.5579 |

All areas are in m². In R, the first row's FloorInternal is 17.9482 m², with the same Air 5.7141. The other stair Air
panels, 5.9072 m² (house A; split 5.7739 + 0.1333 in R, existing behaviour) and 5.7423 m² (house B), lie outside
house D and must be identical.

## Checks and acceptance

| # | Check | Pass when |
| --- | --- | --- |
| T1 | Zones | same zone count (59), the same volumes to 0.001 m³, before vs after, per order |
| T2 | Adjacency | for each zone pair above, the sum of linked `zoneSurface.area` per building element equals the native panel total to 0.001 m²; the surface count drops by exactly 1 per pair (7 in all) and nothing else changes |
| T3 | Link area | every reciprocal link pair has equal `zoneSurface.area` (Tas refuses otherwise); the simulation initialises in all four runs |
| T4 | Constructions | merged surfaces carry the same building element as the panels they replace (`SIM_INT_SLD_FLR`); no surface changes element type, construction or ghost/null status anywhere in the building |
| T5 | Air coupling | each stair Air surface links the same two zones, with the same area and element/null treatment, before vs after |
| T6 | Surface areas | per zone, total surface area per element type is unchanged to 0.001 m² (heat-transfer area conservation) |
| T7 | Loads | annual heating and cooling per zone, before vs after, within 0.1 % (expected: numerically identical, as conduction area and links are unchanged); report the peak hourly difference too |
| T8 | Order | F vs R differences are recorded and compared with the existing differences (ground cell, D102 9.6 / 9.493 m³); they are not judged here |

If T2–T6 pass and T7 differs, the difference must be traced to a TBD surface before any conclusion. A merged surface
can differ in internal point or orientation, and SAM_Tas link matching uses internal points (see the P3 note in
`PAIRED_TAS_RESULTS.md`).

## Outputs to record

Write `tas-surfaces-{before,after}-{F,R}.txt`, `tas-loads-{before,after}-{F,R}.csv`, a T1–T8 table and the SAM_Tas build
SHA-256 into this folder. Then update the record's validation table.
