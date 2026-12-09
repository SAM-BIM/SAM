// SPDX-License-Identifier: LGPL-3.0-or-later
// Copyright (c) 2020–2026 Michal Dengusiak & Jakub Ziolkowski and contributors

using SAM.Analytical;
using SAM.Geometry.Spatial;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using AnalyticalCreate = SAM.Analytical.Create;

namespace SAM.Tests
{
    /// <summary>
    /// Query.Transform(Face3D, Matrix4D) must transform the internal edges (holes) with the face, exactly as it
    /// transforms the external edge. Synthetic fixtures include a 3 x 3 m vertical face with an asymmetric hole,
    /// and a 0.1 m slab with a 1 x 1 m through-opening for the Shell checks.
    /// </summary>
    public class Face3DTransformInternalEdgesTests
    {
        private const double Tol = 1e-9;

        private static Polygon3D Loop(params double[] xyz)
        {
            List<Point3D> point3Ds = new List<Point3D>();
            for (int i = 0; i < xyz.Length; i += 3)
                point3Ds.Add(new Point3D(xyz[i], xyz[i + 1], xyz[i + 2]));
            return new Polygon3D(point3Ds);
        }

        private static Polygon3D Outer() => Loop(0, 0, 0, 3, 0, 0, 3, 0, 3, 0, 0, 3);
        // Off-centre, non-square, no symmetry: a hole rotated or mirrored about its own centre would not match.
        private static Polygon3D Hole() => Loop(0.6, 0, 0.8, 1.9, 0, 0.8, 2.2, 0, 1.6, 1.4, 0, 2.5, 0.6, 0, 2.0);
        private static Polygon3D SquareHole() => Loop(1, 0, 1, 2, 0, 1, 2, 0, 2, 1, 0, 2);

        private static Face3D HoledFace() => Face3D.Create(new IClosedPlanar3D[] { Outer(), Hole() });

        public static IEnumerable<object[]> Motions()
        {
            yield return new object[] { "T(0,0,8)" };
            yield return new object[] { "T(0.5,0,0)" };
            yield return new object[] { "T(0,5,0) along normal" };
            yield return new object[] { "T(123.4,-56.7,7.8)" };
            yield return new object[] { "T(10000,10000,0)" };
            yield return new object[] { "Rz 1deg" };
            yield return new object[] { "Rz 45deg" };
            yield return new object[] { "Rz 90deg" };
            yield return new object[] { "Rz 180deg" };
            yield return new object[] { "Rz 45deg about (1.5,0,1.5)" };
            yield return new object[] { "Rx 30deg (tilt)" };
            yield return new object[] { "Ry 30deg (in-plane rotation)" };
            yield return new object[] { "Mirror YZ (x->-x, in-plane)" };
            yield return new object[] { "Mirror XZ (y->-y, along normal)" };
            yield return new object[] { "Scale (2,1,0.5)" };
        }

        private static Transform3D Get(string name)
        {
            double d = System.Math.PI / 180.0;
            switch (name)
            {
                case "T(0,0,8)": return Transform3D.GetTranslation(0, 0, 8);
                case "T(0.5,0,0)": return Transform3D.GetTranslation(0.5, 0, 0);
                case "T(0,5,0) along normal": return Transform3D.GetTranslation(0, 5, 0);
                case "T(123.4,-56.7,7.8)": return Transform3D.GetTranslation(123.4, -56.7, 7.8);
                case "T(10000,10000,0)": return Transform3D.GetTranslation(10000, 10000, 0);
                case "Rz 1deg": return Transform3D.GetRotationZ(1 * d);
                case "Rz 45deg": return Transform3D.GetRotationZ(45 * d);
                case "Rz 90deg": return Transform3D.GetRotationZ(90 * d);
                case "Rz 180deg": return Transform3D.GetRotationZ(180 * d);
                case "Rz 45deg about (1.5,0,1.5)": return Transform3D.GetRotation(new Point3D(1.5, 0, 1.5), Vector3D.WorldZ, 45 * d);
                case "Rx 30deg (tilt)": return Transform3D.GetRotationX(30 * d);
                case "Ry 30deg (in-plane rotation)": return Transform3D.GetRotationY(30 * d);
                case "Mirror YZ (x->-x, in-plane)": return Transform3D.GetMirrorYZ();
                case "Mirror XZ (y->-y, along normal)": return Transform3D.GetMirrorXZ();
                case "Scale (2,1,0.5)": return Transform3D.GetScale(2, 1, 0.5);
            }
            throw new ArgumentException(name);
        }

        /// <summary>Every point of <paramref name="actual"/> matches a distinct point of <paramref name="expected"/> (order-free).</summary>
        private static bool SameVertexSet(List<Point3D>? actual, List<Point3D> expected, double tol)
        {
            if (actual == null || actual.Count != expected.Count)
                return false;
            List<Point3D> pool = new List<Point3D>(expected);
            foreach (Point3D p in actual)
            {
                Point3D? match = pool.FirstOrDefault(q => q.Distance(p) <= tol);
                if (match == null)
                    return false;
                pool.Remove(match);
            }
            return true;
        }

        private static string Fmt(List<Point3D>? pts) => pts == null ? "-" : string.Join(" ", pts.Select(p => $"({p.X:0.###},{p.Y:0.###},{p.Z:0.###})"));

        [Theory]
        [MemberData(nameof(Motions))]
        public void Transform_HoledFace_HoleFollowsFace(string motion)
        {
            Transform3D transform3D = Get(motion);
            Face3D face3D = HoledFace();
            Assert.Single(face3D.GetInternalEdge3Ds());

            Face3D result = face3D.Transform(transform3D);
            Assert.NotNull(result);

            List<Point3D> expectedOuter = Outer().GetPoints().ConvertAll(p => p.Transform(transform3D));
            List<Point3D> expectedHole = Hole().GetPoints().ConvertAll(p => p.Transform(transform3D));
            double expectedArea = new Polygon3D(expectedOuter).GetArea() - new Polygon3D(expectedHole).GetArea();
            // Independent of SAM's normal code: the face spans a = +X, b = +Z with a x b = n = -Y. Under any linear map the
            // point-mapped loop spans M a, M b, so its normal is unit(M a x M b) (= det(M) M^-T n; -(M n) for a mirror).
            Vector3D expectedNormal = new Vector3D(1, 0, 0).Transform(transform3D).CrossProduct(new Vector3D(0, 0, 1).Transform(transform3D)).Unit;
            List<IClosedPlanar3D>? holes = result.GetInternalEdge3Ds();
            List<Point3D>? holePts = holes != null && holes.Count == 1 ? ((ISegmentable3D)holes[0]).GetPoints() : null;
            Plane resultPlane = result.GetPlane();
            Assert.NotNull(resultPlane);
            Vector3D normal = resultPlane.Normal;
            int holeCount = holes?.Count ?? 0;
            bool holeOk = SameVertexSet(holePts, expectedHole, 1e-6);
            bool outerOk = SameVertexSet(((ISegmentable3D)result.GetExternalEdge3D()).GetPoints(), expectedOuter, 1e-6);
            double area = result.GetArea();
            Assert.True(outerOk, "outer loop");
            Assert.Equal(1, holeCount);
            Assert.True(holeOk, $"hole at {Fmt(holePts)}, expected {Fmt(expectedHole)}");
            Assert.Equal(expectedArea, area, 6);
            Assert.True(normal.DotProduct(expectedNormal) > 1 - 1e-9, "normal follows point-mapped outer loop");

            // Hole winding stays opposite to the external loop in the face's own 2D frame.
            Geometry.Planar.Polygon2D outer2D = (Geometry.Planar.Polygon2D)result.ExternalEdge2D;
            Geometry.Planar.Polygon2D hole2D = (Geometry.Planar.Polygon2D)result.InternalEdge2Ds[0];
            Assert.NotEqual(outer2D.GetOrientation(), hole2D.GetOrientation());
        }

        [Theory]
        [MemberData(nameof(Motions))]
        public void Transform_ThenInverse_IsIdentity(string motion)
        {
            Transform3D transform3D = Get(motion);
            Transform3D inverse = new Transform3D(transform3D);
            inverse.Inverse();

            Face3D face3D = HoledFace();
            Face3D back = face3D.Transform(transform3D).Transform(inverse);

            // Round trip within 1e-9 for every motion, including the 1e4 m offset.
            const double tol = 1e-9;
            Assert.True(SameVertexSet(((ISegmentable3D)back.GetExternalEdge3D()).GetPoints(), Outer().GetPoints(), tol));
            Assert.Single(back.GetInternalEdge3Ds());
            Assert.True(SameVertexSet(((ISegmentable3D)back.GetInternalEdge3Ds()[0]).GetPoints(), Hole().GetPoints(), tol));
        }

        /// <summary>A 3 x 0.1 x 3 m slab with a 1 x 1 m through-opening: 2 holed faces + 4 sides + 4 reveals. Volume 0.8 m3.</summary>
        private static Shell OpeningSlab()
        {
            double t = 0.1;
            List<Face3D> faces = new List<Face3D>
            {
                Face3D.Create(new IClosedPlanar3D[] { Outer(), SquareHole() }),
                Face3D.Create(new IClosedPlanar3D[] { Loop(0, t, 0, 3, t, 0, 3, t, 3, 0, t, 3), Loop(1, t, 1, 2, t, 1, 2, t, 2, 1, t, 2) }),
                new Face3D(Loop(0, 0, 0, 3, 0, 0, 3, t, 0, 0, t, 0)),
                new Face3D(Loop(0, 0, 3, 3, 0, 3, 3, t, 3, 0, t, 3)),
                new Face3D(Loop(0, 0, 0, 0, t, 0, 0, t, 3, 0, 0, 3)),
                new Face3D(Loop(3, 0, 0, 3, t, 0, 3, t, 3, 3, 0, 3)),
                new Face3D(Loop(1, 0, 1, 2, 0, 1, 2, t, 1, 1, t, 1)),
                new Face3D(Loop(1, 0, 2, 2, 0, 2, 2, t, 2, 1, t, 2)),
                new Face3D(Loop(1, 0, 1, 1, t, 1, 1, t, 2, 1, 0, 2)),
                new Face3D(Loop(2, 0, 1, 2, t, 1, 2, t, 2, 2, 0, 2)),
            };
            return new Shell(faces);
        }

        [Theory]
        [MemberData(nameof(Motions))]
        public void Transform_OpeningSlab_VolumeAndArea(string motion)
        {
            Transform3D transform3D = Get(motion);
            Shell shell = OpeningSlab();
            double volume0 = shell.Volume();
            double det = transform3D.Matrix4D[0, 0] * (transform3D.Matrix4D[1, 1] * transform3D.Matrix4D[2, 2] - transform3D.Matrix4D[1, 2] * transform3D.Matrix4D[2, 1])
                       - transform3D.Matrix4D[0, 1] * (transform3D.Matrix4D[1, 0] * transform3D.Matrix4D[2, 2] - transform3D.Matrix4D[1, 2] * transform3D.Matrix4D[2, 0])
                       + transform3D.Matrix4D[0, 2] * (transform3D.Matrix4D[1, 0] * transform3D.Matrix4D[2, 1] - transform3D.Matrix4D[1, 1] * transform3D.Matrix4D[2, 0]);

            Shell moved = shell.Transform(transform3D);
            double volume = moved.Volume();
            int holes = moved.Face3Ds.Sum(f => f.GetInternalEdge3Ds()?.Count ?? 0);

            // Independent reference for translations: Shell.GetMoved does not go through Query.Transform.
            double volumeGetMoved = double.NaN;
            if (transform3D.Matrix4D[0, 0] == 1 && transform3D.Matrix4D[1, 1] == 1 && transform3D.Matrix4D[2, 2] == 1 && transform3D.Matrix4D[0, 1] == 0 && transform3D.Matrix4D[1, 0] == 0)
                volumeGetMoved = ((Shell)shell.GetMoved(new Vector3D(transform3D.Matrix4D[0, 3], transform3D.Matrix4D[1, 3], transform3D.Matrix4D[2, 3]))).Volume();


            Assert.Equal(0.8, volume0, 6);
            Assert.Equal(2, holes);
            Assert.False(double.IsNaN(volume), "volume NaN");
            Assert.Equal(System.Math.Abs(det) * volume0, volume, 6);
            if (!double.IsNaN(volumeGetMoved))
                Assert.Equal(volumeGetMoved, volume, 6); // Transform and the independent GetMoved path agree
        }

        [Theory]
        [MemberData(nameof(Motions))]
        public void Transform_PanelAndFace3D_Parity(string motion)
        {
            Transform3D transform3D = Get(motion);
            Panel panel = AnalyticalCreate.Panel((Construction?)null, PanelType.Wall, HoledFace());
            panel.Transform(transform3D);
            Face3D viaPanel = panel.GetFace3D();
            Face3D viaFace = HoledFace().Transform(transform3D);

            int panelHoles = viaPanel.GetInternalEdge3Ds()?.Count ?? 0;
            int faceHoles = viaFace.GetInternalEdge3Ds()?.Count ?? 0;
            bool sameHole = panelHoles == 1 && faceHoles == 1 && SameVertexSet(((ISegmentable3D)viaPanel.GetInternalEdge3Ds()[0]).GetPoints(), ((ISegmentable3D)viaFace.GetInternalEdge3Ds()[0]).GetPoints(), 1e-6);
            double normalDot = viaPanel.GetPlane().Normal.DotProduct(viaFace.GetPlane().Normal);

            Assert.Equal(1, panelHoles);
            Assert.True(sameHole);
            Assert.Equal(viaPanel.GetArea(), viaFace.GetArea(), 6);
            Assert.True(normalDot > 1 - 1e-9, "Panel and Face3D normals agree");
        }

        [Fact]
        public void Extrusion_HoledBase_KeepsHole()
        {
            Extrusion extrusion = new Extrusion(HoledFace(), new Vector3D(0, 0.1, 0));
            Extrusion moved = extrusion.Transform(Transform3D.GetTranslation(0, 0, 8));
            Assert.Single(moved.Face3D.GetInternalEdge3Ds());
        }

        private static Face3D ApplyAndCountHoles(IClosedPlanar3D[] loops, Transform3D transform3D, out int before, out int after, out double areaBefore, out double areaAfter)
        {
            Face3D face3D = Face3D.Create(loops);
            before = face3D.GetInternalEdge3Ds()?.Count ?? 0;
            areaBefore = face3D.GetArea();
            Face3D result = face3D.Transform(transform3D);
            after = result.GetInternalEdge3Ds()?.Count ?? 0;
            areaAfter = result.GetArea();
            return result;
        }

        public static IEnumerable<object[]> HoleKinds()
        {
            foreach (object[] motion in Motions())
            {
                yield return new object[] { "rectangle", motion[0] };
                yield return new object[] { "triangle", motion[0] };
                yield return new object[] { "two holes", motion[0] };
            }
        }

        private static IClosedPlanar3D[] Loops(string kind)
        {
            switch (kind)
            {
                case "rectangle":
                    // Rectangle3D hole 1.0 x 0.5 m at x 0.7..1.7, z 1.2..1.7 in the face plane (y = 0).
                    Plane plane = new Plane(new Point3D(0, 0, 0), new Vector3D(1, 0, 0), new Vector3D(0, 0, 1));
                    return new IClosedPlanar3D[] { Outer(), new Rectangle3D(plane, new Geometry.Planar.Rectangle2D(new Geometry.Planar.Point2D(0.7, 1.2), 1.0, 0.5)) };
                case "triangle":
                    return new IClosedPlanar3D[] { Outer(), new Triangle3D(new Point3D(0.5, 0, 0.5), new Point3D(2.0, 0, 0.7), new Point3D(0.9, 0, 2.2)) };
                case "two holes":
                    return new IClosedPlanar3D[] { Outer(), Loop(0.3, 0, 0.3, 1.0, 0, 0.3, 1.0, 0, 1.1, 0.3, 0, 1.1), Loop(1.6, 0, 1.5, 2.7, 0, 1.5, 2.7, 0, 2.6, 1.6, 0, 2.6) };
            }
            throw new ArgumentException(kind);
        }

        [Theory]
        [MemberData(nameof(HoleKinds))]
        public void Transform_OtherHoleKinds_KeepHolesAndArea(string kind, string motion)
        {
            Transform3D transform3D = Get(motion);
            ApplyAndCountHoles(Loops(kind), transform3D, out int before, out int after, out double areaBefore, out double areaAfter);

            Assert.True(before > 0);
            Assert.Equal(before, after);
            // Area scales with the in-plane area factor |M a x M b| of the face spanned by a = +X, b = +Z.
            double areaFactor = new Vector3D(1, 0, 0).Transform(transform3D).CrossProduct(new Vector3D(0, 0, 1).Transform(transform3D)).Length;
            // Two or more holes go through Face2D.Create's Polygon2D union, which rounds non-axis-aligned vertices at
            // about 1e-6 m (observed 1.6e-6 m2 under Ry 30deg); single holes are exact to 1e-6.
            Assert.Equal(areaBefore * areaFactor, areaAfter, kind == "two holes" ? 5 : 6);
        }

        [Fact]
        public void Transform_RotatedRectangleHoleWithNonUniformScale_MapsEachCorner()
        {
            double diagonal = System.Math.Sqrt(0.5);
            Plane plane = new Plane(new Point3D(0, 0, 0), new Vector3D(1, 0, 0), new Vector3D(0, 1, 0));
            Geometry.Planar.Rectangle2D hole = new Geometry.Planar.Rectangle2D(
                new Geometry.Planar.Point2D(2, 1.5), 1, 0.5, new Geometry.Planar.Vector2D(-diagonal, diagonal));
            Polygon3D outer = Loop(0, 0, 0, 5, 0, 0, 5, 5, 0, 0, 5, 0);
            Face3D face = Face3D.Create(new IClosedPlanar3D[] { outer, new Rectangle3D(plane, hole) });
            Rectangle3D rectangle = Assert.IsType<Rectangle3D>(Assert.Single(face.GetInternalEdge3Ds()));

            List<Point3D> expected = rectangle.GetPoints().ConvertAll(p => new Point3D(2 * p.X, 0.5 * p.Y, p.Z));
            Face3D result = face.Transform(Transform3D.GetScale(2, 0.5, 1));

            Assert.NotNull(result);
            ISegmentable3D transformedHole = Assert.IsAssignableFrom<ISegmentable3D>(Assert.Single(result.GetInternalEdge3Ds()));
            Assert.Equal(24.5, result.GetArea(), 9);
            Assert.True(SameVertexSet(transformedHole.GetPoints(), expected, Tol));
        }

        /// <summary>Observation: a door-like hole touching the outer edge. Records what Face3D.Create keeps and asserts Transform does not change it.</summary>
        [Theory]
        [MemberData(nameof(Motions))]
        public void Transform_DoorTouchingOuterEdge_HoleCountUnchanged(string motion)
        {
            IClosedPlanar3D[] loops = { Outer(), Loop(1, 0, 0, 2, 0, 0, 2, 0, 2.1, 1, 0, 2.1) };
            ApplyAndCountHoles(loops, Get(motion), out int before, out int after, out double areaBefore, out double areaAfter);
            Assert.Equal(before, after);
        }
    }
}
