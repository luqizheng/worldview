using System;
using System.Collections.Generic;
using System.Text.Json;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Domain.Registry;

namespace WorldView.Domain.Geometry;

/// <summary>Closed exact-Decimal geometry payload hierarchy admitted by the first-slice scene reader.</summary>
public abstract record ExactGeometryPayload;

public sealed record ExactPointGeometryPayload(ExactGeometryPoint Position) : ExactGeometryPayload;

public sealed record ExactLineStringGeometryPayload(
    IReadOnlyList<ExactGeometryPoint> Points) : ExactGeometryPayload;

public sealed record ExactMultiLineStringGeometryPayload(
    IReadOnlyList<IReadOnlyList<ExactGeometryPoint>> Lines) : ExactGeometryPayload;

public sealed record ExactPolygonGeometryPayload(
    IReadOnlyList<IReadOnlyList<ExactGeometryPoint>> Rings) : ExactGeometryPayload;

public sealed record ExactMultiPolygonGeometryPayload(
    IReadOnlyList<IReadOnlyList<IReadOnlyList<ExactGeometryPoint>>> Polygons) : ExactGeometryPayload;

/// <summary>
/// A geometry payload whose envelope, exact coordinates, descriptor role and active Spatial
/// Reference have all been validated. It is a read-only value; no persistence/evidence state is
/// written by this reader.
/// </summary>
public sealed class ValidatedGeometryAsset
{
    internal ValidatedGeometryAsset(GeometryEnvelopeFacts envelope, ExactGeometryPayload geometry)
    {
        Envelope = envelope ?? throw new ArgumentNullException(nameof(envelope));
        Geometry = geometry ?? throw new ArgumentNullException(nameof(geometry));
    }

    public GeometryEnvelopeFacts Envelope { get; }

    public ExactGeometryPayload Geometry { get; }
}

/// <summary>
/// Read-only, exact-decimal reader for the closed POI/River/Landmass first slice.
/// Structural and B3/B4' validation is delegated to GeometryAssetEnvelope; this class then
/// projects the validated body into typed exact-coordinate values and binds it to the immutable
/// manifest and active Spatial Reference supplied by the authoritative Application read.
/// </summary>
public static class ExactGeometryEnvelopeReader
{
    public static ValidatedGeometryAsset ReadFirstSlice(
        string envelopeJson,
        string typeKey,
        GeometryComponentManifest manifest,
        SpatialReferenceDefinitionRecord spatialReference)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(envelopeJson);
        var canonicalTypeKey = RequireCanonicalTypeKey(typeKey);
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(spatialReference);

        SpatialReferenceDefinitionRecord validatedReference;
        try
        {
            validatedReference = SpatialReferenceRules.Validate(spatialReference);
        }
        catch (ArgumentException ex)
        {
            throw new CoreDomainDataException("活动 Spatial Reference 定义或 fingerprint 无效，拒绝读取几何 Asset。", ex);
        }

        var profile = validatedReference.PrecisionProfile
            ?? throw new CoreDomainConflictException(
                GeometryPublicationPrecisionGate.MissingProfileMessage);

        ObjectTypeDescriptor descriptor;
        try
        {
            descriptor = ObjectTypeRegistry.Require(canonicalTypeKey);
        }
        catch (RegistryException ex)
        {
            throw new CoreDomainConflictException(
                $"Object Type \"{typeKey}\" 未知，拒绝解释 first-slice geometry（fail-closed）。", ex);
        }

        // This enforces the required role only (e.g. River.centerline, never River.reach),
        // descriptor family/cardinality, and the manifest's own structural constraints.
        FirstSliceGeometryRoles.ValidateFirstSliceManifests(descriptor, new[] { manifest });

        if (!string.Equals(manifest.SpatialReferenceId, validatedReference.SpatialReferenceId, StringComparison.Ordinal))
        {
            throw new CoreDomainDataException("Geometry manifest SpatialReferenceId 与活动 Spatial Reference 不一致。");
        }

        var facts = GeometryAssetEnvelope.ValidateAndDescribe(envelopeJson, profile);

        RequireEqual(facts.SpatialReferenceId, validatedReference.SpatialReferenceId, "envelope SpatialReferenceId");
        RequireEqual(facts.AxisOrder, validatedReference.AxisOrder.ToString(), "envelope axis_order");
        RequireEqual(facts.Unit, validatedReference.CoordinateUnit, "envelope unit");
        RequireEqual(facts.CoordinatePrecisionProfileId, profile.ProfileId, "envelope precision profile");
        RequireEqual(facts.GeometryFamily, manifest.GeometryFamily, "envelope geometry_family");

        if (validatedReference.Dimension != GeometryRules.SupportedDimension
            || manifest.Dimension != facts.Dimension
            || facts.Dimension != GeometryRules.SupportedDimension)
        {
            throw new CoreDomainDataException("Geometry manifest、envelope 与活动 Spatial Reference 的维度不一致或不受支持。");
        }

        if (manifest.GeometrySchemaVersion != facts.FormatVersion)
        {
            throw new CoreDomainDataException(
                $"Geometry manifest schema version {manifest.GeometrySchemaVersion} 与 envelope format_version {facts.FormatVersion} 不一致。");
        }

        return new ValidatedGeometryAsset(
            facts,
            ReadTypedBody(envelopeJson, facts.GeometryFamily));
    }

    private static string RequireCanonicalTypeKey(string typeKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(typeKey);
        string normalized;
        try
        {
            normalized = ObjectRules.NormalizeTypeKey(typeKey);
        }
        catch (ArgumentException ex)
        {
            throw new CoreDomainDataException("权威 Object Type type_key 非法，拒绝解释 geometry。", ex);
        }

        if (!string.Equals(normalized, typeKey, StringComparison.Ordinal))
        {
            throw new CoreDomainDataException("权威 Object Type type_key 不是规范形式，拒绝解释 geometry。");
        }

        return normalized;
    }

    private static void RequireEqual(string actual, string expected, string field)
    {
        if (!string.Equals(actual, expected, StringComparison.Ordinal))
        {
            throw new CoreDomainDataException(
                $"{field} \"{actual}\" 与权威期望值 \"{expected}\" 不一致。");
        }
    }

    private static ExactGeometryPayload ReadTypedBody(string envelopeJson, string family)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(envelopeJson);
        }
        catch (JsonException ex)
        {
            // ValidateAndDescribe already parsed the same text. Keep this boundary defensive
            // rather than relying on that implementation detail.
            throw new CoreDomainDataException("geometry envelope 在 typed read 阶段不可解析。", ex);
        }

        using (document)
        {
            var root = document.RootElement;
            if (!root.TryGetProperty("body", out var body))
            {
                throw new CoreDomainDataException("geometry envelope 缺少 body。");
            }

            return family switch
            {
                "point" => new ExactPointGeometryPayload(ReadPosition(body)),
                "line_string" => new ExactLineStringGeometryPayload(ReadPositions(body)),
                "multi_line_string" => new ExactMultiLineStringGeometryPayload(ReadMultiLineString(body)),
                "polygon" => new ExactPolygonGeometryPayload(ReadRings(body)),
                "multi_polygon" => new ExactMultiPolygonGeometryPayload(ReadMultiPolygon(body)),
                _ => throw new CoreDomainConflictException(
                    $"Geometry family \"{family}\" 不属于 POI/River/Landmass V1 typed reader 的闭合集合。"),
            };
        }
    }

    private static ExactGeometryPoint ReadPosition(JsonElement position)
    {
        if (position.ValueKind != JsonValueKind.Array || position.GetArrayLength() != GeometryRules.SupportedDimension)
        {
            throw new CoreDomainDataException("typed geometry position 必须是二维坐标数组。");
        }

        return new ExactGeometryPoint(
            ReadExactNumber(position[0]),
            ReadExactNumber(position[1]));
    }

    private static decimal ReadExactNumber(JsonElement component)
    {
        if (component.ValueKind != JsonValueKind.Number
            || !ExactGeometryCoordinates.TryParseNumberToken(component.GetRawText(), out var value))
        {
            throw new CoreDomainDataException(
                "typed geometry 坐标不是 V1 可精确表示的 Decimal JSON number token（fail-closed）。");
        }

        return value;
    }

    private static IReadOnlyList<ExactGeometryPoint> ReadPositions(JsonElement positions)
    {
        if (positions.ValueKind != JsonValueKind.Array)
        {
            throw new CoreDomainDataException("geometry positions 必须为数组。");
        }

        var result = new List<ExactGeometryPoint>(positions.GetArrayLength());
        foreach (var position in positions.EnumerateArray())
        {
            result.Add(ReadPosition(position));
        }

        return Array.AsReadOnly(result.ToArray());
    }

    private static IReadOnlyList<IReadOnlyList<ExactGeometryPoint>> ReadRings(JsonElement rings)
    {
        if (rings.ValueKind != JsonValueKind.Array)
        {
            throw new CoreDomainDataException("polygon rings 必须为数组。");
        }

        var result = new List<IReadOnlyList<ExactGeometryPoint>>(rings.GetArrayLength());
        foreach (var ring in rings.EnumerateArray())
        {
            result.Add(ReadPositions(ring));
        }

        return Array.AsReadOnly(result.ToArray());
    }

    private static IReadOnlyList<IReadOnlyList<ExactGeometryPoint>> ReadMultiLineString(JsonElement lines)
    {
        if (lines.ValueKind != JsonValueKind.Array)
        {
            throw new CoreDomainDataException("multi_line_string body 必须为数组。");
        }

        var result = new List<IReadOnlyList<ExactGeometryPoint>>(lines.GetArrayLength());
        foreach (var line in lines.EnumerateArray())
        {
            result.Add(ReadPositions(line));
        }

        return Array.AsReadOnly(result.ToArray());
    }

    private static IReadOnlyList<IReadOnlyList<IReadOnlyList<ExactGeometryPoint>>> ReadMultiPolygon(JsonElement polygons)
    {
        if (polygons.ValueKind != JsonValueKind.Array)
        {
            throw new CoreDomainDataException("multi_polygon body 必须为数组。");
        }

        var result = new List<IReadOnlyList<IReadOnlyList<ExactGeometryPoint>>>(polygons.GetArrayLength());
        foreach (var polygon in polygons.EnumerateArray())
        {
            result.Add(ReadRings(polygon));
        }

        return Array.AsReadOnly(result.ToArray());
    }
}

/// <summary>
/// Domain read-side validation for an Initial State member. It validates the immutable Object Type
/// pin before using the descriptor and validates the complete geometry manifest collection
/// against the first-slice required-role projection. It deliberately does not read the mutable
/// Object Definition payload or Object Type display name.
/// </summary>
public static class InitialStateGeometryMemberValidator
{
    public static IReadOnlyList<GeometryComponentManifest> Validate(
        ObjectRecord identity,
        string stableTypeKey,
        string membershipPayloadJson)
    {
        ArgumentNullException.ThrowIfNull(identity);
        var canonicalTypeKey = RequireCanonicalTypeKey(stableTypeKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(membershipPayloadJson);

        if (identity.ProjectId == Guid.Empty || identity.ObjectIdentityId == Guid.Empty)
        {
            throw new CoreDomainDataException("Initial State Object identity 缺少合法 Project/Object 身份。");
        }

        ObjectRules.ValidateUsableForMapPresence(identity);
        ObjectRules.ValidateKnownPin(
            canonicalTypeKey,
            identity.ObjectTypeSchemaVersion,
            identity.ObjectTypeSemanticsId);

        ObjectTypeDescriptor descriptor;
        try
        {
            descriptor = ObjectTypeRegistry.Require(canonicalTypeKey);
        }
        catch (RegistryException ex)
        {
            throw new CoreDomainConflictException(
                $"Object Type \"{stableTypeKey}\" 未知，拒绝解释 Initial State membership（fail-closed）。", ex);
        }

        var manifests = GeometryComponentManifestReader.Read(membershipPayloadJson);
        if (FirstSliceGeometryRoles.IsFirstSliceType(canonicalTypeKey))
        {
            FirstSliceGeometryRoles.ValidateFirstSliceManifests(descriptor, manifests);
        }
        else if (manifests.Count > 0)
        {
            GeometryRules.ValidateManifestCollection(descriptor, manifests);
        }

        return Array.AsReadOnly(
            manifests is GeometryComponentManifest[] array ? array : new List<GeometryComponentManifest>(manifests).ToArray());
    }

    private static string RequireCanonicalTypeKey(string typeKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(typeKey);
        string normalized;
        try
        {
            normalized = ObjectRules.NormalizeTypeKey(typeKey);
        }
        catch (ArgumentException ex)
        {
            throw new CoreDomainDataException("权威 Object Type type_key 非法，拒绝解释 Initial State membership。", ex);
        }

        if (!string.Equals(normalized, typeKey, StringComparison.Ordinal))
        {
            throw new CoreDomainDataException("权威 Object Type type_key 不是规范形式，拒绝解释 Initial State membership。");
        }

        return normalized;
    }
}
