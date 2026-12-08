# Targeted Tas validation of the SnapToJunctions fixes (run 2026-12-07/08)

Status: **run 2026-12-07/08 after the owner's go-ahead (2026-12-07). Results: `tas/RESULTS.md`.** The run was held once,
while R1/R2 were open, then approved to start without waiting for R1. Running it needs the owner's go-ahead, a Tas licence and
exclusive use of Tas on the machine. It changes neither SAM nor SAM_Tas.

## Questions

1. **C109/C203 (fix `012ff88a`).** In reversed order, does Tas now see Carpark 2 C109 and Bed 4 C203 as two zones? They
   should be linked by the same slab, with the same construction, as in stored order, where before the fix they were one
   zone.
2. **House-D slab merges (`be843c6b`, unchanged by `cafe6655` and `e7c0ff54`).** Does merging 7 pairs of FloorInternal panels change
   anything Tas sees? That covers adjacency, construction assignments, Air coupling and heat-transfer surface area.
3. **`#87`/`#75` overlap.** What is the thermal impact of the 0.214488 m2 plan overlap introduced by whole-edge snapping?
   The owner accepted it conditionally (2026-12-07; follow-up SAM-BIM/SAM#235).

The native models already answer 1 and 2 at panel level (`native/compare-*`, `native/paneldiff-*`). This run checks that
the answers carry through gbXML, T3D and TBD to links, areas and loads.

## Models (machine-local, `SAM_daily/2026-10-25-Softthouse/handover/evidence`)

All are variant B: stair openings plus Air, the only variant with the stair Air panels. One identical route is used for
all of them, so only the snapping differs.

| Id | Build | Order | Model | SHA-256 prefix |
| --- | --- | --- | --- | --- |
| M0-R | `f8f8eb64` (before both fixes) | reversed | `2026-12-06-snap-corner-backtrack/runs/base-B-R/model.json` | `60a00e9521967fb7` |
| M1-F | `012ff88a` | stored | `2026-12-06-snap-corner-backtrack/runs/fix-B-F/model.json` | `fd7e9ac31906269f` |
| M1-R | `012ff88a` | reversed | `2026-12-06-snap-corner-backtrack/runs/fix-B-R/model.json` | `0c31f53a734d73b9` |
| M2-F | `e7c0ff54` (final) | stored | `2026-12-07-snap-near-tie/runs/fix-B-F/model.json` | see `native/e7c0ff54-B-F/model.sha256` |
| M2-R | `e7c0ff54` (final) | reversed | `2026-12-07-snap-near-tie/runs/fix-B-R/model.json` | see `native/e7c0ff54-B-R/model.sha256` |

- **Optional:** M0-F (`f8f8eb64` B-F, `85febb67b19a6ba0`). Its partition is identical to M1-F.
- **M2, `cafe6655` and `be843c6b`:** their models carry the same snapping: every panel has an identical twin (`native/paneldiff-*`). Only the panel Guids, and so the file hashes, differ, so any of them may stand in for M2.

## Route

- **Basis.** Use the staged-OCCT route of the BS2027 paired experiment (`IBPSA2027-SAM-OCCT/work/STAGED_ROUTE.md`, runs
  `B-rot20`): the same `TasProbe prepare` inputs, the 20° rotation and the same SAM_Tas build. Substitute only the model
  above.
- **Minimum form:** `TasProbe run <model.json> <workdir> <name>`. It runs gbXML, then `WorkflowCalculator` (T3D, TBD,
  UpdateZones, AddIZAMs), then an annual simulation. Then:
  - `TasProbe tbd-surfaces <copy.tbd> <zone>` for every zone named below;
  - `TasProbe results <tsd> <out.csv>` for hourly heating and cooling per zone.
- **Rules:**
  - Every Tas step runs under `timeout -k 10 <s>`. On a timeout, kill the harness and TBD/TSD/TAS3D, and record exit 124.
  - Never open a TSD of 1 KB or less: the refused-run stub raises a modal dialog.
  - Tas COM needs absolute paths. Open copies only.
  - Record the SAM_Tas build SHA-256.

## Zones (identified by volume; cell names differ between runs)

| Zone (stored-order volume, m3) | Role |
| --- | --- |
| 216.913 (R 217.02): D103+D107+D105-6, house-D ground | below the house-D stair slab and the merged slabs |
| 79.389: D206 + Kitchen 1 z3.5 | above the stair slab; stair Air 780 |
| 31.601 Bath 1 D202, 39.323 Bed 1 D204, 43.677 Bed 2 D203 | above the other merged slabs |
| 12.332 Tech-Electro D110, 67.694 Carpark 1 D109 | below the other merged slabs |
| 68.623 Carpark 2 C109, 40.831 Bed 4 C203 | the C109/C203 pair; in M0-R one 109.453 zone |
| the zones on either side of `#87` and `#75` at z 3.475 | found with `tbd-surfaces` from the surfaces that cover the overlap region (T8) |

## Checks and acceptance

| # | Check | Pass when |
| --- | --- | --- |
| T1 | Zones | Zone count and volumes match the native partition, volumes to 0.001 m3. M1 vs M2 identical per order. **Corrected 2026-12-08:** the Tas model has **49 zones in M1/M2 and 48 in M0-R**, not 59/58. The route's `TasProbe prepare` removes the 10 cells the BS2027 cell assignment marks "remove" (stair risers and slivers; `softhouse-cell-assignment.csv`), as in run B-rot20 |
| T2 | Heat-transfer area by adjacency and construction | For every zone pair and building element (construction), the sum of linked `zoneSurface.area` per surface type equals the native panel total to 0.001 m2. M1 and M2 are identical per order. **Surface counts are reported for information only.** gbXML/T3D may split a merged concave panel, so a count is not a pass criterion |
| T3 | Links | Every reciprocal link pair has equal `zoneSurface.area` (Tas refuses otherwise), and the simulation initialises in every run |
| T4 | Constructions | Every surface group in T2 keeps its building element, type and ghost/null status from M1 to M2. The merged house-D slabs carry `SIM_INT_SLD_FLR`, and the C109/C203 slab carries the same construction in R as in F |
| T5 | House-D stair Air | Air 780 (5.7141 m2) links the house-D ground zone and the 79.389 zone with the same area and the same element/null treatment in M1-F, M1-R, M2-F and M2-R. The other stair Air panels (779 5.7423 m2 house B; 738 5.9072 m2 house A, split 5.7739 + 0.1333 in R as existing behaviour) are identical between M1 and M2 |
| T6 | Slab reconciliation | Between the house-D ground zone and the 79.389 zone: FloorInternal 17.9172 m2 (F) or 17.9482 m2 (R), plus Air 5.7141, equals the Q slab 23.6313 / 23.6623 m2. In M1 the same total arrives as 16.4296 + 1.4876 FloorInternal |
| T7 | C109/C203 separation | M0-R has one 109.453 m3 zone. M1-R and M2-R have 68.623 + 40.831 m3 zones linked by FloorInternal 13.610265 m2, with the construction, area and links of M1-F/M2-F. Report annual heating/cooling of the two zones R vs F, and of M0-R's merged zone, as the thermal effect of fix 1 |
| T8 | `#87`/`#75` overlap region | In plan at z 3.475, x -3.5517..-3.3811, y -0.0671..1.5549: no two TBD surfaces of the same zone pair overlap there (no coincident or duplicate surface). The zone pair and area that cover the region are identical in M1 and M2. Report annual heating/cooling of those zones M1 vs M2 as the overlap's thermal impact |
| T9 | Loads | Annual heating and cooling per zone, M1 vs M2 per order: within 0.1 % (expected identical, because conduction area and links are unchanged). Report the peak hourly difference too |
| T10 | Order | F vs R differences are recorded and compared with the existing ones (ground zone 216.913 / 217.02 m3, D102 9.6 / 9.493 m3, house-A Air split). They are not judged here |

If T2–T6 pass and T9 differs, trace the difference to a TBD surface before drawing any conclusion. A merged surface can
differ in internal point or orientation, and SAM_Tas link matching uses internal points (see the P3 note in
`PAIRED_TAS_RESULTS.md`).

## Outputs to record

Write these into this folder:
- `tas-surfaces-<id>.txt`: per zone, surface type, building element, linked zone and area;
- `tas-areas-<id>.tsv`: area per zone pair, element and type;
- `tas-loads-<id>.csv`;
- a T1–T10 table;
- the SAM_Tas build SHA-256.

Then update the record's validation table.
