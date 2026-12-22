// SPDX-License-Identifier: LGPL-3.0-or-later
// Copyright (c) 2020–2026 Michal Dengusiak & Jakub Ziolkowski and contributors

using SAM.Geometry.Spatial;
using SAM.Math;
using System.Collections.Generic;
using Xunit;

namespace SAM.Tests
{
    /// <summary>
    /// Transform3D.GetRotation(axis, angle) and its origin overload must return a proper rotation for every axis.
    /// The general method turns the opposite way to GetRotationX/Y/Z for the same angle. That handedness is existing
    /// behaviour, so it is pinned here rather than changed.
    /// </summary>
    public class Transform3DRotationTests
    {
        private const double Tol = 1e-9;

        // Axes are deliberately not all unit length: GetRotation normalises its axis.
        private static readonly double[][] Axes =
        {
            new double[] { 1, 0, 0 },
            new double[] { 0, 1, 0 },
            new double[] { 0, 0, 1 },
            new double[] { 0, -1, 0 },
            new double[] { 1, 1, 0 },
            new double[] { 1, 0, 1 },
            new double[] { 0, 1, 1 },
            new double[] { 1, 2, 3 },
            new double[] { -2, 0.5, 1 },
        };

        private static readonly double[] Degrees = { 0, 1, 30, 90, 180, 270, -45 };

        private static readonly Point3D[] Points =
        {
            new Point3D(0, 0, 0),
            new Point3D(1, 0, 0),
            new Point3D(0, 2, 0),
            new Point3D(0, 0, 3),
            new Point3D(1.3, -2.7, 0.4),
            new Point3D(-5.1, 0.6, 7.2),
        };

        public static IEnumerable<object[]> Rotations()
        {
            foreach (double[] axis in Axes)
            {
                foreach (double degrees in Degrees)
                {
                    yield return new object[] { axis[0], axis[1], axis[2], degrees };
                }
            }
        }

        public static IEnumerable<object[]> Angles()
        {
            foreach (double degrees in Degrees)
            {
                yield return new object[] { degrees };
            }
        }

        private static double Radians(double degrees) => degrees * System.Math.PI / 180;

        private static void AssertEqual(Matrix4D expected, Matrix4D actual)
        {
            for (int row = 0; row < 4; row++)
            {
                for (int column = 0; column < 4; column++)
                {
                    double difference = System.Math.Abs(expected[row, column] - actual[row, column]);
                    Assert.True(difference <= Tol, $"[{row},{column}] expected {expected[row, column]}, actual {actual[row, column]}");
                }
            }
        }

        private static double Determinant(Matrix4D m)
        {
            return m[0, 0] * (m[1, 1] * m[2, 2] - m[1, 2] * m[2, 1])
                 - m[0, 1] * (m[1, 0] * m[2, 2] - m[1, 2] * m[2, 0])
                 + m[0, 2] * (m[1, 0] * m[2, 1] - m[1, 1] * m[2, 0]);
        }

        private static void AssertPreservesDistancesAndAngles(Transform3D transform3D)
        {
            foreach (Point3D a in Points)
            {
                Point3D a_New = a.Transform(transform3D);
                foreach (Point3D b in Points)
                {
                    Point3D b_New = b.Transform(transform3D);
                    Assert.Equal(a.Distance(b), a_New.Distance(b_New), Tol);

                    foreach (Point3D c in Points)
                    {
                        // Equal dot products of edges sharing a vertex, with equal lengths, mean equal angles.
                        Point3D c_New = c.Transform(transform3D);
                        Assert.Equal(new Vector3D(a, b).DotProduct(new Vector3D(a, c)), new Vector3D(a_New, b_New).DotProduct(new Vector3D(a_New, c_New)), 1e-8);
                    }
                }
            }
        }

        [Theory]
        [MemberData(nameof(Rotations))]
        public void GetRotation_PreservesDistancesAndAngles(double x, double y, double z, double degrees)
        {
            AssertPreservesDistancesAndAngles(Transform3D.GetRotation(new Vector3D(x, y, z), Radians(degrees)));
        }

        [Theory]
        [MemberData(nameof(Rotations))]
        public void GetRotation_DeterminantIsOne(double x, double y, double z, double degrees)
        {
            Assert.Equal(1, Determinant(Transform3D.GetRotation(new Vector3D(x, y, z), Radians(degrees)).Matrix4D), Tol);
        }

        [Theory]
        [MemberData(nameof(Rotations))]
        public void GetRotation_AxisMapsToItself(double x, double y, double z, double degrees)
        {
            Point3D point3D = new Point3D(x, y, z).Transform(Transform3D.GetRotation(new Vector3D(x, y, z), Radians(degrees)));

            Assert.Equal(x, point3D.X, Tol);
            Assert.Equal(y, point3D.Y, Tol);
            Assert.Equal(z, point3D.Z, Tol);
        }

        [Theory]
        [MemberData(nameof(Rotations))]
        public void GetRotation_ThenOppositeAngle_IsIdentity(double x, double y, double z, double degrees)
        {
            Vector3D axis = new Vector3D(x, y, z);
            Transform3D transform3D = Transform3D.GetRotation(axis, -Radians(degrees)) * Transform3D.GetRotation(axis, Radians(degrees));

            AssertEqual(Matrix4D.GetIdentity(), transform3D.Matrix4D);
        }

        /// <summary>Rodrigues' formula, p cos + (p x k) sin + k (k . p)(1 - cos), written with the method's own handedness.</summary>
        [Theory]
        [MemberData(nameof(Rotations))]
        public void GetRotation_MatchesRodrigues(double x, double y, double z, double degrees)
        {
            double angle = Radians(degrees);
            double cos = System.Math.Cos(angle);
            double sin = System.Math.Sin(angle);
            double length = System.Math.Sqrt(x * x + y * y + z * z);
            double kx = x / length, ky = y / length, kz = z / length;

            Transform3D transform3D = Transform3D.GetRotation(new Vector3D(x, y, z), angle);
            foreach (Point3D p in Points)
            {
                double dot = kx * p.X + ky * p.Y + kz * p.Z;
                Point3D actual = p.Transform(transform3D);

                Assert.Equal(p.X * cos + (p.Y * kz - p.Z * ky) * sin + kx * dot * (1 - cos), actual.X, Tol);
                Assert.Equal(p.Y * cos + (p.Z * kx - p.X * kz) * sin + ky * dot * (1 - cos), actual.Y, Tol);
                Assert.Equal(p.Z * cos + (p.X * ky - p.Y * kx) * sin + kz * dot * (1 - cos), actual.Z, Tol);
            }
        }

        [Theory]
        [MemberData(nameof(Rotations))]
        public void GetRotation_AboutOrigin_IsRotationThatFixesTheAxisLine(double x, double y, double z, double degrees)
        {
            Point3D origin = new Point3D(1.5, -2, 4);
            Transform3D transform3D = Transform3D.GetRotation(origin, new Vector3D(x, y, z), Radians(degrees));

            AssertPreservesDistancesAndAngles(transform3D);
            Assert.True(origin.Transform(transform3D).Distance(origin) <= Tol, "origin");

            Point3D onAxis = new Point3D(origin.X + 2 * x, origin.Y + 2 * y, origin.Z + 2 * z);
            Assert.True(onAxis.Transform(transform3D).Distance(onAxis) <= Tol, "point on axis");
        }

        // The next three tests pin the existing handedness: GetRotation(axis, angle) equals the axis-specific method
        // at -angle. X and Z behaved this way before the Y-term sign fix and must not change.

        [Theory]
        [MemberData(nameof(Angles))]
        public void GetRotation_WorldX_EqualsGetRotationXOfOppositeAngle(double degrees)
        {
            AssertEqual(Transform3D.GetRotationX(-Radians(degrees)).Matrix4D, Transform3D.GetRotation(Vector3D.WorldX, Radians(degrees)).Matrix4D);
        }

        [Theory]
        [MemberData(nameof(Angles))]
        public void GetRotation_WorldY_EqualsGetRotationYOfOppositeAngle(double degrees)
        {
            AssertEqual(Transform3D.GetRotationY(-Radians(degrees)).Matrix4D, Transform3D.GetRotation(Vector3D.WorldY, Radians(degrees)).Matrix4D);
        }

        [Theory]
        [MemberData(nameof(Angles))]
        public void GetRotation_WorldZ_EqualsGetRotationZOfOppositeAngle(double degrees)
        {
            AssertEqual(Transform3D.GetRotationZ(-Radians(degrees)).Matrix4D, Transform3D.GetRotation(Vector3D.WorldZ, Radians(degrees)).Matrix4D);
        }
    }
}
