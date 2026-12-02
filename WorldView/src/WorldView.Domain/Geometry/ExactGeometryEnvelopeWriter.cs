using System;
using System.Collections.Generic;
using System.Text.Json;
using WorldView.Domain.Maps;

namespace WorldView.Domain.Geometry;

/// <summary>精确 Decimal 坐标（canonical JSON number token 的唯一来源）。</summary>
public sealed record ExactGeometryPoint(decimal X, decimal Y);

public sealed record ExactCurveLineSegment(IReadOnlyList<ExactGeometryPoint> Points);

public sealed record ExactCurveCubicBezierSegment(IReadOnlyList<ExactGeometryPoint> ControlPoints);

/// <summary>
/// 正式的精确 Decimal geometry-envelope writer（任务书 PA-05 §6.2）：从精确 Decimal 值
/// 生成 canonical JSON number token（固定点、无指数、无冗余零），全程不经过 double
/// 或任何会把 Decimal 隐式转换成 binary64 的通用序列化路径；键序固定、输出确定。
/// 与 <see cref="GeometryAssetEnvelope"/> 的 V1 结构词汇一一对应。
/// </summary>
public static class ExactGeometryEnvelopeWriter
{
    private static void WriteEnvelopeHeader(
        Utf8JsonWriter writer,
        string spatialReferenceId,
        string axisOrder,
        string unit,
        string coordinatePrecisionProfileId,
        string geometryFamily)
    {
        writer.WriteStartObject();
        writer.WriteString("format_id", GeometryAssetEnvelope.FormatId);
        writer.WriteNumber("format_version", GeometryAssetEnvelope.CurrentFormatVersion);
        writer.WriteString("spatial_reference_id", spatialReferenceId);
        writer.WriteString("axis_order", axisOrder);
        writer.WriteString("unit", unit);
        writer.WriteString("coordinate_precision_profile_id", coordinatePrecisionProfileId);
        writer.WriteString("geometry_family", geometryFamily);
        writer.WriteNumber("dimension", GeometryRules.SupportedDimension);
    }

    private static void WritePointToken(Utf8JsonWriter writer, ExactGeometryPoint point)
    {
        writer.WriteStartArray();
        writer.WriteRawValue(Maps.ExactDecimalText.Format(point.X));
        writer.WriteRawValue(Maps.ExactDecimalText.Format(point.Y));
        writer.WriteEndArray();
    }

    private static void WritePoints(Utf8JsonWriter writer, IReadOnlyList<ExactGeometryPoint> points)
    {
        writer.WriteStartArray();
        foreach (var point in points)
        {
            WritePointToken(writer, point);
        }

        writer.WriteEndArray();
    }

    private static void WriteRings(Utf8JsonWriter writer, IReadOnlyList<IReadOnlyList<ExactGeometryPoint>> rings)
    {
        writer.WriteStartArray();
        foreach (var ring in rings)
        {
            WritePoints(writer, ring);
        }

        writer.WriteEndArray();
    }

    /// <summary>供各 Write 入口共用的确定性编码流程。</summary>
    private static string Encode(
        string spatialReferenceId,
        string axisOrder,
        string unit,
        string coordinatePrecisionProfileId,
        string geometryFamily,
        Action<Utf8JsonWriter> writeBody)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spatialReferenceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(axisOrder);
        ArgumentException.ThrowIfNullOrWhiteSpace(unit);
        ArgumentException.ThrowIfNullOrWhiteSpace(coordinatePrecisionProfileId);
        ArgumentException.ThrowIfNullOrWhiteSpace(geometryFamily);

        var buffer = new System.IO.MemoryStream();
        using (buffer)
        {
            using var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { SkipValidation = false });
            WriteEnvelopeHeader(writer, spatialReferenceId, axisOrder, unit, coordinatePrecisionProfileId, geometryFamily);
            writer.WritePropertyName("body");
            writeBody(writer);
            writer.WriteEndObject();
            writer.Flush();
            return System.Text.Encoding.UTF8.GetString(buffer.ToArray());
        }
    }

    public static string WritePoint(
        string spatialReferenceId, string axisOrder, string unit, string coordinatePrecisionProfileId,
        ExactGeometryPoint position) =>
        Encode(spatialReferenceId, axisOrder, unit, coordinatePrecisionProfileId, "point",
            (writer) => WritePointToken(writer, position));

    public static string WriteLineString(
        string spatialReferenceId, string axisOrder, string unit, string coordinatePrecisionProfileId,
        IReadOnlyList<ExactGeometryPoint> points) =>
        Encode(spatialReferenceId, axisOrder, unit, coordinatePrecisionProfileId, "line_string",
            (writer) => WritePoints(writer, points));

    public static string WritePolygon(
        string spatialReferenceId, string axisOrder, string unit, string coordinatePrecisionProfileId,
        IReadOnlyList<IReadOnlyList<ExactGeometryPoint>> rings) =>
        Encode(spatialReferenceId, axisOrder, unit, coordinatePrecisionProfileId, "polygon",
            (writer) => WriteRings(writer, rings));

    public static string WriteMultiPoint(
        string spatialReferenceId, string axisOrder, string unit, string coordinatePrecisionProfileId,
        IReadOnlyList<ExactGeometryPoint> positions) =>
        Encode(spatialReferenceId, axisOrder, unit, coordinatePrecisionProfileId, "multi_point",
            (writer) => WritePoints(writer, positions));

    public static string WriteMultiLineString(
        string spatialReferenceId, string axisOrder, string unit, string coordinatePrecisionProfileId,
        IReadOnlyList<IReadOnlyList<ExactGeometryPoint>> lines) =>
        Encode(spatialReferenceId, axisOrder, unit, coordinatePrecisionProfileId, "multi_line_string",
            (writer) => WriteRings(writer, lines));

    public static string WriteMultiPolygon(
        string spatialReferenceId, string axisOrder, string unit, string coordinatePrecisionProfileId,
        IReadOnlyList<IReadOnlyList<IReadOnlyList<ExactGeometryPoint>>> polygons) =>
        Encode(spatialReferenceId, axisOrder, unit, coordinatePrecisionProfileId, "multi_polygon",
            (writer) =>
            {
                writer.WriteStartArray();
                foreach (var polygon in polygons)
                {
                    WriteRings(writer, polygon);
                }

                writer.WriteEndArray();
            });

    public static string WriteCurve(
        string spatialReferenceId, string axisOrder, string unit, string coordinatePrecisionProfileId,
        IReadOnlyList<object> segments) =>
        Encode(spatialReferenceId, axisOrder, unit, coordinatePrecisionProfileId, "curve",
            (writer) =>
            {
                writer.WriteStartObject();
                writer.WriteStartArray("segments");
                foreach (var segment in segments)
                {
                    switch (segment)
                    {
                        case ExactCurveLineSegment line:
                            writer.WriteStartObject();
                            writer.WriteString("type", "line");
                            WritePoints(writer, line.Points);
                            writer.WriteEndObject();
                            break;
                        case ExactCurveCubicBezierSegment bezier:
                            writer.WriteStartObject();
                            writer.WriteString("type", "cubic_bezier");
                            WritePoints(writer, bezier.ControlPoints);
                            writer.WriteEndObject();
                            break;
                        default:
                            throw new ArgumentException(
                                "curve segment 必须是 line 或 cubic_bezier 的精确类型。", nameof(segments));
                    }
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            });
}
