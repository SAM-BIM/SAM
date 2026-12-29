# Targeted Tas validation of SAM PR 234: results (2026-12-07/08)

Plan: `../TAS-VALIDATION-PLAN.md`. This file holds the outcome of each check, T1–T10.

## Run

- **Route.** The staged-OCCT route of BS2027 run `B-rot20`, with only the model substituted. Script:
  `scripts/run-pr234-tas.ps1`. For each model:
  1. `TasProbe prepare`: the original Tas model's constructions and internal conditions, with the cell assignment
     mapped to this model's cells.
  2. `rotate-z 20`.
  3. `run`: gbXML, T3D, TBD, UpdateZones, AddIZAMs and an annual simulation.
  4. `results`.
  5. `tbd-surfaces`, on a copy of the TBD.
- **Route check.** Before the run, `prepare` on the 2026-11-23 staged model reproduced the BS2027 logs byte for byte
  (`prepare-spaces/panels/apertures.csv`), and so did `inventory` of the result (`occt-matched-*`).
- **Cell mapping** (`scripts/map-cells.awk`, `models/<id>-cellmap.tsv`). Each model's cells are matched one-to-one to
  the BS2027 assignment by volume and bounding box.
  - The only non-exact matches are the known order differences: ground 217.020 / 216.913 and D102 9.493 / 9.600 in R.
  - In M0-R, the merged C109+C203 cell (109.453) takes the C109 row, renamed "SZ11+SZ31 … (one cell in M0-R)".
- **Builds and isolation.**
  - SAM_Tas, from the BS2027 harness `IBPSA2027-SAM-OCCT/work/tas/probe-bin`, is unchanged; hashes are in
    `hashes.txt`.
  - `APPDATA` pointed to a copy of the SAM profile. Production installs and `%APPDATA%\SAM` were not touched.
- **Safety rules.** Every Tas step was time-boxed, with TBD/TSD/TAS3D killed on a timeout. No timeout occurred. Every
  TSD was larger than 31 MB, so no stub was opened.
- **Timings.** Each model took about 3.5 min (`run.console.txt`).

| Model | Build, order | Zones | Volume m3 | Annual heating kWh |
| --- | --- | ---: | ---: | ---: |
| M0-R | `f8f8eb64`, R | 48 | 2778.261 | 538,547.71 |
| M1-F | `012ff88a`, F | 49 | 2778.261 | 538,251.01 |
| M1-R | `012ff88a`, R | 49 | 2778.262 | 538,235.11 |
| M2-F | `e7c0ff54`, F | 49 | 2778.261 | 538,245.22 |
| M2-R | `e7c0ff54`, R | 49 | 2778.262 | 538,230.87 |
| M1-F repeat | `012ff88a`, F, second run | 49 | 2778.261 | 538,251.01 |

Cooling is 0 in every run: the internal conditions carry no cooling setpoint, as in BS2027.

## Checks

| # | Result | Pass? |
| --- | --- | --- |
| T1 | 49 zones in M1/M2 and 48 in M0-R (plan corrected: `prepare` removes the 10 riser and sliver cells). Every zone volume is identical between M1 and M2 in each order (`out/t9-*.csv`) | pass |
| T2 | **M1 vs M2:** 487 surface groups per model (keyed by zone, linked zone, type, element, BEType, ghost). Exactly one pair differs, in both orders: Bed 1 D204 ↔ Kitchen 1 D105-6, Internal Floor, **7.29 m² in M1, 7.36 m² in M2** (`out/t2-M1-vs-M2-*.txt`). **Against the native panel totals:** 9 pairs (10 in M0-R) differ by more than 0.01 m², in every model alike (`out/t2-native-*.txt`). The route drops interzone panels under about 0.05 m² (0.001–0.046 m²; a 0.084 m² panel is kept). The one M1/M2 difference is a case of this: M1 has slivers of 0.046 + 0.030 m², M2 has them merged into 0.076 m², which Tas keeps. The SAM totals are equal (7.380 m²). Surface counts are for information only | pass with one traced difference (route sliver threshold, not snapping) |
| T3 | Every link has a reciprocal link of the same element and area: 350–360 links per model, 0 unpaired (`out/t3-links-*.txt`). Every run initialised and simulated | pass |
| T4 | Element, type, BEType and ghost are identical in every group, M1 vs M2 (T2 keys). The merged house-D slabs and the C109/C203 slab carry `Internal Floor`, the construction `prepare` assigns from the original model. The plan's `SIM_INT_SLD_FLR` is the staged model's name before `prepare`. The C109/C203 slab is the same in R as in F | pass |
| T5 | Three Air links in every model: house D 5.71 m², house B 5.74 m², house A 5.91 m². BEType 0, ghost -1, reciprocal, identical in M0-R, M1 and M2, F and R. House A's R-order split (5.7739 + 0.1333) arrives in Tas as one 5.91 m² link | pass |
| T6 | Kitchen 1 D105-6 ↔ D206: Internal Floor 17.92 m² (F) / 17.95 m² (R) plus Air 5.71 m² = 23.63 / 23.66 m², matching the Q slab 23.6313 / 23.6623 to the printed 0.01 m². In M1 too, the stair slab arrives in Tas as one 17.92 m² surface | pass |
| T7 | M0-R has one 109.452 m³ zone. M1-R and M2-R have Carpark 2 C109 (68.623 m³) and Bed 4 C203 (40.830 m³), linked by Internal Floor 13.61 m², the same as F. **Thermal effect of fix 1:** both zones have 0 heating in every run (no heating demand in this route), so their effect is on temperature: C109 mean 17.27 °C and C203 21.41 °C, against 21.36 °C for M0-R's merged zone. Building heating: M0-R 538,547.71 against M1-R 538,235.11 kWh (-312.60 kWh, -0.058 %), spread through the coupled zones | pass |
| T8 | Over the region (z 3.475, x -3.5517..-3.3811, y -0.0671..1.5549), two panels' extents meet it in every model, each with a different zone pair: Kitchen 1 ↔ Bed 1 D204 (7.287 m², identical in all models) and Kitchen 1 ↔ D206 (the stair slab: 16.430 + 1.4876 in M1, 17.917 merged in M2; F). No zone pair has two surfaces there. The pairs are the same in M1 and M2. **The overlap's thermal impact, M1 vs M2:** Kitchen 1 heating 192.68 → 192.74 kWh (F) and 191.10 → 190.52 kWh (R). Bed 1 and D206 have 0 heating and the same mean temperatures (21.31 / 21.44 °C). The harness gives areas but not TBD polygons, so coincident-surface checking is by zone pair and area, not by polygon | pass |
| T9 | Building heating M1 → M2: -0.0011 % (F), -0.0008 % (R). The largest zone change is 5.06 kWh in Bath 1 D202 (61,770 kWh, -0.008 %). 6 (F) and 5 (R) zones change by more than 0.1 % relative, all on totals of a few to a few hundred kWh. The largest absolute change among those is 0.26 kWh. **Run-to-run noise** (M1-F repeated, `out/t9-repeat-M1-F.txt`): **none**. Zones (apart from the zone GUID), hourly loads and the TBD surface listing are byte-identical, so the route is deterministic and the M1 → M2 changes above are the real effect of the one 0.07 m² link (T2) | pass (every change traced to one TBD surface, building effect -0.0011 %) |
| T10 | F vs R is the same in M1 and M2: ground zone 216.913 / 217.020 m³, D102 9.600 / 9.493 m³, and 68 surface groups differ F vs R in both builds. Heating F vs R differs in the same zones by the same amounts (Kitchen 1 -1.6 / -2.2 kWh, D102 +1.0 kWh, bath zones up to 11 kWh). Recorded, not judged | recorded |

## Conclusion

- The PR's Tas footprint is one 0.07 m² link. It comes from the route's sub-0.05 m² sliver filter acting on two
  slivers the PR merged.
- Tas confirms every native-level finding:
  - C109/C203 are separated in R;
  - the stair Air and the slab are reconciled;
  - constructions are unchanged;
  - links are reciprocal.
- Loads change by at most 0.0011 % of building heating.
- R1 and R2 are in other models and do not enter this validation.
