# Face2D.Offset: holes and silent failure

## Status

Draft, **not safe to merge on its own**. Branch `claude/planar-offset-holes-and-failure-df78cf`, base `sow/2026-Q4` at `74c670199b454b7b1d60ebd0c2191dcf04f092d0`. Tested code and tests: `1fbe9b4a233f47fc05ee10efe0dac5e20de0c8f4`. Commits after it change this record only.

**Merge blocker, owner decision.** SAM_OCCT `Extend3D` (`SnappedPanel.GrowOutward`) calls this method with holes included to grow floor and roof caps. It now keeps openings that it used to lose. An equivalent fix on the SAM_OCCT side (SAM-BIM/SAM_OCCT#90, closed without merging on 2026-11-18) kept the openings, but the Softhouse cell build then failed in both face orders and 28 native integration tests newly failed: the defect had been hiding source gaps in slabs. SAM_OCCT was not run against this change. The owner decides when it can merge, together with the SAM_OCCT work named in #90 (closing small source slab gaps, carrying Air panels).

## Defects

All in `Offset(this Face2D, double, bool, bool, double)`, `SAM/SAM.Geometry/Geometry/Planar/Query/Offset.cs`.

1. The loop over the holes offset `externalEdge`, not the hole. Every hole became a copy of the grown outline and vanished.
2. The original external edge was kept whenever its offset returned null, so the caller received the original face as if it had been offset. This happened for an outline that is invalid in NetTopologySuite (the spiked outline) and also for a face that shrinks away completely.

Two more faults sat behind the first one and had to be handled for a hole to come out right:

- `Create.Face2Ds` returns every region bounded by the edges, so each hole's interior came back as a face of its own.
- `Rectangle2D` edges were skipped by an `is Polygon2D` test: a rectangular outline was returned unchanged and a rectangular hole was dropped.

## Decisions

- **Direction:** a positive offset grows the material. The external edge moves out and every hole closes in by the same distance; a negative offset does the opposite. The callers use it this way: caps are grown with a positive value, frames and window-to-wall ratios are made with a negative one.
- **A hole that closes is dropped only when it has closed:** the offset is positive, the hole is valid and nothing is left of it. A hole that cannot be offset makes the result null.
- **Null instead of repair.** The `Polygon2D` overload already returns null, and most callers handle it (table below). A repair would have to guess the intended outline and would hide a defect in the source geometry. SAM_OCCT handles the spiked outline on its own side.
- **Null also when nothing is left of the face.** It was the same fallback, and the ratio search in `AddApertures` was already written for null.
- **`includeInternalEdges: false` is unchanged,** including the hole interiors it returns as faces of their own. `Fill` works by growing faces until the area is covered, and removing them could leave a hole that nothing fills.
- The public signature is unchanged.

## Callers

| Caller | What changes |
|---|---|
| SAM_OCCT `SnappedPanel.GrowOutward` | **Openings in floor and roof caps are kept, reduced by the margin on each side.** See the merge blocker. An invalid outline still gives "not grown" (null instead of an unchanged area). |
| `Modify.AddApertures(panel, construction, ratio)` | Panel with a hole: the search did not finish (stopped after 20 s); it now returns the requested area. Panels without a hole: same areas. |
| `Modify.AddOpening` (New) and its SAM_Building copy | Same search loop, so the same change is expected. Not measured. |
| `Modify.AddApertures(..., height, sillHeight, ...)` | Only a rectangular panel with holes: the holes now reduce the available area. |
| `Query.Offset(Panel)` and the Grasshopper component `SAMAnalytical.OffsetPanel` | Holes are kept. An outline that cannot be offset, or a panel that shrinks away, gives no panel; before, it gave the original panel. |
| `Spatial.Query.Offset(face3Ds, values, percentage)` (aperture frames, two Grasshopper components) | Changed to offset the outline that the width was solved for, so a hole cannot remove the frame: results as before. A face with `Rectangle2D` edges now gets its frame; before, it got none. |
| `AreaReductionSolver2D` | Where the search fails it now returns null; before, it returned the original face. Its only caller has a fallback with the same result, which took about 0.9 s in one measured case (L-shape, 80 %). |
| `Aperture.GetFace3Ds`, `Opening.GetFace3Ds` | No change. They offset only faces without holes, and a frame wider than the aperture gives pane = whole aperture as before. |
| `Planar.Query.Fill`, `Query.AdjustRoofs`, `ReplaceTransparentPartitions` | No change: they keep a face that cannot be offset, now written explicitly. |
| SAM_UI `GeometryObjectModel` (space edge offset, default -0.08 m) | Spaces with holes are drawn with the holes. It already falls back to the original face on null. |
| SAM_Building `ReplaceTransparentPartitions` | **Needs a follow-up:** it loops over the result without a null check, so an outline that cannot be offset, or that shrinks away, would throw. |

Callers of the `Polygon2D`, `Polyline2D`, `Triangle2D`, `Rectangle2D` and `BoundingBox2D` overloads are not affected.

## Validation

Windows x64, .NET 8, Release, `APPDATA`, `LOCALAPPDATA`, `USERPROFILE`, `TEMP` and `TMP` redirected to private folders. No Grasshopper project was built.

```powershell
dotnet build SAM/SAM.Tests/SAM.Tests.csproj -c Release
dotnet test SAM/SAM.Tests/SAM.Tests.csproj -c Release --no-build --filter FullyQualifiedName~Face2DOffsetTests
dotnet test SAM/SAM.Tests/SAM.Tests.csproj -c Release --no-build
```

- **Before the fix:** 25 of the first 28 cases in `SAM/SAM.Tests/Face2DOffsetTests.cs` failed. The other three cover behaviour that must not change (`includeInternalEdges: false`, two cases, and `Fill`). The two frame cases were added later, for a regression found in the first version of the fix; they were not run on the base.
- **After the fix:** 30 of 30. Full `SAM.Tests` at `1fbe9b4a`: 4,614 passed, 0 failed, 0 skipped, run as ten disjoint filters. Every test of the first baseline (4,185 passed at `4a43dc41`) is included.

| 10 x 10 m face, offset | Before | After |
|---|---|---|
| one 2 x 2 hole, +0.5 | 121 m2, no hole | 120 m2, hole 1 m2 |
| one 2 x 2 hole, -0.5 | 81 m2, no hole | 72 m2, hole 9 m2 |
| two 2 x 2 holes, +0.5 | 121 m2, no hole | 119 m2, two holes of 1 m2 |
| 2 x 2 hole that closes, +1.5 | 169 m2 | 169 m2 |
| no hole, -6 (shrinks away) | 100 m2, unchanged | null |
| spiked outline, +0.05 and +0.55 | area unchanged | null |

| Assembly at `1fbe9b4a` | SHA-256 |
|---|---|
| `SAM.Geometry.dll` | `78442de05fc473d99f9c09b1e82f57131913b88f9c34ec84c4a84d00ff10312e` |
| `SAM.Analytical.dll` | `c8cc431af43ee0120db1f6d27951e7ce7919373621ad4000d868d703e2f2b901` |

## Not verified

- SAM_OCCT, Softhouse, SAM_UI and SAM_Building were read, not built or run, against this change.
- The spiked fixture uses the three measured vertices and a made-up remainder (161.114 m2). The full 19-point outline (266.696 m2) was not available.
- The null fallbacks in `AdjustRoofs` and `ReplaceTransparentPartitions` have no test of their own.
- Deployed Grasshopper needs a coherent redeploy, which is a separate decision.

## Next step

Owner: decide when this can merge relative to the SAM_OCCT slab-gap and Air-panel work, after a Softhouse and native integration run with this `SAM.Geometry.dll`. Add the null check in SAM_Building before or with the merge.

Generated by Michal Dengusiak and CodeClaude
