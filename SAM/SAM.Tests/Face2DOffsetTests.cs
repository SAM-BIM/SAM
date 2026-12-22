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
        public void SpikedExternalEdge_ReturnsNull_NotTheOriginalFace(double offset, double tolerance)
        {
            Assert.Null(new Face2D(SpikedOutline()).Offset(offset, true, true, tolerance));
        }

        [Fact]
        public void SpikedHole_ReturnsNull_NotAFaceWithoutTheHole()
        {
            // The hole is not closed by 0.05 m; it cannot be offset, which must not look like a hole that closed.
            Face2D face2D = Face(Box(-20, -20, 40, 40), SpikedOutline());
            Assert.Single(face2D.InternalEdge2Ds);

            Assert.Null(face2D.Offset(0.05));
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

        [Fact]
        public void Fill_FaceThatCannotBeOffset_IsKept()
        {
            Face2D boundary = Face(Box(-10, -14, 20, 20));
            List<Face2D> face2Ds = new List<Face2D> { new Face2D(SpikedOutline()), Face(Box(5, -14, 4, 20)) };

            List<Face2D> result = boundary.Fill(face2Ds, 0.5);

            Assert.Equal(2, result.Count);
            Assert.Equal(400.0, result.Sum(x => x.GetArea()), 0.001);
        }
    }
}
