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
    /// <see cref="Query.SnapToJunctions(IEnumerable{Panel}, Core.Diagnostics, double, double)"/> where a snapped corner runs
    /// past the far end of a moved edge (SAM PR 234, second review). Each case is one floor at z 0 with walls standing on
    /// its edges. Every case is checked for every start vertex, both windings, and three placements: as given, rotated and
    /// moved, and mirrored then rotated. The snapped floor must have exactly the expected outline (the same vertex
    /// sequence, each vertex within 1e-6 m), its holes unchanged, no two non-neighbouring edges closer than the distance
    /// tolerance (no crossing or touching), no edge shorter than the tolerance, a valid face and no collapse reported.
    /// </summary>
    public class SnapToJunctionsRunawayCornerTests
    {
        private const double Snap = 0.3;
        private const double Close = 1e-6;

        private sealed class Case
        {
            public List<Point3D> Outline;
            public List<Point3D> Hole;
            public List<Point3D[]> Walls = new List<Point3D[]>();
            public List<Point3D> Expected;
        }

        private static readonly System.Func<Point3D, Point3D>[] Placements =
        {
            p => p,
            p => Rotate(p, 37, 3.7, -1.2),
            p => Rotate(new Point3D(-p.X, p.Y, p.Z), 120, -2.5, 4.1),
        };

        private static Point3D Rotate(Point3D p, double degrees, double dx, double dy)
        {
            double a = degrees * System.Math.PI / 180, c = System.Math.Cos(a), s = System.Math.Sin(a);
            return new Point3D(p.X * c - p.Y * s + dx, p.X * s + p.Y * c + dy, p.Z);
        }

        private static Point3D P(double x, double y)
        {
            return new Point3D(x, y, 0);
        }

        private static Point3D Moved(Point3D p, Vector3D v, double t)
        {
            return new Point3D(p.X + v.X * t, p.Y + v.Y * t, 0);
        }

        /// <summary>Unit outward normal (to the right of a counter-clockwise outline) of the edge from a to b.</summary>
        private static Vector3D Outward(Point3D a, Point3D b)
        {
            Vector3D d = new Vector3D(a, b).Unit;
            return new Vector3D(d.Y, -d.X, 0);
        }

        /// <summary>The foot of p on the line through a along the edge a-b.</summary>
        private static Point3D Foot(Point3D p, Point3D a, Point3D b)
        {
            Vector3D d = new Vector3D(a, b).Unit;
            double t = (p.X - a.X) * d.X + (p.Y - a.Y) * d.Y;
            return Moved(a, d, t);
        }

        /// <summary>Where the line through a1-b1 meets the line through a2-b2.</summary>
        private static Point3D Meet(Point3D a1, Point3D b1, Point3D a2, Point3D b2)
        {
            Vector3D d1 = new Vector3D(a1, b1), d2 = new Vector3D(a2, b2);
            double cross = d1.X * d2.Y - d1.Y * d2.X;
            double t = ((a2.X - a1.X) * d2.Y - (a2.Y - a1.Y) * d2.X) / cross;
            return Moved(a1, d1, t);
        }

        /// <summary>A wall on the line a-b moved <paramref name="move"/> along the edge's outward normal, from y0 to y1 of its run.</summary>
        private static Point3D[] Wall(Point3D a, Point3D b, double move, double from = 0, double to = 1)
        {
            Vector3D o = Outward(a, b);
            Point3D s = new Point3D(a.X + (b.X - a.X) * from, a.Y + (b.Y - a.Y) * from, 0), t = new Point3D(a.X + (b.X - a.X) * to, a.Y + (b.Y - a.Y) * to, 0);
            return new[] { Moved(s, o, move), Moved(t, o, move) };
        }

        // ---- the cases -------------------------------------------------------------------------------------------

        /// <summary>
        /// Reviewer probe A (double runaway). Edge (10,0)-(20,0.1) moves 0.15 m out onto a wall; both neighbours are 0.57
        /// degrees off it and do not move. Both its corners run far past the edge's ends (15 m), so both become steps and the
        /// moved edge stays within its own extent.
        /// </summary>
        private static Case DoubleRunaway()
        {
            Point3D a = P(10, 0), b = P(20, 0.1);
            Vector3D o = Outward(a, b);
            return new Case
            {
                Outline = new List<Point3D> { P(0, 0), a, b, P(25, 0.1), P(25, 5), P(0, 5) },
                Walls = { Wall(a, b, 0.15) },
                Expected = new List<Point3D> { P(0, 0), a, Moved(a, o, 0.15), Moved(b, o, 0.15), b, P(25, 0.1), P(25, 5), P(0, 5) },
            };
        }

        private static readonly Point3D S = P(-0.01625, 0), M = P(0, 2.5), N = P(0.1175, 5);

        /// <summary>
        /// Reviewer probe B (inward trim). The Softhouse #87 miniature with the wall 0.2 m inside M-N: the moved M-N meets
        /// line S-M 4.9 m south of M, past S. The corner becomes a step at M.
        /// </summary>
        private static Case InwardTrim()
        {
            Vector3D o = Outward(N, M);
            Point3D[] wall = Wall(N, M, -0.2, 0, 0.48);
            return new Case
            {
                Outline = new List<Point3D> { S, P(3, 0), P(3, 5), N, M },
                Walls = { wall },
                Expected = new List<Point3D> { S, P(3, 0), P(3, 5), Meet(wall[0], wall[1], P(3, 5), N), Moved(M, o, -0.2), M },
            };
        }

        /// <summary>
        /// The inward trim with a 0.2 x 0.4 m hole 0.1 m from the step. The hole is kept as it is and stays clear of the
        /// outline.
        /// </summary>
        private static Case HoleBesideStep()
        {
            Case result = InwardTrim();
            result.Hole = new List<Point3D> { P(0.3, 2.3), P(0.5, 2.3), P(0.5, 2.7), P(0.3, 2.7) };
            return result;
        }

        /// <summary>
        /// Both lines at the runaway corner move: M-N 0.2 m and S-M 0.05 m out onto walls. They meet 3.7 m north of M, past
        /// N. The step joins M's feet on the two moved lines; neither is M itself.
        /// </summary>
        private static Case BothLinesMoved()
        {
            Point3D[] wallMN = Wall(N, M, 0.2, 0, 0.48), wallSM = Wall(M, S, 0.05);
            return new Case
            {
                Outline = new List<Point3D> { S, P(3, 0), P(3, 5), N, M },
                Walls = { wallMN, wallSM },
                Expected = new List<Point3D>
                {
                    Meet(wallSM[0], wallSM[1], S, P(3, 0)), P(3, 0), P(3, 5), Meet(wallMN[0], wallMN[1], P(3, 5), N),
                    Foot(M, wallMN[0], wallMN[1]), Foot(M, wallSM[0], wallSM[1]),
                },
            };
        }

        /// <summary>
        /// Reviewer probe C (exact tie). An L-shaped floor with a 45 degree chamfer at its re-entrant corner; both arms move
        /// 0.25 m into the courtyard. The chamfer's two corners run past each other by the same distance. Stepping either
        /// or both corners leaves the two moved arms crossing at (2.25, 2.25), so the chamfer is taken up and the arms meet
        /// there, as at an ordinary corner.
        /// </summary>
        private static Case SymmetricChamfer()
        {
            return Chamfer(2.05);
        }

        /// <summary>Probe C with an asymmetric chamfer (no tie): the same outline as the symmetric one.</summary>
        private static Case AsymmetricChamfer()
        {
            return Chamfer(2.06);
        }

        private static Case Chamfer(double x)
        {
            return new Case
            {
                Outline = new List<Point3D> { P(0, 0), P(4, 0), P(4, 2), P(x, 2), P(2, 2.05), P(2, 4), P(0, 4) },
                Walls = { new[] { P(2, 2.25), P(4, 2.25) }, new[] { P(2.25, 2), P(2.25, 4) } },
                Expected = new List<Point3D> { P(0, 0), P(4, 0), P(4, 2.25), P(2.25, 2.25), P(2.25, 4), P(0, 4) },
            };
        }

        // ---- the check -------------------------------------------------------------------------------------------

        private static Panel Make(string sourceName, PanelType panelType, Face3D face3D)
        {
            Panel panel = Analytical.Create.Panel(null, panelType, face3D);
            panel.SetValue(PanelSourceParameter.SourceName, sourceName);
            return panel;
        }

        private static List<Panel> Scene(Case @case, System.Func<Point3D, Point3D> place, int start, bool reversed)
        {
            List<Point3D> outline = @case.Outline.Select(place).ToList();
            outline = outline.Skip(start).Concat(outline.Take(start)).ToList();
            if (reversed)
            {
                outline.Reverse();
            }

            List<IClosedPlanar3D> edges = new List<IClosedPlanar3D> { new Polygon3D(outline) };
            if (@case.Hole != null)
            {
                edges.Add(new Polygon3D(@case.Hole.Select(place).ToList()));
            }

            List<Panel> result = new List<Panel> { Make("F", PanelType.Floor, Face3D.Create(edges)) };
            int index = 0;
            foreach (Point3D[] wall in @case.Walls)
            {
                Point3D a = place(wall[0]), b = place(wall[1]);
                result.Add(Make("W" + index++, PanelType.Wall, new Face3D(new Polygon3D(new List<Point3D> { a, b, new Point3D(b.X, b.Y, 3), new Point3D(a.X, a.Y, 3) }))));
            }

            return result;
        }

        /// <summary>Whether <paramref name="actual"/> is <paramref name="expected"/> as a closed sequence, in either direction.</summary>
        private static bool SameLoop(List<Point3D> actual, List<Point3D> expected)
        {
            int count = expected.Count;
            if (actual.Count != count)
            {
                return false;
            }

            foreach (int direction in new[] { 1, -1 })
            {
                for (int offset = 0; offset < count; offset++)
                {
                    bool same = true;
                    for (int k = 0; k < count && same; k++)
                    {
                        same = actual[((offset + direction * k) % count + count) % count].Distance(expected[k]) < Close;
                    }

                    if (same)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static double SegmentDistance(Point3D a, Point3D b, Point3D c, Point3D d)
        {
            double Cross(Point3D o, Point3D p, Point3D q) => (p.X - o.X) * (q.Y - o.Y) - (p.Y - o.Y) * (q.X - o.X);
            if (Cross(a, b, c) * Cross(a, b, d) < 0 && Cross(c, d, a) * Cross(c, d, b) < 0)
            {
                return 0; // a proper crossing
            }

            return new[] { new Segment3D(a, b).Distance(c), new Segment3D(a, b).Distance(d), new Segment3D(c, d).Distance(a), new Segment3D(c, d).Distance(b) }.Min();
        }

        /// <summary>Whether p lies inside the closed outline, in plan (ray casting).</summary>
        private static bool InsideInPlan(List<Point3D> outline, Point3D p)
        {
            bool inside = false;
            for (int i = 0, j = outline.Count - 1; i < outline.Count; j = i++)
            {
                Point3D a = outline[i], b = outline[j];
                if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X)
                {
                    inside = !inside;
                }
            }

            return inside;
        }

        /// <summary>Why the loops (outline first, then holes) are not simple and disjoint, or null.</summary>
        private static string Simplicity(List<List<Point3D>> loops, double tolerance)
        {
            List<(int loop, int index, Point3D a, Point3D b)> edges = new List<(int, int, Point3D, Point3D)>();
            for (int l = 0; l < loops.Count; l++)
            {
                for (int k = 0; k < loops[l].Count; k++)
                {
                    Point3D a = loops[l][k], b = loops[l][(k + 1) % loops[l].Count];
                    if (a.Distance(b) <= tolerance)
                    {
                        return $"loop {l} edge {k} is degenerate ({a.Distance(b)})";
                    }

                    edges.Add((l, k, a, b));
                }
            }

            for (int i = 0; i < edges.Count; i++)
            {
                for (int j = i + 1; j < edges.Count; j++)
                {
                    var x = edges[i];
                    var y = edges[j];
                    if (x.loop == y.loop)
                    {
                        int count = loops[x.loop].Count;
                        if (y.index == x.index + 1 || (x.index == 0 && y.index == count - 1))
                        {
                            continue; // neighbours share a vertex
                        }
                    }

                    double distance = SegmentDistance(x.a, x.b, y.a, y.b);
                    if (distance <= tolerance)
                    {
                        return $"loop {x.loop} edge {x.index} and loop {y.loop} edge {y.index} meet ({distance})";
                    }
                }
            }

            return null;
        }

        private static string Check(Case @case, System.Func<Point3D, Point3D> place, int start, bool reversed)
        {
            List<Panel> scene = Scene(@case, place, start, reversed);
            Core.Diagnostics diagnostics = new Core.Diagnostics();
            Panel floor = scene.SnapToJunctions(diagnostics, Snap).Find(x => x.Guid == scene[0].Guid);
            if (floor == null)
            {
                return "dropped";
            }

            Face3D face3D = floor.GetFace3D();
            if (!face3D.IsValid())
            {
                return "invalid face";
            }

            if (diagnostics.Any(x => x.Code == BySolidsDiagnosticCode.SnapCollapsed))
            {
                return "collapse reported";
            }

            List<Point3D> outline = ((ISegmentable3D)face3D.GetExternalEdge3D()).GetPoints();
            List<Point3D> expected = @case.Expected.Select(place).ToList();
            if (!SameLoop(outline, expected))
            {
                return "outline " + string.Join(" ", outline.Select(p => $"({p.X:0.000000},{p.Y:0.000000})"));
            }

            List<List<Point3D>> loops = new List<List<Point3D>> { outline };
            List<IClosedPlanar3D> holes = face3D.GetInternalEdge3Ds() ?? new List<IClosedPlanar3D>();
            if (holes.Count != (@case.Hole == null ? 0 : 1))
            {
                return $"{holes.Count} holes";
            }

            if (@case.Hole != null)
            {
                List<Point3D> hole = ((ISegmentable3D)holes[0]).GetPoints();
                if (!SameLoop(hole, @case.Hole.Select(place).ToList()))
                {
                    return "hole changed";
                }

                if (!InsideInPlan(outline, hole[0]))
                {
                    return "hole outside the outline";
                }

                loops.Add(hole);
            }

            return Simplicity(loops, Core.Tolerance.Distance);
        }

        private static void AssertCase(Case @case)
        {
            List<string> failures = new List<string>();
            for (int p = 0; p < Placements.Length; p++)
            {
                for (int start = 0; start < @case.Outline.Count; start++)
                {
                    foreach (bool reversed in new[] { false, true })
                    {
                        string failure = Check(@case, Placements[p], start, reversed);
                        if (failure != null)
                        {
                            failures.Add($"placement {p} start {start}{(reversed ? " reversed" : string.Empty)}: {failure}");
                        }
                    }
                }
            }

            Assert.True(failures.Count == 0, $"{failures.Count} of {Placements.Length * @case.Outline.Count * 2} variants fail:\n" + string.Join("\n", failures));
        }

        [Fact]
        public void SnapToJunctions_DoubleRunaway_StepsBothCorners()
        {
            AssertCase(DoubleRunaway());
        }

        [Fact]
        public void SnapToJunctions_InwardTrimPastTheFarVertex_StepsAtTheVertex()
        {
            AssertCase(InwardTrim());
        }

        [Fact]
        public void SnapToJunctions_HoleBesideTheStep_IsKeptAndClearOfTheOutline()
        {
            AssertCase(HoleBesideStep());
        }

        [Fact]
        public void SnapToJunctions_BothLinesMovedAtTheRunawayCorner_StepsBetweenTheFeet()
        {
            AssertCase(BothLinesMoved());
        }

        [Fact]
        public void SnapToJunctions_SymmetricChamferTie_ArmsMeetForEveryStartAndWinding()
        {
            AssertCase(SymmetricChamfer());
        }

        [Fact]
        public void SnapToJunctions_AsymmetricChamfer_ArmsMeetAsForTheTie()
        {
            AssertCase(AsymmetricChamfer());
        }
    }
}
