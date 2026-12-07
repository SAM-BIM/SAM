# Wider model regression of SnapToJunctions (SAM PR 234)

Status: **round 1 run 2026-12-07; differences R1 and R2 introduced by this PR reported; no algorithm change.** The owner
then approved (2026-12-07): R1 is to be diagnosed separately (reviewer session), R2 accepted as a documented limitation
where pre-existing (section R2 below; record SAM-BIM/SAM#237), the Tas validation to start, and the outstanding benchmark
comparisons to be completed (section "Round 2" below).

## What was compared

- **Builds:** `f8f8eb64` (the `sow/2026-Q4` base, before the PR) against `e7c0ff54` (the tested content; branch head
  `55e2c39d` adds docs only). Where the two differ, the intermediate builds `012ff88a`, `be843c6b` and `cafe6655` were
  also run to attribute each difference to a commit. The only product file changed between `f8f8eb64` and `e7c0ff54` is
  `SAM/SAM.Analytical/Query/SnapToJunctions.cs`. DLL hashes in `hashes.txt` match `../provenance.sha256`.
- **Call:** the public `Query.SnapToJunctions(panels, diagnostics, 0.3)` on each input's panels. This is the call
  `PanelsBySolids` makes, so the comparison covers every caller. Probe mode `regress` (`../probe/Regress.cs.txt`).
- **Orders:** each input runs as stored (F) and reversed (R).
- **Written per input and order:** the input, output and dropped (`SnapCollapsed`) counts, every output panel as type plus
  every loop vertex to 1e-9 m (sorted, without Guids), and every diagnostic (sorted).
- **Per-panel comparison:** probe mode `regdiff` (`../probe/RegDiff.cs.txt`), pure geometry on the written vertices.
  - Identical panels are matched first.
  - Every other panel is paired with the nearest panel of the same type in the same plane (normal within 0.5°, offset
    under 0.05 m, centroid within 2 m). Anything unpaired is listed as only in one build.
  - For each panel it reports area, hole area and vertex count. It also checks that the outer loop is **simple**: no two
    non-adjacent edges meet and no edge is shorter than 1e-6 m.
  - For each pair it reports the largest vertex-to-outline distance (outline shift).
  - A last pass pairs panels of the same type and plane whose net area agrees within 1 %. This catches an outline whose
    vertex average moved because a spike was removed. Such pairs are marked "(paired by area)".
  - **Limit:** the simplicity check tests orientation to 1e-9 in plan coordinates. A near-collinear backtrack can pass
    as simple, as the `AdjacencyCluster-home` roof does in R1.

## Inputs (42; `list.tsv`, hashes in `hashes.txt`)

| Group | Inputs |
| --- | --- |
| Tower | `Tower-panel-input`, `TowerTilted-panel-input`, `Tower-adjacencycluster-output`, `TowerTilted-adjacencycluster-output` (`SAM_daily/2026-10-24-OCCT-models`); SAM_OCCT fixture `whole-level-towers` |
| Tilted | SAM_OCCT fixtures `tilted-two-spaces`, `two-level-tilted`, `whole-level-tilted` |
| SAM_OCCT integration fixtures | `AdjacencyCluster-home`, `Face3D-home`, `Revit-home-panels`, `three-spaces`, `whole-level-flat`, ControlledWorkflow (4), Extend3D-Regression PR49 (4), `House-TwoStorey-23panels`, Revit-Reconstruction (2), `offset-crash-input` |
| SAM test | `SAM.Tests/Golden/PanelsBySolid/contemporary1_solids.json` through `PanelsBySolid` (the complex-house golden test) |
| Other local models | Generic L-shape and the three 2026-10-24 validated generic examples; MissingWalls 2026-07-06 (8); TestOCCT 2026-06-18 Solver3D; 2026-12-02 test (3) |

**Not run, and why:**
- Four inputs hold no panels and were loaded but contribute nothing: `Spaces-9SpacesModel` (twice), `Spaces-EastSouth-Isolated` and `offset-crash-input`.
- The `sam-models` collection was not found in round 1; it was found for round 2 (section "Round 2").
- Solid models (`.3dm`) through the native pipeline (`pipe.exe`) were not run. Their panels reach `SnapToJunctions`
  through the same call, which the golden test covers. Softhouse, the one native model, has its own native evidence in
  `../native/`.
- Native cells or rooms were not compared for these inputs, because they are panel sets, not pipeline runs.

## Result

`matrix.txt` gives each output with its attribution.

- **66 of 84 outputs are byte-identical** between `f8f8eb64` and `e7c0ff54`. That covers 33 of 42 inputs, including
  `Tower-panel-input`, both `TowerTilted` inputs, `whole-level-towers` and every tilted fixture.
- **18 outputs differ (9 inputs, F and R alike).**
- **The near-tie correction `e7c0ff54` changes none of them.** All 18 are byte-identical to `cafe6655`.
  - All 9 inputs change at `012ff88a` (corner backtrack: cyclic merge of vertices within the tolerance, and the
    signed-area collapse guard).
  - `AdjacencyCluster-home`, `Face3D-home` and `Revit-home-panels` change again at `be843c6b` (runaway-corner step).
  - `AdjacencyCluster-home` changes once more at `cafe6655` (fixed point, ties, take-up).
- **F vs R:** the inputs whose panels differ between F and R are the same four in both builds, and those four are
  byte-identical base vs fix. The PR adds no order dependence and removes none on these inputs.

### Per input (`diff/<input>-<F|R>.txt`; steps in `diff/step-*`)

| Input | Base → fix (output / dropped) | What changed | Class |
| --- | --- | --- | --- |
| `Dec02-model-change1` | 69/0 → 69/0 | 1 wall: a zero-length edge removed, same outline (shift 0) | clean-up |
| `TestOCCT-InputPanels-Solver3D` | 143/8 → 143/8 | 1 floor: a zero-length edge removed, shift 0 | clean-up |
| `complex-house-golden` | 39/0 → 39/0 | 1 wall: a zero-length edge removed, shift 0 | clean-up |
| `Revit-home-solved-july-105panels` | 80/25 → 80/25 | 2 panels: zero-length edges removed, shift 0. Not simple: 2 → 0 | clean-up |
| `Revit-home-solved-current-131panels` | 104/27 → 104/27 (base 103/28) | 3 panels: zero-length edges removed, shift 0. One roof of 0.4470 m², dropped by the base, is kept as a simple 4-vertex outline. Not simple: 3 → 0 | improvement |
| `Tower-adjacencycluster-output` | 183/16 → 185/14 | 21 panels: zero-length edges removed, shift 0. Two FloorExposed panels at z 12.24 (81.82 and 26.40 m²), dropped by the base as "closed up", are kept as simple outlines. Not simple: 20 → 0; FloorExposed +108.22 m² | improvement |
| `Face3D-home` | 124/0 → 124/0 | 8 panels: zero-length edges removed (`012ff88a`). One floor at z 3 is a self-crossing 58,088 m² runaway (centroid y 36,866 m) in the base and at `012ff88a`; from `be843c6b` it is a simple 25.17 m² outline. Not simple: 10 → 1 (the remaining one is unchanged from the base) | improvement |
| `AdjacencyCluster-home` | 103/3 → 106/0 | See **R1** | mixed; owner decision |
| `Revit-home-panels` | 39/0 unsnapped → 37/2 snapped | See **R2** | changed behaviour; owner decision |

### R1: `AdjacencyCluster-home` keeps a panel the base dropped, as a self-crossing outline

- **The base drops 3 floor panels as `SnapCollapsed`** (areas before snapping: 4.993, 7.898 and 8.75 m²). The fix
  keeps all 3.
  - The 8.75 m² and 7.8975 m² FloorInternal panels are kept as simple outlines.
  - **The 4.993 m² panel is kept as a FloorExposed outline that is not simple:** 25 vertices, net 1.9719 m², at
    z 3.000.
- **Its shape:** a 0.225 m strip, x -3.0897..-2.8647, y -2.5803..4.7997, joined to a band, y -2.5803..-1.6003,
  x -3.0897..0.5353. The strip's inner edge (x -2.8647) properly crosses the band's top edge (y -1.6003) at about
  (-2.865, -1.600). The outline crosses itself. It is not merely touching.
- **Attribution:**
  - At `012ff88a` the same panel is a 256,460 m² runaway (centroid y 103,620 m).
  - From `be843c6b` it is the 1.9719 m² crossing outline.
  - `cafe6655` and `e7c0ff54` leave it unchanged.
- **The rest of this input improves:**
  - 4 floor outlines that crossed themselves in the base (7.448, 3.332, 12.305 and 21.760 m²) become simple, with the
    same area. Each had a zero-area backtrack, so the pairs show outline shifts of 1.3–3.6 m.
  - A 4.1457 m² floor had a zero-area spike 196 m long. It is now simple, with the same area.
  - A simple 4.6349 m² floor gains a vertex: shift 1.08 m, same area.
  - A roof (30.7828 m²) had a near-collinear zero-area spike along y 0.4247, out to x 38.82 (outline shift 30.69 m).
    - The simplicity check misses it, because the spike's edges are not collinear within its 1e-9 tolerance.
    - The fix removes the spike, but leaves two jogs of 9 and 13 µm, at x 6.036 and 3.635: the feet of steps. Net
      -0.0003 m².
  - One wall loses a zero-length edge.
  - Not simple: 6 → 1.
- **Net area:** FloorInternal +16.65 m², FloorExposed +1.97 m², Roof -0.0003 m².

### R2: `Revit-home-panels` is now snapped; the base returned it unsnapped

- **In the base the set of dropped panels never settles.** Error `SNP003`: 3 panels repeat after 2 passes. So all 39
  panels are returned unsnapped, as with snap distance 0.
- **From `012ff88a` the set settles and snapping applies:**
  - 32 panels change, most by the snap distance (outline shifts 0.045–0.36 m, one 1.07 m).
  - Two 1.8012 m² walls, at x -3.91 and -6.07 (y 4.575, centroid z 2.197), are dropped as `SnapCollapsed`.
  - Net area: Wall -14.51 m², Roof -9.55 m², Floor -1.38 m².
  - **One 97.28 m² wall at y 4.575 is not simple.** A 0.2 m slot between x 1.4353 and 1.6353 (z 4.15..5.35) is
    closed by snapping, which leaves a zero-width spike at x 1.6353: vertices (1.6353, 5.35) → (1.6353, 4.15) →
    (1.6353, 5.35).
  - In the base no panel here is non-simple, because none is snapped.
- **Attribution:** `be843c6b` changes one more panel (shift 1.06 m, -0.093 m²). The spike is the same from `012ff88a`
  on.
- **Context:** a closed slot left as a zero-width spike is the existing whole-edge snapping behaviour (record, "Known
  limitations": folds). It now shows on this model because the drop set settles.

**R2 pre-existence check (round 2; `r2/`, record SAM-BIM/SAM#237).**
- **The base oscillates between three walls:**
  - `8efbe3f3`, 1.8012 m², x -6.07;
  - `e13d070e`, 9.9736 m², x -4.65;
  - `ea0a205b`, 1.8012 m², x -3.91.
  - All three are at y 4.575 (`r2/facts.txt`).
- **The two walls the fix drops are `8efbe3f3` and `ea0a205b`.** That is two of those three.
- **The base was run on the same fixture with one or all of the three walls left out** (list column 4). Wherever its
  dropped set settles, its snap can be compared directly with the fix:

| Input | `f8f8eb64` | `e7c0ff54` | Base vs fix (`r2/diff/`) |
| --- | --- | --- | --- |
| full | `SNP003`, unsnapped | snapped, drops `8efbe3f3` + `ea0a205b` | not comparable |
| without `e13d070e` | snapped, 0 dropped | snapped, 0 dropped | 33 identical; 4 lose zero-length edges (shift 0); 1 wall -0.0928 m² (`be843c6b`) |
| without `ea0a205b` | snapped, drops `8efbe3f3` | snapped, drops `8efbe3f3` | same drop set; same kind of differences |
| without all three | snapped, 0 dropped | snapped, 0 dropped | same kind of differences |
| without `8efbe3f3` | `SNP003`, unsnapped | snapped, drops `ea0a205b` | not comparable |

- **Pre-existing:**
  - The 97.28 m² wall's zero-width spike. The base produces the same spike vertices in all three settled cases.
  - Dropping the small walls. The base itself drops `8efbe3f3` once `ea0a205b` is absent.
  - The snapped geometry. In the settled cases, base and fix differ only by zero-length edges and the one `be843c6b`
    wall.
- **New with this PR, for the owner's decision:**
  - On the full fixture, and on the fixture without `8efbe3f3`, the dropped set now settles, from `012ff88a` (cyclic
    vertex merge and the signed-area collapse guard).
  - The outcome replaces the base's `SNP003` Error and unsnapped return: both small walls dropped, `e13d070e` kept.
  - This outcome is consistent with what the base reaches on the settled sub-cases. The base never produced it for
    this exact input, because it never settled.
- **Capability:**
  - `SnapToJunctions` is called only by `Create.PanelsBySolid(s)` in SAM. SAM_OCCT, SAM_Solver and SAM_Tas do not call
    it; checked by search of their `sow/2026-Q4` checkouts.
  - The full `SAM.Tests` suite passes at `e7c0ff54`.
  - No capability is removed. A model on which snapping failed with an Error now snaps.

## Round 2: outstanding benchmark comparisons (owner approval 2026-12-07)

Same method and builds: `f8f8eb64` against `e7c0ff54`, each input as stored (F) and reversed (R).

**`sam-models` (`sam-models/`).**
- **Where it is.** This is the Revit-home attribution collection: workspace `.review-occt-integration19-20261022/sam-models/`,
  exported on 2026-10-22 by that review's `attrib/export-src`. It is machine-local and not in a repository. It is a
  panels collection, not a solid collection.
- **What was run:**
  - `01` is the `Revit-home-panels` fixture, already covered above (same SHA-256).
  - `02` and `03` were damaged in the sew-guard review (SAM_OCCT `PROJECT_PROGRESS.md`). Their staged reconstructions
    were used instead, from `.review-sew-guard-q4-20261022/staged-sam-models-restore/`.
  - `04`–`10` were run.
- **Result: 4 of 18 outputs are identical** (`09` and `10`).
  - The other 7 inputs differ only by zero-length edges removed (not simple 1–3 → 0), and one 0.4470 m² roof (or
    floor, in `08`) that the base drops is now kept as a simple 4-vertex outline.
  - The same panel was seen in `Revit-home-solved-current-131panels` in round 1.
  - No new invalid outline appears.

**Other local `.sam` models (`extra/`, 45 inputs, 10 with no panels).**
- **Coverage:** every `.sam` under 60 MB in `SAM_daily` not in round 1. That is the 2026-06-17 Solver set (20),
  2026-07-15 Part O (7), 2026-06-18 TestOCCT (4, including the duck models), 2026-06-11 SAM_OCCT tests (4, no panels),
  2026-10-12 flat (3), the evaluator references (4), and the migration (2,828 panels) and shading models.
- **Result: 82 of 90 outputs are byte-identical.** 4 inputs differ, with unchanged counts:
  - **`Solver_Panels_BSA-roofs_Input`:** 1 floor loses a zero-length edge (shift 0).
  - **`…-Solved3D`:** 1 wall loses a zero-length edge (not simple → simple).
  - **`Solver_Results-Panles2`:** a self-crossing 30.25 m² roof becomes a simple 28.34 m² outline.
  - **`TestOCCT_duck-AM`:** a curved, tessellated form with 2,930 panels.
    - 13 panels change locally: shifts up to 0.85 m, one roof 4.21 m with -0.30 m².
    - Not simple: 9 → 0.
    - Net FloorExposed -1.22 m², Roof -0.014 m².
- **The second duck model (`duck2`, 4,287 panels) is byte-identical.**

**Curved walls and rounded corners.**
- No local model built from Revit or IFC with curved walls or rounded slab corners was found. Search of `SAM_daily`,
  the SAM, SAM_OCCT and SAM_Solver test data, and the `.3dm` inputs found none.
- The two duck models are the only curved (tessellated) geometry. On them the PR leaves 0 invalid outlines, against
  9 at the base.
- The reviewer's synthetic tessellated-arc probes (ARC1–ARC7, `review-pr234-r3`) remain the targeted coverage. They are
  invalid in every build, and are recorded as a known limitation.

**Native solid route: not run.**
- The `.3dm` solid models on this machine (2026-10-13 House, 2026-10-24 OCCT models, Lambert hospital block, CESBP2025)
  would need a per-model driver.
- The only native driver, `pipe.exe` (`handover/tools-2026-10-27-combined`), is a Softhouse-specific private harness:
  fixed inputs, layers and window file.
- Their panels would reach `SnapToJunctions` through the same public call compared here. The golden house
  (`contemporary1`) covers the `PanelsBySolid` path.
- Softhouse keeps its own native evidence (`../native/`).

**Totals over both rounds:**
- 82 inputs with panels (96 listed: 42 + 45 + 9), each in two orders.
- The near-tie correction `e7c0ff54` is identical to `cafe6655` wherever attributed.
- Every difference from the base is one of:
  - a zero-length edge removed;
  - a self-crossing outline made simple;
  - a wrongly dropped panel kept as a simple outline;
  - a runaway fixed;
  - R1 or R2.

## Reproduce

```sh
# probe: copy ../probe/*.cs.txt to *.cs and ../probe/probe.csproj.txt to probe.csproj, then
dotnet build probe.csproj -c Release "-p:SAMBIN=<Windows path of any build>"
dotnet bin/Release/net8.0/probe.dll <SAMBIN of build X> regress list.tsv <out/X>   # list.tsv with absolute paths
dotnet bin/Release/net8.0/probe.dll <any SAMBIN> regdiff <out/A/label-F.txt> <out/B/label-F.txt>
```

The builds are the ones in `../provenance-builds.txt`. Each run uses an isolated `APPDATA`.
