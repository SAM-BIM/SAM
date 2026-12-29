// SPDX-License-Identifier: LGPL-3.0-or-later
// Copyright (c) 2020–2026 Michal Dengusiak & Jakub Ziolkowski and contributors

using SAM.Analytical;
using SAM.Core;
using SAM.Geometry.Spatial;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace SAM.Tests
{
    /// <summary>
    /// <see cref="Analytical.Query.SnapToJunctions(IEnumerable{Panel}, Core.Diagnostics, double, double)"/>: three junction
    /// lines that meet at one point within the distance tolerance must not decide by rounding whether a floor survives.
    /// <para>
    /// The scene (metres, snap 0.3, tolerance 1e-6) reproduces Softhouse slab #85 (C109/C203). A concave floor at z 0 with a
    /// 0.5 x 0.5 m hole has a skew edge from (1.8, 0) to (2.0, 2.04) that meets nothing. Its east edge (x 2.0) snaps to a
    /// wall at x 2.05, its north step (y 2.5) to a wall at y 2.55 and its south edge (y 0) to a wall at y -0.05. Extended,
    /// the skew line reaches x 2.05 at y 2.55 + <c>offset</c>: on the corner of the two snapped lines, to within the
    /// offset. A positive offset makes the snapped east edge run backwards by that amount.
    /// </para>
    /// </summary>
    public class SnapToJunctionsCornerBacktrackTests
    {
        private const double Snap = 0.3;

        private static Panel Make(string sourceName, PanelType panelType, Face3D face3D)
        {
            Panel panel = Analytical.Create.Panel(null, panelType, face3D);
            panel.SetValue(PanelSourceParameter.SourceName, sourceName);
            return panel;
        }

        private static Panel Wall(string sourceName, params Point3D[] point3Ds)
        {
            return Make(sourceName, PanelType.Wall, new Face3D(new Polygon3D(point3Ds.ToList())));
        }

        private static List<Point3D> Rotate(List<Point3D> point3Ds, int start)
        {
            return point3Ds.Skip(start).Concat(point3Ds.Take(start)).ToList();
        }

        /// <summary>The floor's outer outline before snapping, clockwise seen from above (+z).</summary>
        private static List<Point3D> FloorOutline(double offset)
        {
            // The skew line through (2.0, 2.04) and (1.8 + shift, 0) reaches x 2.05 at y 2.55 + 2.55 shift (to first order).
            double shift = offset / 2.55;
            return new List<Point3D>
            {
                new Point3D(2.0, 2.04, 0), new Point3D(1.8 + shift, 0, 0), new Point3D(0, 0, 0), new Point3D(0, 3, 0),
                new Point3D(1.6, 3, 0), new Point3D(1.6, 2.5, 0), new Point3D(2.0, 2.5, 0),
            };
        }

        private static readonly List<Point3D> Hole = new List<Point3D> { new Point3D(0.5, 1.0, 0), new Point3D(1.0, 1.0, 0), new Point3D(1.0, 1.5, 0), new Point3D(0.5, 1.5, 0) };

        /// <summary>The floor (outline starting at vertex <paramref name="start"/>, reversed if asked) and its three walls.</summary>
        private static List<Panel> Scene(double offset, int start, bool reversed)
        {
            List<Point3D> outline = Rotate(FloorOutline(offset), start);
            List<Point3D> hole = new List<Point3D>(Hole);
            if (reversed)
            {
                outline.Reverse();
                hole.Reverse();
            }

            Face3D face3D = Face3D.Create(new List<IClosedPlanar3D> { new Polygon3D(outline), new Polygon3D(hole) });
            return new List<Panel>
            {
                Make("S", PanelType.Floor, face3D),
                Wall("E", new Point3D(2.05, 1.9, 0), new Point3D(2.05, 2.55, 0), new Point3D(2.05, 2.55, 3), new Point3D(2.05, 1.9, 3)),
                Wall("N", new Point3D(1.5, 2.55, 0), new Point3D(2.05, 2.55, 0), new Point3D(2.05, 2.55, 3), new Point3D(1.5, 2.55, 3)),
                Wall("W", new Point3D(0, -0.05, 0), new Point3D(2.0, -0.05, 0), new Point3D(2.0, -0.05, 3), new Point3D(0, -0.05, 3)),
            };
        }

        /// <summary>Every start vertex of the outline, in both windings (which flips the floor's plane and frame).</summary>
        private static IEnumerable<(int Start, bool Reversed)> Variants()
        {
            for (int start = 0; start < 7; start++)
            {
                yield return (start, false);
                yield return (start, true);
            }
        }

        private static string Label((int Start, bool Reversed) variant)
        {
            return $"start {variant.Start}{(variant.Reversed ? " reversed" : string.Empty)}";
        }

        /// <summary>The snapped outline: the skew line meets the south junction at y -0.05 and the corner at (2.05, 2.55).</summary>
        private static List<Point3D> ExpectedOutline()
        {
            double xSouth = 1.8 - 0.05 * 0.2 / 2.04;
            return new List<Point3D>
            {
                new Point3D(2.05, 2.55, 0), new Point3D(xSouth, -0.05, 0), new Point3D(0, -0.05, 0), new Point3D(0, 3, 0),
                new Point3D(1.6, 3, 0), new Point3D(1.6, 2.55, 0),
            };
        }

        private static double ExpectedArea()
        {
            List<Point3D> points = ExpectedOutline();
            double area = 0;
            for (int k = 0; k < points.Count; k++)
            {
                Point3D a = points[k], b = points[(k + 1) % points.Count];
                area += a.X * b.Y - b.X * a.Y;
            }

            return System.Math.Abs(area / 2) - 0.25;
        }

        private static Panel SnappedFloor(List<Panel> scene, Core.Diagnostics diagnostics)
        {
            return scene.SnapToJunctions(diagnostics, Snap).Find(x => x.Guid == scene[0].Guid);
        }

        /// <summary>
        /// Why the snapped floor is not one valid floor on the expected footprint (same Guid, the expected area, every
        /// expected corner on the walls' mid-planes, <paramref name="vertexCount"/> outline vertices, the hole kept, no
        /// collapse reported), or null when it is.
        /// </summary>
        private static string Kept(List<Panel> scene, int vertexCount)
        {
            Core.Diagnostics diagnostics = new Core.Diagnostics();
            Panel floor = SnappedFloor(scene, diagnostics);
            if (floor == null)
            {
                return "dropped";
            }

            if (!floor.GetFace3D().IsValid())
            {
                return "invalid face";
            }

            if (System.Math.Abs(floor.GetArea() - ExpectedArea()) >= 1e-5)
            {
                return $"area {floor.GetArea()} instead of {ExpectedArea()}";
            }

            List<Point3D> outline = ((ISegmentable3D)floor.GetFace3D().GetExternalEdge3D()).GetPoints();
            if (outline.Count != vertexCount)
            {
                return $"{outline.Count} outline vertices instead of {vertexCount}";
            }

            Point3D missing = ExpectedOutline().Find(expected => !outline.Any(x => x.Distance(expected) < 1e-5));
            if (missing != null)
            {
                return $"no outline vertex at {missing}";
            }

            List<IClosedPlanar3D> holes = floor.GetFace3D().GetInternalEdge3Ds();
            if (holes == null || holes.Count != 1 || System.Math.Abs(holes[0].GetArea() - 0.25) >= 1e-9)
            {
                return "hole not kept";
            }

            return diagnostics.Any(x => x.Code == BySolidsDiagnosticCode.SnapCollapsed) ? "collapse reported" : null;
        }

        /// <summary>Asserts <see cref="Kept"/> for every start and winding, listing each one that fails.</summary>
        private static void AssertKept(double offset, int vertexCount)
        {
            List<string> failures = new List<string>();
            foreach ((int Start, bool Reversed) variant in Variants())
            {
                string failure = Kept(Scene(offset, variant.Start, variant.Reversed), vertexCount);
                if (failure != null)
                {
                    failures.Add($"{Label(variant)}: {failure}");
                }
            }

            Assert.True(failures.Count == 0, $"offset {offset}: " + string.Join("; ", failures));
        }

        /// <summary>Asserts the floor is dropped, with a collapse Warning, for every start and winding of <paramref name="scene"/>.</summary>
        private static void AssertDropped(IEnumerable<(string Label, List<Panel> Scene)> scenes)
        {
            List<string> kept = new List<string>();
            foreach ((string label, List<Panel> scene) in scenes)
            {
                Core.Diagnostics diagnostics = new Core.Diagnostics();
                if (SnappedFloor(scene, diagnostics) != null || !diagnostics.Any(x => x.Code == BySolidsDiagnosticCode.SnapCollapsed))
                {
                    kept.Add(label);
                }
            }

            Assert.True(kept.Count == 0, "kept: " + string.Join("; ", kept));
        }

        [Theory]
        [InlineData(0.229e-6)] // Softhouse reverse order: the corner step runs 0.229 µm backwards
        [InlineData(0.9e-6)]
        [InlineData(0.05e-6)]
        [InlineData(0.0)]
        [InlineData(-0.5e-6)] // a forward step shorter than the tolerance is one point too
        public void SnapToJunctions_CornerStepWithinTolerance_KeepsFloorForEveryStartAndWinding(double offset)
        {
            AssertKept(offset, 6);
        }

        [Fact]
        public void SnapToJunctions_ShortForwardEdgeBeyondTolerance_IsKept()
        {
            // Softhouse stored order: the corner step runs 3.737 µm forwards, longer than the tolerance. It is a real edge.
            AssertKept(-3.737e-6, 7);
        }

        [Fact]
        public void SnapToJunctions_SkewLineCrossingTheStepByMillimetres_IsNotRepairedAndIsDecidedTheSameForEveryStartAndWinding()
        {
            // The skew line passes 10 mm above the corner: the snapped outline crosses itself. Not a rounding step, so it is
            // not repaired (the 10 mm step stays). Whether it is kept is decided by its signed area, the same for every start
            // vertex and winding. A crossing alone does not drop a panel (unchanged). The 10 mm backtrack is shorter than the
            // 50 mm step that would replace its corner, so the near-parallel step (SnapToJunctionsNearParallelTests) leaves it.
            List<string> outcomes = new List<string>();
            foreach ((int Start, bool Reversed) variant in Variants())
            {
                Panel floor = SnappedFloor(Scene(0.01, variant.Start, variant.Reversed), new Core.Diagnostics());
                string outcome = floor == null ? "dropped" : $"kept with {((ISegmentable3D)floor.GetFace3D().GetExternalEdge3D()).GetPoints().Count} vertices";
                outcomes.Add($"{Label(variant)}: {outcome}");
            }

            Assert.True(outcomes.Select(x => x.Substring(x.IndexOf(':'))).Distinct().Count() == 1, string.Join("; ", outcomes));
            Assert.EndsWith(": kept with 7 vertices", outcomes[0]);
        }

        [Fact]
        public void SnapToJunctions_StripTrimmedToZeroWidth_IsDroppedForEveryStartAndWinding()
        {
            // A 0.1 m strip whose two long edges both trim back onto the wall mid-plane at x 0.05.
            List<Point3D> strip = new List<Point3D> { new Point3D(0, 0, 0), new Point3D(0.1, 0, 0), new Point3D(0.1, 2, 0), new Point3D(0, 2, 0) };
            List<(string, List<Panel>)> scenes = new List<(string, List<Panel>)>();
            for (int start = 0; start < 4; start++)
            {
                foreach (bool reversed in new[] { false, true })
                {
                    List<Point3D> outline = Rotate(strip, start);
                    if (reversed)
                    {
                        outline.Reverse();
                    }

                    scenes.Add((Label((start, reversed)), new List<Panel>
                    {
                        Make("S", PanelType.Floor, new Face3D(new Polygon3D(outline))),
                        Wall("C", new Point3D(0.05, 0, 0), new Point3D(0.05, 2, 0), new Point3D(0.05, 2, 3), new Point3D(0.05, 0, 3)),
                    }));
                }
            }

            AssertDropped(scenes);
        }
    }
}
