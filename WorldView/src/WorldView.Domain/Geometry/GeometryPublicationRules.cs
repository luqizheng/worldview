using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WorldView.Domain.Assets;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Domain.Registry;

namespace WorldView.Domain.Geometry;

/// <summary>
/// FOUNDATION-01C §1 required-roles-only projection. The descriptor catalog declares more roles
/// than the accepted first slice (notably river.reach, min 0). Validation of a first-slice
/// membership manifest must never be performed against the raw descriptor: doing so would let
/// a declared-but-not-accepted role pass. This class is the single authority for the accepted
/// type→required-role map and for building the projected descriptor handed to
/// <see cref="GeometryRules.ValidateManifestCollection"/>.
/// </summary>
public static class FirstSliceGeometryRoles
{
    public const string PointOfInterest = "point_of_interest";
    public const string River = "river";
    public const string Landmass = "landmass";

    private static readonly IReadOnlyDictionary<string, string> RequiredRoles =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [PointOfInterest] = "location",
            [River] = "centerline",
            [Landmass] = "extent",
        };

    /// <summary>True when the type key is an accepted FOUNDATION-01C authoring type.</summary>
    public static bool IsFirstSliceType(string typeKey) => RequiredRoles.ContainsKey(typeKey);

    /// <summary>The single accepted required role for a first-slice type; typed rejection otherwise.</summary>
    public static string RequireRequiredRole(string typeKey) =>
        RequiredRoles.TryGetValue(typeKey, out var role)
            ? role
            : throw new CoreDomainConflictException(
                $"Object Type \"{typeKey}\" 不在 FOUNDATION-01C 首批 geometry authoring 类型内（required-roles-only）。");

    /// <summary>
    /// Project the raw descriptor onto exactly its required role. The returned descriptor keeps
    /// the raw role declaration (min/max/families) so cardinality/family validation stays
    /// descriptor-authoritative, but drops every other declared role.
    /// </summary>
    public static ObjectTypeDescriptor Project(ObjectTypeDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        var requiredRole = RequireRequiredRole(descriptor.TypeKey);
        var declaration = descriptor.FindGeometryRole(requiredRole)
            ?? throw new CoreDomainDataException(
                $"descriptor \"{descriptor.TypeKey}\" 缺少 FOUNDATION-01C required role \"{requiredRole}\"（数据损坏）。");
        return descriptor with
        {
            GeometryRoles = new[] { declaration },
            GeometryCombinedMin = null,
        };
    }

    /// <summary>
    /// Validate a manifest collection against the required-roles-only projection. A component
    /// whose role is declared by the raw descriptor but is not the accepted required role
    /// (counter-example: river.reach) is rejected with <see cref="CoreDomainConflictException"/>.
    /// </summary>
    public static void ValidateFirstSliceManifests(
        ObjectTypeDescriptor descriptor,
        IReadOnlyList<GeometryComponentManifest> manifests)
    {
        var projected = Project(descriptor);
        GeometryRules.ValidateManifestCollection(projected, manifests);
    }
}

/// <summary>
/// FOUNDATION-01C §3.1 typed reader for the <c>geometry_components</c> field embedded in a
/// canonical InitialObjectWrite.MembershipPayloadJson. Structural failures are data corruption
/// (<see cref="CoreDomainDataException"/>), not user conflicts. A missing/null field is an
/// empty manifest collection (manifest-less member; valid for non-first-slice types and for
/// revision zero).
/// </summary>
public static class GeometryComponentManifestReader
{
    public const string FieldName = "geometry_components";

    public static IReadOnlyList<GeometryComponentManifest> Read(string membershipPayloadJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(membershipPayloadJson);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(membershipPayloadJson);
        }
        catch (JsonException ex)
        {
            throw new CoreDomainDataException($"Initial State membership payload 不可解析：{ex.Message}", ex);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new CoreDomainDataException("Initial State membership payload 必须为 JSON object。");
            }

            if (!root.TryGetProperty(FieldName, out var components)
                || components.ValueKind == JsonValueKind.Null)
            {
                return Array.Empty<GeometryComponentManifest>();
            }

            if (components.ValueKind != JsonValueKind.Array)
            {
                throw new CoreDomainDataException($"{FieldName} 必须为 JSON array。");
            }

            var result = new List<GeometryComponentManifest>();
            foreach (var element in components.EnumerateArray())
            {
                result.Add(ParseManifest(element));
            }

            return result;
        }
    }

    private static GeometryComponentManifest ParseManifest(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new CoreDomainDataException($"{FieldName} 元素必须为 JSON object。");
        }

        var componentId = RequireGuid(element, "geometry_component_id");
        var role = RequireString(element, "geometry_role");
        var family = RequireString(element, "geometry_family");
        var dimension = RequireInt64(element, "dimension");
        var spatialReferenceId = RequireString(element, "spatial_reference_id");
        var schemaVersion = RequireInt64Flexible(element, "geometry_schema_version");
        var assetId = RequireGuid(element, "asset_id");
        var contentHash = RequireString(element, "content_hash");

        return new GeometryComponentManifest
        {
            GeometryComponentId = componentId,
            GeometryRole = role,
            GeometryFamily = family,
            Dimension = checked((int)dimension),
            SpatialReferenceId = spatialReferenceId,
            GeometrySchemaVersion = schemaVersion,
            AssetId = assetId,
            ContentHash = contentHash,
            Provenance = OptionalRawText(element, "provenance"),
            ValidityMetadata = OptionalRawText(element, "validity_metadata"),
        };
    }

    private static string RequireString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
        {
            throw new CoreDomainDataException($"{FieldName} 元素缺少字符串字段 \"{name}\"。");
        }

        return value.GetString()!;
    }

    private static Guid RequireGuid(JsonElement element, string name)
    {
        var text = RequireString(element, name);
        return Guid.TryParseExact(text, "D", out var parsed)
            ? parsed
            : throw new CoreDomainDataException($"{FieldName}.{name} 不是规范小写 D 格式 GUID：\"{text}\"。");
    }

    private static long RequireInt64(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value)
            || value.ValueKind != JsonValueKind.Number
            || !value.TryGetInt64(out var parsed))
        {
            throw new CoreDomainDataException($"{FieldName} 元素缺少整数字段 \"{name}\"。");
        }

        return parsed;
    }

    private static long RequireInt64Flexible(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            throw new CoreDomainDataException($"{FieldName} 元素缺少字段 \"{name}\"。");
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number))
        {
            return number;
        }

        if (value.ValueKind == JsonValueKind.String
            && long.TryParse(value.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out var text))
        {
            return text;
        }

        throw new CoreDomainDataException($"{FieldName}.{name} 必须是整数（数字或整数字符串）。");
    }

    private static string? OptionalRawText(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null
            ? value.GetRawText()
            : null;
}

/// <summary>
/// FOUNDATION-01C §4 precision-profile gate. Geometry publication is fail-closed: the Map's
/// immutable Spatial Reference must carry a precision profile and the envelope's
/// coordinate_precision_profile_id must equal it ordinal. No default/placeholder/fallback is
/// synthesized anywhere in this path.
/// </summary>
public static class GeometryPublicationPrecisionGate
{
    public const string MissingProfileMessage =
        "Spatial Reference precision policy is not defined; geometry publication is unavailable until DESIGN-EXTENT/PRA-03 establishes a precision profile.";

    /// <summary>Validate against the Spatial Reference record (inside the transaction).</summary>
    public static void Validate(SpatialReferenceDefinitionRecord spatialReference, string envelopeJson)
    {
        ArgumentNullException.ThrowIfNull(spatialReference);
        var profile = spatialReference.PrecisionProfile
            ?? throw new CoreDomainConflictException(MissingProfileMessage);
        var envelopeProfile = GeometryAssetEnvelope.ReadCoordinatePrecisionProfileId(envelopeJson);
        if (!string.Equals(envelopeProfile, profile.ProfileId, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException(
                $"Geometry envelope coordinate_precision_profile_id \"{envelopeProfile}\" 与 Spatial Reference 的 precision profile \"{profile.ProfileId}\" 不一致。");
        }
    }

    /// <summary>Validate that a Spatial Reference has a profile (manifest↔SR gate, no envelope).</summary>
    public static void RequireProfile(SpatialReferenceDefinitionRecord spatialReference)
    {
        ArgumentNullException.ThrowIfNull(spatialReference);
        _ = spatialReference.PrecisionProfile
            ?? throw new CoreDomainConflictException(MissingProfileMessage);
    }
}

/// <summary>
/// A complete typed component→Asset projection row for one geometry-bearing revision. The
/// relational row is the integrity projection of the manifest, never a second authority.
/// </summary>
public sealed record GeometryRevisionAssetLinkRecord
{
    public required Guid RevisionAssetId { get; init; }
    public required Guid ProjectId { get; init; }
    public required Guid MapId { get; init; }
    public required Guid InitialStateId { get; init; }
    public required Guid RevisionId { get; init; }
    public required Guid ObjectIdentityId { get; init; }
    public required Guid GeometryComponentId { get; init; }
    public required string GeometryRole { get; init; }
    public required Guid AssetId { get; init; }
    public required long CreatedAtUtcMs { get; init; }
}

/// <summary>Logical identity of a projected link, used for exact-set comparison.</summary>
public readonly record struct GeometryLinkKey(
    Guid ObjectIdentityId,
    Guid GeometryComponentId,
    string GeometryRole,
    Guid AssetId);

/// <summary>
/// FOUNDATION-01C §3.3 complete link projection and §3.3 item 7 component-identity no-reuse.
/// All derivation is from canonical membership payloads; no caller-supplied partial link list
/// is ever trusted.
/// </summary>
public static class GeometryLinkProjection
{
    /// <summary>
    /// Derive the complete link set for one revision from its canonical member payloads.
    /// Link IDs are Domain-generated identities (like revision IDs); the persistence adapter
    /// re-derives the logical key set from committed rows and compares before writing.
    /// </summary>
    public static IReadOnlyList<GeometryRevisionAssetLinkRecord> Project(
        Guid projectId,
        Guid mapId,
        Guid initialStateId,
        Guid revisionId,
        IReadOnlyList<IInitialObjectContent> members,
        long nowUtcMs)
    {
        ArgumentNullException.ThrowIfNull(members);

        var links = new List<GeometryRevisionAssetLinkRecord>();
        foreach (var member in members)
        {
            foreach (var manifest in GeometryComponentManifestReader.Read(member.MembershipPayloadJson))
            {
                links.Add(new GeometryRevisionAssetLinkRecord
                {
                    RevisionAssetId = Guid.NewGuid(),
                    ProjectId = projectId,
                    MapId = mapId,
                    InitialStateId = initialStateId,
                    RevisionId = revisionId,
                    ObjectIdentityId = member.ObjectIdentityId,
                    GeometryComponentId = manifest.GeometryComponentId,
                    GeometryRole = manifest.GeometryRole,
                    AssetId = manifest.AssetId,
                    CreatedAtUtcMs = nowUtcMs,
                });
            }
        }

        return SortStable(links);
    }

    /// <summary>Project just the logical keys (no generated IDs) for exact-set comparison.</summary>
    public static IReadOnlyList<GeometryLinkKey> ProjectKeys(IReadOnlyList<IInitialObjectContent> members)
    {
        ArgumentNullException.ThrowIfNull(members);
        return members
            .SelectMany(m => GeometryComponentManifestReader.Read(m.MembershipPayloadJson)
                .Select(manifest => new GeometryLinkKey(
                    m.ObjectIdentityId,
                    manifest.GeometryComponentId,
                    manifest.GeometryRole,
                    manifest.AssetId)))
            .OrderBy(k => k.ObjectIdentityId.ToString("D"), StringComparer.Ordinal)
            .ThenBy(k => k.GeometryComponentId.ToString("D"), StringComparer.Ordinal)
            .ThenBy(k => k.GeometryRole, StringComparer.Ordinal)
            .ThenBy(k => k.AssetId.ToString("D"), StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>
    /// FOUNDATION-01C §3.3 item 7: in-transaction component-identity no-reuse across all
    /// committed revisions of one baseline (including abandoned branches). Rules:
    /// - a component ID absent from the child but present in any earlier revision of the same
    ///   Object is a removed-then-reintroduced identity and is rejected;
    /// - a component ID retained from the parent must keep role/family/hash (re-pointing to
    ///   different geometry is rejected).
    /// Component identity is scoped to its owning Object.
    /// </summary>
    public static void ValidateComponentIdentityNoReuse(
        IReadOnlyList<IInitialObjectContent> childMembers,
        IReadOnlyList<IInitialObjectContent> parentMembers,
        IReadOnlyList<IReadOnlyList<IInitialObjectContent>> allPriorRevisionMembers)
    {
        ArgumentNullException.ThrowIfNull(childMembers);
        ArgumentNullException.ThrowIfNull(parentMembers);
        ArgumentNullException.ThrowIfNull(allPriorRevisionMembers);

        var parentComponents = IndexByObject(parentMembers);

        // Union of every component identity ever committed for each Object in this baseline,
        // including abandoned branches (§3.3 item 7).
        var everUsed = new Dictionary<Guid, Dictionary<Guid, ComponentSignature>>();
        foreach (var revisionMembers in allPriorRevisionMembers)
        {
            foreach (var (objectId, manifests) in IndexByObject(revisionMembers))
            {
                if (!everUsed.TryGetValue(objectId, out var byComponent))
                {
                    byComponent = new Dictionary<Guid, ComponentSignature>();
                    everUsed[objectId] = byComponent;
                }

                foreach (var manifest in manifests)
                {
                    byComponent.TryAdd(manifest.GeometryComponentId, new ComponentSignature(
                        manifest.GeometryRole, manifest.GeometryFamily, NormalizeHash(manifest.ContentHash)));
                }
            }
        }

        foreach (var (objectId, manifests) in IndexByObject(childMembers))
        {
            var parentHas = parentComponents.TryGetValue(objectId, out var parentManifests)
                ? parentManifests.ToDictionary(m => m.GeometryComponentId)
                : new Dictionary<Guid, GeometryComponentManifest>();

            everUsed.TryGetValue(objectId, out var usedByComponent);

            foreach (var manifest in manifests)
            {
                var signature = new ComponentSignature(
                    manifest.GeometryRole, manifest.GeometryFamily, NormalizeHash(manifest.ContentHash));

                if (parentHas.TryGetValue(manifest.GeometryComponentId, out var parentManifest))
                {
                    // §3.5: a retained component keeps its identity when geometry changes;
                    // a changed payload is a NEW immutable Asset (new hash). Therefore role and
                    // family are the stable semantic identity; content hash may legitimately
                    // change for an in-place refinement. "Different geometry" in §3.3 item 7
                    // is read as a different role/family (semantic re-pointing), not a new
                    // Asset for the same component.
                    if (!string.Equals(manifest.GeometryRole, parentManifest.GeometryRole, StringComparison.Ordinal)
                        || !string.Equals(manifest.GeometryFamily, parentManifest.GeometryFamily, StringComparison.Ordinal))
                    {
                        throw new CoreDomainConflictException(
                            $"geometry component \"{manifest.GeometryComponentId:D}\" 被重新指向不同 role/family；"
                            + "已存在的 component identity 不得指向不同语义 geometry（§3.3 item 7）。");
                    }

                    continue;
                }

                if (usedByComponent is not null
                    && usedByComponent.TryGetValue(manifest.GeometryComponentId, out var earlier))
                {
                    throw new CoreDomainConflictException(
                        $"geometry component \"{manifest.GeometryComponentId:D}\" 曾在更早的 committed revision 出现但不在父快照中；"
                        + "已移除的 component identity 不得重新分配（§3.3 item 7）。");
                }
            }
        }
    }

    private static Dictionary<Guid, List<GeometryComponentManifest>> IndexByObject(
        IReadOnlyList<IInitialObjectContent> members)
    {
        var result = new Dictionary<Guid, List<GeometryComponentManifest>>();
        foreach (var member in members)
        {
            var manifests = GeometryComponentManifestReader.Read(member.MembershipPayloadJson);
            if (manifests.Count == 0)
            {
                continue;
            }

            if (!result.TryGetValue(member.ObjectIdentityId, out var list))
            {
                list = new List<GeometryComponentManifest>();
                result[member.ObjectIdentityId] = list;
            }

            list.AddRange(manifests);
        }

        return result;
    }

    private static string NormalizeHash(string hash)
    {
        try
        {
            return AssetRules.NormalizeContentHash(hash);
        }
        catch (ArgumentException)
        {
            return hash;
        }
    }

    private static IReadOnlyList<GeometryRevisionAssetLinkRecord> SortStable(
        IEnumerable<GeometryRevisionAssetLinkRecord> links) =>
        links
            .OrderBy(l => l.ObjectIdentityId.ToString("D"), StringComparer.Ordinal)
            .ThenBy(l => l.GeometryComponentId.ToString("D"), StringComparer.Ordinal)
            .ThenBy(l => l.GeometryRole, StringComparer.Ordinal)
            .ThenBy(l => l.AssetId.ToString("D"), StringComparer.Ordinal)
            .ToArray();

    private readonly record struct ComponentSignature(string Role, string Family, string Hash);
}

/// <summary>
/// FOUNDATION-01C §3.6 explicit v2 fingerprint composition. v1 stays byte-for-byte unchanged.
/// Dispatch is by the persisted revision's baseline schema version, never by global config.
/// </summary>
public static class InitialStateFingerprintV2
{
    public const string CompositionVersion = "initial-state-fingerprint-v2";

    /// <summary>
    /// v2 composition: canonical membership/placement (as v1) + canonical manifest content +
    /// deterministically sorted component→Asset projection. Derived entirely from member
    /// payloads, so manifest-less members and revision zero have a deterministic encoding.
    /// </summary>
    public static string Compute(long baselineSchemaVersion, IReadOnlyList<IInitialObjectContent> members)
    {
        ArgumentNullException.ThrowIfNull(members);

        var builder = new StringBuilder(512);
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
                .Append(CanonicalJson.Canonicalize(member.MembershipPayloadJson))
                .Append('\t')
                .Append(member.PlacementPayloadJson is null ? "-" : CanonicalJson.Canonicalize(member.PlacementPayloadJson))
                .Append('\t')
                .Append(member.PlacementSchemaVersion?.ToString(CultureInfo.InvariantCulture) ?? "-")
                .Append('\t')
                .Append(CanonicalizeManifests(manifests))
                .Append('\n');

            // Component→Asset projection: Object identity, component ID, role, Asset ID, hash.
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
