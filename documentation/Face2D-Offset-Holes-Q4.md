# Face2D.Offset: holes, topology and silent failure

## Status

SAM-BIM/SAM#248. Branch `claude/planar-offset-holes-and-failure-df78cf`, base `sow/2026-Q4` at `74c670199b454b7b1d60ebd0c2191dcf04f092d0`. Tested code and tests: `dbcc1024d62d8c8b680745bc574a7853337b8e3d`. Commits after it change this record only.

**SAM side:** reviewed independently on 2026-12-22 (6 and 7 below) and again before the merge on 2026-12-29 (8 below); every defect found is fixed.

**Merge: owner decision. Nothing has to go first any more:** the companion change, SAM-BIM/SAM_OCCT#113, was merged on 2026-12-23 as `4793d880`. SAM_OCCT Q4 at `db31c9a` gives identical test results with and without this change (see "SAM_OCCT Q4 on 2026-12-29"). With the companion SAM_OCCT gives the same results before and after this change: Softhouse keeps 59 rooms in both orders with its stairs open, and no native test newly fails. The rest of this paragraph and "SAM_OCCT comparison" describe this change **without** the companion, at `387a1681`. SAM_OCCT `Extend3D` (`SnappedPanel.GrowOutward`) grows floor and roof caps with this method. SAM-BIM/SAM_OCCT#90, an equivalent fix closed on 2026-11-18, could not build Softhouse and had 28 new native failures. With this change Softhouse builds and there are 4 new native failures, but its rooms change, because the old defect was filling real stairs and hiding gaps in the source slabs. See "SAM_OCCT comparison" and "Companion change".

## Defects

All in `Offset(this Face2D, double, bool, bool, double)`, `SAM/SAM.Geometry/Geometry/Planar/Query/Offset.cs`.

1. The loop over the holes offset `externalEdge`, not the hole. Every hole became a copy of the grown outline and vanished.
2. The original external edge was kept whenever its offset returned null, so the caller received the original face as if it had been offset.
3. **Courtyard returned as material** (independent review). A concave external edge that closes on itself, such as a C-shape grown by 0.3 m, encloses a courtyard. The offset outline was reduced to loose loops, `Create.Face2Ds` returned every region they bound, and the courtyard came back as a second face. The first version of this PR had the same defect: it only looked at internal edges, and compared areas.
4. **Surviving holes filled.** The first version took a hole for closed when `Area < tolerance`, an area compared with a distance: at 1e-6 a hole of 0.8 x 0.8 mm was closed. Conversion back to `Face2D` could also drop a hole (see "Pre-existing").
5. `Rectangle2D` edges were skipped by an `is Polygon2D` test.
6. **A hole that crosses itself vanished under a large offset** (independent review, `387a1681`): the check "nothing is left" ran before the check for a crossing. Now only a sliver narrower than the distance tolerance may vanish first; a crossing gives null at any offset.
7. **A courtyard joined to the outline by a retraced line became material** (independent review, `387a1681`). Such an outline encloses a hole and is ambiguous: null.
8. **Edges that meet exactly lost a region** (review of `85bc54da`, 2026-12-29). Offset points are rounded to 1 um, so two edges that should coincide, such as the sides of a 1 m notch grown by 0.5 m, can miss each other. The result then had a null face in it (`NullReferenceException` in the caller), was null, or was short of floor area. With all edges offset this was rare (about 1 in 10,000 random faces); with the outline fixed about 1 in 500. With the holes fixed it was a **regression of this branch**: the base kept those regions.

## Decisions

- **Direction:** a positive offset grows the material. The external edge moves out and every hole closes in by the same distance; a negative offset does the opposite.
- **Topology comes from polygons, not areas.** Each edge is offset into regions with their own shell and holes. A region of the result is kept when its interior point is inside an external region and outside every hole region. No loop order, winding or "largest face" is used. The result is then compared with the same regions calculated by polygon overlay (`Regions`), and replaced by them only when area was lost or gained; otherwise it is kept as it is. Disconnected parts and enclosed islands are kept.
- **Failure and disappearance are separate:**

| Case | Result |
|---|---|
| The offset was calculated and nothing is left of a hole, or less than the distance tolerance in width (up to twice that, the rounding of the points) | hole dropped |
| An edge touches itself but encloses exactly one region, with the same area as the edge itself (a spike or sliver without width) | offset by that region |
| The same, and nothing is left of a hole after the offset | hole dropped |
| An edge crosses itself (what is inside is ambiguous), its type is not supported, or the calculation fails | null |
| An opening is still there but was lost in conversion | put back, or taken from the overlay; null when neither is exact |
| Nothing is left of the face | null |

- **Spikes are left out, crossings are not repaired.** The first version returned null for both. The SAM_OCCT comparison showed the cost: the roof in `Face3D-home` has a spike 7 um long and a sliver opening 0.2 um wide, was not grown, and 15 of 20 rooms were left. A spike without width encloses nothing, so leaving it out changes no area and guesses nothing. The `Polygon2D` overload is not changed: it still gives null.
- **`includeInternalEdges: false` keeps its meaning,** including the hole interiors it returns as faces of their own (`Fill` relies on them). Courtyards are not returned.
- Public signatures and tolerance constants are unchanged. No shared conversion or snapping method is changed.

## Callers

| Caller | What changes |
|---|---|
| SAM_OCCT `SnappedPanel.GrowOutward` | **Openings in floor and roof caps are kept, reduced by the margin on each side.** An outline with a spike now grows; one that crosses itself gives "not grown". |
| `Modify.AddApertures(panel, construction, ratio)` | Panel with a hole: the search did not finish (stopped after 20 s); it now returns the requested area. Panels without a hole: same areas. |
| `Modify.AddOpening` (New) | Same search loop, so the same change is expected. Not measured. |
| `Modify.AddApertures(..., height, sillHeight, ...)` | Only a rectangular panel with holes: the holes now reduce the available area. |
| `Query.Offset(Panel)` and the Grasshopper component `SAMAnalytical.OffsetPanel` | Holes are kept. An outline that crosses itself, or a panel that shrinks away, gives no panel; before, it gave the original panel. |
| `Spatial.Query.Offset(face3Ds, values, percentage)` (aperture frames, two Grasshopper components) | Offsets the outline that the width was solved for, so a hole cannot remove the frame: results as before. A face with `Rectangle2D` edges now gets its frame. |
| `AreaReductionSolver2D` | Null where the search fails; its only caller has a fallback with the same result. |
| `Aperture.GetFace3Ds`, `Opening.GetFace3Ds` | No change. |
| `Planar.Query.Fill`, `Query.AdjustRoofs`, `ReplaceTransparentPartitions` | No change: they keep a face that cannot be offset, now written explicitly. |
| SAM_UI `GeometryObjectModel` (space edge offset) | Spaces with holes are drawn with the holes. It already falls back on null. |
| SAM_Building `ReplaceTransparentPartitions` | Deferred: the repository is inactive and was not changed or validated. It loops over the result without a null check. |

## SAM validation

Windows x64, .NET 8, Release; `APPDATA`, `LOCALAPPDATA`, `USERPROFILE`, `TEMP` and `TMP` redirected to private folders.

```powershell
dotnet build SAM/SAM.Tests/SAM.Tests.csproj -c Release
dotnet test SAM/SAM.Tests/SAM.Tests.csproj -c Release --no-build --filter FullyQualifiedName~Face2DOffsetTests
dotnet test SAM/SAM.Tests/SAM.Tests.csproj -c Release --no-build
```

- At `dbcc1024`: full `SAM.Tests` **4,688 passed, 0 failed, 0 skipped**, run as four disjoint filters; `Face2DOffsetTests` 104 of 104. The 8 new cases (`EdgesThatMeetExactly_LoseNoRegion`) all fail on `85bc54da`.
- 96,000 random faces with right angles, notches and holes on a grid (many edges meet exactly), rotated and moved, all edges / holes fixed / outline fixed, tolerance 1e-9 and 1e-6: **83 wrong at `85bc54da`, 3 at `dbcc1024`** (see "Pre-existing"). 95,831 results are identical to the last digit; the correct ones that differ lost only slivers or a null face.
- At `8b4bb444`: `Face2DOffsetTests` 96 of 96; full `SAM.Tests` 4,680 passed. The two tests added there fail on `387a1681`.
- Fail-first: 25 of the first 28 cases failed on the base. Of the topology cases added after the review, 27 of 85 failed on the first version of this PR. The spike cases (7) failed before the spike rule. Removing the check for lost openings fails 5.
- 20,000 random faces (concave, with holes, moved, rotated, reversed) against an independent NetTopologySuite overlay: 1 hole lost (3 cm2 left; NetTopologySuite itself returns nothing for it) and 3 area differences of up to 0.004 m2 (see "Pre-existing"). No outline was wrongly reported as vanished among the convex ones. Before: about half were wrong.

| Case | Base | First version | Now |
|---|---|---|---|
| C-shape, +0.3 | 2 faces: 57.60 and the courtyard, 54.76 m2 | same as base | 1 face, 57.60 m2, courtyard 54.76 m2 open |
| C-shape with 0.8 x 1.0 hole, +0.3 | 2 faces, hole lost | 2 faces: 57.52 and 54.76 m2 | 1 face, 57.52 m2, 2 holes |
| 10 x 10 with 2 x 2 hole, +0.5 | 121 m2, no hole | 120 m2, hole 1 m2 | same |
| 10 x 10 with 2 x 2 hole, -0.5 | 81 m2, no hole | 72 m2, hole 9 m2 | same |
| 10 x 10, -6 (shrinks away) | 100 m2, unchanged | null | null |
| spiked outline, +0.55 | area unchanged (161.114 m2) | null | 190.837 m2, as without the spike |
| outline that crosses itself | area unchanged | null | null |

| Assembly (SAM.Tests output) | SHA-256 |
|---|---|
| `SAM.Geometry.dll` | `d1b64de64252de6d19c55131a8d49abb4e1ddca212bf4119871799d4197f6072` |
| `SAM.Analytical.dll` | `b6a4ca8420a2e517c6d04bce299cb14bddfc2822038d1811ee3be758cc39081f` |

## SAM_OCCT Q4 on 2026-12-29

SAM_OCCT at `db31c9a` (Q4, after SAM-BIM/SAM_OCCT#128), Release test output copied twice; only the six SAM assemblies differ. Same native bridge (`SAM.Occt.Native.dll` SHA-256 `c073261123f242d3...`), classes split over 8 processes per stack.

| Check | SAM `74c67019` | SAM `dbcc1024` | Difference |
|---|---|---|---|
| Unit tests | 2,548 passed | 2,548 passed | none |
| Native integration, 1,167 tests | 1,146 passed, 14 failed, 7 not run | same | none: every outcome and every message is the same |

The 14 failures and 7 tests not run are the entries of `native-test-baseline.json`; that file does not have to change with this merge. Softhouse in Rhino was not replayed again.

## SAM_OCCT comparison

Historical, 2026-12-22: without the companion change. With it, see `documentation/Cap-Openings-Air-Q4.md` in SAM-BIM/SAM_OCCT#113, which was tested with `8b4bb444`.

Two isolated stacks on the same machine, 2026-12-22. Only the six SAM assemblies differ; SAM_OCCT, SAM_Solver, the native bridge, the OCCT runtime, fixtures, settings and resource libraries are the same files. The deployed SAM add-ins were not used or changed.

| | Baseline A | Candidate B |
|---|---|---|
| SAM | `74c67019` (base of this PR) | `387a1681` |
| `SAM.Geometry.dll` | `3b7a6dbe5565d43d8d4c7712d5aeddc29969c0848e50df175084b8044cac7d93` | `02274f1139acd6aa5df68c74fe20a3bbde7e39bbed0d99fc1682f1d06542d637` |
| `SAM.Analytical.dll` | `cec6887db07ebac342258e7edd6b024f59219a3ff8eb4739e404e60939682463` | `d252b2702c35db2073d93117d90eaa233871927924116a383b6ddef740677420` |
| SAM_OCCT / SAM_Solver | `6db7e60b3bbe999f772cdcf351a19c269516515d` / `fd63b4670cd4baeb20a74312aacc17eb177ecc18` | same |
| `SAM.Occt.Native.dll` | `b40d3d282cc8d3b2b701773ff8d866e236a038b0bca727875d0d61e9d3738b19` | same |

Softhouse was replayed in Rhino 9.1.26315.13001 (.NET 10.0.12). Each Softhouse process logged the path and SHA-256 of the assemblies it had loaded; they match the table and none came from `%APPDATA%\SAM`.

| Check | Baseline A | Candidate B | Difference |
|---|---|---|---|
| Unit tests | 1,882 passed | 1,882 passed | none |
| Native integration, 731 tests | 679 passed, 45 failed, 7 not run (the documented baseline) | 676 / 48 / 7 | **4 newly fail, 1 known failure passes** |
| Tower, Tilted Tower, stored and reversed | 32 rooms, 32 closed, 9,712.822 m3 | same | identical output |
| 20 building inputs x 2 orders | | | 39 of 40 identical; `Face3D-home` stored differs |
| `Face3D-home`, `Solve3D`, stored | 20 rooms, 16 strictly closed, 160 panels | 20 rooms, 20 strictly closed, 161 panels | same rooms, volume and area |
| `Face3D-home`, room workflow | 20 rooms, 601.302 m3, 47 separating panels | same | none |
| Tests with "Air" in the name | 34 passed | 34 passed | none |
| Softhouse, stored / reversed | 59 / 59 rooms | **56 / 56 rooms** | three stairs open |
| Softhouse, stairs and `Air` added by hand | 59 / 59 rooms | **58** / 59 rooms | slab gap in one order |
| Softhouse room gates G1, G2, G3a | 47/47, 48/48, 18/18 | same in all six runs | none |
| Softhouse closed rooms | all, no naked edges | all, no naked edges | none |

### Differences, one by one

1. **Three stair openings stay open (56 rooms instead of 59).** The reference model has an `Air` surface, not a floor, over all of each opening. The baseline filled them. The candidate gives exactly the rooms, volumes and closure that the baseline gives when the three openings are cut by hand, in both orders. The rooms above and below join because the pipeline does not carry the `Air` surfaces. This is a hidden baseline error becoming visible, not a wrong offset.
2. **One slab gap stays open, stored order only (58 rooms instead of 59 with `Air`).** The source panels leave a 2.86 m2 gap in the Kitchen 1 ceiling, where the reference has a floor. 0.75 m2 of it is left after the cap has grown, and Kitchen 1 and Circulation 9 become one space over two storeys. In the reversed order the cap grows further and the gap closes. The other small gaps close in both orders. **This is an unintended room merge caused by this change.**
3. **Stair openings are too small.** The cap closes in on them by the growth margin: 5.7 to 5.9 m2 in the reference, 2.5 to 2.7 m2 stored and 0.6 to 0.7 m2 reversed. The rooms are right, but the floor area is not.
4. **Four `Face3D-home` tests fail.** One roof has a spike in its outline. The baseline reported it as grown (`cap-grow 52.844 -> 52.844`) but it was not. It now grows to 64.085 m2 and overlaps the next roof in the same plane, which cuts one roof panel in two with the same total area: 161 panels, not 160. The solver also reports 4 free edges. They are not gaps: every edge of the candidate lies on an edge of another panel within 1e-6 m (the baseline has 44 that do not), and the count is the native measure that SAM_OCCT documents as dependent on face order (SAM-BIM/SAM_OCCT#102). The tests are `Solve3D_Face3DHomeAsStored_KeepsTheNativeZeroFreeEdgeGuarantee`, `Solve3D_Face3DHomeAsStored_KeepsTheDecodedFacesAndClosesThePublishedOrder`, `Solve3D_Face3DHome_InteriorDividerKeepsManagedRoomPartition` and `WorkflowParity_AllWorkflows_ObservedAcrossAllFixtures(Face3D-home.sam)`. `Solve3D_ManagedPath_Face3DHome_PlaneTargetRebaseline`, a known failure, now passes.

The comparison also found two faults in unpushed versions of this change, both corrected: null for every spike (22 newly failing tests, `Face3D-home` with 15 of 20 rooms), and a change to the shared `InternalPoint2D` that kept a sliver in another model. That change was removed.

### Companion change (SAM_OCCT): done in SAM-BIM/SAM_OCCT#113

Approved by the owner on 2026-12-22. The scope as it was proposed:

A separate PR in SAM_OCCT, reviewed and merged together with this one. No tolerance in SAM should change to hide these cases.

1. `GrowOutward`: grow only the outer boundary, as its own summary says, and keep openings at full size.
2. Close source gaps in slabs before caps grow, with a diagnostic for each one, and without filling stairs. This has to come with step 1: with the gaps at full size Softhouse could not be built (SAM-BIM/SAM_OCCT#90).
3. Carry `Air` panels through Clean3D and Extend3D, so that an open stair still separates two spaces.
4. Handle the grown roof that overlaps a coplanar one in `Face3D-home`, then decide on the four assertions and remove the known-failure entry that now passes.

Accept with: Softhouse 59 rooms in both orders with stairs open and `Air` present, no new native failure, Towers unchanged.

### Reproduce

Clone SAM, SAM_OCCT and SAM_Solver side by side at the commits above, build Release with `SAM_OCCT_SKIP_NATIVE_BUILD=true` and `APPDATA` redirected, and copy the SAM_OCCT test output once per stack, replacing the SAM assemblies in the second. Put `files/resources` of SAM in `Documents\SAM\resources` of the private profile; without it 10 house tests fail on both sides.

```powershell
dotnet vstest SAM.OCCT.UnitTests.dll
dotnet vstest SAM.OCCT.IntegrationTests.dll /Logger:trx
tools/ci/Compare-NativeBaseline.ps1 -Trx <trx files> -Baseline native-test-baseline.json -Inventory native-test-inventory.txt -RequireIssue -DotnetExitCode 1
```

Machine-local, not committed: scripts, TRX files, room lists and hashes in the session notes folder `sam-248-occt-comparison-2026-12-22`; the Softhouse inputs in `SAM_daily/2026-10-25-Softthouse/handover`. The replay tool was built for Rhino 8; a private copy with a Rhino 9 loader was used.

## Pre-existing, not changed here

- `Face2D.Create` leaves out a hole when `InternalPoint2D` finds no point for it: a 2.0 m2 triangle at coordinates of about 500 km, in some directions. The hole is gone before `Offset` is called.
- `SimplifyBySnapper` can lose a hole in its zero-width buffer.
- NetTopologySuite simplifies small concavities by up to 1 % of the offset distance.
- NetTopologySuite can leave out one part of an outline that a negative offset cuts in two (1 of the 3 cases above: 14.16 of 23.52 m2 left). `Polygon2D.Offset` on the base gives the same.
- With `includeInternalEdges: false`, an outline that has shrunk to a sliver about 2 um wide still counts as an outline, so the hole interiors are returned instead of null (the other 2 cases).
- `HostPartitionType(HostPartitionType)` does not copy the material layers, so no partition type read from a `BuildingModel` is transparent. The fallback in `ReplaceTransparentPartitions` could therefore not be reached by a test.

## Not verified

- The SAM_OCCT Grasshopper tests, SAM_UI, and Grasshopper itself with these assemblies.
- SAM_Building: inactive, deferred.
- The original 19-point spiked outline (266.696 m2) was not available; the test uses its three measured vertices and a made-up remainder. The spike in `Face3D-home` is measured.
- One Softhouse scoring process ended without output while several Rhino instances ran; repeated alone, it completed.

## Next step

Owner: authorise the merge. Then add the `PROJECT_PROGRESS.md` closeout with the merge SHA to `sow/2026-Q4` and delete the branch.

Generated by Michal Dengusiak and CodeClaude
