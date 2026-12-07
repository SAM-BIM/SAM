// SPDX-License-Identifier: LGPL-3.0-or-later
// Copyright (c) 2020–2026 Michal Dengusiak & Jakub Ziolkowski and contributors

using SAM.Analytical;
using SAM.Geometry.Spatial;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace SAM.Tests
{
    /// <summary>
    /// <see cref="Query.SnapToJunctions(IEnumerable{Panel}, Core.Diagnostics, double, double)"/> where a moved edge meets a
    /// nearly parallel neighbour that does not move (Softhouse floor #87).
    /// <para>
    /// The floor's west boundary is two nearly collinear segments: S-M (slope 0.0065) and M-N (slope 0.047), 2.34 degrees
    /// apart. One wall, parallel to M-N and <c>move</c> west of it, covers only the northern part of M-N (y 3.8 to 5), so
    /// only M-N snaps. Its moved line meets line S-M move / sin(2.34 degrees) along S-M: 4.9 m for a 0.2 m move, past the
    /// far end of the 2.5 m edge M-N, which would then run backwards and cross the north edge. 1.2 m for a 0.05 m move,
    /// which stays on the edge and is an ordinary corner.
    /// </para>
    /// </summary>
    public class SnapToJunctionsNearParallelTests
    {
        private const double Snap = 0.3;

        private static readonly Point3D S = new Point3D(-0.01625, 0, 0);
        private static readonly Point3D M = new Point3D(0, 2.5, 0);
        private static readonly Point3D N = new Point3D(0.1175, 5, 0);

        private static Panel Make(string sourceName, PanelType panelType, Face3D face3D)
        {
            Panel panel = Analytical.Create.Panel(null, panelType, face3D);
            panel.SetValue(PanelSourceParameter.SourceName, sourceName);
            return panel;
        }

        /// <summary>The floor's outline before snapping, counter-clockwise seen from above (+z).</summary>
        private static List<Point3D> FloorOutline()
        {
            return new List<Point3D> { S, new Point3D(3, 0, 0), new Point3D(3, 5, 0), N, M };
        }

        private static Vector3D Along()
        {
            return new Vector3D(M, N).Unit;
        }

        /// <summary>Unit vector perpendicular to M-N, pointing west (out of the floor).</summary>
        private static Vector3D West()
        {
            Vector3D along = Along();
            return new Vector3D(-along.Y, along.X, 0);
        }

        /// <summary>The point of the wall's mid-plane line (M-N moved <paramref name="move"/> west) at <paramref name="y"/>.</summary>
        private static Point3D OnWall(double move, double y)
        {
            Vector3D along = Along(), west = West();
            double s = (y - M.Y - west.Y * move) / along.Y;
            return new Point3D(M.X + west.X * move + along.X * s, M.Y + west.Y * move + along.Y * s, 0);
        }

        /// <summary>The floor (outline starting at vertex <paramref name="start"/>, reversed if asked) and the wall.</summary>
        private static List<Panel> Scene(double move, int start, bool reversed)
        {
            List<Point3D> outline = FloorOutline();
            outline = outline.Skip(start).Concat(outline.Take(start)).ToList();
            if (reversed)
            {
                outline.Reverse();
            }

            Point3D a = OnWall(move, 3.8), b = OnWall(move, 5.0);
            return new List<Panel>
            {
                Make("S", PanelType.Floor, new Face3D(new Polygon3D(outline))),
                Make("K", PanelType.Wall, new Face3D(new Polygon3D(new List<Point3D> { a, b, new Point3D(b.X, b.Y, 3), new Point3D(a.X, a.Y, 3) }))),
            };
        }

        private static double Area(List<Point3D> points)
        {
            double area = 0;
            for (int k = 0; k < points.Count; k++)
            {
                Point3D a = points[k], b = points[(k + 1) % points.Count];
                area += a.X * b.Y - b.X * a.Y;
            }

            return System.Math.Abs(area / 2);
        }

        /// <summary>Signed distance of <paramref name="p"/> from the line s-t, in the xy plane.</summary>
        private static double Side(Point3D s, Point3D t, Point3D p)
        {
            return ((t.X - s.X) * (p.Y - s.Y) - (t.Y - s.Y) * (p.X - s.X)) / s.Distance(t);
        }

        /// <summary>The first pair of non-neighbouring edges of the closed outline that cross, or null.</summary>
        private static string Crossing(List<Point3D> points)
        {
            int count = points.Count;
            for (int i = 0; i < count; i++)
            {
                for (int j = i + 2; j < count; j++)
                {
                    if (i == 0 && j == count - 1)
                    {
                        continue;
                    }

                    Point3D a = points[i], b = points[(i + 1) % count], d = points[j], e = points[(j + 1) % count];
                    if (Side(a, b, d) * Side(a, b, e) < 0 && Side(d, e, a) * Side(d, e, b) < 0)
                    {
                        return $"edges {i} and {j} cross";
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// For every start vertex and winding, why the snapped floor is not one valid floor with exactly the outline
        /// <paramref name="expected"/> (every vertex within 1e-6, its area, no crossing, no collapse reported); asserts there
        /// is no such reason.
        /// </summary>
        private static void AssertOutline(double move, List<Point3D> expected)
        {
            List<string> failures = new List<string>();
            for (int start = 0; start < 5; start++)
            {
                foreach (bool reversed in new[] { false, true })
                {
                    List<Panel> scene = Scene(move, start, reversed);
                    Core.Diagnostics diagnostics = new Core.Diagnostics();
                    Panel floor = scene.SnapToJunctions(diagnostics, Snap).Find(x => x.Guid == scene[0].Guid);
                    string label = $"start {start}{(reversed ? " reversed" : string.Empty)}";
                    if (floor == null || !floor.GetFace3D().IsValid())
                    {
                        failures.Add($"{label}: dropped or invalid");
                        continue;
                    }

                    List<Point3D> outline = ((ISegmentable3D)floor.GetFace3D().GetExternalEdge3D()).GetPoints();
                    Point3D missing = expected.Find(x => !outline.Any(y => y.Distance(x) < 1e-6));
                    string failure = outline.Count != expected.Count ? $"{outline.Count} vertices instead of {expected.Count}"
                        : missing != null ? $"no vertex at {missing}"
                        : System.Math.Abs(floor.GetArea() - Area(expected)) >= 1e-6 ? $"area {floor.GetArea()} instead of {Area(expected)}"
                        : Crossing(outline)
                        ?? (diagnostics.Any(x => x.Code == BySolidsDiagnosticCode.SnapCollapsed) ? "collapse reported" : null);
                    if (failure != null)
                    {
                        failures.Add($"{label}: {failure}");
                    }
                }
            }

            Assert.True(failures.Count == 0, $"move {move}: " + string.Join("; ", failures));
        }

        [Fact]
        public void SnapToJunctions_NearParallelNeighbourOvershoot_StepsAtTheVertexForEveryStartAndWinding()
        {
            // M-N moves 0.2 m onto the wall. Its corner with the unmoved line S-M would run 4.9 m, past N, and the snapped
            // edge would run 2.4 m backwards across the north edge. Instead the moved line ends at M's projection and steps
            // back to M: a 0.2 m step perpendicular to M-N, and the outline stays within the floor's own extent.
            Point3D stepped = new Point3D(M.X + West().X * 0.2, M.Y + West().Y * 0.2, 0);
            AssertOutline(0.2, new List<Point3D> { S, new Point3D(3, 0, 0), new Point3D(3, 5, 0), OnWall(0.2, 5), stepped, M });
        }

        [Fact]
        public void SnapToJunctions_NearParallelCornerStayingOnItsEdge_IsUnchanged()
        {
            // M-N moves 0.05 m: its corner with line S-M runs 1.2 m along S-M but stays on the moved edge, so it is an
            // ordinary corner (a thin wedge), not repaired.
            Vector3D along = Along(), west = West();
            Point3D p = new Point3D(M.X + west.X * 0.05, M.Y + west.Y * 0.05, 0);
            Vector3D d = new Vector3D(S, M).Unit;
            double cross = d.X * along.Y - d.Y * along.X;
            double s = ((p.X - S.X) * along.Y - (p.Y - S.Y) * along.X) / cross;
            Point3D corner = new Point3D(S.X + d.X * s, S.Y + d.Y * s, 0);
            AssertOutline(0.05, new List<Point3D> { S, new Point3D(3, 0, 0), new Point3D(3, 5, 0), OnWall(0.05, 5), corner });
        }
    }
}
