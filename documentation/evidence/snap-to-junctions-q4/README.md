# SnapToJunctions Q4 evidence (SAM PR 234)

This folder holds the evidence for the record `documentation/SnapToJunctions-Corner-Backtrack-Q4.md`. It contains small
text reports only. Models, builds and inputs are machine-local; `provenance.sha256` identifies each one by SHA-256.

## Builds compared

| Label | SAM content | Meaning |
| --- | --- | --- |
| `f8f8eb64` | `sow/2026-Q4` base | before both fixes |
| `012ff88a` | corner backtrack | first fix (C109/C203) |
| `be843c6b` | near-parallel step | second fix (`#87`/`#59`); later branch commits change docs only |

Every native run uses the pinned native `SAM.Occt.Native.dll` `438089f8...` and the stock adapter
`_kink_build/SAM_OCCT_bvfinal4` (SAM.Geometry.OCCT.Solver `cc43d447...`, SAM.Analytical.OCCT.Solver `0a9d2857...`).
They run one process at a time in an isolated `APPDATA` profile. `scripts/run.sh` refuses to run if the native differs
from the pinned one.

## Files

| Path | What it shows |
| --- | --- |
| `native/<build>-<run>/gates.txt` | Gates G1/G2/G3a for each native run: Q = control, A = with stair openings, B = openings plus Air; F = stored face order, R = reversed |
| `native/<build>-<run>/partition.tsv` | Room set per cell: volume, closed, naked edges |
| `native/<build>-<run>/stairs.txt` | Panels between the cells above and below each stair rectangle, Air panels and their areas |
| `native/compare-*.txt` | `scripts/compare.sh`: each variant against its own control, and controls base vs fix |
| `native/paneldiff-012ff88a-vs-be843c6b-<run>.txt` | Panel-by-panel diff of the native models (probe mode `modeldiff`) |
| `managed/snapdump-diff-*.txt` | Per-panel diff of the snapped output on the saved F/R extractions |
| `managed/overlap-87.txt` | Exact plan overlap of floor `#87` with each other panel at z 3.475 (probe mode `overlap`) |
| `managed/failfirst-*.txt`, `focused-be843c6b.txt`, `full-tests-be843c6b.txt` | Fail-first on the previous content, then focused and full `SAM.Tests` |
| `scripts/` | `env.sh`, `build.sh`, `run.sh`, `compare.sh` from the 2026-12-07 evidence; `build-2026-12-06.sh` built `f8f8eb64` and `012ff88a` |
| `probe/*.cs.txt`, `probe.csproj.txt` | Source of the managed probe (scratch tool; `.txt` keeps it out of builds and the SPDX check) |
| `TAS-VALIDATION-PLAN.md` | Targeted Tas validation, prepared but not run |

`modeldiff` keys each space by its volume and bounding box. A cell's room set is matched by volume from `rooms.tsv`,
because cell numbering differs between files. It keys each panel by its two spaces, type, construction and plane.
Panels with an identical twin are matched first; every remaining key is listed with its panel count and total area,
base then fix.

## Reproduce (Git Bash, on the machine that holds the inputs)

The native evidence root is `SAM_daily/2026-10-25-Softthouse/handover/evidence/2026-12-07-snap-near-parallel/`; the
2026-12-06 root holds the `f8f8eb64` and `012ff88a` runs. Prerequisites are the files listed in `provenance.sha256`:
`_kink_build/{SAM_OCCT_bvfinal4/build,native-frozen,profile}`, `tools-2026-10-27-combined` (private driver `pipe.exe`;
its source is in that folder, not in a repository), `handover/inputs`, the 2026-11-19 probe and `gbxml-air.tsv`.

```sh
sh scripts/build.sh            # Release build of the branch into builds/sam_fix (isolated profile)
sh scripts/run.sh fix          # Q, A, B in F and R; gates; stair report (about 3 min)
sh scripts/compare.sh          # partitions per run
# managed probe (net8.0); SAMBIN must be a Windows path
dotnet build probe/probe.csproj -c Release "-p:SAMBIN=$(cygpath -w $E/builds/sam_fix)"
dotnet probe/bin/Release/net8.0/probe.dll <SAMBIN> modeldiff <base model.json> <base rooms.tsv> <fix model.json> <fix rooms.tsv> <out>
dotnet probe/bin/Release/net8.0/probe.dll <SAMBIN> overlap <folder with F-/R-extracted.json> <out>
dotnet probe/bin/Release/net8.0/probe.dll <SAMBIN> copydump <folder> <out> none   # equals the 012ff88a snapdump
```

To rebuild the probe from this folder, copy `probe/*.cs.txt` to `*.cs` and `probe.csproj.txt` to `probe.csproj`.
Without the Softhouse inputs, a reviewer can still check the reports here against each other. The unit tests in
`SAM/SAM.Tests/SnapToJunctions*Tests.cs` reproduce both defects without any machine-local file.
