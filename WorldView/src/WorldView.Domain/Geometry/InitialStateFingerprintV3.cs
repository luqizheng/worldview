using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using WorldView.Domain.Assets;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;

namespace WorldView.Domain.Geometry;

/// <summary>
/// Declared-extent revision fingerprint. The member and geometry body is identical to v2;
/// only the composition marker changes and one exact-decimal extent line is appended.
/// </summary>
public static class InitialStateFingerprintV3
{
    public const string CompositionVersion = "initial-state-fingerprint-v3";

    public static string Compute(
        long baselineSchemaVersion,
        IReadOnlyList<IInitialObjectContent> members,
        MapExtent extent)
    {
        ArgumentNullException.ThrowIfNull(members);
        ArgumentNullException.ThrowIfNull(extent);
        MapExtentRules.Validate(extent);

        var builder = new StringBuilder(640);
        builder.Append(CompositionVersion)
            .Append('\n')
            .Append(baselineSchemaVersion.ToString(CultureInfo.InvariantCulture))
            .Append('\n');

        var sorted = new List<IInitialObjectContent>(members);
        sorted.Sort(static (a, b) => string.CompareOrdinal(
            a.ObjectIdentityId.ToString("D"),
            b.ObjectIdentityId.ToString("D")));

        foreach (var member in sorted)
        {
            var manifests = GeometryComponentManifestReader.Read(member.MembershipPayloadJson)
                .OrderBy(m => m.GeometryComponentId.ToString("D"), StringComparer.Ordinal)
                .ThenBy(m => m.GeometryRole, StringComparer.Ordinal)
                .ThenBy(m => m.AssetId.ToString("D"), StringComparer.Ordinal)
                .ToArray();

            builder.Append(member.ObjectIdentityId.ToString("D"))
                .Append('\t')
                .Append(GeometryComponentCollectionCanonicalization.CanonicalizeMembershipPayload(member.MembershipPayloadJson))
                .Append('\t')
                .Append(member.PlacementPayloadJson is null ? "-" : CanonicalJson.Canonicalize(member.PlacementPayloadJson))
                .Append('\t')
                .Append(member.PlacementSchemaVersion?.ToString(CultureInfo.InvariantCulture) ?? "-")
                .Append('\t')
                .Append(CanonicalizeManifests(manifests))
                .Append('\n');

            foreach (var manifest in manifests)
            {
                builder.Append(member.ObjectIdentityId.ToString("D"))
                    .Append('\t')
                    .Append(manifest.GeometryComponentId.ToString("D"))
                    .Append('\t')
                    .Append(manifest.GeometryRole)
                    .Append('\t')
                    .Append(manifest.AssetId.ToString("D"))
                    .Append('\t')
                    .Append(AssetRules.NormalizeContentHash(manifest.ContentHash))
                    .Append('\n');
            }
        }

        var coordinates = MapExtentRules.Format(extent);
        builder.Append("extent\t")
            .Append(coordinates.MinX).Append('\t')
            .Append(coordinates.MinY).Append('\t')
            .Append(coordinates.MaxX).Append('\t')
            .Append(coordinates.MaxY).Append('\n');

        return CanonicalJson.Sha256Hex(builder.ToString());
    }

    private static string CanonicalizeManifests(IReadOnlyList<GeometryComponentManifest> manifests)
    {
        if (manifests.Count == 0)
        {
            return "[]";
        }

        var elements = manifests.Select(m => new
        {
            geometry_component_id = m.GeometryComponentId.ToString("D"),
            geometry_role = m.GeometryRole,
            geometry_family = m.GeometryFamily,
            dimension = m.Dimension,
            spatial_reference_id = m.SpatialReferenceId,
            geometry_schema_version = m.GeometrySchemaVersion,
            asset_id = m.AssetId.ToString("D"),
            content_hash = AssetRules.NormalizeContentHash(m.ContentHash),
            provenance = m.Provenance,
            validity_metadata = m.ValidityMetadata,
        });

        return CanonicalJson.Canonicalize(JsonSerializer.Serialize(elements));
    }
}
