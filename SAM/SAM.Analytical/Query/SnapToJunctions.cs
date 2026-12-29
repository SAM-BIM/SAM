// SPDX-License-Identifier: LGPL-3.0-or-later
// Copyright (c) 2020–2026 Michal Dengusiak & Jakub Ziolkowski and contributors

using SAM.Core;
using SAM.Geometry.Planar;
using SAM.Geometry.Spatial;
using System.Collections.Generic;
using System.Linq;

namespace SAM.Analytical
{
    public static partial class Query
    {
        /// <summary>
        /// Moves the outer edges of mid-surface panels onto the mid-planes of the panels they meet, so walls,
        /// slabs and roofs that end at a neighbour's face (half a thickness short of its mid-plane) meet on shared
        /// mid-planes. Typical input is the output of <see cref="Create.PanelsBySolid"/>.
        /// <para>
        /// Each outer edge is moved within its own plane, along its outward in-plane normal. A target is another
        /// panel's plane that runs parallel to the edge, lies within <paramref name="snapDistance"/> of it, and
        /// has a point of the moved edge (its middle, ends or quarter points) within <paramref name="snapDistance"/> of
        /// the target's actual face. That last check confirms a real local junction, not just an infinite plane, also
        /// where the target's face covers only part of the edge (a slab with a void reaching the facade).
        /// </para>
        /// <para>
        /// The farthest target ahead (an extension) wins. A wall that passes a ceiling at a T-junction carries on
        /// to the roof above it, which is what closes an attic. When nothing lies ahead, the nearest target behind
        /// wins (a trim back to the neighbour's mid-plane, e.g. a wall running past a corner).
        /// A snapped corner can run past the far end of a moved edge (typically where the edge meets a nearly parallel
        /// neighbour that moves less, but the rule has no angle condition). Where that edge would then run backwards by more
        /// than the step that replaces the corner, the corner becomes a step between its vertex's feet on the two moved
        /// lines. Where the moved edges on either side of such an edge cross each other, the edge is taken up and they meet.
        /// </para>
        /// <para>
        /// A panel whose edges snap together (it lies within the thickness of the elements it meets) is dropped, and a
        /// dropped panel is not a junction for any other panel. The dropped set is found by repeated passes: every panel
        /// is snapped against the panels not dropped so far, and the dropped set becomes the panels that close up. This
        /// stops when the set no longer changes, so a panel that closed up only on a dropped panel is kept. If the set does
        /// not settle (a set repeats, or the pass limit is reached), snapping is not applied and the panels are returned
        /// unsnapped with an Error. The result does not depend on the input order.
        /// </para>
        /// <para>
        /// Holes are left untouched. Air panels are neither moved nor used as targets. Final junction resolution
        /// remains the 3D solver's job (SAMOCCT.Solve3D).
        /// </para>
        /// </summary>
        /// <param name="panels">Mid-surface panels, in metres.</param>
        /// <param name="diagnostics">How many edges were extended or trimmed.</param>
        /// <param name="snapDistance">Maximum edge move [m]; zero returns copies of the input.</param>
        /// <param name="tolerance_Distance">Distance tolerance [m].</param>
        /// <returns>New panels (same Guids, constructions and parameters) with snapped outer edges, without the collapsed ones.</returns>
        public static List<Panel> SnapToJunctions(this IEnumerable<Panel> panels, out List<string> diagnostics, double snapDistance = 0.3, double tolerance_Distance = Tolerance.Distance)
        {
            Core.Diagnostics diagnostics_Structured = new Core.Diagnostics(DiagnosticDetail.Detailed);
            List<Panel> result = SnapToJunctions(panels, diagnostics_Structured, snapDistance, tolerance_Distance);
            diagnostics = diagnostics_Structured.Format();
            return result;
        }

        /// <summary>
        /// <see cref="SnapToJunctions(IEnumerable{Panel}, out List{string}, double, double)"/> with structured diagnostics:
        /// one Summary Info record (<see cref="BySolidsDiagnosticCode.SnapChecked"/>, Value = snap distance [m]; its edge
        /// counts are those of the final pass, zero when snapping is not applied), and a Warning
        /// (<see cref="BySolidsDiagnosticCode.SnapCollapsed"/>) for each panel snapping trimmed to nothing, which is dropped.
        /// If the dropped set does not settle (a set repeats, or the pass limit is reached), no pass is a valid result:
        /// snapping is not applied, the panels are returned unsnapped (as with a zero snap distance) and an Error
        /// (<see cref="BySolidsDiagnosticCode.SnapNotSettled"/>) names the unsettled panels.
        /// The panels do not depend on the detail level.
        /// </summary>
        /// <param name="panels">Mid-surface panels, in metres.</param>
        /// <param name="diagnostics">Collection the record is appended to. Null collects nothing.</param>
        /// <param name="snapDistance">Maximum edge move [m]; zero returns copies of the input.</param>
        /// <param name="tolerance_Distance">Distance tolerance [m].</param>
        /// <returns>New panels (same Guids, constructions and parameters) with snapped outer edges.</returns>
        public static List<Panel> SnapToJunctions(this IEnumerable<Panel> panels, Core.Diagnostics diagnostics, double snapDistance = 0.3, double tolerance_Distance = Tolerance.Distance)
        {
            return SnapToJunctions(panels, diagnostics, snapDistance, tolerance_Distance, SnapPasses);
        }

        /// <summary>
        /// <see cref="SnapToJunctions(IEnumerable{Panel}, Core.Diagnostics, double, double)"/> with at most
        /// <paramref name="passes"/> passes to settle the dropped set (a repeated set ends it earlier).
        /// </summary>
        internal static List<Panel> SnapToJunctions(IEnumerable<Panel> panels, Core.Diagnostics diagnostics, double snapDistance, double tolerance_Distance, int passes)
        {
            diagnostics = diagnostics ?? new Core.Diagnostics();
            List<Panel> panels_Temp = panels?.Where(x => x != null && x.GetFace3D() != null).ToList() ?? new List<Panel>();
            if (snapDistance <= 0)
            {
                return panels_Temp.ConvertAll(x => Create.Panel(x));
            }

            List<SnapTarget> targets = new List<SnapTarget>();
            foreach (Panel panel in panels_Temp)
            {
                if (panel.PanelType == Analytical.PanelType.Air)
                {
                    continue;
                }

                Face3D face3D = panel.GetFace3D();
                Plane plane = face3D.GetPlane();
                Face2D face2D = plane?.Convert(face3D);
                if (face2D != null)
                {
                    targets.Add(new SnapTarget(panel.Guid, plane, face2D));
                }
            }

            // Each panel's own target and counter-clockwise outer edge; a panel without them is copied unchanged.
            int count = panels_Temp.Count;
            SnapTarget[] selves = new SnapTarget[count];
            Polygon2D[] externals = new Polygon2D[count];
            for (int i = 0; i < count; i++)
            {
                SnapTarget self = targets.Find(x => x.Guid == panels_Temp[i].Guid);
                Polygon2D external = (self?.Face2D.ExternalEdge2D as ISegmentable2D)?.GetPoints() is List<Point2D> point2Ds && point2Ds.Count >= 3 ? new Polygon2D(point2Ds) : null;
                if (self == null || external == null)
                {
                    continue;
                }

                if (external.GetOrientation() == Geometry.Orientation.Clockwise)
                {
                    external.Reverse();
                }

                selves[i] = self;
                externals[i] = external;
            }

            // A dropped panel is not a junction for any other panel. Snap every panel against the targets outside the
            // dropped set, make the panels that close up the new dropped set, and repeat until it no longer changes. The
            // set is re-evaluated, not only grown: a panel that closed up only on a dropped target is kept again.
            HashSet<System.Guid> dropped = new HashSet<System.Guid>();
            List<HashSet<System.Guid>> states = new List<HashSet<System.Guid>> { dropped };
            HashSet<System.Guid> unsettled = null;
            int repeat = -1;
            Polygon2D[] snapped = new Polygon2D[count];
            int extended = 0, trimmed = 0, pass = 0;
            while (true)
            {
                pass++;
                List<SnapTarget> targets_Pass = targets.FindAll(x => !dropped.Contains(x.Guid));
                HashSet<System.Guid> collapsed = new HashSet<System.Guid>();
                extended = 0;
                trimmed = 0;
                for (int i = 0; i < count; i++)
                {
                    snapped[i] = selves[i] == null ? null : Snap(externals[i], selves[i], targets_Pass, snapDistance, tolerance_Distance, ref extended, ref trimmed);
                    if (selves[i] != null && snapped[i] == null)
                    {
                        collapsed.Add(panels_Temp[i].Guid);
                    }
                }

                if (collapsed.SetEquals(dropped))
                {
                    break;
                }

                // A dropped set seen before is a cycle: no set is consistent (a panel is dropped only while another is a
                // junction, and that one only while the first is not). Unsettled are the panels dropped in some of its
                // states but not all. Without a repeat, the pass limit leaves those changing between the last two passes.
                repeat = states.FindIndex(x => x.SetEquals(collapsed));
                if (repeat != -1 || pass >= passes)
                {
                    List<HashSet<System.Guid>> cycle = repeat != -1 ? states.GetRange(repeat, states.Count - repeat) : new List<HashSet<System.Guid>> { dropped, collapsed };
                    unsettled = new HashSet<System.Guid>(cycle.SelectMany(x => x));
                    unsettled.RemoveWhere(x => cycle.TrueForAll(y => y.Contains(x)));
                    break;
                }

                states.Add(collapsed);
                dropped = collapsed;
            }

            if (unsettled != null)
            {
                extended = 0;
                trimmed = 0;
            }

            diagnostics.Add(DiagnosticSeverity.Info, DiagnosticDetail.Summary, null, () => string.Format(System.Globalization.CultureInfo.InvariantCulture, "Checked {0} for junctions: extended {1} and trimmed {2} (snap distance {3:0.###} m).", Core.Query.Plural(panels_Temp.Count, "panel"), Core.Query.Plural(extended, "edge"), Core.Query.Plural(trimmed, "edge"), snapDistance), BySolidsDiagnosticCode.SnapChecked, null, snapDistance, null, "m");

            // Not settled: no pass is a valid result, as each still lets a dropped panel move its neighbours. Snapping is
            // not applied (the panels come back unsnapped, as with a zero snap distance), and the run reports an Error.
            if (unsettled != null)
            {
                List<string> names = panels_Temp.FindAll(x => unsettled.Contains(x.Guid)).ConvertAll(SnapName).Distinct().OrderBy(x => x, System.StringComparer.Ordinal).ToList();
                string list = string.Join(", ", names.Take(10).Select(x => string.Format("'{0}'", x))) + (names.Count > 10 ? string.Format(" and {0} more", names.Count - 10) : string.Empty);
                string reason = repeat != -1
                    ? string.Format(System.Globalization.CultureInfo.InvariantCulture, "the set of panels it drops repeats after {0} without settling: {1} are dropped or kept depending on which of them are junctions", Core.Query.Plural(pass, "pass", "passes"), list)
                    : string.Format(System.Globalization.CultureInfo.InvariantCulture, "the set of panels it drops did not settle within {0}: {1} still changed in the last pass", Core.Query.Plural(passes, "pass", "passes"), list);
                diagnostics.Add(new Diagnostic(DiagnosticSeverity.Error, DiagnosticDetail.Summary, null, string.Format(System.Globalization.CultureInfo.InvariantCulture, "Snapping to junctions was not applied: {0}. The panels are returned unsnapped (as with snap distance 0).", reason), BySolidsDiagnosticCode.SnapNotSettled, null, unsettled.Count, passes, null));
                return panels_Temp.ConvertAll(x => Create.Panel(x));
            }

            List<Panel> result = new List<Panel>();
            List<Panel> collapsed_Panels = new List<Panel>();
            for (int i = 0; i < count; i++)
            {
                Panel panel = panels_Temp[i];
                if (selves[i] == null)
                {
                    result.Add(Create.Panel(panel));
                    continue;
                }

                if (snapped[i] == null)
                {
                    collapsed_Panels.Add(panel);
                    continue;
                }

                Face2D face2D = Geometry.Planar.Create.Face2D(snapped[i], selves[i].Face2D.InternalEdge2Ds);
                Face3D face3D = face2D == null ? null : selves[i].Plane.Convert(face2D);
                Panel snappedPanel = face3D == null || !face3D.IsValid() ? null : Create.Panel(panel.Guid, panel, face3D, null, false);
                if (snappedPanel != null)
                {
                    RebindSourceEvidence(panel, snappedPanel, tolerance_Distance);
                }

                result.Add(snappedPanel ?? Create.Panel(panel));
            }

            foreach (Panel panel in collapsed_Panels)
            {
                diagnostics.Add(new Diagnostic(DiagnosticSeverity.Warning, DiagnosticDetail.Summary, string.Format("Panel '{0}'", SnapName(panel)), string.Format(System.Globalization.CultureInfo.InvariantCulture, "Dropped. Snapping its edges to the junctions closed it up (no wider than the distance tolerance, or turned inside out): it lies within the thickness of the elements it meets. Area before snapping: {0:G4} m2.", panel.GetArea()), BySolidsDiagnosticCode.SnapCollapsed, null, panel.GetArea(), null, "m2"));
            }

            return result;
        }

        /// <summary>
        /// Binds the <see cref="SourceEvidence"/> of <paramref name="input"/> to the footprint snapping has just written onto
        /// <paramref name="snapped"/>. Snapping is the one SAM tool that legitimately changes a footprint, so it is the one that
        /// rebinds. Only a record that is valid on the input panel (frame and footprint as bound) is rebound, and only if it is
        /// valid on the result; any other record, including a stale one that the snapped face happens to match again, is
        /// dropped, so stale evidence never becomes valid by snapping.
        /// </summary>
        private static void RebindSourceEvidence(Panel input, Panel snapped, double tolerance_Distance)
        {
            if (input.SourceEvidence == null)
            {
                return;
            }

            SourceEvidence sourceEvidence = input.ValidSourceEvidence(tolerance_Distance);
            Face2D footprint = sourceEvidence == null ? null : sourceEvidence.Plane.Convert(snapped.GetFace3D());
            snapped.SetSourceEvidence(footprint == null ? null : sourceEvidence.WithBoundFootprint(new List<Face2D> { footprint }));

            // The rebound record has to describe the panel it is on; if it does not, there is no evidence.
            if (snapped.SourceEvidence != null && snapped.ValidSourceEvidence(tolerance_Distance) == null)
            {
                snapped.SetSourceEvidence(null);
            }
        }

        /// <summary>
        /// A panel's name in snapping diagnostics: its source name, else its Guid.
        /// </summary>
        private static string SnapName(Panel panel)
        {
            return panel.TryGetValue(PanelSourceParameter.SourceName, out string sourceName) && !string.IsNullOrWhiteSpace(sourceName) ? sourceName : panel.Guid.ToString();
        }

        /// <summary>
        /// One panel's outer edge (counter-clockwise in its own plane) with every edge moved onto its junction among
        /// <paramref name="targets"/>, or null when the edges close up and nothing of the panel is left. Counts the
        /// extended and trimmed edges.
        /// </summary>
        private static Polygon2D Snap(Polygon2D external, SnapTarget self, IEnumerable<SnapTarget> targets, double snapDistance, double tolerance_Distance, ref int extended, ref int trimmed)
        {
            List<Point2D> points = external.GetPoints();
            int count = points.Count;
            Point2D[] linePoints = new Point2D[count];
            Vector2D[] lineDirections = new Vector2D[count];
            for (int k = 0; k < count; k++)
            {
                Point2D a = points[k], b = points[(k + 1) % count];
                Vector2D direction = new Vector2D(a, b).Unit;
                Vector2D outward = new Vector2D(direction.Y, -direction.X);
                Point2D middle = new Point2D((a.X + b.X) / 2, (a.Y + b.Y) / 2);

                Point3D middle3D = self.Plane.Convert(middle);
                Vector3D direction3D = new Vector3D(self.Plane.Convert(a), self.Plane.Convert(b)).Unit;
                Vector3D outward3D = new Vector3D(middle3D, self.Plane.Convert(middle.GetMoved(outward))).Unit;

                double ahead = 0, behind = double.NegativeInfinity;
                foreach (SnapTarget target in targets)
                {
                    if (target.Guid == self.Guid)
                    {
                        continue;
                    }

                    Vector3D normal = target.Plane.Normal;
                    if (System.Math.Abs(direction3D.DotProduct(normal)) > 1e-3)
                    {
                        continue; // the edge must run parallel to the target plane
                    }

                    double denominator = outward3D.DotProduct(normal);
                    if (System.Math.Abs(denominator) < 0.05)
                    {
                        continue;
                    }

                    double t = new Vector3D(middle3D, target.Plane.Origin).DotProduct(normal) / denominator;
                    if (System.Math.Abs(t) <= tolerance_Distance || System.Math.Abs(t) > snapDistance)
                    {
                        continue;
                    }

                    // A real junction: the target's face is near the moved edge somewhere along it, not only at its
                    // middle (a slab with a void at the facade still meets the wall at both ends of its edge).
                    bool junction = false;
                    foreach (double factor in EdgeSamples)
                    {
                        Point3D sample = self.Plane.Convert(new Point2D(a.X + (b.X - a.X) * factor, a.Y + (b.Y - a.Y) * factor));
                        Point3D moved = new Point3D(sample.X + outward3D.X * t, sample.Y + outward3D.Y * t, sample.Z + outward3D.Z * t);
                        if (target.Face2D.Distance(target.Plane.Convert(moved), tolerance_Distance) <= snapDistance)
                        {
                            junction = true;
                            break;
                        }
                    }

                    if (!junction)
                    {
                        continue; // no real junction there: the target's face is not near this edge
                    }

                    if (t > 0)
                    {
                        ahead = System.Math.Max(ahead, t);
                    }
                    else
                    {
                        behind = System.Math.Max(behind, t);
                    }
                }

                double best = ahead > 0 ? ahead : (double.IsNegativeInfinity(behind) ? 0 : behind);
                if (best > 0)
                {
                    extended++;
                }
                else if (best < 0)
                {
                    trimmed++;
                }

                linePoints[k] = middle.GetMoved(outward * best);
                lineDirections[k] = direction;
            }

            List<Point2D> snapped = new List<Point2D>();
            for (int k = 0; k < count; k++)
            {
                int j = (k - 1 + count) % count;
                double cross = lineDirections[j].X * lineDirections[k].Y - lineDirections[j].Y * lineDirections[k].X;
                if (System.Math.Abs(cross) < 1e-9)
                {
                    // Collinear neighbours: keep the vertex, moved onto line k.
                    Vector2D offset = new Vector2D(points[k], linePoints[k]);
                    double along = offset.X * lineDirections[k].X + offset.Y * lineDirections[k].Y;
                    snapped.Add(linePoints[k].GetMoved(lineDirections[k] * -along));
                    continue;
                }

                double s = ((linePoints[k].X - linePoints[j].X) * lineDirections[k].Y - (linePoints[k].Y - linePoints[j].Y) * lineDirections[k].X) / cross;
                snapped.Add(linePoints[j].GetMoved(lineDirections[j] * s));
            }

            // A corner can run past the far end of its moved edge (nearly parallel neighbours of which only one moves meet
            // far away: the move over the sine of the angle between them) and turn that edge backwards, so the outline
            // overshoots or crosses itself. Such a corner becomes a step between its vertex's feet on the two moved lines,
            // decided on the closed outline until no corner is added.
            snapped = StepRunawayCorners(points, linePoints, lineDirections, snapped, tolerance_Distance);

            // Two moved lines can meet within the distance tolerance of the previous corner, a step shorter than the tolerance
            // that may even point backwards (rounding where three junction lines meet at one point). Such neighbours are one
            // point: the first of each run is kept. An edge longer than the tolerance is kept, however short.
            snapped = MergeCoincident(snapped, tolerance_Distance);
            if (snapped.Count < 3)
            {
                return null;
            }

            // Opposite edges trimmed onto one junction (or past each other): the panel lies within its neighbours'
            // thickness and nothing of it is left. Dropped, never returned as a degenerate face. Collapsed means its mean
            // width (twice the area over the perimeter, a length) is within the distance tolerance, or the outline is
            // turned inside out (clockwise by its signed area); a small but real face is many tolerances wide and is kept.
            // The signed area, not the first turn of the outline, decides the winding, so the result does not depend on which
            // vertex the outline starts at. An outline that crosses itself is decided the same way: as before, the crossing
            // alone does not drop it.
            Polygon2D polygon2D = new Polygon2D(snapped);
            double perimeter = polygon2D.Perimeter();
            double signedArea = SignedArea(snapped);
            if (!(perimeter > 0) || !(signedArea > 0) || 2 * signedArea / perimeter <= tolerance_Distance)
            {
                return null;
            }

            return polygon2D;
        }

        /// <summary>
        /// The snapped outline <paramref name="corners"/> (corner k where moved lines k-1 and k meet) with each runaway corner
        /// replaced by a step: the foot of its own vertex on moved line k-1, then its foot on moved line k.
        /// <para>
        /// An edge runs backwards when its end lies behind its start, along its own line, by more than
        /// <paramref name="tolerance_Distance"/>. Its start is the corner, or the step's second foot where that corner is
        /// stepped; its end is the next corner, or that corner's step's first foot. The runaway corner of such an edge is the one
        /// of its corners not yet stepped that moved farther from its vertex. Where the two distances are within
        /// <paramref name="tolerance_Distance"/> of each other (a tie, exact or up to rounding), both are. A runaway corner is
        /// stepped only when the edge runs backwards by more than the step. This is a heuristic: a shorter backtrack (rounding
        /// where three junction lines nearly meet, or a short edge taken up by its neighbour's move) is the smaller distortion
        /// and is left as it is. The rule has no angle condition and applies at any corner.
        /// </para>
        /// <para>
        /// Stepping a corner can turn the neighbouring edge backwards (a moved edge whose neighbours on both sides hardly
        /// turn), so the test is repeated on the stepped outline until no corner is added. Each round decides every edge on
        /// the outline left by the previous round, so the result does not depend on the order of the edges. Ties step both
        /// corners, and the tie is decided with the distance tolerance rather than exact equality, so a symmetric corner pair
        /// is not split by rounding that differs with the start vertex, winding or placement. Corners are only ever added, so
        /// there are at most as many rounds as corners. An edge whose two corners are both stepped runs between its vertices' feet on its own line and
        /// cannot run backwards.
        /// </para>
        /// <para>
        /// Finally, where the moved edges on either side of an edge with a stepped corner cross each other (two moved lines
        /// that meet within both of them, as at a chamfered re-entrant corner whose arms both move outward), that edge and
        /// its steps lie in a loop that runs backwards. The edge is taken up instead: the two moved edges meet at their
        /// crossing, as at an ordinary corner. Where two such edges are within two edges of each other (counted along the
        /// outline, so an extra collinear vertex changes it), they would change each other's moved edges, and neither is
        /// taken up. Only a proper crossing counts: where a moved edge ends exactly on the other, the outcome depends on
        /// rounding.
        /// </para>
        /// </summary>
        private static List<Point2D> StepRunawayCorners(List<Point2D> points, Point2D[] linePoints, Vector2D[] lineDirections, List<Point2D> corners, double tolerance_Distance)
        {
            int count = corners.Count;
            Point2D[] ends = new Point2D[count];
            Point2D[] starts = new Point2D[count];
            for (int k = 0; k < count; k++)
            {
                int q = (k - 1 + count) % count;
                ends[k] = FootOnLine(points[k], linePoints[q], lineDirections[q]);
                starts[k] = FootOnLine(points[k], linePoints[k], lineDirections[k]);
            }

            bool[] stepped = new bool[count];
            while (true)
            {
                bool[] next = (bool[])stepped.Clone();
                bool changed = false;
                for (int e = 0; e < count; e++)
                {
                    int f = (e + 1) % count;
                    Point2D from = stepped[e] ? starts[e] : corners[e];
                    Point2D to = stepped[f] ? ends[f] : corners[f];
                    double along = (to.X - from.X) * lineDirections[e].X + (to.Y - from.Y) * lineDirections[e].Y;
                    if (!(along < -tolerance_Distance))
                    {
                        continue;
                    }

                    double distance_e = stepped[e] ? double.NegativeInfinity : corners[e].Distance(points[e]);
                    double distance_f = stepped[f] ? double.NegativeInfinity : corners[f].Distance(points[f]);
                    foreach (int r in new[] { e, f })
                    {
                        double distance = r == e ? distance_e : distance_f;
                        double other = r == e ? distance_f : distance_e;
                        // Distances within the tolerance of each other are a tie: rounding must not pick one corner.
                        if (!stepped[r] && !next[r] && distance >= other - tolerance_Distance && -along > ends[r].Distance(starts[r]))
                        {
                            next[r] = true;
                            changed = true;
                        }
                    }
                }

                if (!changed)
                {
                    break;
                }

                stepped = next;
            }

            Point2D[] takenUp = new Point2D[count];
            if (count >= 4)
            {
                Point2D[] crossings = new Point2D[count];
                for (int e = 0; e < count; e++)
                {
                    int f = (e + 1) % count, q = (e - 1 + count) % count, g = (f + 1) % count;
                    if (!stepped[e] && !stepped[f])
                    {
                        continue;
                    }

                    // Moved edge q (before edge e) and moved edge f (after it), as the stepped outline has them.
                    Point2D a = stepped[q] ? starts[q] : corners[q], b = stepped[e] ? ends[e] : corners[e];
                    Point2D c = stepped[f] ? starts[f] : corners[f], d = stepped[g] ? ends[g] : corners[g];
                    if (!(Turn(a, b, c) * Turn(a, b, d) < 0 && Turn(c, d, a) * Turn(c, d, b) < 0))
                    {
                        continue;
                    }

                    double cross = lineDirections[q].X * lineDirections[f].Y - lineDirections[q].Y * lineDirections[f].X;
                    double s = ((linePoints[f].X - linePoints[q].X) * lineDirections[f].Y - (linePoints[f].Y - linePoints[q].Y) * lineDirections[f].X) / cross;
                    crossings[e] = linePoints[q].GetMoved(lineDirections[q] * s);
                }

                for (int e = 0; e < count; e++)
                {
                    if (crossings[e] == null)
                    {
                        continue;
                    }

                    bool near = false;
                    for (int n = 1; n <= 2 && !near; n++)
                    {
                        near = crossings[(e + n) % count] != null || crossings[(e - n + count) % count] != null;
                    }

                    if (!near)
                    {
                        takenUp[e] = crossings[e];
                    }
                }
            }

            List<Point2D> result = new List<Point2D>();
            for (int k = 0; k < count; k++)
            {
                if (takenUp[(k - 1 + count) % count] != null)
                {
                    continue; // the second corner of a taken-up edge
                }

                if (takenUp[k] != null)
                {
                    result.Add(takenUp[k]);
                }
                else if (stepped[k])
                {
                    result.Add(ends[k]);
                    result.Add(starts[k]);
                }
                else
                {
                    result.Add(corners[k]);
                }
            }

            return result;
        }

        /// <summary>Twice the signed area of the triangle a, b, c: positive when c lies to the left of a-b.</summary>
        private static double Turn(Point2D a, Point2D b, Point2D c)
        {
            return (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        }

        /// <summary>
        /// The foot of <paramref name="point2D"/> on the line through <paramref name="linePoint"/> along the unit
        /// <paramref name="lineDirection"/>.
        /// </summary>
        private static Point2D FootOnLine(Point2D point2D, Point2D linePoint, Vector2D lineDirection)
        {
            double along = (point2D.X - linePoint.X) * lineDirection.X + (point2D.Y - linePoint.Y) * lineDirection.Y;
            return linePoint.GetMoved(lineDirection * along);
        }

        /// <summary>
        /// The closed outline <paramref name="points"/> with each run of consecutive vertices no more than
        /// <paramref name="tolerance_Distance"/> apart replaced by the first vertex of the run, in outline order. The runs
        /// do not depend on which vertex the outline starts at. Empty when every vertex is within the tolerance of the next.
        /// </summary>
        private static List<Point2D> MergeCoincident(List<Point2D> points, double tolerance_Distance)
        {
            int count = points.Count;
            int start = -1;
            for (int k = 0; k < count; k++)
            {
                if (points[(k - 1 + count) % count].Distance(points[k]) > tolerance_Distance)
                {
                    start = k;
                    break;
                }
            }

            List<Point2D> result = new List<Point2D>();
            if (start == -1)
            {
                return result;
            }

            for (int n = 0; n < count; n++)
            {
                int k = (start + n) % count;
                if (n == 0 || points[(k - 1 + count) % count].Distance(points[k]) > tolerance_Distance)
                {
                    result.Add(points[k]);
                }
            }

            return result;
        }

        /// <summary>
        /// Shoelace area of the closed outline <paramref name="points"/>: positive when counter-clockwise.
        /// </summary>
        private static double SignedArea(List<Point2D> points)
        {
            double area = 0;
            for (int k = 0; k < points.Count; k++)
            {
                Point2D a = points[k], b = points[(k + 1) % points.Count];
                area += a.X * b.Y - b.X * a.Y;
            }

            return area / 2;
        }

        /// <summary>
        /// Where along an outer edge (start 0, end 1) a junction with a target face is looked for.
        /// </summary>
        private static readonly double[] EdgeSamples = { 0.5, 0, 1, 0.25, 0.75 };

        /// <summary>
        /// Most passes <see cref="SnapToJunctions(IEnumerable{Panel}, Core.Diagnostics, double, double)"/> takes to settle
        /// the dropped set (a building model typically needs two or three).
        /// </summary>
        private const int SnapPasses = 10;

        private sealed class SnapTarget
        {
            public SnapTarget(System.Guid guid, Plane plane, Face2D face2D)
            {
                Guid = guid;
                Plane = plane;
                Face2D = face2D;
            }

            public System.Guid Guid { get; }

            public Plane Plane { get; }

            public Face2D Face2D { get; }
        }
    }
}
