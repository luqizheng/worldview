using System;
using System.Collections.Generic;
using WorldView.Presentation.Scene;

namespace WorldView.Presentation.Text;

/// <summary>
/// Deterministic V1 map-space anchor policy (pra04-label-anchor-v1):
/// point → the point position; line → the arc-length midpoint of the longest part (lowest part
/// index wins ties); polygon → the centre of the first (exterior) ring's bounds. Anchor values
/// stay binary64 map coordinates; viewport transform happens later in logical-pixel layout.
/// </summary>
public static class MapLabelAnchorPolicy
{
    public static bool TryGetAnchor(SceneContentItem item, out double anchorX, out double anchorY)
    {
        ArgumentNullException.ThrowIfNull(item);
        switch (item)
        {
            case ScenePointItem point:
                anchorX = point.Position.X;
                anchorY = point.Position.Y;
                return double.IsFinite(anchorX) && double.IsFinite(anchorY);

            case SceneLineItem line:
                return TryGetLineMidpoint(line, out anchorX, out anchorY);

            case ScenePolygonItem polygon:
                return TryGetPolygonCenter(polygon, out anchorX, out anchorY);

            default:
                anchorX = 0;
                anchorY = 0;
                return false;
        }
    }

    private static bool TryGetLineMidpoint(SceneLineItem line, out double anchorX, out double anchorY)
    {
        anchorX = 0;
        anchorY = 0;
        var bestLength = -1.0;
        var bestIndex = -1;
        for (var i = 0; i < line.Parts.Count; i++)
        {
            var length = PolylineLength(line.Parts[i]);
            if (!double.IsFinite(length))
                return false;
            if (length > bestLength)
            {
                bestLength = length;
                bestIndex = i;
            }
        }

        if (bestIndex < 0 || bestLength <= 0)
            return false;

        var vertices = line.Parts[bestIndex].Vertices;
        var half = bestLength / 2.0;
        var traversed = 0.0;
        for (var i = 0; i + 1 < vertices.Count; i++)
        {
            var a = vertices[i];
            var b = vertices[i + 1];
            var segment = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
            if (segment == 0)
                continue;
            if (traversed + segment >= half)
            {
                var t = (half - traversed) / segment;
                if (t < 0) t = 0;
                if (t > 1) t = 1;
                anchorX = a.X + (b.X - a.X) * t;
                anchorY = a.Y + (b.Y - a.Y) * t;
                return double.IsFinite(anchorX) && double.IsFinite(anchorY);
            }

            traversed += segment;
        }

        var last = vertices[vertices.Count - 1];
        anchorX = last.X;
        anchorY = last.Y;
        return double.IsFinite(anchorX) && double.IsFinite(anchorY);
    }

    private static double PolylineLength(ScenePolyline polyline)
    {
        var vertices = polyline.Vertices;
        var total = 0.0;
        for (var i = 0; i + 1 < vertices.Count; i++)
        {
            var dx = vertices[i + 1].X - vertices[i].X;
            var dy = vertices[i + 1].Y - vertices[i].Y;
            total += Math.Sqrt(dx * dx + dy * dy);
        }

        return total;
    }

    private static bool TryGetPolygonCenter(ScenePolygonItem polygon, out double anchorX, out double anchorY)
    {
        anchorX = 0;
        anchorY = 0;
        if (polygon.Polygons.Count == 0 || polygon.Polygons[0].Rings.Count == 0)
            return false;
        var ring = polygon.Polygons[0].Rings[0];
        var minX = double.PositiveInfinity;
        var minY = double.PositiveInfinity;
        var maxX = double.NegativeInfinity;
        var maxY = double.NegativeInfinity;
        foreach (var point in ring.Vertices)
        {
            if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
                return false;
            minX = Math.Min(minX, point.X);
            minY = Math.Min(minY, point.Y);
            maxX = Math.Max(maxX, point.X);
            maxY = Math.Max(maxY, point.Y);
        }

        anchorX = minX / 2 + maxX / 2;
        anchorY = minY / 2 + maxY / 2;
        return double.IsFinite(anchorX) && double.IsFinite(anchorY);
    }
}