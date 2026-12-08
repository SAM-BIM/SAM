# SnapToJunctions Q4 evidence (SAM PR 234)

This folder holds the evidence for the record `documentation/SnapToJunctions-Corner-Backtrack-Q4.md`. It contains small
text reports only. Models, builds and inputs are machine-local. `provenance.sha256` identifies each one by SHA-256, and
`provenance-builds.txt` ties every SAM build to its source commit, working-tree state, configuration and native.

## Builds compared

| Label | SAM content | Meaning |
| --- | --- | --- |
| `f8f8eb64` | `sow/2026-Q4` base | before all fixes |
| `012ff88a` | corner backtrack | first fix (C109/C203) |
| `be843c6b` | near-parallel step | second fix (`#87`/`#59`) |
| `cafe6655` | fixed point, ties, take-up | second-review correction of the step |
| `e7c0ff54` | near-tie | ties within the distance tolerance (second review finding 1); **tested content**. Later branch commits change docs only |

Every native run uses:
- the pinned native `SAM.Occt.Native.dll` `438089f8...`;
- the stock adapter `_kink_build/SAM_OCCT_bvfinal4` (SAM.Geometry.OCCT.Solver `cc43d447...`,
  SAM.Analytical.OCCT.Solver `0a9d2857...`).

Runs go one process at a time, in an isolated `APPDATA` profile. `scripts/run.sh` refuses to run if the native differs
from the pinned one.

## Files

| Path | What it shows |
| --- | --- |
| `native/<build>-<run>/gates.txt` | Gates G1/G2/G3a for each native run. Q = control, A = with stair openings, B = openings plus Air; F = stored face order, R = reversed |
| `native/<build>-<run>/partition.tsv` | Room set per cell: volume, closed, naked edges |
| `native/<build>-<run>/stairs.txt` | Panels between the cells above and below each stair rectangle, Air panels and their areas |
| `native/{cafe6655,e7c0ff54}-<run>/model.sha256` | Hash of that run's `model.json`. Panel Guids are regenerated per run, so it differs from `be843c6b` |
| `native/compare-*.txt` | `scripts/compare.sh`: each variant against its own control, and controls base vs fix. `compare-be843c6b-vs-{cafe6655,e7c0ff54}.txt` add the second-review comparisons |
| `native/paneldiff-<a>-vs-<b>-<run>.txt` | Panel-by-panel diff of the native models (probe mode `modeldiff`) |
| `managed/snapdump-diff-*.txt` | Per-panel diff of the snapped output on the saved F/R extractions (rounds 1 and 2) |
| `managed/snapdump-be843c6b-vs-{cafe6655,e7c0ff54}.txt` | Snapped panels, every outline vertex (1e-9 m) and every diagnostic, `be843c6b` vs each later build, with file hashes and panel counts |
| `managed/reviewer-probes-e7c0ff54.txt`, `managed/fuzz-3000-e7c0ff54.txt` | The second reviewer's named probes (A–I) and 3000-seed random-floor regression rerun at `e7c0ff54`, compared with `be843c6b` and `cafe6655` |
| `managed/snapdump-cafe6655-diagnostics-{F,R}.txt` | All diagnostics of the managed snap at `cafe6655`, including the dropped (`SnapCollapsed`) panels |
| `managed/candidate-rules.txt` | The per-corner rule investigated first, and the fixed-point rule, on the probe's copy of `Snap`: Softhouse differences and every decision |
| `managed/overlap-87.txt`, `overlap-87-{cafe6655,e7c0ff54}.txt` | Exact plan overlap of floor `#87` with each other panel at z 3.475 (probe mode `overlap`), with the `be843c6b` and `cafe6655` builds |
| `managed/failfirst-*.txt` | Fail-first: new tests on the previous content (`failfirst-be843c6b-runaway.txt` is round 2, `failfirst-cafe6655-near-tie.txt` round 3) |
| `managed/focused-*.txt`, `full-tests-*.txt` | Focused and full `SAM.Tests` results |
| `scripts/` | `env.sh`, `build.sh`, `run.sh`, `compare.sh` from the 2026-12-07 near-parallel evidence. `build-2026-12-06.sh` built `f8f8eb64` and `012ff88a`. `build-2026-12-07-fixed-point.sh`/`env-2026-12-07-fixed-point.sh` built and ran `cafe6655`, and `build-2026-12-07-near-tie.sh`/`env-2026-12-07-near-tie.sh` `e7c0ff54`; `run.sh` and `compare.sh` are unchanged |
| `probe/*.cs.txt`, `probe.csproj.txt` | Source of the managed probe: a scratch tool, saved as `.txt` to keep it out of builds and the SPDX check. `NewRule.cs.txt` holds the candidate rules |
| `provenance.sha256`, `provenance-builds.txt` | Input, tool and build hashes; build commit and state |
| `regression/` | Wider model regression, `f8f8eb64` vs `e7c0ff54`, F and R: round 1 (42 inputs: Tower, tilted Tower, SAM_OCCT fixtures, golden house) plus round 2 (`extra/` 45 local models, `sam-models/` 9, `r2/` the R2 pre-existence check); `SUMMARY.md` (findings R1, R2), `matrix.txt` (identical or not, with per-commit attribution), `diff/` (per-panel diffs, probe mode `regdiff`), `list.tsv`, `hashes.txt` |
| `TAS-VALIDATION-PLAN.md` | Targeted Tas validation plan (revised after the second review; T1 zone count corrected 2026-12-08) |
| `tas/` | Targeted Tas validation results, run 2026-12-07/08: `RESULTS.md` (T1–T10), per-model zones and TBD surfaces (`runs/`), cell mapping and prepare logs (`models/`), comparison tables (`out/`), scripts and `hashes.txt` for the machine-local TBD/TSD/models |

How `modeldiff` matches panels:
- It keys each space by its volume and bounding box. A cell's room set is matched by volume from `rooms.tsv`, because
  cell numbering differs between files.
- It keys each panel by its two spaces, type, construction and plane.
- Panels with an identical twin are matched first. Every remaining key is listed with its panel count and total area,
  base then fix.

## Reproduce (Git Bash, on the machine that holds the inputs)

Evidence roots, all under `SAM_daily/2026-10-25-Softthouse/handover/evidence/`:
- `2026-12-06-snap-corner-backtrack/`: the `f8f8eb64` and `012ff88a` runs;
- `2026-12-07-snap-near-parallel/`: `be843c6b`;
- `2026-12-07-snap-fixed-point/`: `cafe6655`, and `2026-12-07-snap-near-tie/`: `e7c0ff54`, each with `runs/base-*` copied from the `be843c6b` runs.

Prerequisites are the files listed in `provenance.sha256`:
- `_kink_build/{SAM_OCCT_bvfinal4/build,native-frozen,profile}`;
- `tools-2026-10-27-combined`: the private driver `pipe.exe`, whose source is in that folder, not in a repository;
- `handover/inputs`;
- the 2026-11-19 probe and `gbxml-air.tsv`.

```sh
sh scripts/build.sh            # Release build of the branch into builds/sam_fix (isolated profile); prints HEAD and dirty state
sh scripts/run.sh fix          # Q, A, B in F and R; gates; stair report (about 3 min)
sh scripts/compare.sh          # partitions per run
# managed probe (net8.0); SAMBIN must be a Windows path
dotnet build probe/probe.csproj -c Release "-p:SAMBIN=$(cygpath -w $E/builds/sam_fix)"
dotnet probe/bin/Release/net8.0/probe.dll <SAMBIN> snapdump <folder with F-/R-extracted.json> <out>   # -snapped, -outlines, -diagnostics
dotnet probe/bin/Release/net8.0/probe.dll <SAMBIN> modeldiff <base model.json> <base rooms.tsv> <fix model.json> <fix rooms.tsv> <out>
dotnet probe/bin/Release/net8.0/probe.dll <SAMBIN> overlap <folder with F-/R-extracted.json> <out>
dotnet probe/bin/Release/net8.0/probe.dll <SAMBIN> regress <list.tsv> <out>   # wider model regression (regression/SUMMARY.md)
dotnet probe/bin/Release/net8.0/probe.dll <SAMBIN> regdiff <a.txt> <b.txt>   # per-panel diff of two regress outputs
dotnet probe/bin/Release/net8.0/probe.dll <SAMBIN> copydump <folder> <out> <revs|fp|fpn|pc>   # candidate rules on the probe copy
```

To rebuild the probe from this folder, copy `probe/*.cs.txt` to `*.cs` and `probe.csproj.txt` to `probe.csproj`.

Without the Softhouse inputs, a reviewer can still check the reports here against each other. The unit tests in
`SAM/SAM.Tests/SnapToJunctions*Tests.cs` reproduce every defect without any machine-local file.
