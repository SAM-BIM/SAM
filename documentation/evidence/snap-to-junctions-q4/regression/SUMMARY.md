# Wider model regression of SnapToJunctions (SAM PR 234)

Status: **run 2026-12-07; differences introduced by this PR found, reported to the owner, no algorithm change.** The
targeted Tas validation was not started, per the owner's stop condition.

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
- No `sam-models` collection was found on this machine.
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

## Reproduce

```sh
# probe: copy ../probe/*.cs.txt to *.cs and ../probe/probe.csproj.txt to probe.csproj, then
dotnet build probe.csproj -c Release "-p:SAMBIN=<Windows path of any build>"
dotnet bin/Release/net8.0/probe.dll <SAMBIN of build X> regress list.tsv <out/X>   # list.tsv with absolute paths
dotnet bin/Release/net8.0/probe.dll <any SAMBIN> regdiff <out/A/label-F.txt> <out/B/label-F.txt>
```

The builds are the ones in `../provenance-builds.txt`. Each run uses an isolated `APPDATA`.
