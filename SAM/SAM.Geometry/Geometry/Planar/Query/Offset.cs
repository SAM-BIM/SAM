// SPDX-License-Identifier: LGPL-3.0-or-later
// Copyright (c) 2020–2026 Michal Dengusiak & Jakub Ziolkowski and contributors

//using ClipperLib;
using NetTopologySuite.Algorithm.Locate;
using NetTopologySuite.Geometries;
using NetTopologySuite.Geometries.Utilities;
using NetTopologySuite.Noding.Snapround;
using NetTopologySuite.Operation.Buffer;
using NetTopologySuite.Operation.Overlay;
using NetTopologySuite.Operation.OverlayNG;
using NetTopologySuite.Operation.Polygonize;
using SAM.Core;
using SAM.Geometry.Spatial;
using System.Collections.Generic;
using System.Linq;

namespace SAM.Geometry.Planar
{
    public static partial class Query
    {
        /// <summary>
        /// Offsets the edges of a face in its own plane. A positive offset grows the material: the external edge moves out
        /// and every hole closes in by the same distance. A negative offset shrinks the material: the external edge moves in
        /// and every hole opens up.
        /// </summary>
        /// <param name="face2D">Face2D to offset.</param>
        /// <param name="offset">Offset distance, positive to grow the face and negative to shrink it.</param>
        /// <param name="includeExternalEdge">False leaves the external edge where it is.</param>
        /// <param name="includeInternalEdges">False leaves the holes where they are; the interior of each hole is then also returned as a face of its own.</param>
        /// <param name="tolerance">Distance tolerance.</param>
        /// <returns>
        /// The faces of the offset material. A hole that closes completely is dropped, holes that meet become one and a hole
        /// that reaches the external edge cuts it. An external edge that closes on itself encloses a new hole, and a hole that
        /// closes on itself encloses an island. A spike without width in an edge is left out. Null when an edge cannot be
        /// offset (for example it crosses itself), when an opening which is still there cannot be kept, or when nothing is left of
        /// the face; the original face is never returned in place of a result.
        /// </returns>
        public static List<Face2D> Offset(this Face2D face2D, double offset, bool includeExternalEdge = true, bool includeInternalEdges = true, double tolerance = Tolerance.MicroDistance)
        {
            if (face2D == null)
                return null;

            IClosed2D externalEdge = face2D.ExternalEdge2D;
            if (externalEdge == null)
                return null;

            List<IClosed2D> internalEdges = face2D.InternalEdge2Ds ?? new List<IClosed2D>();
            List<IClosed2D> edges = new List<IClosed2D>();

            //Regions enclosed by the external edge
            List<Polygon> polygons_External = null;
            if (includeExternalEdge)
            {
                polygons_External = OffsetPolygons(Create.Polygon2D(externalEdge), offset, tolerance);
                if (polygons_External == null || polygons_External.Count == 0)
                    return null;

                polygons_External.ForEach(x => edges.AddRange(x.ToSAM_Polygon2Ds(tolerance)));
            }
            else
            {
                polygons_External = new List<Polygon>() { new Polygon(externalEdge.ToNTS(tolerance)) };
                edges.Add(externalEdge);
            }

            //Regions of the holes
            List<Polygon> polygons_Internal = new List<Polygon>();
            foreach (IClosed2D internalEdge in internalEdges)
            {
                if (!includeInternalEdges)
                {
                    edges.Add(internalEdge);
                    continue;
                }

                //Hole moves against the external edge. Null: hole could not be offset, empty: hole is closed
                List<Polygon> polygons = OffsetPolygons(Create.Polygon2D(internalEdge), -offset, tolerance);
                if (polygons == null)
                    return null;

                polygons_Internal.AddRange(polygons);
                polygons.ForEach(x => edges.AddRange(x.ToSAM_Polygon2Ds(tolerance)));
            }

            List<Face2D> result = Create.Face2Ds(edges) ?? new List<Face2D>();

            //Face2Ds returns every region bounded by the edges: keep only regions of the material
            result.RemoveAll(x =>
            {
                Coordinate coordinate = x.ToNTS(Tolerance.MicroDistance).InteriorPoint.Coordinate;
                if (polygons_Internal.Exists(y => Inside(y, coordinate)))
                    return true;

                return !polygons_External.Exists(y => Inside(y, coordinate)) && !(!includeInternalEdges && internalEdges.Exists(y => y.Inside(coordinate.ToSAM(), tolerance)));
            });

            //Opening which is still there must not come back as material: Face2D leaves out a hole when it finds no internal point for it
            List<Polygon> holes = includeInternalEdges ? polygons_Internal : internalEdges.ConvertAll(x => new Polygon(x.ToNTS(tolerance)));
            List<Polygon> openings = new List<Polygon>(holes);
            polygons_External.ForEach(x => openings.AddRange(x.InteriorRings.Select(y => new Polygon((LinearRing)y))));

            foreach (Polygon opening in openings)
            {
                int index = IndexOfFilled(opening, result, tolerance);
                if (index == -1)
                    continue;

                //Null: opening is a sliver which has no outline of its own any more
                Polygon2D polygon2D = ((LinearRing)opening.ExteriorRing).ToSAM(Tolerance.MicroDistance);
                if (polygon2D == null)
                    continue;

                if (openings.Exists(x => x != opening && x.Intersects(opening)) || !result[index].ToNTS(Tolerance.MicroDistance).Contains(opening))
                {
                    result = null;
                    break;
                }

                result[index] = Geometry.Planar.Face2D.Create(result[index], polygon2D);
            }

            //Edges which should meet can miss each other by the rounding of their points, and a region between them is then lost or
            //filled above. The same regions by overlay show it, and replace the result only then
            List<Polygon> regions = Regions(polygons_External, holes, !includeInternalEdges);
            if (regions != null)
            {
                double area = regions.Sum(x => x.Area);
                double area_Tolerance = 2 * System.Math.Max(tolerance, Tolerance.Distance) * (polygons_External.Sum(x => x.Length) + holes.Sum(x => x.Length));

                if (result == null || System.Math.Abs(result.Sum(x => x.GetArea()) - area) > area_Tolerance)
                {
                    result = regions.ConvertAll(x => WithoutSlivers(x, tolerance)?.ToSAM(Tolerance.MicroDistance));
                    result.RemoveAll(x => x == null);

                    if (System.Math.Abs(result.Sum(x => x.GetArea()) - area) > area_Tolerance)
                        return null;
                }
            }

            return result == null || result.Count == 0 ? null : result;
        }

        /// <summary>
        /// Calculates the material by overlay: external regions without the holes.
        /// </summary>
        /// <param name="interiors">True adds the interior of each hole, divided where an external region ends.</param>
        /// <returns>Regions; null when they cannot be calculated.</returns>
        private static List<Polygon> Regions(List<Polygon> polygons_External, List<Polygon> holes, bool interiors)
        {
            if (polygons_External.Exists(x => !x.IsValid) || holes.Exists(x => !x.IsValid))
                return null;

            try
            {
                NetTopologySuite.Geometries.Geometry external = OverlayNGRobust.Union(polygons_External);

                NetTopologySuite.Geometries.Geometry material = external;
                if (holes.Count != 0)
                    material = OverlayNGRobust.Overlay(external, OverlayNGRobust.Union(holes), SpatialFunction.Difference);

                List<NetTopologySuite.Geometries.Geometry> geometries = new List<NetTopologySuite.Geometries.Geometry>() { material };
                if (interiors)
                {
                    foreach (Polygon hole in holes)
                    {
                        geometries.Add(OverlayNGRobust.Overlay(hole, external, SpatialFunction.Intersection));
                        geometries.Add(OverlayNGRobust.Overlay(hole, external, SpatialFunction.Difference));
                    }
                }

                return geometries.SelectMany(x => PolygonExtracter.GetPolygons(x)).Cast<Polygon>().ToList();
            }
            catch (TopologyException)
            {
                return null;
            }
        }

        /// <summary>
        /// Leaves out holes which are only as wide as the rounding of the points.
        /// </summary>
        /// <returns>Polygon; null when the polygon itself is not wider than that.</returns>
        private static Polygon WithoutSlivers(Polygon polygon, double tolerance)
        {
            tolerance = System.Math.Max(tolerance, Tolerance.Distance);
            if (polygon.Buffer(-tolerance).IsEmpty)
                return null;

            return new Polygon((LinearRing)polygon.ExteriorRing, polygon.InteriorRings.Cast<LinearRing>().Where(x => !new Polygon(x).Buffer(-tolerance).IsEmpty).ToArray());
        }

        private static bool Inside(Polygon polygon, Coordinate coordinate)
        {
            return SimplePointInAreaLocator.Locate(coordinate, polygon) == NetTopologySuite.Geometries.Location.Interior;
        }

        /// <summary>
        /// Finds a face which covers an opening wider than the distance tolerance and is not the interior of that opening.
        /// </summary>
        private static int IndexOfFilled(Polygon opening, List<Face2D> face2Ds, double tolerance)
        {
            tolerance = System.Math.Max(tolerance, Tolerance.Distance);
            if (!opening.IsValid || opening.Buffer(-tolerance / 2).IsEmpty)
                return -1;

            Coordinate coordinate = opening.InteriorPoint.Coordinate;
            return face2Ds.FindIndex(x =>
            {
                Polygon polygon = x.ToNTS(Tolerance.MicroDistance);
                return polygon.Area > opening.Area + (tolerance * opening.Length) && Inside(polygon, coordinate);
            });
        }

        /// <summary>
        /// Outline of the region enclosed by a line which touches or crosses itself. Spike without width encloses nothing, so it is
        /// left out and the region stays as it is.
        /// </summary>
        /// <returns>Outline; null when the line does not enclose exactly one region wider than the distance tolerance.</returns>
        private static LinearRing Outline(LinearRing linearRing, double tolerance)
        {
            tolerance = System.Math.Max(tolerance, Tolerance.Distance);

            Polygon polygon = new Polygon(linearRing);
            NetTopologySuite.Geometries.Geometry geometry = GeometryFixer.Fix(polygon);

            Polygon result = null;
            for (int i = 0; i < geometry.NumGeometries; i++)
            {
                if (geometry.GetGeometryN(i) is not Polygon polygon_Temp || polygon_Temp.Buffer(-tolerance / 2).IsEmpty)
                    continue;

                if (result != null)
                    return null;

                result = polygon_Temp;
            }

            //Line which crosses itself goes round a part of the region the other way or twice: area by the line is then not the area of the region
            if (result == null || result.NumInteriorRings != 0 || System.Math.Abs(result.Area - polygon.Area) > tolerance * linearRing.Length)
                return null;

            return result.ExteriorRing as LinearRing;
        }

        /// <summary>
        /// Only a sub-tolerance sliver may disappear before validation. A large offset cannot excuse a crossing.
        /// </summary>
        private static bool IsSliver(LinearRing linearRing, double tolerance, double distance)
        {
            return GeometryFixer.Fix(new Polygon(linearRing)).Buffer(-System.Math.Min(distance, System.Math.Max(tolerance, Tolerance.Distance) / 2)).IsEmpty;
        }

        /// <summary>
        /// Offsets a closed outline and returns the regions it encloses afterwards, each with its own holes (a growing concave
        /// outline can close on itself and enclose a region which is not part of it).
        /// </summary>
        /// <returns>Regions; empty when a shrinking outline has disappeared; null when the outline cannot be offset.</returns>
        private static List<Polygon> OffsetPolygons(Polygon2D polygon2D, double offset, double tolerance)
        {
            LineString lineString = (polygon2D as ISegmentable2D)?.ToNTS(tolerance);
            if (lineString is not LinearRing linearRing)
                return null;

            if (!new Polygon(linearRing).IsValid)
            {
                if (offset < 0 && IsSliver(linearRing, tolerance, -offset))
                    return new List<Polygon>();

                lineString = Outline(linearRing, tolerance);
                if (lineString == null)
                    return null;
            }

            List<LineString> lineStrings = OffsetLineStrings(lineString, offset, JoinStyle.Mitre, EndCapStyle.Square, tolerance, out NetTopologySuite.Geometries.Geometry geometry, out NetTopologySuite.Geometries.Geometry geometry_Offset);

            //Offset has been calculated and there is nothing left
            if (offset < 0 && geometry_Offset != null && geometry_Offset.IsEmpty)
                return new List<Polygon>();

            List<Polygon> result = new List<Polygon>();
            if (lineStrings != null && lineStrings.Count != 0)
            {
                result = lineStrings.ConvertAll(x => x.ToSAM()).Segment2Ds().ToNTS_Polygons(tolerance) ?? result;

                //Offset lines are all at the offset distance from the outline: a growing region contains the outline, a shrinking one is inside it
                result.RemoveAll(x => offset < 0 ? !Inside((Polygon)geometry, x.InteriorPoint.Coordinate) : !x.Intersects(geometry));
            }

            //No calculated offset
            if (geometry_Offset == null)
                return result.Count == 0 ? null : result;

            //Region lost above (ToNTS_Polygons leaves out areas below tolerance) is taken from the calculated offset, unless it is narrower than the distance tolerance
            for (int i = 0; i < geometry_Offset.NumGeometries; i++)
            {
                if (geometry_Offset.GetGeometryN(i) is not Polygon polygon || result.Exists(x => Inside(x, polygon.InteriorPoint.Coordinate)))
                    continue;

                if (!polygon.Buffer(-tolerance / 2).IsEmpty)
                    result.Add(polygon);
            }

            //Region which is only as wide as the rounding of the points has disappeared
            if (offset < 0)
                result.RemoveAll(x => x.Buffer(-System.Math.Max(tolerance, Tolerance.Distance)).IsEmpty);

            //Only a shrinking outline can disappear
            return result.Count == 0 && offset >= 0 ? null : result;
        }

        public static List<Polygon2D> Offset(this Polygon2D polygon2D, double offset, double tolerance = Tolerance.MicroDistance)
        {
            if (polygon2D == null)
                return null;

            //return Offset(polygon2D.Points, offset, JoinType.jtMiter, EndType.etClosedPolygon, tolerance)?.ConvertAll(x => new Polygon2D(x));

            return Offset(polygon2D, offset, JoinStyle.Mitre, EndCapStyle.Square, tolerance);
        }

        public static List<Polygon2D> Offset(this Polyline2D polyline2D, double offset, double tolerance = Tolerance.MicroDistance)
        {
            if (polyline2D == null)
                return null;

            //EndType endType = EndType.etOpenSquare;
            //if (polyline2D.IsClosed())
            //    endType = EndType.etClosedPolygon;

            //return Offset(polyline2D.Points, offset, JoinType.jtMiter, endType, tolerance).ConvertAll(x => new Polygon2D(x));

            return Offset(polyline2D, offset, JoinStyle.Mitre, EndCapStyle.Square, tolerance);
        }

        public static Triangle2D Offset(Triangle2D triangle2D, double offset, double tolerance = Tolerance.MicroDistance)
        {
            if (triangle2D == null)
            {
                return null;
            }

            List<Polygon2D> polygon2Ds = Offset(triangle2D, offset, JoinStyle.Mitre, EndCapStyle.Square, tolerance);
            if (polygon2Ds == null || polygon2Ds.Count == 0)
            {
                return null;
            }

            List<Point2D> point2Ds = polygon2Ds[0].GetPoints();
            if (point2Ds == null || point2Ds.Count < 3)
            {
                return null;
            }

            return new Triangle2D(point2Ds[0], point2Ds[1], point2Ds[2]);

            //List<List<Point2D>> point2DsList =  Offset(triangle2D.GetPoints(), offset, JoinType.jtMiter, EndType.etClosedPolygon, tolerance);
            //if(point2DsList == null)
            //{
            //    return null;
            //}

            //point2DsList.RemoveAll(x => x == null || x.Count < 3);
            //if(point2DsList.Count == 0)
            //{
            //    return null;
            //}

            //if (point2DsList.Count > 1)
            //{
            //    point2DsList.Sort((x, y) => Area(y).CompareTo(Area(x)));

            //}

            //return new Triangle2D(point2DsList[0][0], point2DsList[0][1], point2DsList[0][2]);
        }

        public static BoundingBox2D Offset(BoundingBox2D boundingBox2D, double offset, double tolerance = Tolerance.MicroDistance)
        {
            if (boundingBox2D == null)
            {
                return null;
            }

            List<Polygon2D> polygon2Ds = Offset(boundingBox2D, offset, JoinStyle.Mitre, EndCapStyle.Square, tolerance);
            if (polygon2Ds == null || polygon2Ds.Count == 0)
            {
                return null;
            }

            List<Point2D> point2Ds = polygon2Ds[0].GetPoints();
            if (point2Ds == null || point2Ds.Count < 4)
            {
                return null;
            }

            return new BoundingBox2D(point2Ds);

            //List<List<Point2D>> point2DsList = Offset(boundingBox2D.GetPoints(), offset, JoinType.jtMiter, EndType.etClosedPolygon, tolerance);
            //if (point2DsList == null)
            //{
            //    return null;
            //}

            //point2DsList.RemoveAll(x => x == null || x.Count < 3);
            //if (point2DsList.Count == 0)
            //{
            //    return null;
            //}

            //if (point2DsList.Count > 1)
            //{
            //    point2DsList.Sort((x, y) => Area(y).CompareTo(Area(x)));

            //}

            //return new BoundingBox2D(point2DsList[0]);
        }

        public static Rectangle2D Offset(Rectangle2D rectangle2D, double offset, double tolerance = Tolerance.MicroDistance)
        {
            if (rectangle2D == null)
            {
                return null;
            }

            List<Polygon2D> polygon2Ds = Offset(rectangle2D, offset, JoinStyle.Mitre, EndCapStyle.Square, tolerance);
            if (polygon2Ds == null || polygon2Ds.Count == 0)
            {
                return null;
            }

            List<Point2D> point2Ds = polygon2Ds[0].GetPoints();
            if (point2Ds == null || point2Ds.Count < 4)
            {
                return null;
            }

            return Create.Rectangle2D(point2Ds);

            //List<List<Point2D>> point2DsList = Offset(rectangle2D.GetPoints(), offset, JoinType.jtMiter, EndType.etClosedPolygon, tolerance);
            //if (point2DsList == null)
            //{
            //    return null;
            //}

            //point2DsList.RemoveAll(x => x == null || x.Count < 3);
            //if (point2DsList.Count == 0)
            //{
            //    return null;
            //}

            //if (point2DsList.Count > 1)
            //{
            //    point2DsList.Sort((x, y) => Area(y).CompareTo(Area(x)));

            //}

            //return Create.Rectangle2D(point2DsList[0]);
        }

        public static Circle2D Offset(Circle2D circle2D, double offset)
        {
            return new Circle2D(circle2D.Center, System.Math.Abs(circle2D.Radius + offset));
        }

        public static Ellipse2D Offset(Ellipse2D ellipse2D, double offset)
        {
            return new Ellipse2D(ellipse2D.Center, System.Math.Abs(ellipse2D.Width + offset), System.Math.Abs(ellipse2D.Height + offset), ellipse2D.HeightDirection);
        }

        public static List<Polygon2D> Offset(this Polygon2D polygon2D, double offset, bool inside, double tolerance = Tolerance.Distance)
        {
            if (inside && offset > 0)
                offset = -offset;

            return Offset(polygon2D, offset, tolerance);
        }

        //public static List<Polygon2D> Offset(this ISegmentable2D segmentable2D, double offset, JoinType joinType, EndType endType, double tolerance = Tolerance.MicroDistance)
        //{
        //    if (segmentable2D == null)
        //        return null;

        //    List<IntPoint> intPoints = segmentable2D.ToClipper(tolerance);
        //    if (intPoints == null)
        //        return null;

        //    ClipperOffset clipperOffset = new ClipperOffset();
        //    clipperOffset.AddPath(intPoints, joinType, endType);
        //    List<List<IntPoint>> intPointList = new List<List<IntPoint>>();
        //    clipperOffset.Execute(ref intPointList, offset / tolerance);

        //    if (intPointList == null)
        //        return null;

        //    return intPointList.ConvertAll(x => new Polygon2D(x.ToSAM(tolerance)));
        //}

        //public static List<List<Point2D>> Offset(this IEnumerable<Point2D> point2Ds, double offset, JoinType joinType, EndType endType, double tolerance = Tolerance.MicroDistance)
        //{
        //    List<IntPoint> intPoints = point2Ds?.ToClipper(tolerance);
        //    if (intPoints == null)
        //        return null;

        //    ClipperOffset clipperOffset = new ClipperOffset();
        //    clipperOffset.AddPath(intPoints, joinType, endType);
        //    List<List<IntPoint>> intPointList = new List<List<IntPoint>>();
        //    clipperOffset.Execute(ref intPointList, offset / tolerance);

        //    if (intPointList == null)
        //        return null;

        //    return intPointList.ConvertAll(x => x.ToSAM(tolerance));
        //}

        public static List<Polygon2D> Offset(this ISegmentable2D segmentable2D, double offset, JoinStyle joinStyle, EndCapStyle endCapStyle, double tolerance = Tolerance.MicroDistance)
        {
            LineString lineString = segmentable2D.ToNTS(tolerance);
            if (lineString == null)
            {
                return null;
            }

            List<LineString> lineStrings = OffsetLineStrings(lineString, offset, joinStyle, endCapStyle, tolerance, out NetTopologySuite.Geometries.Geometry _, out NetTopologySuite.Geometries.Geometry _);
            if (lineStrings == null || lineStrings.Count == 0)
            {
                return null;
            }

            List<Polygon2D> result = new List<Polygon2D>();

            List<Segment2D> segment2Ds = lineStrings.ConvertAll(x => x.ToSAM())?.Segment2Ds();
            List<Polygon> polygons = segment2Ds.ToNTS_Polygons(tolerance);
            if (polygons != null && polygons.Count > 0)
            {
                //Polygon2Ds by SAM -> Added 2022.09.07

                foreach (Polygon polygon in polygons)
                {
                    List<Polygon2D> polygon2Ds_Temp = polygon?.ToSAM_Polygon2Ds(tolerance);
                    if (polygon2Ds_Temp == null || polygon2Ds_Temp.Count == 0)
                    {
                        continue;
                    }

                    result.AddRange(polygon2Ds_Temp);
                }
            }
            else
            {
                //Polygon2Ds by Polygonizer

                Polygonizer polygonizer = new Polygonizer(true);
                polygonizer.Add(lineStrings.ToArray());

                IEnumerable<NetTopologySuite.Geometries.Geometry> geometries = polygonizer.GetPolygons();
                if (geometries == null)
                {
                    return null;
                }


                foreach (NetTopologySuite.Geometries.Geometry geometry_Temp in geometries)
                {
                    ISAMGeometry2D sAMGeometry2D = geometry_Temp?.ToSAM(tolerance);
                    if (sAMGeometry2D == null)
                    {
                        continue;
                    }

                    if (sAMGeometry2D is Polygon2D)
                    {
                        result.Add((Polygon2D)sAMGeometry2D);
                        continue;
                    }

                    if (sAMGeometry2D is Face2D)
                    {
                        List<IClosed2D> edge2Ds = ((Face2D)sAMGeometry2D).Edge2Ds;
                        if (edge2Ds != null)
                        {
                            foreach (IClosed2D edge2D in edge2Ds)
                            {
                                if (edge2D is ISegmentable2D)
                                {
                                    result.Add(new Polygon2D(((ISegmentable2D)edge2D).GetPoints()));
                                }
                            }
                        }
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Calculates the lines at the offset distance from the given line or closed outline.
        /// </summary>
        /// <param name="geometry">Source geometry: polygon for a closed outline; null when it is invalid.</param>
        /// <param name="geometry_Offset">Offset calculated by NetTopologySuite, empty when nothing is left; null when the calculation failed.</param>
        /// <returns>Lines, null when there are none.</returns>
        private static List<LineString> OffsetLineStrings(LineString lineString, double offset, JoinStyle joinStyle, EndCapStyle endCapStyle, double tolerance, out NetTopologySuite.Geometries.Geometry geometry, out NetTopologySuite.Geometries.Geometry geometry_Offset)
        {
            geometry_Offset = null;

            GeometryFactory geometryFactory = lineString.Factory;

            PrecisionModel precisionModel = new PrecisionModel(1 / tolerance);

            BufferParameters bufferParameters = new BufferParameters()
            {
                EndCapStyle = endCapStyle,
                JoinStyle = joinStyle
            };

            geometry = lineString;
            if (lineString is LinearRing)
            {
                geometry = new Polygon((LinearRing)lineString);
            }

            if (!geometry.IsValid)
            {
                geometry = null;
                return null;
            }

            List<LineString> lineStrings = null;

            try
            {
                NetTopologySuite.Geometries.Geometry geometry_Temp = geometry.Buffer(offset, bufferParameters);
                if (geometry_Temp.IsValid)
                {
                    geometry_Offset = geometry_Temp;
                }

                if (geometry_Temp.IsValid && !geometry_Temp.IsEmpty)
                {
                    lineStrings = new GeometryNoder(precisionModel).Node([geometry_Temp]).ToList();
                }
            }
            catch
            {
                try
                {
                    BufferCurveSetBuilder bufferCurveSetBuilder = new BufferCurveSetBuilder(geometry, offset, precisionModel, geometry.Factory.ElevationModel, bufferParameters);
                    IEnumerable<NetTopologySuite.Noding.ISegmentString> segmentStrings = segmentStrings = bufferCurveSetBuilder.GetCurves();

                    lineStrings = new List<LineString>();
                    foreach (NetTopologySuite.Noding.ISegmentString segmentString in segmentStrings)
                    {
                        NetTopologySuite.Noding.NodedSegmentString nodedSegmentString = segmentString as NetTopologySuite.Noding.NodedSegmentString;

                        if (nodedSegmentString == null)
                        {
                            continue;
                        }

                        for (int i = 0; i < nodedSegmentString.Count - 1; i++)
                        {
                            lineStrings.Add(nodedSegmentString[i].ToGeometry(geometryFactory));
                        }
                    }

                    lineStrings = new GeometryNoder(precisionModel).Node(lineStrings).ToList();
                }
                catch
                {

                }
            }

            if (lineStrings == null || lineStrings.Count == 0)
            {
                return null;
            }

            if (lineString.IsClosed)
            {
                double offset_Abs = System.Math.Abs(offset) - (tolerance * 10); // given tolerance has to be greater than input tolerance so multiply by 10

                for (int i = lineStrings.Count - 1; i >= 0; i--)
                {
                    double distance = lineStrings[i].Distance(lineString);
                    if (distance < offset_Abs)
                    {
                        lineStrings.RemoveAt(i);
                    }
                }
            }

            return lineStrings;
        }


        public static List<Polyline2D> Offset(this Polyline2D polyline2D, double offset, Orientation orientation, double tolerance = Tolerance.Distance)
        {
            return Offset(polyline2D, new double[] { offset }, orientation, tolerance);
        }

        public static List<Polygon2D> Offset(this Polygon2D polygon2D, IEnumerable<double> offsets, bool inside, bool simplify = true, bool orient = true, double tolerance = Tolerance.Distance)
        {
            if (polygon2D == null || offsets == null)
                return null;

            if (offsets.Count() < 1)
                return null;

            if (offsets.Count() == 1)
                return Offset(polygon2D, offsets.First(), inside, tolerance);

            int count = polygon2D.Count;

            List<double> offsets_Temp = new List<double>(offsets);
            double offset_Temp = offsets.Last();
            while (offsets_Temp.Count < count)
                offsets_Temp.Add(offset_Temp);

            if (offsets_Temp.TrueForAll(x => System.Math.Abs(offsets_Temp.First() - x) <= tolerance))
                return Offset(polygon2D, offsets.First(), inside, tolerance);

            if (inside)
                return Offset_Inside(polygon2D, offsets_Temp, simplify, orient, tolerance);
            else
                return Offset_Outside(polygon2D, offsets_Temp, simplify, orient, tolerance);
        }

        public static List<Polyline2D> Offset(this Polyline2D polyline2D, IEnumerable<double> offsets, Orientation orientation, double tolerance = Tolerance.Distance)
        {
            if (polyline2D == null || polyline2D.CountPoints() <= 1 || offsets == null || orientation == Geometry.Orientation.Collinear || orientation == Geometry.Orientation.Undefined)
                return null;

            int count = offsets.Count();
            if (count == 0)
                return null;

            List<Segment2D> segment2Ds_Polyline2D = polyline2D.GetSegments();
            if (segment2Ds_Polyline2D.Count == 0)
                return null;

            List<double> offsets_Temp = new List<double>(offsets);
            double offset_Temp = offsets.Last();
            while (offsets_Temp.Count < count)
                offsets_Temp.Add(offset_Temp);

            List<Segment2D> segment2Ds = new List<Segment2D>();
            for (int i = 0; i < segment2Ds_Polyline2D.Count; i++)
            {
                Segment2D segment2D = segment2Ds_Polyline2D[i];

                Vector2D vector2D = segment2D.Direction.GetPerpendicular(orientation).Unit * offsets_Temp[i];
                segment2Ds.Add(segment2D.GetMoved(vector2D));
            }

            Modify.JoinByIntersections(segment2Ds, false, tolerance);

            List<Polyline2D> result = new List<Polyline2D>() { new Polyline2D(segment2Ds) };

            return result;
        }

        private static List<Polygon2D> Offset_Inside(this Polygon2D polygon2D, List<double> offsets, bool simplify = true, bool orient = true, double tolerance = Tolerance.Distance)
        {
            Orientation orientation = polygon2D.GetOrientation();

            List<Segment2D> segment2Ds = polygon2D?.GetSegments();
            if (segment2Ds == null || segment2Ds.Count == 0)
            {
                return null;
            }

            List<Segment2D> segment2Ds_Offset = new List<Segment2D>();
            for (int i = 0; i < segment2Ds.Count; i++)
            {
                Segment2D segment2D = segment2Ds[i];

                Segment2D segment2D_Offset = segment2D.Offset(offsets[i], orientation);
                segment2D_Offset = segment2D_Offset.Join(polygon2D, tolerance);

                if (segment2D_Offset != null && segment2D_Offset.GetLength() >= tolerance)
                {
                    segment2Ds_Offset.Add(segment2D_Offset);
                }
            }

            segment2Ds_Offset = Split(segment2Ds_Offset, tolerance);
            segment2Ds_Offset.RemoveAll(x => !polygon2D.Inside(x.Mid()) && !polygon2D.On(x.Mid()));

            for (int i = 0; i < segment2Ds.Count; i++)
            {
                if (offsets[i] - Tolerance.MacroDistance < 0)
                {
                    continue;
                }

                Segment2D segment2D = segment2Ds[i];
                segment2Ds_Offset.RemoveAll(x => segment2D.On(x[0]) || segment2D.On(x[1]));
            }

            List<Polygon2D> polygon2Ds_Temp = Create.Polygon2Ds(segment2Ds_Offset, tolerance);
            if (polygon2Ds_Temp == null || polygon2Ds_Temp.Count == 0)
            {
                return null;
            }

            List<Polygon2D> polygon2Ds = new List<Polygon2D>();
            for (int i = 0; i < polygon2Ds_Temp.Count; i++)
            {
                Polygon2D polygon2D_Temp = polygon2Ds_Temp[i];

                List<Point2D> point2Ds = polygon2D_Temp.Points;
                if (point2Ds == null || point2Ds.Count < 3)
                {
                    continue;
                }

                bool remove = false;
                foreach (Point2D point2D in point2Ds)
                {
                    for (int j = 0; j < segment2Ds.Count; j++)
                    {
                        double distance = segment2Ds[j].Distance(point2D);
                        double offset = offsets[j];
                        if (distance < offset - tolerance)
                        {
                            //START ADDED 2022.09.06
                            List<Point2D> point2Ds_Closest = segment2Ds.ConvertAll(x => x.Closest(point2D));
                            Point2D point2D_Project = point2Ds_Closest[j];
                            List<int> indexes = new List<int>();
                            for (int k = 0; k < point2Ds_Closest.Count; k++)
                            {
                                if (point2Ds_Closest[k].AlmostEquals(point2D_Project, tolerance))
                                {
                                    indexes.Add(k);
                                }
                            }

                            if (indexes.Count > 1)
                            {
                                offset = indexes.ConvertAll(x => offsets[x]).Min();
                                if (distance >= offset - tolerance)
                                {
                                    continue;
                                }
                            }
                            //END ADDED 2022.09.06

                            remove = true;
                            break;
                        }
                    }

                    if (remove)
                    {
                        break;
                    }
                }

                if (remove)
                {
                    continue;
                }

                List<Segment2D> segment2Ds_Temp = IntersectionSegment2Ds(polygon2D, polygon2D_Temp, false, tolerance);
                if (segment2Ds_Temp == null || segment2Ds_Temp.Count == 0)
                {
                    polygon2Ds.Add(polygon2D_Temp);
                    continue;
                }

                remove = false;
                foreach (Segment2D Segment2Ds in segment2Ds_Temp)
                {
                    Point2D point2D = Segment2Ds.Mid();
                    int index = segment2Ds.FindIndex(x => x.On(point2D));
                    if (index == -1 || offsets[index] != 0)
                    {
                        remove = true;
                        break;
                    }
                }

                if (remove)
                {
                    continue;
                }

                polygon2Ds.Add(polygon2D_Temp);
            }

            polygon2Ds = ExternalPolygon2Ds(polygon2Ds, tolerance);
            if (polygon2Ds == null || polygon2Ds.Count == 0)
            {
                return null;
            }

            for (int i = 0; i < polygon2Ds.Count; i++)
            {
                if (simplify)
                {
                    List<Point2D> point2Ds_Simplify = SimplifyByAngle(polygon2Ds[i].GetPoints(), true, Tolerance.Angle);
                    polygon2Ds[i] = new Polygon2D(point2Ds_Simplify);
                }

                if (orient)
                {
                    polygon2Ds[i].SetOrientation(orientation);
                }
            }

            return polygon2Ds;
        }

        private static List<Polygon2D> Offset_Outside(this Polygon2D polygon2D, List<double> offsets, bool simplify = true, bool orient = true, double tolerance = Tolerance.Distance)
        {
            //TODO: Implement Outside Offset
            throw new System.Exception();
        }
    }
}
