using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Domain.Assets;
using WorldView.Domain.Geometry;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Domain.Registry;

namespace WorldView.Application.UseCases;

/// <summary>Authoritative editing capability summary for the Map Editor surface.</summary>
public sealed record MapEditingReadiness(
    bool HasDeclaredExtent,
    bool HasPrecisionProfile,
    int MemberCount,
    bool CanUndo,
    bool CanRedo,
    MapExtent? Extent)
{
    public bool IsReady => HasDeclaredExtent && HasPrecisionProfile;
}

/// <summary>Read-only identity and editable definition projection for the inspector.</summary>
public sealed record MapObjectEditInfo(
    Guid ObjectIdentityId,
    string TypeKey,
    string CanonicalName,
    bool IsPoint)
{
    /// <summary>Type-specific definition field key editable in the inspector, if any.</summary>
    public string? EditableAttributeKey { get; init; }

    /// <summary>User-facing label of the type-specific definition field.</summary>
    public string? EditableAttributeLabel { get; init; }

    /// <summary>Current string value of the type-specific definition field.</summary>
    public string? EditableAttributeValue { get; init; }

    /// <summary>Declared enum values accepted for the editable definition field.</summary>
    public IReadOnlyList<string> EditableAttributeOptions { get; init; } = Array.Empty<string>();
}

/// <summary>Updated type-specific definition attribute identity, key and normalized value.</summary>
public sealed record UpdatedMapObjectAttribute(Guid ObjectIdentityId, string AttributeKey, string AttributeValue);

/// <summary>Created point identity and authoritative coordinates.</summary>
public sealed record CreatedMapPoint(Guid ObjectIdentityId, decimal X, decimal Y);

/// <summary>Renamed object identity and normalized canonical name.</summary>
public sealed record RenamedMapObject(Guid ObjectIdentityId, string CanonicalName);

/// <summary>Exact authoring coordinate supplied by the editor before profile quantization.</summary>
public readonly record struct MapCoordinate(decimal X, decimal Y);

/// <summary>Created line/polygon identity, type and default canonical name.</summary>
public sealed record CreatedMapGeometry(Guid ObjectIdentityId, string TypeKey, string CanonicalName);

/// <summary>
/// Formal Application boundary for the minimal manual Map Editor vertical slice:
/// initialize a blank Map for authoring (default extent + precision profile), create points,
/// move points (new immutable geometry Asset under the same component identity), delete an
/// object from the active Initial State revision, and move the authoritative cursor for
/// Undo/Redo. All writes remain Domain-authoritative through Initial State revisions and
/// Asset publication evidence; no table is written directly.
/// </summary>
public sealed class MapEditingUseCase(
    ICoreDomainDatabase database,
    IAssetStore assetStore,
    TimeProvider? timeProvider = null)
{
    /// <summary>Default extent used only when the user explicitly initializes a blank Map.</summary>
    public static readonly MapExtent DefaultExtent = new(-1000m, -1000m, 1000m, 1000m);

    /// <summary>Smallest meaningful feature size used by the explicit blank-Map initialization.</summary>
    public const decimal DefaultSmallestMeaningfulFeatureSize = 1m;

    public const string PointTypeKey = FirstSliceGeometryRoles.PointOfInterest;
    public const string PointGeometryRole = "location";
    public const string PointGeometryFamily = "point";

    public const string RiverTypeKey = "river";
    public const string RiverGeometryRole = "centerline";
    public const string RiverGeometryFamily = "line_string";

    public const string LandmassTypeKey = "landmass";
    public const string LandmassGeometryRole = "extent";
    public const string LandmassGeometryFamily = "polygon";

    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    private long NowUtcMs => _timeProvider.GetUtcNow().ToUnixTimeMilliseconds();

    /// <summary>Read editing readiness without mutating the Map.</summary>
    public MapEditingReadiness ReadReadiness(Guid projectId, Guid mapId)
    {
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        var hasProfile = HasPrecisionProfile(projectId, mapId, state);
        var canUndo = state.Snapshot.Revision.ParentRevisionId is not null
            && !IsAuthoringBaselineRevision(projectId, mapId, state);
        return new MapEditingReadiness(
            state.Snapshot.Extent is not null,
            hasProfile,
            state.Snapshot.Members.Count,
            canUndo,
            state.RedoChildren.Count > 0,
            state.Snapshot.Extent);
    }

    /// <summary>
    /// True when the active revision is the editor's initialization baseline (formal extent
    /// declaration over the empty revision-zero Map). The editor must not undo through this
    /// boundary back to an uninitialized Map.
    /// </summary>
    private bool IsAuthoringBaselineRevision(
        Guid projectId,
        Guid mapId,
        MapInitialStateRevisionState state)
    {
        if (state.Snapshot.Members.Count != 0
            || state.Snapshot.Extent is null
            || state.Snapshot.Revision.ParentRevisionId is not { } parentRevisionId)
        {
            return false;
        }

        var parent = MapInitialStateService.ReadRevisionSnapshot(database, projectId, mapId, parentRevisionId);
        return parent.Members.Count == 0 && parent.Extent is null;
    }

    /// <summary>
    /// Explicit initialization of an empty Map for authoring. Declares the default extent when
    /// absent, then installs the precision profile through the formal Profile Adoption path.
    /// Existing extent/profile facts are never overwritten.
    /// </summary>
    public async Task<MapEditingReadiness> InitializeForAuthoringAsync(
        Guid projectId,
        Guid mapId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        if (state.Snapshot.Members.Count > 0)
        {
            throw new CoreDomainConflictException(
                "地图已有内容，不能再用空白地图的默认范围初始化；当前仅支持初始化空白地图。");
        }

        if (state.Snapshot.Extent is null)
        {
            state = MapInitialStateService.DeclareMapExtent(
                database,
                projectId,
                mapId,
                state.Cursor.ActiveRevisionId,
                state.Cursor.CursorVersion,
                DefaultExtent,
                NowUtcMs);
        }

        if (!HasPrecisionProfile(projectId, mapId, state))
        {
            MapSpatialReferenceService.AdoptDefinition(
                database,
                new MapSpatialReferenceAdoptionRequest
                {
                    ProjectId = projectId,
                    MapId = mapId,
                    SmallestMeaningfulFeatureSize = DefaultSmallestMeaningfulFeatureSize,
                    NowUtcMs = NowUtcMs,
                });
        }

        return await Task.FromResult(ReadReadiness(projectId, mapId)).ConfigureAwait(false);
    }

    /// <summary>Create one point_of_interest with a user-visible default name at world coordinates.</summary>
    public async Task<CreatedMapPoint> CreatePointAsync(
        Guid projectId,
        Guid mapId,
        decimal x,
        decimal y,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        if (state.Snapshot.Extent is not { } extent || !HasPrecisionProfile(projectId, mapId, state))
        {
            throw new CoreDomainConflictException("地图尚未初始化编辑范围与精度配置，请先初始化编辑范围。");
        }

        var spatialReference = RequireSpatialReference(projectId, mapId);
        var profile = spatialReference.PrecisionProfile
            ?? throw new CoreDomainConflictException(GeometryPublicationPrecisionGate.MissingProfileMessage);
        x = QuantizeCoordinate(x, profile);
        y = QuantizeCoordinate(y, profile);
        if (!IsInsideExtent(extent, x, y))
        {
            throw new CoreDomainConflictException(
                $"点位 ({x}, {y}) 超出地图范围 [{extent.MinX}, {extent.MinY}] - [{extent.MaxX}, {extent.MaxY}]。");
        }

        var canonicalName = NextName(projectId, state, "Point");
        var definitionJson = JsonSerializer.Serialize(new
        {
            canonical_name = canonicalName,
            poi_category = "natural_feature",
        });

        var objectIdentityId = await CreateFirstSliceObjectAsync(
            projectId,
            mapId,
            PointTypeKey,
            PointGeometryRole,
            PointGeometryFamily,
            definitionJson,
            new[] { x, y },
            cancellationToken).ConfigureAwait(false);
        return new CreatedMapPoint(objectIdentityId, x, y);
    }

    /// <summary>Create one river line_string from draft vertices (at least two distinct vertices).</summary>
    public async Task<CreatedMapGeometry> CreateLineAsync(
        Guid projectId,
        Guid mapId,
        IReadOnlyList<MapCoordinate> vertices,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (state, extent, _, profile) = RequireAuthoringContext(projectId, mapId);
        var points = NormalizeVertices(vertices, profile, closeRing: false, minimumVertices: 2, "线");
        RequireInsideExtent(extent, points, "线");
        var canonicalName = NextName(projectId, state, "River");
        var definitionJson = JsonSerializer.Serialize(new
        {
            canonical_name = canonicalName,
            river_class = "perennial",
        });
        var body = points.Select(p => new[] { p.X, p.Y }).ToArray();
        var objectIdentityId = await CreateFirstSliceObjectAsync(
            projectId,
            mapId,
            RiverTypeKey,
            RiverGeometryRole,
            RiverGeometryFamily,
            definitionJson,
            body,
            cancellationToken).ConfigureAwait(false);
        return new CreatedMapGeometry(objectIdentityId, RiverTypeKey, canonicalName);
    }

    /// <summary>Create one landmass polygon from draft vertices (at least three distinct vertices; ring auto-closed).</summary>
    public async Task<CreatedMapGeometry> CreateLandmassAsync(
        Guid projectId,
        Guid mapId,
        IReadOnlyList<MapCoordinate> vertices,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (state, extent, _, profile) = RequireAuthoringContext(projectId, mapId);
        var points = NormalizeVertices(vertices, profile, closeRing: true, minimumVertices: 3, "面");
        RequireInsideExtent(extent, points, "面");
        var canonicalName = NextName(projectId, state, "Island");
        var definitionJson = JsonSerializer.Serialize(new
        {
            canonical_name = canonicalName,
            landform_class = "island",
        });
        var ring = points.Select(p => new[] { p.X, p.Y }).ToList();
        ring.Add(new[] { points[0].X, points[0].Y });
        var body = new[] { ring.ToArray() };
        var objectIdentityId = await CreateFirstSliceObjectAsync(
            projectId,
            mapId,
            LandmassTypeKey,
            LandmassGeometryRole,
            LandmassGeometryFamily,
            definitionJson,
            body,
            cancellationToken).ConfigureAwait(false);
        return new CreatedMapGeometry(objectIdentityId, LandmassTypeKey, canonicalName);
    }

    /// <summary>
    /// Move a point by publishing a new immutable geometry Asset under the existing component
    /// identity and appending one complete Initial State revision.
    /// </summary>
    public async Task MovePointAsync(
        Guid projectId,
        Guid mapId,
        Guid objectIdentityId,
        decimal x,
        decimal y,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        var extent = state.Snapshot.Extent
            ?? throw new CoreDomainConflictException("地图尚未声明范围，无法移动点位。");
        if (!HasPrecisionProfile(projectId, mapId, state))
        {
            throw new CoreDomainConflictException("地图尚未安装空间精度配置，无法移动点位。");
        }

        var spatialReference = RequireSpatialReference(projectId, mapId);
        var profile = spatialReference.PrecisionProfile
            ?? throw new CoreDomainConflictException(GeometryPublicationPrecisionGate.MissingProfileMessage);
        x = QuantizeCoordinate(x, profile);
        y = QuantizeCoordinate(y, profile);
        if (!IsInsideExtent(extent, x, y))
        {
            throw new CoreDomainConflictException(
                $"点位 ({x}, {y}) 超出地图范围 [{extent.MinX}, {extent.MinY}] - [{extent.MaxX}, {extent.MaxY}]。");
        }

        var target = state.Snapshot.Members.FirstOrDefault(m => m.ObjectIdentityId == objectIdentityId)
            ?? throw new CoreDomainConflictException($"对象 {objectIdentityId} 不在当前地图的初始状态中。");
        var identity = database.FindObject(projectId, objectIdentityId)
            ?? throw new CoreDomainConflictException($"对象 {objectIdentityId} 不存在。");
        var type = database.FindObjectType(projectId, identity.ObjectTypeId)
            ?? throw new CoreDomainDataException($"对象 {objectIdentityId} 引用的 Object Type 不存在。");
        if (!string.Equals(type.TypeKey, PointTypeKey, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException("当前最小编辑器仅支持移动点对象（point_of_interest）。");
        }

        var manifests = GeometryComponentManifestReader.Read(target.MembershipPayloadJson);
        var pointManifest = manifests.SingleOrDefault(m =>
            string.Equals(m.GeometryFamily, PointGeometryFamily, StringComparison.Ordinal))
            ?? throw new CoreDomainConflictException("点对象缺少可移动的点几何组件。");

        var envelopeBytes = BuildEnvelopeBytes(projectId, mapId, PointGeometryFamily, new[] { x, y });
        var (assetId, contentHash) = await PublishEnvelopeAssetAsync(
            projectId, envelopeBytes, spatialReference, pointManifest, cancellationToken).ConfigureAwait(false);

        var updatedMembershipJson = RewriteMembershipGeometryComponent(
            target.MembershipPayloadJson, pointManifest.GeometryComponentId, assetId, contentHash);
        var writes = state.Snapshot.Members.Select(m => new InitialObjectWrite
        {
            ObjectIdentityId = m.ObjectIdentityId,
            MembershipPayloadJson = m.ObjectIdentityId == objectIdentityId
                ? updatedMembershipJson
                : m.MembershipPayloadJson,
            PlacementPayloadJson = m.PlacementPayloadJson,
            PlacementSchemaVersion = m.PlacementSchemaVersion,
        }).ToArray();

        MapInitialStateService.AppendRevision(
            database,
            projectId,
            mapId,
            state.Cursor.ActiveRevisionId,
            state.Cursor.CursorVersion,
            writes,
            NowUtcMs);
    }

    /// <summary>
    /// Translate a line or landmass by a world-space delta: every vertex is quantized on the
    /// Map precision grid, checked against the declared extent, published as a new immutable
    /// geometry Asset under the same component identity, and appended as one complete
    /// Initial State revision. Returns false when quantization leaves every vertex unchanged.
    /// </summary>
    public async Task<bool> TranslateGeometryAsync(
        Guid projectId,
        Guid mapId,
        Guid objectIdentityId,
        decimal deltaX,
        decimal deltaY,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        var extent = state.Snapshot.Extent
            ?? throw new CoreDomainConflictException("地图尚未声明范围，无法平移对象。");
        if (!HasPrecisionProfile(projectId, mapId, state))
        {
            throw new CoreDomainConflictException("地图尚未安装空间精度配置，无法平移对象。");
        }

        var spatialReference = RequireSpatialReference(projectId, mapId);
        var profile = spatialReference.PrecisionProfile
            ?? throw new CoreDomainConflictException(GeometryPublicationPrecisionGate.MissingProfileMessage);

        var target = state.Snapshot.Members.FirstOrDefault(m => m.ObjectIdentityId == objectIdentityId)
            ?? throw new CoreDomainConflictException($"对象 {objectIdentityId} 不在当前地图的初始状态中。");
        var identity = database.FindObject(projectId, objectIdentityId)
            ?? throw new CoreDomainConflictException($"对象 {objectIdentityId} 不存在。");
        var type = database.FindObjectType(projectId, identity.ObjectTypeId)
            ?? throw new CoreDomainDataException($"对象 {objectIdentityId} 引用的 Object Type 不存在。");

        string geometryFamily;
        if (string.Equals(type.TypeKey, RiverTypeKey, StringComparison.Ordinal))
        {
            geometryFamily = RiverGeometryFamily;
        }
        else if (string.Equals(type.TypeKey, LandmassTypeKey, StringComparison.Ordinal))
        {
            geometryFamily = LandmassGeometryFamily;
        }
        else
        {
            throw new CoreDomainConflictException("当前最小编辑器仅支持整体平移线或面对象。");
        }

        var manifests = GeometryComponentManifestReader.Read(target.MembershipPayloadJson);
        var component = manifests.SingleOrDefault(m =>
            string.Equals(m.GeometryFamily, geometryFamily, StringComparison.Ordinal))
            ?? throw new CoreDomainConflictException("对象缺少可平移的线/面几何组件。");

        var originalBytes = await ReadAssetBytesAsync(component.ContentHash, cancellationToken).ConfigureAwait(false);
        var changed = false;
        object body;
        using (var document = JsonDocument.Parse(originalBytes))
        {
            if (!document.RootElement.TryGetProperty("body", out var bodyElement))
            {
                throw new CoreDomainDataException("几何 Asset 缺少 body。");
            }

            if (geometryFamily == RiverGeometryFamily)
            {
                var positions = new List<decimal[]>();
                foreach (var position in bodyElement.EnumerateArray())
                {
                    positions.Add(TranslatePosition(position, deltaX, deltaY, extent, profile, ref changed));
                }

                if (positions.Count < 2 || positions.Distinct(new PositionComparer()).Count() < 2)
                {
                    throw new CoreDomainConflictException("平移后线至少需要 2 个不同顶点。");
                }

                body = positions.ToArray();
            }
            else
            {
                var rings = new List<decimal[][]>();
                foreach (var ringElement in bodyElement.EnumerateArray())
                {
                    var ring = new List<decimal[]>();
                    foreach (var position in ringElement.EnumerateArray())
                    {
                        ring.Add(TranslatePosition(position, deltaX, deltaY, extent, profile, ref changed));
                    }

                    var distinctCount = ring.Count > 1 && ring[0].SequenceEqual(ring[^1])
                        ? ring.Take(ring.Count - 1).Distinct(new PositionComparer()).Count()
                        : ring.Distinct(new PositionComparer()).Count();
                    if (ring.Count < 4 || distinctCount < 3)
                    {
                        throw new CoreDomainConflictException("平移后面至少需要 3 个不同顶点并保持闭合环。");
                    }

                    rings.Add(ring.ToArray());
                }

                if (rings.Count == 0)
                {
                    throw new CoreDomainDataException("面几何缺少多边形环。");
                }

                body = rings.ToArray();
            }
        }

        if (!changed)
        {
            return false;
        }

        var envelopeBytes = BuildEnvelopeBytes(projectId, mapId, geometryFamily, body);
        var (assetId, contentHash) = await PublishEnvelopeAssetAsync(
            projectId, envelopeBytes, spatialReference, component, cancellationToken).ConfigureAwait(false);
        var updatedMembershipJson = RewriteMembershipGeometryComponent(
            target.MembershipPayloadJson, component.GeometryComponentId, assetId, contentHash);
        var writes = state.Snapshot.Members.Select(m => new InitialObjectWrite
        {
            ObjectIdentityId = m.ObjectIdentityId,
            MembershipPayloadJson = m.ObjectIdentityId == objectIdentityId
                ? updatedMembershipJson
                : m.MembershipPayloadJson,
            PlacementPayloadJson = m.PlacementPayloadJson,
            PlacementSchemaVersion = m.PlacementSchemaVersion,
        }).ToArray();

        MapInitialStateService.AppendRevision(
            database,
            projectId,
            mapId,
            state.Cursor.ActiveRevisionId,
            state.Cursor.CursorVersion,
            writes,
            NowUtcMs);
        return true;
    }

    /// <summary>
    /// Replace the full vertex list of an existing line or landmass. Input is normalized on
    /// the Map precision grid (adjacent duplicates removed, polygon rings closed), checked
    /// against the declared extent, published as a new immutable geometry Asset under the same
    /// component identity, and appended as one complete Initial State revision. Returns false
    /// when the normalized vertices equal the current geometry body.
    /// </summary>
    public async Task<bool> UpdateGeometryVerticesAsync(
        Guid projectId,
        Guid mapId,
        Guid objectIdentityId,
        IReadOnlyList<MapCoordinate>? vertices,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (state, extent, spatialReference, profile) = RequireAuthoringContext(projectId, mapId);

        var target = state.Snapshot.Members.FirstOrDefault(m => m.ObjectIdentityId == objectIdentityId)
            ?? throw new CoreDomainConflictException($"对象 {objectIdentityId} 不在当前地图的初始状态中。");
        var identity = database.FindObject(projectId, objectIdentityId)
            ?? throw new CoreDomainConflictException($"对象 {objectIdentityId} 不存在。");
        var type = database.FindObjectType(projectId, identity.ObjectTypeId)
            ?? throw new CoreDomainDataException($"对象 {objectIdentityId} 引用的 Object Type 不存在。");

        bool isPolygon;
        string geometryFamily;
        if (string.Equals(type.TypeKey, RiverTypeKey, StringComparison.Ordinal))
        {
            isPolygon = false;
            geometryFamily = RiverGeometryFamily;
        }
        else if (string.Equals(type.TypeKey, LandmassTypeKey, StringComparison.Ordinal))
        {
            isPolygon = true;
            geometryFamily = LandmassGeometryFamily;
        }
        else
        {
            throw new CoreDomainConflictException("当前最小编辑器仅支持编辑线或面的顶点。");
        }

        var normalized = NormalizeVertices(
            vertices,
            profile,
            closeRing: isPolygon,
            minimumVertices: isPolygon ? 3 : 2,
            label: isPolygon ? "面" : "线");
        RequireInsideExtent(extent, normalized, isPolygon ? "面" : "线");

        object body;
        if (isPolygon)
        {
            var ring = normalized.Select(p => new[] { p.X, p.Y }).ToList();
            ring.Add(new[] { normalized[0].X, normalized[0].Y });
            body = new[] { ring.ToArray() };
        }
        else
        {
            body = normalized.Select(p => new[] { p.X, p.Y }).ToArray();
        }

        var manifests = GeometryComponentManifestReader.Read(target.MembershipPayloadJson);
        var component = manifests.SingleOrDefault(m =>
            string.Equals(m.GeometryFamily, geometryFamily, StringComparison.Ordinal))
            ?? throw new CoreDomainConflictException("对象缺少可更新的线/面几何组件。");

        var currentBytes = await ReadAssetBytesAsync(component.ContentHash, cancellationToken).ConfigureAwait(false);
        if (BodyMatches(currentBytes, body))
        {
            return false;
        }

        var envelopeBytes = BuildEnvelopeBytes(projectId, mapId, geometryFamily, body);
        var (assetId, contentHash) = await PublishEnvelopeAssetAsync(
            projectId, envelopeBytes, spatialReference, component, cancellationToken).ConfigureAwait(false);
        var updatedMembershipJson = RewriteMembershipGeometryComponent(
            target.MembershipPayloadJson, component.GeometryComponentId, assetId, contentHash);
        var writes = state.Snapshot.Members.Select(m => new InitialObjectWrite
        {
            ObjectIdentityId = m.ObjectIdentityId,
            MembershipPayloadJson = m.ObjectIdentityId == objectIdentityId
                ? updatedMembershipJson
                : m.MembershipPayloadJson,
            PlacementPayloadJson = m.PlacementPayloadJson,
            PlacementSchemaVersion = m.PlacementSchemaVersion,
        }).ToArray();

        MapInitialStateService.AppendRevision(
            database,
            projectId,
            mapId,
            state.Cursor.ActiveRevisionId,
            state.Cursor.CursorVersion,
            writes,
            NowUtcMs);
        return true;
    }

    private static bool BodyMatches(byte[] currentEnvelopeBytes, object newBody)
    {
        using var document = JsonDocument.Parse(currentEnvelopeBytes);
        if (!document.RootElement.TryGetProperty("body", out var currentBody))
        {
            return false;
        }

        var serializedNewBody = JsonSerializer.SerializeToElement(newBody);
        return JsonElement.DeepEquals(currentBody, serializedNewBody);
    }

    private static decimal[] TranslatePosition(
        JsonElement position,
        decimal deltaX,
        decimal deltaY,
        MapExtent extent,
        CoordinatePrecisionProfileRecord profile,
        ref bool changed)
    {
        if (position.ValueKind != JsonValueKind.Array || position.GetArrayLength() != 2)
        {
            throw new CoreDomainDataException("几何顶点必须是二维坐标数组。");
        }

        var x = QuantizeCoordinate(position[0].GetDecimal() + deltaX, profile);
        var y = QuantizeCoordinate(position[1].GetDecimal() + deltaY, profile);
        if (!IsInsideExtent(extent, x, y))
        {
            throw new CoreDomainConflictException(
                $"平移后顶点 ({x}, {y}) 超出地图范围 [{extent.MinX}, {extent.MinY}] - [{extent.MaxX}, {extent.MaxY}]。");
        }

        if (x != position[0].GetDecimal() || y != position[1].GetDecimal())
        {
            changed = true;
        }

        return new[] { x, y };
    }

    private sealed class PositionComparer : IEqualityComparer<decimal[]>
    {
        public bool Equals(decimal[]? left, decimal[]? right)
            => left is not null && right is not null && left.Length == 2 && right.Length == 2
                && left[0] == right[0] && left[1] == right[1];

        public int GetHashCode(decimal[] obj) => HashCode.Combine(obj[0], obj[1]);
    }

    private async Task<byte[]> ReadAssetBytesAsync(string contentHash, CancellationToken cancellationToken)
    {
        await using var stream = await assetStore.OpenReadAsync(contentHash, cancellationToken).ConfigureAwait(false)
            ?? throw new CoreDomainDataException($"几何 Asset {contentHash} 缺少字节数据。");
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
        return buffer.ToArray();
    }

    /// <summary>Delete an object from the active Initial State revision (revision history remains).</summary>
    public Task DeleteObjectAsync(
        Guid projectId,
        Guid mapId,
        Guid objectIdentityId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        if (!state.Snapshot.Members.Any(m => m.ObjectIdentityId == objectIdentityId))
        {
            throw new CoreDomainConflictException($"对象 {objectIdentityId} 不在当前地图的初始状态中，无法删除。");
        }

        var writes = state.Snapshot.Members
            .Where(m => m.ObjectIdentityId != objectIdentityId)
            .Select(m => new InitialObjectWrite
            {
                ObjectIdentityId = m.ObjectIdentityId,
                MembershipPayloadJson = m.MembershipPayloadJson,
                PlacementPayloadJson = m.PlacementPayloadJson,
                PlacementSchemaVersion = m.PlacementSchemaVersion,
            })
            .ToArray();

        MapInitialStateService.AppendRevision(
            database,
            projectId,
            mapId,
            state.Cursor.ActiveRevisionId,
            state.Cursor.CursorVersion,
            writes,
            NowUtcMs);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Edit the current Object Definition's canonical_name through the formal CAS definition
    /// service while preserving all unrelated descriptor fields. Definition edits are
    /// retroactive current-definition changes and therefore are not part of Initial State
    /// revision Undo/Redo history.
    /// </summary>
    public Task<RenamedMapObject> RenameObjectAsync(
        Guid projectId,
        Guid mapId,
        Guid objectIdentityId,
        string newCanonicalName,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var name = (newCanonicalName ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            throw new CoreDomainConflictException("对象名称不能为空。");
        }

        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        if (!state.Snapshot.Members.Any(m => m.ObjectIdentityId == objectIdentityId))
        {
            throw new CoreDomainConflictException($"对象 {objectIdentityId} 不在当前地图的初始状态中，无法重命名。");
        }

        var definition = database.ReadObjectDefinition(projectId, objectIdentityId)
            ?? throw new CoreDomainConflictException($"对象 {objectIdentityId} 缺少当前定义，无法重命名。");
        var root = JsonNode.Parse(definition.DefinitionPayloadJson) as JsonObject
            ?? throw new CoreDomainDataException("Object Definition payload 必须为 JSON object。");
        root["canonical_name"] = name;
        ObjectDefinitionService.EditDefinition(
            database,
            projectId,
            objectIdentityId,
            definition.DefinitionHash,
            root.ToJsonString(),
            definition.DefinitionSchemaVersion,
            NowUtcMs);
        return Task.FromResult(new RenamedMapObject(objectIdentityId, name));
    }

    /// <summary>Return the inspector-editable type-specific definition field and enum options.</summary>
    public static (string Key, string Label, IReadOnlyList<string> Options)? GetEditableAttribute(string typeKey) => typeKey switch
    {
        PointTypeKey => ("poi_category", "POI 类别", new[] { "landmark", "natural_feature", "facility", "heritage", "other" }),
        RiverTypeKey => ("river_class", "河流类型", new[] { "perennial", "seasonal", "intermittent", "other" }),
        LandmassTypeKey => ("landform_class", "地貌类型", new[] { "continent", "island", "archipelago", "other" }),
        _ => null,
    };

    /// <summary>
    /// Edit one type-specific Object Definition string field (poi_category / river_class /
    /// landform_class) through the formal CAS definition service, preserving canonical_name
    /// and all unrelated descriptor fields. Definition edits are not part of Initial State
    /// revision Undo/Redo history.
    /// </summary>
    public Task<UpdatedMapObjectAttribute> UpdateObjectAttributeAsync(
        Guid projectId,
        Guid mapId,
        Guid objectIdentityId,
        string attributeKey,
        string? newValue,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        if (!state.Snapshot.Members.Any(m => m.ObjectIdentityId == objectIdentityId))
        {
            throw new CoreDomainConflictException($"对象 {objectIdentityId} 不在当前地图的初始状态中，无法编辑属性。");
        }

        var identity = database.FindObject(projectId, objectIdentityId)
            ?? throw new CoreDomainConflictException($"对象 {objectIdentityId} 不存在。");
        var type = database.FindObjectType(projectId, identity.ObjectTypeId)
            ?? throw new CoreDomainDataException($"对象 {objectIdentityId} 引用的 Object Type 不存在。");
        var editable = GetEditableAttribute(type.TypeKey)
            ?? throw new CoreDomainConflictException($"对象类型 \"{type.TypeKey}\" 暂无可编辑属性字段。");
        if (!string.Equals(attributeKey, editable.Key, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException(
                $"对象类型 \"{type.TypeKey}\" 的属性字段应为 \"{editable.Key}\"，而不是 \"{attributeKey}\"。");
        }

        var value = (newValue ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            throw new CoreDomainConflictException("属性值不能为空。");
        }

        if (value.Length > 64)
        {
            throw new CoreDomainConflictException("属性值不能超过 64 个字符。");
        }

        if (!editable.Options.Contains(value, StringComparer.Ordinal))
        {
            throw new CoreDomainConflictException(
                $"属性 \"{editable.Key}\" 必须为以下值之一：{string.Join(" / ", editable.Options)}。");
        }

        var definition = database.ReadObjectDefinition(projectId, objectIdentityId)
            ?? throw new CoreDomainConflictException($"对象 {objectIdentityId} 缺少当前定义，无法编辑属性。");
        var root = JsonNode.Parse(definition.DefinitionPayloadJson) as JsonObject
            ?? throw new CoreDomainDataException("Object Definition payload 必须为 JSON object。");
        root[editable.Key] = value;
        ObjectDefinitionService.EditDefinition(
            database,
            projectId,
            objectIdentityId,
            definition.DefinitionHash,
            root.ToJsonString(),
            definition.DefinitionSchemaVersion,
            NowUtcMs);
        return Task.FromResult(new UpdatedMapObjectAttribute(objectIdentityId, editable.Key, value));
    }

    public Task UndoAsync(
        Guid projectId,
        Guid mapId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        if (state.Snapshot.Revision.ParentRevisionId is null
            || IsAuthoringBaselineRevision(projectId, mapId, state))
        {
            throw new CoreDomainConflictException("没有可撤销的编辑操作（初始化基线不可撤销）。");
        }

        MapInitialStateService.Undo(
            database,
            projectId,
            mapId,
            state.Cursor.ActiveRevisionId,
            state.Cursor.CursorVersion,
            NowUtcMs);
        return Task.CompletedTask;
    }

    public Task RedoAsync(
        Guid projectId,
        Guid mapId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        if (state.RedoChildren.Count == 0)
        {
            throw new CoreDomainConflictException("没有可重做的操作。");
        }

        MapInitialStateService.Redo(
            database,
            projectId,
            mapId,
            state.Cursor.ActiveRevisionId,
            state.Cursor.CursorVersion,
            childRevisionId: null,
            NowUtcMs);
        return Task.CompletedTask;
    }

    /// <summary>Read inspector fields for a currently active member; null when it is not present.</summary>
    public MapObjectEditInfo? ReadObjectInfo(Guid projectId, Guid mapId, Guid objectIdentityId)
    {
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        return state.Snapshot.Members.Any(m => m.ObjectIdentityId == objectIdentityId)
            ? ReadObjectInfoCore(projectId, objectIdentityId)
            : null;
    }

    /// <summary>Read every active member of the map in authoritative Initial State member order.</summary>
    public IReadOnlyList<MapObjectEditInfo> ReadActiveObjects(Guid projectId, Guid mapId)
    {
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        var result = new List<MapObjectEditInfo>(state.Snapshot.Members.Count);
        foreach (var member in state.Snapshot.Members)
        {
            if (ReadObjectInfoCore(projectId, member.ObjectIdentityId) is { } info)
            {
                result.Add(info);
            }
        }

        return result;
    }

    private MapObjectEditInfo? ReadObjectInfoCore(Guid projectId, Guid objectIdentityId)
    {
        var identity = database.FindObject(projectId, objectIdentityId);
        var type = identity is null ? null : database.FindObjectType(projectId, identity.ObjectTypeId);
        var definition = database.ReadObjectDefinition(projectId, objectIdentityId);
        var typeKey = type?.TypeKey ?? "unknown";
        var editable = GetEditableAttribute(typeKey);
        return new MapObjectEditInfo(
            objectIdentityId,
            typeKey,
            ReadCanonicalName(definition?.DefinitionPayloadJson) ?? "（未命名）",
            string.Equals(typeKey, PointTypeKey, StringComparison.Ordinal))
        {
            EditableAttributeKey = editable?.Key,
            EditableAttributeLabel = editable?.Label,
            EditableAttributeValue = editable is { } field
                ? ReadStringProperty(definition?.DefinitionPayloadJson, field.Key) ?? string.Empty
                : null,
            EditableAttributeOptions = editable?.Options ?? Array.Empty<string>(),
        };
    }

    private static string? ReadStringProperty(string? definitionPayloadJson, string propertyName)
    {
        if (string.IsNullOrWhiteSpace(definitionPayloadJson))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(definitionPayloadJson);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty(propertyName, out var value)
                && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<Guid> CreateFirstSliceObjectAsync(
        Guid projectId,
        Guid mapId,
        string typeKey,
        string geometryRole,
        string geometryFamily,
        string definitionJson,
        object body,
        CancellationToken cancellationToken)
    {
        var author = new AuthorFirstSliceGeometryUseCase(database, assetStore, _timeProvider);
        var envelopeBytes = BuildEnvelopeBytes(projectId, mapId, geometryFamily, body);
        var result = await author.ExecuteAsync(
            new AuthorFirstSliceGeometryRequest
            {
                ProjectId = projectId,
                MapId = mapId,
                Object = new FirstSliceGeometryAuthoringInput
                {
                    TypeKey = typeKey,
                    DefinitionPayloadJson = definitionJson,
                    Components = new[]
                    {
                        new FirstSliceGeometryComponentInput
                        {
                            GeometryComponentId = GeometryRules.NewComponentId(),
                            GeometryRole = geometryRole,
                            GeometryFamily = geometryFamily,
                            EnvelopeBytes = envelopeBytes,
                        },
                    },
                },
            },
            cancellationToken).ConfigureAwait(false);
        return result.ObjectIdentityId;
    }

    private (MapInitialStateRevisionState State,
        MapExtent Extent,
        SpatialReferenceDefinitionRecord SpatialReference,
        CoordinatePrecisionProfileRecord Profile) RequireAuthoringContext(Guid projectId, Guid mapId)
    {
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        var extent = state.Snapshot.Extent
            ?? throw new CoreDomainConflictException("地图尚未初始化编辑范围与精度配置，请先初始化编辑范围。");
        var spatialReference = RequireSpatialReference(projectId, mapId);
        var profile = spatialReference.PrecisionProfile
            ?? throw new CoreDomainConflictException(GeometryPublicationPrecisionGate.MissingProfileMessage);
        return (state, extent, spatialReference, profile);
    }

    private static List<MapCoordinate> NormalizeVertices(
        IReadOnlyList<MapCoordinate>? vertices,
        CoordinatePrecisionProfileRecord profile,
        bool closeRing,
        int minimumVertices,
        string label)
    {
        if (vertices is null || vertices.Count == 0)
        {
            throw new CoreDomainConflictException($"{label}至少需要 {minimumVertices} 个不同顶点。");
        }

        var normalized = new List<MapCoordinate>(vertices.Count);
        foreach (var vertex in vertices)
        {
            var point = new MapCoordinate(
                QuantizeCoordinate(vertex.X, profile),
                QuantizeCoordinate(vertex.Y, profile));
            if (normalized.Count == 0 || normalized[^1] != point)
            {
                normalized.Add(point);
            }
        }

        if (closeRing && normalized.Count > 1 && normalized[^1] == normalized[0])
        {
            normalized.RemoveAt(normalized.Count - 1);
        }

        if (normalized.Count < minimumVertices || normalized.Distinct().Count() < minimumVertices)
        {
            throw new CoreDomainConflictException($"{label}至少需要 {minimumVertices} 个不同顶点。");
        }

        return normalized;
    }

    private static void RequireInsideExtent(MapExtent extent, IReadOnlyList<MapCoordinate> vertices, string label)
    {
        foreach (var vertex in vertices)
        {
            if (!IsInsideExtent(extent, vertex.X, vertex.Y))
            {
                throw new CoreDomainConflictException(
                    $"{label}顶点 ({vertex.X}, {vertex.Y}) 超出地图范围 "
                    + $"[{extent.MinX}, {extent.MinY}] - [{extent.MaxX}, {extent.MaxY}]。");
            }
        }
    }

    private string NextName(Guid projectId, MapInitialStateRevisionState state, string prefix)
    {
        var existing = new HashSet<string>(StringComparer.Ordinal);
        foreach (var member in state.Snapshot.Members)
        {
            var definition = database.ReadObjectDefinition(projectId, member.ObjectIdentityId);
            if (ReadCanonicalName(definition?.DefinitionPayloadJson) is { Length: > 0 } name)
            {
                existing.Add(name);
            }
        }

        for (var number = 1; ; number++)
        {
            var candidate = $"{prefix} {number}";
            if (!existing.Contains(candidate))
            {
                return candidate;
            }
        }
    }

    private static string? ReadCanonicalName(string? definitionPayloadJson)
    {
        if (string.IsNullOrWhiteSpace(definitionPayloadJson))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(definitionPayloadJson);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("canonical_name", out var value)
                && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private bool HasPrecisionProfile(Guid projectId, Guid mapId, MapInitialStateRevisionState state)
    {
        var map = database.FindMap(projectId, mapId);
        if (map?.SpatialReferenceId is not { Length: > 0 } spatialReferenceId)
        {
            return false;
        }

        var definition = database.FindSpatialReferenceDefinition(projectId, spatialReferenceId);
        return definition?.PrecisionProfile is not null;
    }

    private SpatialReferenceDefinitionRecord RequireSpatialReference(Guid projectId, Guid mapId)
    {
        var map = database.FindMap(projectId, mapId)
            ?? throw new CoreDomainConflictException($"Map {mapId} 不存在或不属于 Project {projectId}。");
        if (string.IsNullOrWhiteSpace(map.SpatialReferenceId))
        {
            throw new CoreDomainConflictException($"Map {mapId} 未绑定 Spatial Reference。");
        }

        var spatialReference = database.FindSpatialReferenceDefinition(projectId, map.SpatialReferenceId)
            ?? throw new CoreDomainDataException($"Map {mapId} 绑定的 Spatial Reference 不存在。");
        GeometryPublicationPrecisionGate.RequireProfile(spatialReference);
        return spatialReference;
    }

    private byte[] BuildEnvelopeBytes(
        Guid projectId,
        Guid mapId,
        string geometryFamily,
        object body)
    {
        var spatialReference = RequireSpatialReference(projectId, mapId);
        var profile = spatialReference.PrecisionProfile
            ?? throw new CoreDomainConflictException(GeometryPublicationPrecisionGate.MissingProfileMessage);
        var json = JsonSerializer.Serialize(new
        {
            format_id = GeometryAssetEnvelope.FormatId,
            format_version = GeometryAssetEnvelope.CurrentFormatVersion,
            spatial_reference_id = spatialReference.SpatialReferenceId,
            axis_order = spatialReference.AxisOrder.ToString(),
            unit = spatialReference.CoordinateUnit,
            coordinate_precision_profile_id = profile.ProfileId,
            geometry_family = geometryFamily,
            dimension = GeometryRules.SupportedDimension,
            body,
        });
        return Encoding.UTF8.GetBytes(json);
    }

    private async Task<(Guid AssetId, string ContentHash)> PublishEnvelopeAssetAsync(
        Guid projectId,
        byte[] envelopeBytes,
        SpatialReferenceDefinitionRecord spatialReference,
        GeometryComponentManifest component,
        CancellationToken cancellationToken)
    {
        var profile = spatialReference.PrecisionProfile
            ?? throw new CoreDomainConflictException(GeometryPublicationPrecisionGate.MissingProfileMessage);
        var declaredProof = GeometryEnvelopeValidator.Validate(envelopeBytes, profile);
        RequireProofMatchesIntent(declaredProof, spatialReference, spatialReference.SpatialReferenceId, component);

        var contentHash = AssetRules.Sha256Hex(envelopeBytes);
        var put = await assetStore.PutAsync(
            new MemoryStream(envelopeBytes, writable: false), cancellationToken).ConfigureAwait(false);
        if (!put.Success || !string.Equals(put.ContentHash, contentHash, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException(
                $"IAssetStore.PutAsync 未返回与本地计算一致的 SHA-256：{put.Diagnostic ?? "hash mismatch"}");
        }

        byte[] publishedBytes;
        await using (var published = await assetStore.OpenReadAsync(contentHash, cancellationToken).ConfigureAwait(false))
        {
            if (published is null)
            {
                throw new CoreDomainDataException($"Asset {contentHash} 已登记但字节不可读取（Asset Store 数据损坏）。");
            }

            using var buffer = new MemoryStream();
            await published.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
            publishedBytes = buffer.ToArray();
        }

        var digest = await AssetByteDigest.MeasureAsync(
            new MemoryStream(publishedBytes, writable: false), cancellationToken).ConfigureAwait(false);
        if (!string.Equals(digest.ContentHash, contentHash, StringComparison.Ordinal)
            || digest.ByteLength != envelopeBytes.LongLength)
        {
            throw new CoreDomainDataException($"Asset {contentHash} 的回读字节摘要与发布输入不一致。");
        }

        var proof = GeometryEnvelopeValidator.Validate(publishedBytes, profile);
        RequireProofMatchesIntent(proof, spatialReference, spatialReference.SpatialReferenceId, component);
        var nowUtcMs = NowUtcMs;
        var asset = database.FindAssetByContentHash(projectId, "sha-256", contentHash)
            ?? AssetService.RegisterAsset(
                database, projectId, Guid.NewGuid(), contentHash,
                digest.ByteLength, "application/json", "1", nowUtcMs);
        database.MarkAssetVerified(projectId, asset.AssetId, digest, nowUtcMs);
        database.RecordAssetEnvelopeValidation(projectId, asset.AssetId, proof, nowUtcMs);
        return (asset.AssetId, contentHash);
    }

    private static void RequireProofMatchesIntent(
        EnvelopeValidationProof proof,
        SpatialReferenceDefinitionRecord spatialReference,
        string mapSpatialReferenceId,
        GeometryComponentManifest component)
    {
        if (!string.Equals(proof.GeometryFamily, component.GeometryFamily, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException(
                $"envelope geometry_family \"{proof.GeometryFamily}\" 与声明的 \"{component.GeometryFamily}\" 不一致。");
        }

        if (!string.Equals(proof.SpatialReferenceId, mapSpatialReferenceId, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException(
                $"envelope spatial_reference_id \"{proof.SpatialReferenceId}\" 与 Map Spatial Reference "
                + $"\"{mapSpatialReferenceId}\" 不一致。");
        }

        if (!string.Equals(proof.AxisOrder, spatialReference.AxisOrder.ToString(), StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException("envelope axis_order 与 Map Spatial Reference 不一致。");
        }

        if (!string.Equals(proof.Unit, spatialReference.CoordinateUnit, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException("envelope unit 与 Map Spatial Reference coordinate_unit 不一致。");
        }

        var profile = spatialReference.PrecisionProfile
            ?? throw new CoreDomainConflictException(GeometryPublicationPrecisionGate.MissingProfileMessage);
        if (!string.Equals(proof.CoordinatePrecisionProfileId, profile.ProfileId, StringComparison.Ordinal))
        {
            throw new CoreDomainConflictException("envelope coordinate_precision_profile_id 与 Spatial Reference precision profile 不一致。");
        }
    }

    private static string RewriteMembershipGeometryComponent(
        string membershipPayloadJson,
        Guid geometryComponentId,
        Guid assetId,
        string contentHash)
    {
        var root = JsonNode.Parse(membershipPayloadJson) as JsonObject
            ?? throw new CoreDomainDataException("Initial State membership payload 必须为 JSON object。");
        var components = root[GeometryComponentManifestReader.FieldName] as JsonArray
            ?? throw new CoreDomainDataException("点对象 membership 缺少 geometry_components。");
        JsonObject? updated = null;
        foreach (var node in components)
        {
            if (node is not JsonObject item)
            {
                continue;
            }

            if (Guid.TryParse(item["geometry_component_id"]?.GetValue<string>(), out var componentId)
                && componentId == geometryComponentId)
            {
                updated = item;
                break;
            }
        }

        if (updated is null)
        {
            throw new CoreDomainDataException($"membership 中找不到几何组件 {geometryComponentId:D}。");
        }

        updated["asset_id"] = assetId.ToString("D");
        updated["content_hash"] = contentHash;
        return CanonicalJson.Canonicalize(root.ToJsonString());
    }

    /// <summary>Snap an authored coordinate to the Map precision profile's decimal grid.</summary>
    public static decimal QuantizeCoordinate(decimal value, CoordinatePrecisionProfileRecord profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var decimalPlaces = ExactGeometryCoordinates.ParseDecimalPlaces(profile.NumericRepresentation);
        var rounded = decimal.Round(value, decimalPlaces, profile.RoundingMode);
        ExactGeometryCoordinates.RequireWithinConversionBudget(
            rounded, decimalPlaces, profile.MaximumAbsoluteQuantizationError);
        return rounded;
    }

    private static bool IsInsideExtent(MapExtent extent, decimal x, decimal y)
        => x >= extent.MinX && x <= extent.MaxX && y >= extent.MinY && y <= extent.MaxY;
}