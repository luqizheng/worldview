using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using WorldView.Domain.Maps;
using WorldView.Domain.Persistence;

namespace WorldView.Domain.Geometry;

/// <summary>
/// `worldview.geometry-json` Asset 负载 envelope 校验（P2-09-25 §2/§3 Recommended V1
/// 方向的有界实现；该决策非冻结 ADR——若编码决策变更，本类是唯一替换点）。
/// 校验为结构层：format_id/format_version/spatial_reference/axis_order/unit/dimension/
/// family/precision profile 存在性与类型、body 与 family 形状一致、坐标为有限数值、
/// 环闭合（polygon）、未知曲线段类型拒绝（不得静默线性化）。
/// 精度量化与 ring orientation 深校验待 spatial-reference 契约关门（P2-09-25 §5）。
/// </summary>
public static class GeometryAssetEnvelope
{
    public const string FormatId = "worldview.geometry-json";
    public const long CurrentFormatVersion = 1;

    /// <summary>
    /// FOUNDATION-01C-R2 §4.3: the exact set of envelope schema versions this build accepts.
    /// An unsupported version cannot produce validation evidence, so publication stays closed
    /// until the validator and the evidence schema are advanced together.
    /// </summary>
    public static FrozenSet<long> SupportedFormatVersions { get; } = new[] { CurrentFormatVersion }.ToFrozenSet();

    /// <summary>True when the envelope schema version is in the supported (closed) set.</summary>
    public static bool IsSupportedFormatVersion(long formatVersion) =>
        SupportedFormatVersions.Contains(formatVersion);

    /// <summary>
    /// FOUNDATION-01C-R2.1 §3: the closed axis-order vocabulary of the V1 envelope. It mirrors
    /// <see cref="SpatialAxisOrder"/> exactly — the envelope may not declare an axis order the
    /// Spatial Reference model cannot express, and an unknown value is rejected at parse time
    /// rather than silently read as <c>XY</c>.
    /// </summary>
    public static FrozenSet<string> SupportedAxisOrders { get; } =
        new[] { nameof(SpatialAxisOrder.XY), nameof(SpatialAxisOrder.YX) }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>True when the declared axis order is in the closed V1 vocabulary.</summary>
    public static bool IsSupportedAxisOrder(string axisOrder) =>
        axisOrder is not null && SupportedAxisOrders.Contains(axisOrder);

    /// <summary>
    /// FOUNDATION-01C-R2.1 §3: the closed coordinate-unit vocabulary of the V1 envelope. V1
    /// geometry is authored in the Map-local abstract unit only. Physical units (<c>m</c>,
    /// <c>meters</c>, <c>feet</c>, ...) have no unit-conversion contract in this package, so they
    /// are rejected at parse time rather than compared and silently reinterpreted as the abstract
    /// unit. Widening this set requires a new envelope schema version plus a matching migration of
    /// the evidence CHECK — the validator and the database advance together.
    /// </summary>
    public const string WorldUnit = "world-unit";

    /// <summary>Supported coordinate units (closed set).</summary>
    public static FrozenSet<string> SupportedUnits { get; } = new[] { WorldUnit }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>True when the declared coordinate unit is in the closed V1 vocabulary.</summary>
    public static bool IsSupportedUnit(string unit) =>
        unit is not null && SupportedUnits.Contains(unit);

    /// <summary>校验 envelope JSON 文本（通常为已发布 Asset 字节的 UTF-8 文本）。</summary>
    public static void Validate(string envelopeJson, string expectedFamily, int expectedDimension)
    {
        var facts = ValidateAndDescribe(envelopeJson);

        if (facts.Dimension != expectedDimension)
        {
            throw new CoreDomainDataException(
                $"geometry envelope dimension {facts.Dimension} 与期望 {expectedDimension} 不一致。");
        }

        if (!string.Equals(facts.GeometryFamily, expectedFamily, StringComparison.Ordinal))
        {
            throw new CoreDomainDataException(
                $"geometry envelope family \"{facts.GeometryFamily}\" 与期望 \"{expectedFamily}\" 不一致。");
        }
    }

    /// <summary>
    /// Structural validation of a complete envelope, reporting the facts the bytes actually
    /// declare. This is the authority behind <see cref="GeometryEnvelopeValidator"/>: it never
    /// takes an expected family/dimension, so evidence records what the bytes say rather than
    /// echoing the caller's intent.
    /// </summary>
    public static GeometryEnvelopeFacts ValidateAndDescribe(string envelopeJson) =>
        ValidateAndDescribe(envelopeJson, precisionProfile: null);

    /// <summary>
    /// PA-05：结构校验 + 传入可信 Precision Profile 时的逐坐标精确校验（B3/B4′）与
    /// 精确环闭合。profile 为 null 时保持既有纯结构语义（v1 历史行为不变）。
    /// </summary>
    public static GeometryEnvelopeFacts ValidateAndDescribe(
        string envelopeJson,
        CoordinatePrecisionProfileRecord? precisionProfile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(envelopeJson);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(envelopeJson);
        }
        catch (JsonException ex)
        {
            throw new CoreDomainDataException($"geometry envelope 不可解析：{ex.Message}", ex);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new CoreDomainDataException("geometry envelope 必须为 JSON object。");
            }

            var formatId = RequireString(root, "format_id");
            if (!string.Equals(formatId, FormatId, StringComparison.Ordinal))
            {
                throw new CoreDomainDataException($"geometry envelope format_id \"{formatId}\" 不是 {FormatId}。");
            }

            var formatVersion = RequireInt64(root, "format_version");
            if (!IsSupportedFormatVersion(formatVersion))
            {
                throw new CoreDomainDataException(
                    $"geometry envelope format_version {formatVersion} 不在受支持版本 "
                    + $"[{string.Join(", ", SupportedFormatVersions)}] 内，拒绝 envelope 语义验证。");
            }

            var spatialReferenceId = RequireString(root, "spatial_reference_id");
            var axisOrder = RequireString(root, "axis_order");

            // FOUNDATION-01C-R2.1 §3.1: the axis order is a closed vocabulary that mirrors the
            // Spatial Reference model. A blank, missing or foreign value is rejected here — it is
            // never coerced to XY, and it never reaches publication authorization as a fact that
            // looks normal.
            if (!IsSupportedAxisOrder(axisOrder))
            {
                throw new CoreDomainDataException(
                    $"geometry envelope axis_order \"{axisOrder}\" 不在受支持词汇 "
                    + $"[{string.Join(", ", SupportedAxisOrders)}] 内，拒绝 envelope 语义验证。");
            }

            // FOUNDATION-01C-R2.1 §3.2: the unit must be one of the explicitly supported envelope
            // semantics. Physical units are not supported by V1 and are never coerced to the
            // abstract unit; whether the supported unit is acceptable for this Map is decided by
            // publication authorization against the Map Spatial Reference.
            var unit = RequireUnit(root);
            var precisionProfileId = RequireString(root, "coordinate_precision_profile_id");
            var family = RequireString(root, "geometry_family");

            var dimension = RequireInt64(root, "dimension");
            if (dimension != GeometryRules.SupportedDimension)
            {
                throw new CoreDomainDataException($"geometry envelope dimension {dimension} 不受 V1 支持（仅 2D）。");
            }

            if (!root.TryGetProperty("body", out var body))
            {
                throw new CoreDomainDataException("geometry envelope 缺少 body。");
            }

            // profile 存在时逐坐标执行 B3/B4′（p* 只来自 NumericRepresentation 的精确解析）。
            var policy = precisionProfile is null
                ? null
                : new CoordinatePolicy(
                    ExactGeometryCoordinates.ParseDecimalPlaces(precisionProfile.NumericRepresentation),
                    precisionProfile.MaximumAbsoluteQuantizationError);
            ValidateBody(family, body, policy);

            return new GeometryEnvelopeFacts
            {
                FormatId = formatId,
                FormatVersion = formatVersion,
                SpatialReferenceId = spatialReferenceId,
                AxisOrder = axisOrder,
                Unit = unit,
                CoordinatePrecisionProfileId = precisionProfileId,
                GeometryFamily = family,
                Dimension = checked((int)dimension),
            };
        }
    }

    /// <summary>
    /// Read the envelope's coordinate_precision_profile_id for the FOUNDATION-01C precision gate
    /// (§4). Structural failures are data corruption; callers compare the value ordinal with the
    /// Map's immutable Spatial Reference profile. No default/placeholder value is synthesized.
    /// </summary>
    public static string ReadCoordinatePrecisionProfileId(string envelopeJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(envelopeJson);
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(envelopeJson);
        }
        catch (JsonException ex)
        {
            throw new CoreDomainDataException($"geometry envelope 不可解析：{ex.Message}", ex);
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new CoreDomainDataException("geometry envelope 必须为 JSON object。");
            }

            return RequireString(document.RootElement, "coordinate_precision_profile_id");
        }
    }

    /// <summary>
    /// PA-06：只读取 envelope 的身份事实（format/schema/SR/axis/unit/profile/family/dimension），
    /// 不下降进入 body、不做任何坐标校验——坐标的全部校验属于携带可信 profile 的精确路径。
    /// 供 Application 在解析 Spatial Reference、选择可信 profile 时使用，保证 UseCase 路径
    /// 上不存在任何 binary64 坐标校验步骤。
    /// </summary>
    public static GeometryEnvelopeFacts ReadEnvelopeIdentity(string envelopeJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(envelopeJson);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(envelopeJson);
        }
        catch (JsonException ex)
        {
            throw new CoreDomainDataException($"geometry envelope 不可解析：{ex.Message}", ex);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new CoreDomainDataException("geometry envelope 必须为 JSON object。");
            }

            var formatId = RequireString(root, "format_id");
            if (!string.Equals(formatId, FormatId, StringComparison.Ordinal))
            {
                throw new CoreDomainDataException($"geometry envelope format_id \"{formatId}\" 不是 {FormatId}。");
            }

            var formatVersion = RequireInt64(root, "format_version");
            if (!IsSupportedFormatVersion(formatVersion))
            {
                throw new CoreDomainDataException(
                    $"geometry envelope format_version {formatVersion} 不在受支持版本 "
                    + $"[{string.Join(", ", SupportedFormatVersions)}] 内，拒绝 envelope 语义验证。");
            }

            var axisOrder = RequireString(root, "axis_order");
            if (!IsSupportedAxisOrder(axisOrder))
            {
                throw new CoreDomainDataException(
                    $"geometry envelope axis_order \"{axisOrder}\" 不在受支持词汇 "
                    + $"[{string.Join(", ", SupportedAxisOrders)}] 内，拒绝 envelope 语义验证。");
            }

            var unit = RequireUnit(root);
            var family = RequireString(root, "geometry_family");
            var dimension = RequireInt64(root, "dimension");
            if (dimension != GeometryRules.SupportedDimension)
            {
                throw new CoreDomainDataException($"geometry envelope dimension {dimension} 不受 V1 支持（仅 2D）。");
            }

            return new GeometryEnvelopeFacts
            {
                FormatId = formatId,
                FormatVersion = formatVersion,
                SpatialReferenceId = RequireString(root, "spatial_reference_id"),
                AxisOrder = axisOrder,
                Unit = unit,
                CoordinatePrecisionProfileId = RequireString(root, "coordinate_precision_profile_id"),
                GeometryFamily = family,
                Dimension = checked((int)dimension),
            };
        }
    }

    private sealed record CoordinatePolicy(int PStar, decimal MaximumAbsoluteQuantizationError);

    private static void ValidateBody(string family, JsonElement body, CoordinatePolicy? policy)
    {
        switch (family)
        {
            case "point":
                ValidatePosition(body, policy);
                break;
            case "line_string":
                ValidateLineString(body, policy);
                break;
            case "polygon":
                ValidatePolygon(body, policy);
                break;
            case "multi_point":
                RequireMultiMembers(body, "multi_point");
                foreach (var position in body.EnumerateArray())
                {
                    ValidatePosition(position, policy);
                }

                break;
            case "multi_line_string":
                RequireMultiMembers(body, "multi_line_string");
                foreach (var line in body.EnumerateArray())
                {
                    ValidateLineString(line, policy);
                }

                break;
            case "multi_polygon":
                RequireMultiMembers(body, "multi_polygon");
                foreach (var polygon in body.EnumerateArray())
                {
                    ValidatePolygon(polygon, policy);
                }

                break;
            case "curve":
                ValidateCurve(body, policy);
                break;
            default:
                throw new CoreDomainDataException($"geometry family \"{family}\" 不在 V1 词汇内。");
        }
    }

    private static void ValidatePosition(JsonElement position, CoordinatePolicy? policy)
    {
        if (position.ValueKind != JsonValueKind.Array)
        {
            throw new CoreDomainDataException("坐标必须为 [x, y] 数组。");
        }

        var count = position.GetArrayLength();
        if (count != GeometryRules.SupportedDimension)
        {
            throw new CoreDomainDataException($"坐标分量数 {count} 与 dimension {GeometryRules.SupportedDimension} 不一致。");
        }

        foreach (var component in position.EnumerateArray())
        {
            // JSON 规范不允许 NaN/Infinity（Parse 已拒绝）；此处校验分量确为数值。
            if (component.ValueKind != JsonValueKind.Number)
            {
                throw new CoreDomainDataException("坐标分量必须为数值（拒绝 NaN/Inf/非数值，P2-09-25 §7）。");
            }

            if (policy is null)
            {
                // 纯结构路径（v1 历史行为）：有限性经 binary64 检查，仅服务 v1 证据。
                var value = component.GetDouble();
                if (!IsFinite(value))
                {
                    throw new CoreDomainDataException("坐标分量必须为有限数值。");
                }

                continue;
            }

            // 精确路径（PA-05）：从原始 number token 解析为 Decimal，逐分量 B3 + B4′。
            RequireExactCoordinate(component, policy);
        }
    }

    private static void RequireExactCoordinate(JsonElement component, CoordinatePolicy policy)
    {
        var rawToken = component.GetRawText();
        if (!ExactGeometryCoordinates.TryParseNumberToken(rawToken, out var coordinate))
        {
            throw new CoreDomainDataException(
                $"坐标 token \"{rawToken}\" 不是 V1 支持的无指数十进制词法或超出 Decimal 精确表示范围（fail-closed）。");
        }

        ExactGeometryCoordinates.RequireOnGridWithinCoefficient(coordinate, policy.PStar);
        ExactGeometryCoordinates.RequireWithinConversionBudget(
            coordinate, policy.PStar, policy.MaximumAbsoluteQuantizationError);
    }

    private static decimal ParseExactComponent(JsonElement component)
    {
        var rawToken = component.GetRawText();
        if (!ExactGeometryCoordinates.TryParseNumberToken(rawToken, out var value))
        {
            throw new CoreDomainDataException(
                $"坐标 token \"{rawToken}\" 不是 V1 支持的无指数十进制词法或超出 Decimal 精确表示范围（fail-closed）。");
        }

        return value;
    }

    private static void ValidateLineString(JsonElement lineString, CoordinatePolicy? policy)
    {
        RequireArray(lineString, "line_string body");
        if (lineString.GetArrayLength() < 2)
        {
            throw new CoreDomainDataException("line_string 至少需要 2 个坐标。");
        }

        foreach (var position in lineString.EnumerateArray())
        {
            ValidatePosition(position, policy);
        }
    }

    private static void ValidatePolygon(JsonElement polygon, CoordinatePolicy? policy)
    {
        RequireArray(polygon, "polygon body");
        if (polygon.GetArrayLength() < 1)
        {
            throw new CoreDomainDataException("polygon 至少需要 1 个环（exterior）。");
        }

        foreach (var ring in polygon.EnumerateArray())
        {
            RequireArray(ring, "polygon ring");
            if (ring.GetArrayLength() < 4)
            {
                throw new CoreDomainDataException("环至少需要 4 个位置（闭合）。");
            }

            if (policy is null)
            {
                // 纯结构路径：binary64 相等判断（v1 历史行为不变）。
                var structural = new List<(double X, double Y)>();
                foreach (var position in ring.EnumerateArray())
                {
                    ValidatePosition(position, policy);
                    structural.Add((position[0].GetDouble(), position[1].GetDouble()));
                }

                if (structural[0].X != structural[^1].X || structural[0].Y != structural[^1].Y)
                {
                    throw new CoreDomainDataException("polygon 环未闭合（首尾坐标不一致）。");
                }

                continue;
            }

            // 精确路径：环闭合用精确 Decimal 相等，不因 binary64 碰撞把不同坐标视为相等。
            var exact = new List<(decimal X, decimal Y)>();
            foreach (var position in ring.EnumerateArray())
            {
                ValidatePosition(position, policy);
                exact.Add((ParseExactComponent(position[0]), ParseExactComponent(position[1])));
            }

            if (exact[0].X != exact[^1].X || exact[0].Y != exact[^1].Y)
            {
                throw new CoreDomainDataException("polygon 环未闭合（首尾坐标不一致）。");
            }
        }
    }

    private static void ValidateCurve(JsonElement curve, CoordinatePolicy? policy)
    {
        if (curve.ValueKind != JsonValueKind.Object || !curve.TryGetProperty("segments", out var segments))
        {
            throw new CoreDomainDataException("curve body 必须为含 segments 的 object。");
        }

        RequireArray(segments, "curve segments");
        if (segments.GetArrayLength() < 1)
        {
            throw new CoreDomainDataException("curve 至少需要 1 个段。");
        }

        foreach (var segment in segments.EnumerateArray())
        {
            if (segment.ValueKind != JsonValueKind.Object || !segment.TryGetProperty("type", out var type))
            {
                throw new CoreDomainDataException("curve segment 缺少 type。");
            }

            var segmentType = type.GetString();
            switch (segmentType)
            {
                case "line":
                    if (!segment.TryGetProperty("points", out var points))
                    {
                        throw new CoreDomainDataException("line segment 缺少 points。");
                    }

                    RequireArray(points, "line segment points");
                    if (points.GetArrayLength() < 2)
                    {
                        throw new CoreDomainDataException("line segment 至少需要 2 个坐标。");
                    }

                    foreach (var position in points.EnumerateArray())
                    {
                        ValidatePosition(position, policy);
                    }

                    break;
                case "cubic_bezier":
                    if (!segment.TryGetProperty("control_points", out var controlPoints))
                    {
                        throw new CoreDomainDataException("cubic_bezier segment 缺少 control_points。");
                    }

                    RequireArray(controlPoints, "cubic_bezier control_points");
                    if (controlPoints.GetArrayLength() != 4)
                    {
                        throw new CoreDomainDataException("cubic_bezier 恰需要 4 个控制点。");
                    }

                    foreach (var position in controlPoints.EnumerateArray())
                    {
                        ValidatePosition(position, policy);
                    }

                    break;
                default:
                    // 未知段类型拒绝，不得静默线性化（P2-09-25 §3）。
                    throw new CoreDomainDataException(
                        $"curve segment type \"{segmentType ?? "(null)"}\" 不在 V1 词汇（line/cubic_bezier）内，拒绝。");
            }
        }
    }

    private static void RequireArray(JsonElement value, string what)
    {
        if (value.ValueKind != JsonValueKind.Array)
        {
            throw new CoreDomainDataException($"{what} 必须为数组。");
        }
    }

    /// <summary>
    /// FOUNDATION-01C closure remediation (empty Multi geometry): a Multi geometry is a collection
    /// of member geometries, and an empty collection is not a geometry at all — it carries no
    /// content, cannot satisfy a required role, and cannot be rendered. The rule is family-level
    /// and applies uniformly to every <c>multi_*</c> family, including <c>multi_point</c>, so a
    /// required first-slice role (River <c>centerline</c> → <c>multi_line_string</c>, Landmass
    /// <c>extent</c> → <c>multi_polygon</c>) cannot be satisfied by a manifest whose Asset bytes
    /// are an empty top-level array. Cardinality of roles is a separate, additional check — this
    /// validation runs on the actual geometry body at every envelope validation boundary (Domain
    /// validator → evidence → Domain gate → SQLite transaction re-read), never only in the UI.
    /// </summary>
    private static void RequireMultiMembers(JsonElement body, string family)
    {
        RequireArray(body, $"{family} body");
        if (body.GetArrayLength() == 0)
        {
            throw new CoreDomainDataException(
                $"{family} 不允许空数组：Multi geometry 必须至少包含一个成员几何（空集合不是几何）。");
        }
    }

    private static string RequireString(JsonElement root, string property)
    {
        if (root.TryGetProperty(property, out var element)
            && element.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(element.GetString()))
        {
            return element.GetString()!;
        }

        throw new CoreDomainDataException($"geometry envelope 缺少合法字符串属性 \"{property}\"。");
    }

    /// <summary>
    /// FOUNDATION-01C-R2.1 §3.2: require <c>unit</c> to be an explicit member of the closed V1
    /// vocabulary. A missing, blank, empty or foreign unit is rejected here — it is never read as
    /// the abstract world unit, and <c>m</c> / <c>meters</c> / <c>feet</c> stay unsupported
    /// semantics rather than becoming aliases of <c>world-unit</c>. The value is returned verbatim
    /// so evidence records exactly what the bytes declare.
    /// </summary>
    private static string RequireUnit(JsonElement root)
    {
        var unit = RequireString(root, "unit");
        if (!IsSupportedUnit(unit))
        {
            throw new CoreDomainDataException(
                $"geometry envelope unit \"{unit}\" 不在受支持词汇 "
                + $"[{string.Join(", ", SupportedUnits)}] 内（本包不提供物理单位或单位换算），拒绝 envelope 语义验证。");
        }

        return unit;
    }

    private static long RequireInt64(JsonElement root, string property)
    {
        if (root.TryGetProperty(property, out var element) && element.ValueKind == JsonValueKind.Number)
        {
            return element.GetInt64();
        }

        throw new CoreDomainDataException($"geometry envelope 缺少合法数值属性 \"{property}\"。");
    }

    private static bool IsFinite(double value) =>
        !double.IsNaN(value) && !double.IsInfinity(value) && !double.IsNegativeInfinity(value) && !double.IsPositiveInfinity(value);
}

/// <summary>
/// Facts declared by a structurally valid <c>worldview.geometry-json</c> envelope. These are the
/// values persisted as envelope validation evidence; they are read from the bytes, never supplied
/// by the authoring caller.
/// </summary>
public sealed record GeometryEnvelopeFacts
{
    public required string FormatId { get; init; }

    public required long FormatVersion { get; init; }

    public required string SpatialReferenceId { get; init; }

    public required string AxisOrder { get; init; }

    public required string Unit { get; init; }

    public required string CoordinatePrecisionProfileId { get; init; }

    public required string GeometryFamily { get; init; }

    public required int Dimension { get; init; }
}
