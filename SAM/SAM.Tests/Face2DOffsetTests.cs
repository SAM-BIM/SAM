// SPDX-License-Identifier: LGPL-3.0-or-later
// Copyright (c) 2020–2026 Michal Dengusiak & Jakub Ziolkowski and contributors

using SAM.Analytical;
using SAM.Geometry.Planar;
using SAM.Geometry.Spatial;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace SAM.Tests
{
    /// <summary>
    /// Query.Offset(Face2D): a positive offset grows the material, so the external edge moves out and every hole closes in
    /// by the same distance; a negative offset does the opposite. A hole that closes completely is dropped. When there is
    /// nothing to return (an outline that cannot be offset, or a face that shrinks away) the result is null, never the
    /// original face.
    /// </summary>
    public class Face2DOffsetTests
    {
        private const double Tol = 1e-5;

        private static Polygon2D Loop(params double[] xy)
        {
            List<Point2D> point2Ds = new List<Point2D>();
            for (int i = 0; i < xy.Length; i += 2)
                point2Ds.Add(new Point2D(xy[i], xy[i + 1]));
            return new Polygon2D(point2Ds);
        }

        private static Polygon2D Box(double x, double y, double width, double height) =>
            Loop(x, y, x + width, y, x + width, y + height, x, y + height);

        private static Face2D Face(IClosed2D external, params IClosed2D[] holes) =>
            Geometry.Planar.Create.Face2D(external, holes);

        private static Face2D OneHole() => Face(Box(0, 0, 10, 10), Box(3, 4, 2, 2));

        private static Face2D TwoHoles() => Face(Box(0, 0, 10, 10), Box(2, 2, 2, 2), Box(6, 5, 2, 3));

        private static void AssertBox(IClosed2D closed2D, double minX, double minY, double maxX, double maxY)
        {
            BoundingBox2D boundingBox2D = closed2D.GetBoundingBox();
            Assert.Equal(minX, boundingBox2D.Min.X, Tol);
            Assert.Equal(minY, boundingBox2D.Min.Y, Tol);
            Assert.Equal(maxX, boundingBox2D.Max.X, Tol);
            Assert.Equal(maxY, boundingBox2D.Max.Y, Tol);
            Assert.Equal((maxX - minX) * (maxY - minY), closed2D.GetArea(), Tol);
        }

        // Measured outline: the point (-6.43447, 2.304765) lies on the segment between the next two, so the boundary runs out
        // to (-7.441895, 2.622131) and back over itself - a zero-width spike. The last two points only close the outline.
        private static Polygon2D SpikedOutline() =>
            Loop(-6.43447, 2.304765, -7.441895, 2.622131, 4.629508, -1.18069, 4.629508, -14, -6.43447, -14);

        // The same outline without the spike, which encloses nothing.
        private static Polygon2D OutlineWithoutSpike() =>
            Loop(-6.43447, 2.304765, 4.629508, -1.18069, 4.629508, -14, -6.43447, -14);

        // The boundary crosses itself near a corner and makes a second loop of 0.25 m2: it is not known what is inside.
        private static Polygon2D CrossedOutline() =>
            Loop(-7, 2, 4.6, 2, 4.6, -13, 3.6, -14, 4.6, -14, 3.6, -13, -7, -13);

        [Theory]
        [InlineData(0.5, 1e-9)]
        [InlineData(0.5, 1e-6)]
        [InlineData(-0.5, 1e-9)]
        [InlineData(-0.5, 1e-6)]
        public void OneHole_HoleMovesAgainstExternalEdge(double offset, double tolerance)
        {
            List<Face2D> result = OneHole().Offset(offset, true, true, tolerance);

            Face2D face2D = Assert.Single(result);
            AssertBox(face2D.ExternalEdge2D, -offset, -offset, 10 + offset, 10 + offset);
            AssertBox(Assert.Single(face2D.InternalEdge2Ds), 3 + offset, 4 + offset, 5 - offset, 6 - offset);
        }

        [Theory]
        [InlineData(0.5)]
        [InlineData(-0.5)]
        public void TwoHoles_EachHoleKeepsItsOwnPlace(double offset)
        {
            List<Face2D> result = TwoHoles().Offset(offset);

            Face2D face2D = Assert.Single(result);
            AssertBox(face2D.ExternalEdge2D, -offset, -offset, 10 + offset, 10 + offset);
            List<IClosed2D> holes = face2D.InternalEdge2Ds.OrderBy(x => x.GetBoundingBox().Min.X).ToList();
            Assert.Equal(2, holes.Count);
            AssertBox(holes[0], 2 + offset, 2 + offset, 4 - offset, 4 - offset);
            AssertBox(holes[1], 6 + offset, 5 + offset, 8 - offset, 8 - offset);
        }

        [Theory]
        [InlineData(0.5)]
        [InlineData(-0.5)]
        public void ExternalEdgeExcluded_OnlyHoleMoves(double offset)
        {
            List<Face2D> result = OneHole().Offset(offset, false, true);

            Face2D face2D = Assert.Single(result);
            AssertBox(face2D.ExternalEdge2D, 0, 0, 10, 10);
            AssertBox(Assert.Single(face2D.InternalEdge2Ds), 3 + offset, 4 + offset, 5 - offset, 6 - offset);
        }

        [Theory]
        [InlineData(0.5)]
        [InlineData(-0.5)]
        public void InternalEdgesExcluded_HolesStayWhereTheyWere(double offset)
        {
            // This path is unchanged: Fill relies on the hole interiors it also returns as faces of their own, so only the
            // face that carries the holes is checked here.
            List<Face2D> result = TwoHoles().Offset(offset, true, false);

            Face2D face2D = result.OrderByDescending(x => x.GetArea()).First();
            AssertBox(face2D.ExternalEdge2D, -offset, -offset, 10 + offset, 10 + offset);
            List<IClosed2D> holes = face2D.InternalEdge2Ds.OrderBy(x => x.GetBoundingBox().Min.X).ToList();
            Assert.Equal(2, holes.Count);
            AssertBox(holes[0], 2, 2, 4, 4);
            AssertBox(holes[1], 6, 5, 8, 8);
        }

        [Theory]
        [InlineData(1.0)]
        [InlineData(1.2)]
        public void HoleThatCloses_IsDropped_OthersAreKept(double offset)
        {
            // The 2 x 2 hole closes at 1.0; the 4 x 4 hole does not.
            Face2D face2D = Face(Box(0, 0, 12, 12), Box(1, 1, 2, 2), Box(6, 6, 4, 4));

            Face2D result = Assert.Single(face2D.Offset(offset));

            AssertBox(result.ExternalEdge2D, -offset, -offset, 12 + offset, 12 + offset);
            AssertBox(Assert.Single(result.InternalEdge2Ds), 6 + offset, 6 + offset, 10 - offset, 10 - offset);
        }

        [Fact]
        public void HolesThatMeet_BecomeOneHole()
        {
            // 0.4 m of material between the holes, 0.3 m taken from each side.
            Face2D face2D = Face(Box(0, 0, 10, 10), Box(2, 4, 2, 2), Box(4.4, 4, 2, 2));

            Face2D result = Assert.Single(face2D.Offset(-0.3));

            AssertBox(result.ExternalEdge2D, 0.3, 0.3, 9.7, 9.7);
            AssertBox(Assert.Single(result.InternalEdge2Ds), 1.7, 3.7, 6.7, 6.3);
        }

        [Fact]
        public void HoleThatReachesTheExternalEdge_CutsIt()
        {
            // 0.6 m between the hole and the edge, 1.0 m removed: the hole opens onto the boundary.
            Face2D face2D = Face(Box(0, 0, 10, 10), Box(0.6, 4, 2, 2));

            Face2D result = Assert.Single(face2D.Offset(-0.5));

            Assert.True((result.InternalEdge2Ds?.Count ?? 0) == 0);
            Assert.Equal((9.0 * 9.0) - (2.6 * 3.0), result.GetArea(), Tol);
        }

        [Fact]
        public void ConcaveHoleThatClosesItsMouth_KeepsTheEnclosedIsland()
        {
            // A C-shaped hole with a 0.4 m mouth: grown by 0.3 the mouth closes and the material inside it is an island.
            Polygon2D hole = Loop(5, 5, 15, 5, 15, 9.8, 14, 9.8, 14, 6, 6, 6, 6, 14, 14, 14, 14, 10.2, 15, 10.2, 15, 15, 5, 15);
            Face2D face2D = Face(Box(0, 0, 20, 20), hole);

            List<Face2D> result = face2D.Offset(-0.3).OrderByDescending(x => x.GetArea()).ToList();

            Assert.Equal(2, result.Count);
            AssertBox(result[0].ExternalEdge2D, 0.3, 0.3, 19.7, 19.7);
            AssertBox(Assert.Single(result[0].InternalEdge2Ds), 4.7, 4.7, 15.3, 15.3);
            AssertBox(result[1].ExternalEdge2D, 6.3, 6.3, 13.7, 13.7);
        }

        [Fact]
        public void RectangleEdges_AreOffsetLikePolygonEdges()
        {
            Face2D face2D = Face(new Rectangle2D(new Point2D(0, 0), 10, 10), new Rectangle2D(new Point2D(3, 4), 2, 2));

            Face2D result = Assert.Single(face2D.Offset(0.5));

            AssertBox(result.ExternalEdge2D, -0.5, -0.5, 10.5, 10.5);
            AssertBox(Assert.Single(result.InternalEdge2Ds), 3.5, 4.5, 4.5, 5.5);
        }

        [Theory]
        [InlineData(0.05, 1e-9)]
        [InlineData(0.55, 1e-9)]
        [InlineData(0.05, 1e-6)]
        [InlineData(0.55, 1e-6)]
        [InlineData(-0.05, 1e-6)]
        public void SpikedExternalEdge_IsOffsetLikeTheOutlineWithoutTheSpike(double offset, double tolerance)
        {
            Face2D expected = Assert.Single(new Face2D(OutlineWithoutSpike()).Offset(offset, true, true, tolerance));

            AssertFaces(new Face2D(SpikedOutline()).Offset(offset, true, true, tolerance), expected.GetArea(), 0);
            Assert.NotEqual(OutlineWithoutSpike().GetArea(), expected.GetArea(), 0.1);
        }

        [Fact]
        public void SpikedHole_IsOffsetLikeTheHoleWithoutTheSpike()
        {
            Face2D face2D = Face(Box(-20, -20, 40, 40), SpikedOutline());
            Assert.Equal(1, HoleCount(face2D));
            double hole = Assert.Single(new Face2D(OutlineWithoutSpike()).Offset(-0.05)).GetArea();

            AssertFaces(face2D.Offset(0.05), (40.1 * 40.1) - hole, 1);
        }

        [Fact]
        public void RoofWithSpikeAndSliver_Grows()
        {
            // Measured in SAM_OCCT Face3D-home: a spike 7 um long in the outline and a 0.2 um wide opening.
            Polygon2D external = Loop(-6.625033, -4.536363, -13.125033, -4.536323, -16.525033, -4.536298, -16.524998, 0.267728, -13.124998, 0.267703, -5.524997, 0.267649, -5.525032, -4.536377, -6.625033, -4.536370, -6.625033, -4.536363, -6.625033, -4.536369, -8.625033, -4.536355, -11.025931, -4.536338);
            Polygon2D sliver = Loop(-11.0259310, -4.5363380, -11.0259240, -3.6550620, -6.6250270, -3.6550930, -6.6250270, -3.6550940, -8.6250260, -3.6550790, -11.0259240, -3.6550620);

            Polygon2D corners = Loop(-16.525033, -4.536298, -16.524998, 0.267728, -5.524997, 0.267649, -5.525032, -4.536377);

            foreach (double offset in new[] { 0.0005, 0.34, 0.5 })
                AssertFaces(Face(external, sliver).Offset(offset, true, true, 1e-6), Assert.Single(new Face2D(corners).Offset(offset)).GetArea(), 0);
        }

        [Theory]
        [InlineData(0.05)]
        [InlineData(-0.05)]
        public void CrossedOutline_ReturnsNull_NotTheOriginalFace_NorAFaceWithoutTheHole(double offset)
        {
            Assert.Null(new Face2D(CrossedOutline()).Offset(offset));

            Face2D face2D = Face(Box(-20, -20, 40, 40), CrossedOutline());
            Assert.Equal(1, HoleCount(face2D));
            Assert.Null(face2D.Offset(offset));
        }

        [Theory]
        [InlineData(-5.0)]
        [InlineData(-6.0)]
        public void FaceThatShrinksAway_ReturnsNull(double offset)
        {
            Assert.Null(Face(Box(0, 0, 10, 10)).Offset(offset));
            Assert.Null(OneHole().Offset(offset));
        }

        [Fact]
        public void HoleThatConsumesTheFace_ReturnsNull()
        {
            // The external edge alone would leave a 3.6 x 3.6 face, but the hole has grown over all of it.
            Assert.Null(Face(Box(0, 0, 10, 10), Box(4, 4, 2, 2)).Offset(-3.2));
        }

        [Fact]
        public void Face3D_Offset_KeepsHole()
        {
            Plane plane = new Plane(new Point3D(1, 2, 3), new Vector3D(0, -1, 0));

            Face3D result = Assert.Single(plane.Convert(OneHole()).Offset(0.5));

            Assert.Single(result.GetInternalEdge3Ds());
            Assert.Equal(121.0 - 1.0, result.GetArea(), Tol);
        }

        // --- Topology of the offset outline ---

        // A C-shaped ring, 1 m thick, with a 0.4 m mouth on its right side.
        private static Polygon2D CShape() =>
            Loop(5, 5, 15, 5, 15, 9.8, 14, 9.8, 14, 6, 6, 6, 6, 14, 14, 14, 14, 10.2, 15, 10.2, 15, 15, 5, 15);

        private static Polygon2D Reversed(Polygon2D polygon2D)
        {
            List<Point2D> point2Ds = polygon2D.GetPoints();
            point2Ds.Reverse();
            return new Polygon2D(point2Ds);
        }

        // Starts the loop at another vertex, optionally reverses it, then rotates and moves it.
        private static Polygon2D Moved(Polygon2D polygon2D, double degrees, double dx, double dy, bool reverse = false, int start = 0)
        {
            double cos = System.Math.Cos(degrees * System.Math.PI / 180), sin = System.Math.Sin(degrees * System.Math.PI / 180);
            List<Point2D> point2Ds = polygon2D.GetPoints();
            point2Ds = point2Ds.Skip(start).Concat(point2Ds.Take(start)).ToList();
            if (reverse)
                point2Ds.Reverse();
            return new Polygon2D(point2Ds.ConvertAll(p => new Point2D((p.X * cos) - (p.Y * sin) + dx, (p.X * sin) + (p.Y * cos) + dy)));
        }

        private static int HoleCount(Face2D face2D) => face2D.InternalEdge2Ds?.Count ?? 0;

        /// <summary>Net area, number of faces, holes per face (largest face first), validity, and no face lying on another.</summary>
        private static void AssertFaces(List<Face2D> face2Ds, double area, params int[] holes)
        {
            Assert.NotNull(face2Ds);
            List<Face2D> sorted = face2Ds.OrderByDescending(x => x.ExternalEdge2D.GetArea()).ToList();
            Assert.Equal(holes, sorted.Select(HoleCount));
            Assert.All(sorted, x => Assert.True(x.IsValidTopologically(out string reason), reason));
            Assert.Equal(area, sorted.Sum(x => x.GetArea()), 1e-4);
            for (int i = 0; i < sorted.Count; i++)
                for (int j = i + 1; j < sorted.Count; j++)
                    Assert.True((sorted[i].Intersection(sorted[j])?.Sum(x => x.GetArea()) ?? 0) < 1e-6);
        }

        public static IEnumerable<object[]> Motions()
        {
            foreach (bool reverse in new[] { false, true })
            {
                yield return new object[] { 0.0, 0.0, 0.0, reverse, 0 };
                yield return new object[] { 0.0, 1234.567, -987.654, reverse, 3 };
                yield return new object[] { 17.3, 0.0, 0.0, reverse, 5 };
                yield return new object[] { 45.0, -50.25, 80.75, reverse, 7 };
                yield return new object[] { 90.0, 10000.0, 10000.0, reverse, 1 };
                yield return new object[] { 211.7, 531234.5, 181234.5, reverse, 11 };
            }
        }

        [Theory]
        [MemberData(nameof(Motions))]
        public void ConcaveExternalEdgeThatClosesItsMouth_ReturnsOneFaceWithACourtyard(double degrees, double dx, double dy, bool reverse, int start)
        {
            List<Face2D> result = new Face2D(Moved(CShape(), degrees, dx, dy, reverse, start)).Offset(0.3);

            AssertFaces(result, 57.60, 1);
            Assert.Equal(112.36, result[0].ExternalEdge2D.GetArea(), 1e-4);
            Assert.Equal(54.76, result[0].InternalEdge2Ds[0].GetArea(), 1e-4);
        }

        [Theory]
        [MemberData(nameof(Motions))]
        public void ConcaveExternalEdgeWithHole_KeepsTheHoleAndTheCourtyard(double degrees, double dx, double dy, bool reverse, int start)
        {
            // The 0.8 x 1.0 m hole becomes 0.2 x 0.4 m: 57.60 - 0.08.
            Face2D face2D = Face(Moved(CShape(), degrees, dx, dy, reverse, start), Moved(Box(5.1, 7, 0.8, 1), degrees, dx, dy, !reverse, 2));
            Assert.Equal(1, HoleCount(face2D));

            AssertFaces(face2D.Offset(0.3), 57.52, 2);
        }

        [Fact]
        public void ConcaveExternalEdgeWithHole_InternalEdgesExcluded_CourtyardIsNotMaterial()
        {
            // The interior of the hole (0.8 m2) is still returned as a face of its own, the courtyard is not.
            AssertFaces(Face(CShape(), Box(5.1, 7, 0.8, 1)).Offset(0.3, true, false), 57.60, 2, 0);
        }

        [Theory]
        [MemberData(nameof(Motions))]
        public void ConcaveExternalEdgeThatSplits_KeepsEveryPart(double degrees, double dx, double dy, bool reverse, int start)
        {
            // Three 4 x 4 rooms joined by 0.5 m necks; 0.3 m inwards cuts the necks and leaves three 3.4 x 3.4 parts.
            Polygon2D external = Loop(0, 0, 4, 0, 4, 1.5, 6, 1.5, 6, 0, 10, 0, 10, 1.5, 12, 1.5, 12, 0, 16, 0, 16, 4, 12, 4, 12, 2, 10, 2, 10, 4, 6, 4, 6, 2, 4, 2, 4, 4, 0, 4);

            AssertFaces(new Face2D(Moved(external, degrees, dx, dy, reverse, start)).Offset(-0.3), 3 * 3.4 * 3.4, 0, 0, 0);
        }

        [Theory]
        [MemberData(nameof(Motions))]
        public void ConcaveHoleThatClosesItsMouth_KeepsTheIsland_InEveryPosition(double degrees, double dx, double dy, bool reverse, int start)
        {
            Face2D face2D = Face(Moved(Box(0, 0, 20, 20), degrees, dx, dy), Moved(CShape(), degrees, dx, dy, reverse, start));

            AssertFaces(face2D.Offset(-0.3), (19.4 * 19.4) - 112.36 + 54.76, 1, 0);
        }

        [Fact]
        public void IslandInsideAGrownHole_IsCutByAnotherHole()
        {
            // The second hole lies where the first one encloses material: the island keeps its own hole.
            Face2D face2D = Face(Box(0, 0, 20, 20), CShape(), Box(9, 9, 2, 2));

            AssertFaces(face2D.Offset(-0.3), (19.4 * 19.4) - 112.36 + 54.76 - (2.6 * 2.6), 1, 1);
        }

        [Fact]
        public void HolesMergingClosingAndMoving_DoNotDependOnOrderOrWinding()
        {
            Polygon2D[] holes = { Box(2, 2, 2, 2), Box(4.4, 2, 2, 2), Box(12, 12, 0.5, 3), CShape() };
            int[][] orders = { new[] { 0, 1, 2 }, new[] { 2, 1, 0 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 } };
            foreach (int[] order in orders)
            {
                foreach (bool reverse in new[] { false, true })
                {
                    IClosed2D[] ordered = order.Select(i => (IClosed2D)(reverse ? Reversed(holes[i]) : holes[i])).ToArray();
                    Polygon2D external = reverse ? Reversed(Box(0, 0, 20, 20)) : Box(0, 0, 20, 20);

                    // Shrinking the face: the first two holes meet (5.0 x 2.6), the third grows to 1.1 x 3.6.
                    AssertFaces(Face(external, ordered).Offset(-0.3), (19.4 * 19.4) - (5.0 * 2.6) - (1.1 * 3.6), 2);
                    // Growing it: the first two close to 1.4 x 1.4, the third (0.5 m wide) disappears.
                    AssertFaces(Face(external, ordered).Offset(0.3), (20.6 * 20.6) - (2 * 1.4 * 1.4), 2);
                }
            }
        }

        // --- Edges which meet exactly after the offset, but miss each other by the rounding of their points ---

        // "x y, x y | x y, x y": outline and holes, rotated (radians) and moved along x.
        private static Face2D Face(string loops, double angle, double dx)
        {
            Polygon2D[] polygon2Ds = loops.Split('|').Select(loop => new Polygon2D(loop.Split(',').Select(point =>
            {
                double[] xy = point.Trim().Split(' ').Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                return new Point2D(dx + (xy[0] * System.Math.Cos(angle)) - (xy[1] * System.Math.Sin(angle)), (xy[0] * System.Math.Sin(angle)) + (xy[1] * System.Math.Cos(angle)));
            }).ToList())).ToArray();

            return Face(polygon2Ds[0], polygon2Ds.Skip(1).ToArray());
        }

        // Measured in a random comparison. The area is that of the same face before it was rotated and moved.
        [Theory]
        // A notch or hole which closes exactly leaves a sliver 1 um wide: the result had a null face in it, or was null.
        [InlineData("6 11, 6 12, 11 12, 11 6, 9 6, 8 6, 7 6, 7 8, 6 8, 6 6, 5 6, 3 6, 1 6, 1 11 | 9 9, 10 9, 10 11, 9 11", 0.788086406266357, 0.0, 0.5, true, true, 1e-6, 72.0)]
        [InlineData("9 1, 9 2, 9 5, 8 5, 8 2, 2 2, 2 8, 3 8, 3 9, 5 9, 5 11, 10 11, 10 9, 15 9, 15 2, 12 2, 12 1 | 3 6, 6 6, 6 7, 3 7", 0.9911295640613557, 311.9869978688597, 0.5, true, true, 1e-6, 127.0)]
        [InlineData("2 4, 2 6, 1 6, 1 12, 7 12, 8 12, 14 12, 14 7, 13 7, 13 1, 6 1, 6 6, 5 6, 5 4 | 3 8, 5 8, 8 8, 8 9, 5 9, 5 10, 3 10", 5.504112672165089, 0.0, 0.5, true, true, 1e-6, 144.0)]
        // A part of the floor was missing.
        [InlineData("7 0, 7 3, 9 3, 9 6, 7 6, 4 6, 4 11, 11 11, 11 8, 13 8, 13 6, 15 6, 15 3, 14 3, 14 0 | 5 8, 7 8, 7 9, 5 9", 4.79684631123992, 0.0, -1.0, true, true, 1e-9, 25.0)]
        // Only the holes move.
        [InlineData("4 12, 4 13, 9 13, 9 6, 8 6, 8 3, 3 3, 3 6, 3 12 | 5 7, 7 7, 7 10, 5 10", 0.0, 883.7185436318249, -2.0, false, true, 1e-6, 15.0)]
        [InlineData("3 4, 3 7, 6 7, 6 9, 7 9, 7 7, 8 7, 8 6, 8 4, 8 1, 8 0, 1 0, 1 4 | 4 2, 7 2, 7 5, 4 5", 0.0, 750.9693283359378, -1.0, false, true, 1e-6, 20.0)]
        // Only the outline moves: the interior of the hole is returned as well.
        [InlineData("3 3, 3 5, 5 5, 5 6, 6 6, 6 7, 8 7, 8 0, 7 0, 5 0, 1 0, 1 3 | 4 2, 7 2, 7 3, 4 3", 4.007557299941572, 0.0, -2.0, true, false, 1e-6, 3.0)]
        [InlineData("7 2, 7 5, 7 7, 7 8, 7 9, 7 11, 9 11, 14 11, 14 5, 14 4, 12 4, 12 2 | 8 7, 11 7, 11 9, 8 9", 4.411348001440683, 162.85498447849182, -2.0, true, false, 1e-6, 13.0)]
        public void EdgesThatMeetExactly_LoseNoRegion(string loops, double angle, double dx, double offset, bool includeExternalEdge, bool includeInternalEdges, double tolerance, double area)
        {
            List<Face2D> result = Face(loops, angle, dx).Offset(offset, includeExternalEdge, includeInternalEdges, tolerance);

            Assert.NotNull(result);
            Assert.All(result, Assert.NotNull);
            Assert.Equal(area, result.Sum(x => x.GetArea()), 1e-3);
        }

        // --- Closed hole versus a hole whose offset is lost ---

        [Theory]
        [InlineData(1e-9)]
        [InlineData(1e-6)]
        public void SmallSurvivingHole_IsNotTakenForAClosedOne(double tolerance)
        {
            // 0.8 x 0.8 mm is left: less than 1e-6 m2, but far wider than the distance tolerance.
            Face2D face2D = Face(Box(0, 0, 10, 10), Box(4, 4, 1.0008, 1.0008));

            Face2D result = Assert.Single(face2D.Offset(0.5, true, true, tolerance));

            Assert.Equal(6.4e-7, Assert.Single(result.InternalEdge2Ds).GetArea(), 1e-8);
        }

        [Theory]
        [InlineData(0.0, 0.0, 1e-5)]
        [InlineData(27030.0, 9370.0, 1e-4)]
        [InlineData(531234.5, 181234.5, 1e-3)]
        public void SmallTriangularRemainder_StaysOpen(double dx, double dy, double left)
        {
            // The centroid of a small triangle far from the origin is not precise enough to lie inside it, and Face2D then leaves
            // out the hole. 0.5666... is the radius of the inscribed circle.
            for (int degrees = 0; degrees < 360; degrees += 3)
            {
                Face2D face2D = Face(Moved(Box(-5, -5, 10, 10), 0, dx, dy), Moved(Loop(0, 0, 3, 0.2, 1, 1.4), degrees, dx, dy));
                if (HoleCount(face2D) == 0)
                    continue; // left out before the offset, at the largest coordinates only

                Face2D result = Assert.Single(face2D.Offset(0.5666119580186899 - left));

                Assert.Equal(1, HoleCount(result));
                Assert.NotEqual(result.ExternalEdge2D.Orientation(), result.InternalEdge2Ds[0].Orientation());
            }
        }

        [Theory]
        [InlineData(0.34, 1e-6)]
        [InlineData(0.0005, 1e-9)]
        public void SelfTouchingSliverHole_IsClosed_AndTheFaceStillGrows(double offset, double tolerance)
        {
            // Measured in SAM_OCCT Face3D-home: a 0.2 um wide opening left by a union, not valid in NetTopologySuite.
            Polygon2D sliver = Loop(-11.0259310, -4.5363380, -11.0259240, -3.6550620, -6.6250270, -3.6550930, -6.6250270, -3.6550940, -8.6250260, -3.6550790, -11.0259240, -3.6550620);
            Face2D face2D = Face(Box(-15, -8, 10, 10), sliver);
            Assert.Equal(1, HoleCount(face2D));

            double side = 10 + (2 * offset);
            AssertFaces(face2D.Offset(offset, true, true, tolerance), side * side, 0);
        }

        [Fact]
        public void HoleNarrowedBelowTheDistanceTolerance_IsClosed()
        {
            // 0.5 um is left over a length of 3 m: no opening at a tolerance of 1 um.
            Face2D face2D = Face(Box(0, 0, 10, 10), Box(4, 4, 1.0000005, 4));

            AssertFaces(face2D.Offset(0.5, true, true, 1e-6), 121.0, 0);
        }

        [Fact]
        public void CrossedHole_StillFailsWhenTheOffsetWouldConsumeBothLobes()
        {
            Face2D face = Face(Box(-20, -20, 40, 40), CrossedOutline());
            Assert.Equal(1, HoleCount(face));
            Assert.Null(face.Offset(10));
        }

        [Fact]
        public void RetracedBridgeToCourtyard_DoesNotFillTheCourtyard()
        {
            // The doubled bridge encloses no material, but the inner loop does bound a void.
            Face2D face = new Face2D(Loop(0, 0, 10, 0, 10, 10, 0, 10, 0, 5, 2, 5,
                2, 8, 8, 8, 8, 2, 2, 2, 2, 5, 0, 5));
            Assert.Null(face.Offset(0.5));
        }

        [Fact]
        public void UnsupportedExternalEdge_ReturnsNull()
        {
            // A curved outline has no polygon to offset. (A curved hole cannot be put in a Face2D at all.)
            Assert.Null(new Face2D(new Circle2D(new Point2D(5, 5), 1)).Offset(0.1));
        }

        // --- Callers inside SAM ---

        [Fact]
        public async Task AddApertures_ByRatio_PanelWithHole_Finishes()
        {
            // The hole-less candidate never matched the panel area, so the search ran for ever on a panel with a hole.
            Panel panel = Analytical.Create.Panel(new Construction("Wall"), PanelType.WallExternal, new Plane(new Point3D(0, 0, 0), new Vector3D(0, -1, 0)).Convert(OneHole()));
            ApertureConstruction apertureConstruction = new ApertureConstruction("Window", ApertureType.Window);

            Task<List<Aperture>> task = Task.Run(() => panel.AddApertures(apertureConstruction, 0.4));
            Assert.Same(task, await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(20))));

            Assert.Equal(0.4 * 96.0, (await task).Sum(x => x.Face3D.GetArea()), 0.01);
        }

        [Theory]
        [InlineData(true, 80.0, 80.0)]
        [InlineData(false, 3.5, 91.0)]
        public void FrameOffset_FaceWithHole_FrameFollowsTheOutlineOnly(bool percentage, double value, double frameArea)
        {
            // The frame is solved for the outline (10 x 10); a hole in the face must not remove it.
            Face3D face3D = new Plane(new Point3D(0, 0, 0), new Vector3D(0, -1, 0)).Convert(OneHole());

            List<Face3D> result = Geometry.Spatial.Query.Offset(new[] { face3D }, new[] { value }, percentage);

            Face3D frame = Assert.Single(result);
            Assert.Single(frame.GetInternalEdge3Ds());
            Assert.Equal(frameArea, frame.GetArea(), 0.01);
        }

        private static Shell Box3D(double x, double y, double width, double depth, double height)
        {
            Polygon3D Side(double x1, double y1, double x2, double y2) =>
                new Polygon3D(new List<Point3D> { new Point3D(x1, y1, 0), new Point3D(x2, y2, 0), new Point3D(x2, y2, height), new Point3D(x1, y1, height) });
            Polygon3D Level(double z) =>
                new Polygon3D(new List<Point3D> { new Point3D(x, y, z), new Point3D(x + width, y, z), new Point3D(x + width, y + depth, z), new Point3D(x, y + depth, z) });
            return new Shell(new List<Face3D>
            {
                new Face3D(Level(0)), new Face3D(Level(height)), new Face3D(Side(x, y, x + width, y)), new Face3D(Side(x + width, y, x + width, y + depth)),
                new Face3D(Side(x + width, y + depth, x, y + depth)), new Face3D(Side(x, y + depth, x, y)),
            });
        }

        [Fact]
        public void AdjustRoofs_RoofThatCannotBeOffset_StaysAsItIs()
        {
            // The roof covers the 4 x 4 m room completely, but its outline crosses itself and cannot be offset.
            Panel roof = Analytical.Create.Panel(new Construction("Roof"), PanelType.Roof, new Plane(new Point3D(0, 0, 3), Vector3D.WorldZ).Convert(new Face2D(CrossedOutline())));
            Assert.Null(new Face2D(CrossedOutline()).Offset(1, true, false, Core.Tolerance.Distance));

            List<Panel> result = new List<Panel> { roof }.AdjustRoofs(new List<Shell> { Box3D(-4, -10, 4, 4, 3) });

            Assert.Equal(16.0, Assert.Single(result).GetFace3D().GetArea(), 0.001);
        }

        [Fact]
        public void Fill_FaceWithSpike_FillsTheBoundary()
        {
            Face2D boundary = Face(Box(-10, -14, 20, 20));
            List<Face2D> face2Ds = new List<Face2D> { new Face2D(SpikedOutline()), Face(Box(5, -14, 4, 20)) };

            List<Face2D> result = boundary.Fill(face2Ds, 0.5);

            Assert.Equal(2, result.Count);
            Assert.Equal(400.0, result.Sum(x => x.GetArea()), 0.001);
        }
    }
}
