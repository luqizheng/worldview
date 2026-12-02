using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Application.Bootstrap;
using WorldView.Application.UseCases;
using WorldView.Domain.Assets;
using WorldView.Domain.Geometry;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Domain.Projects;
using WorldView.Domain.Registry;
using WorldView.Infrastructure.Assets;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;
using WorldView.Infrastructure.Tests.Persistence.Fixtures;
using Moq;
using Xunit;

namespace WorldView.Infrastructure.Tests.Persistence.CoreDomain;

/// <summary>
/// FOUNDATION-01C Stage 5: the Application use case drives the complete first-slice geometry
/// publication flow against the real SQLite Core Domain adapter and a real file Asset Store.
/// Bytes are published before the final Domain write; Core Asset metadata, Verified state,
/// revision, member, link and cursor are asserted as one committed V2 snapshot. Negative cases
/// prove fail-closed behavior without leaving partial formal state.
/// </summary>
public sealed class Foundation01CApplicationOrchestrationTests : IDisposable
{
    private const long Now = 20_000L;
    private const string ProfileId = "test-01c:application-precision-v1";
    private const string SpatialReferenceId = "test-01c:application-cartesian-v1";

    private readonly string _root;
    private readonly SqliteMemoryDatabase _database = new();
    private readonly SqliteCoreDomainDatabase _core;
    private bool _fileStoreCreated;

    public Foundation01CApplicationOrchestrationTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"wv-01c-app-{Guid.NewGuid():N}");
        _core = _database.Core;
    }

    public void Dispose()
    {
        _database.DisposeAsync().AsTask().GetAwaiter().GetResult();
        if (_fileStoreCreated)
        {
            try { Directory.Delete(_root, recursive: true); }
            catch (IOException) { }
        }
    }

    private SqliteConnectionAccess Access() => _database.Access;

    private FileAssetStore CreateFileAssetStore()
    {
        _fileStoreCreated = true;
        return new FileAssetStore(_root);
    }

    private long CountRows(string table, string? where = null) =>
        Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT COUNT(*) FROM {table} {where ?? string.Empty};";
            return (long)command.ExecuteScalar()!;
        });

    private string[] ReadLinks(Guid revisionId) =>
        Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"""
                SELECT object_identity_id, geometry_component_id, geometry_role, asset_id
                FROM core_map_initial_state_revision_asset WHERE revision_id = '{revisionId:D}';
                """;
            using var reader = command.ExecuteReader();
            var rows = new List<string>();
            while (reader.Read())
            {
                rows.Add(string.Join("|",
                    reader.GetGuid(0).ToString("D"),
                    reader.GetGuid(1).ToString("D"),
                    reader.GetString(2),
                    reader.GetGuid(3).ToString("D")));
            }

            return rows.ToArray();
        });

    private (ProjectRecord Project, Guid MapId) SeedMap(bool withPrecisionProfile)
    {
        var project = ProjectRules.CreateProject("01C application", Now);
        _core.InsertProject(ProjectCreationPlan.Create(project));
        var mapPlan = MapRules.CreateMap(project, "01C Application Map", Now + 1);
        mapPlan = mapPlan with
        {
            Map = mapPlan.Map with { MapSpaceId = Guid.NewGuid().ToString("N") },
        };
        _core.CreateMapStructure(mapPlan);

        if (withPrecisionProfile)
        {
            SpatialReferenceFixtureSeed.SeedDefinition(Access(), TestSpatialReference(project.ProjectId));
            SpatialReferenceFixtureSeed.SeedBinding(_database.Access,  project.ProjectId, mapPlan.Map.MapId, SpatialReferenceId, Now + 2);
        }

        return (project, mapPlan.Map.MapId);
    }

    private static SpatialReferenceDefinitionRecord TestSpatialReference(Guid projectId) => new()
    {
        ProjectId = projectId,
        SpatialReferenceId = SpatialReferenceId,
        DefinitionVersion = 1,
        Kind = SpatialReferenceKind.LocalCartesian,
        CoordinateUnit = "world-unit",
        AxisOrder = SpatialAxisOrder.XY,
        Dimension = 2,
        ValidDomainJson = """{"max_x":"1000000","max_y":"1000000","min_x":"-1000000","min_y":"-1000000"}""",
        WrapBehavior = SpatialWrapBehavior.None,
        VerticalReferenceId = null,
        PrecisionProfile = new CoordinatePrecisionProfileRecord
        {
            ProfileId = ProfileId,
            Version = 1,
            CoordinateUnit = "world-unit",
            AxisOrder = SpatialAxisOrder.XY,
            // r10 形状：decimal-fixed/2；坐标族 0..1000 全部通过 B3/B4′。
            NumericRepresentation = "decimal-fixed/2",
            MaximumAbsoluteQuantizationError = 0.05m,
            RoundingMode = MidpointRounding.ToEven,
            MinimumAuthoringTolerance = 0.5m,
            SmallestMeaningfulFeatureSize = 1m,
        },
        DefinitionParametersJson = """{"origin_x":"0","origin_y":"0"}""",
        MeasurementCapabilitiesJson = """{"area":true,"distance":true}""",
        ProvenanceJson = """{"source":"test-fixture"}""",
        DefinitionFingerprint = string.Empty,
        CreatedAtUtcMs = Now + 1,
    };

    private static byte[] EnvelopeBytes(string family, string profile = ProfileId)
    {
        object body = family switch
        {
            "point" => new double[] { 1, 2 },
            "line_string" => new double[][] { [1, 2], [3, 4] },
            "polygon" => new double[][][]
            {
                [new double[] { 0, 0 }, new double[] { 1, 0 }, new double[] { 1, 1 }, new double[] { 0, 0 }],
            },
            _ => throw new ArgumentOutOfRangeException(nameof(family), family, "unsupported test family"),
        };

        return Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
        {
            format_id = GeometryAssetEnvelope.FormatId,
            format_version = 1,
            spatial_reference_id = SpatialReferenceId,
            axis_order = "XY",
            unit = "world-unit",
            coordinate_precision_profile_id = profile,
            geometry_family = family,
            dimension = GeometryRules.SupportedDimension,
            body,
        }));
    }

    private static AuthorFirstSliceGeometryRequest Request(
        Guid projectId,
        Guid mapId,
        string typeKey,
        string role,
        string family,
        string definitionPayload,
        byte[] envelopeBytes,
        Guid? componentId = null) => new()
    {
        ProjectId = projectId,
        MapId = mapId,
        Object = new FirstSliceGeometryAuthoringInput
        {
            TypeKey = typeKey,
            DefinitionPayloadJson = definitionPayload,
            Components =
            [
                new FirstSliceGeometryComponentInput
                {
                    GeometryComponentId = componentId ?? GeometryRules.NewComponentId(),
                    GeometryRole = role,
                    GeometryFamily = family,
                    EnvelopeBytes = envelopeBytes,
                },
            ],
        },
    };

    [Theory]
    [InlineData(
        "point_of_interest", "location", "point",
        """{"canonical_name":"Spring","poi_category":"natural_feature"}""")]
    [InlineData(
        "river", "centerline", "line_string",
        """{"canonical_name":"River","river_class":"perennial"}""")]
    [InlineData(
        "landmass", "extent", "polygon",
        """{"canonical_name":"Island","landform_class":"island"}""")]
    public async Task RequiredRole_PublishesBytesRegistersVerifiedAssetAndCommitsV2Revision(
        string typeKey,
        string role,
        string family,
        string definitionPayload)
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var bytes = EnvelopeBytes(family);
        var hash = AssetRules.Sha256Hex(bytes);
        var componentId = GeometryRules.NewComponentId();
        await using var store = CreateFileAssetStore();
        var useCase = new AuthorFirstSliceGeometryUseCase(_core, store);

        var result = await useCase.ExecuteAsync(
            Request(project.ProjectId, mapId, typeKey, role, family, definitionPayload, bytes, componentId));

        Assert.True(store.Exists(hash));
        await using var published = await store.OpenReadAsync(hash);
        Assert.NotNull(published);
        using var buffer = new MemoryStream();
        await published.CopyToAsync(buffer);
        Assert.Equal(bytes, buffer.ToArray());

        var asset = _core.FindAssetByContentHash(project.ProjectId, "sha-256", hash);
        Assert.NotNull(asset);
        Assert.Equal(AssetIntegrityState.Verified, asset.IntegrityState);
        Assert.Equal(bytes.LongLength, asset.ByteLength);
        Assert.Contains(asset.AssetId, result.AssetIds);

        var state = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;
        Assert.Equal(result.RevisionId, state.Cursor.ActiveRevisionId);
        Assert.Equal(1, state.Cursor.CursorVersion);
        Assert.Equal(2, state.Snapshot.Revision.BaselineSchemaVersion);
        Assert.Equal(1, state.Snapshot.Revision.RevisionNumber);
        Assert.Equal(
            state.Snapshot.Revision.ContentFingerprint,
            InitialStateFingerprint.Compute(state.Snapshot.Revision.BaselineSchemaVersion, state.Snapshot.Members));
        Assert.NotNull(_core.FindMapInitialStateRevisionSnapshot(
            project.ProjectId, mapId, result.RevisionId));
        Assert.Equal(
            new[] { $"{result.ObjectIdentityId:D}|{componentId:D}|{role}|{asset.AssetId:D}" },
            ReadLinks(result.RevisionId));
    }

    [Fact]
    public async Task RiverReach_RejectedBeforeAssetPublicationOrCoreWrites()
    {        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var bytes = EnvelopeBytes("line_string");
        var store = StubAssetStore(AssetPutResult.Ok(new string('a', 64)));
        await using (store.Object)
        {
            var useCase = new AuthorFirstSliceGeometryUseCase(_core, store.Object);
            var error = await Assert.ThrowsAsync<CoreDomainConflictException>(() => useCase.ExecuteAsync(
                Request(
                    project.ProjectId, mapId, "river", "reach", "line_string",
                    """{"canonical_name":"River","river_class":"perennial"}""", bytes)));
            Assert.Contains("reach", error.Message, StringComparison.Ordinal);
            VerifyPutCalls(store, Times.Never());
        }

        Assert.Equal(0, CountRows("core_asset"));
        Assert.Equal(0, CountRows("core_map_initial_state_revision", "WHERE revision_number > 0"));
    }

    [Fact]
    public async Task MissingPrecisionProfile_RejectedBeforeAssetPublicationOrCoreWrites()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: false);
        var bytes = EnvelopeBytes("point");
        var store = StubAssetStore(AssetPutResult.Ok(new string('a', 64)));
        await using (store.Object)
        {
            var useCase = new AuthorFirstSliceGeometryUseCase(_core, store.Object);
            var error = await Assert.ThrowsAsync<CoreDomainConflictException>(() => useCase.ExecuteAsync(
                Request(
                    project.ProjectId, mapId, "point_of_interest", "location", "point",
                    """{"canonical_name":"Spring","poi_category":"natural_feature"}""", bytes)));
            Assert.Contains("precision policy", error.Message, StringComparison.Ordinal);
            VerifyPutCalls(store, Times.Never());
        }

        Assert.Equal(0, CountRows("core_asset"));
        Assert.Equal(0, CountRows("core_map_initial_state_revision", "WHERE revision_number > 0"));
    }

    [Fact]
    public async Task MismatchedEnvelopeProfile_RejectedBeforeAssetPublicationOrCoreWrites()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var bytes = EnvelopeBytes("point", "test-01c:wrong-profile");
        var store = StubAssetStore(AssetPutResult.Ok(new string('a', 64)));
        await using (store.Object)
        {
            var useCase = new AuthorFirstSliceGeometryUseCase(_core, store.Object);
            var error = await Assert.ThrowsAsync<CoreDomainConflictException>(() => useCase.ExecuteAsync(
                Request(
                    project.ProjectId, mapId, "point_of_interest", "location", "point",
                    """{"canonical_name":"Spring","poi_category":"natural_feature"}""", bytes)));
            Assert.Contains("coordinate_precision_profile_id", error.Message, StringComparison.Ordinal);
            VerifyPutCalls(store, Times.Never());
        }

        Assert.Equal(0, CountRows("core_asset"));
        Assert.Equal(0, CountRows("core_map_initial_state_revision", "WHERE revision_number > 0"));
    }

    [Fact]
    public async Task AssetStoreHashMismatch_RejectedBeforeCoreRegistration()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var bytes = EnvelopeBytes("point");
        var store = StubAssetStore(AssetPutResult.Ok(new string('b', 64)));
        await using (store.Object)
        {
            var useCase = new AuthorFirstSliceGeometryUseCase(_core, store.Object);
            var error = await Assert.ThrowsAsync<CoreDomainConflictException>(() => useCase.ExecuteAsync(
                Request(
                    project.ProjectId, mapId, "point_of_interest", "location", "point",
                    """{"canonical_name":"Spring","poi_category":"natural_feature"}""", bytes)));
            Assert.Contains("SHA-256", error.Message, StringComparison.Ordinal);
            VerifyPutCalls(store, Times.Once());
        }

        Assert.Equal(0, CountRows("core_asset"));
        Assert.Equal(0, CountRows("core_map_initial_state_revision", "WHERE revision_number > 0"));
    }

    [Fact]
    public async Task MissingPublishedBytes_RejectedBeforeCoreRegistration()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var bytes = EnvelopeBytes("point");
        var hash = AssetRules.Sha256Hex(bytes);
        var store = StubAssetStore(AssetPutResult.Ok(hash));
        await using (store.Object)
        {
            var useCase = new AuthorFirstSliceGeometryUseCase(_core, store.Object);
            var error = await Assert.ThrowsAsync<CoreDomainDataException>(() => useCase.ExecuteAsync(
                Request(
                    project.ProjectId, mapId, "point_of_interest", "location", "point",
                    """{"canonical_name":"Spring","poi_category":"natural_feature"}""", bytes)));
            Assert.Contains("不可读取", error.Message, StringComparison.Ordinal);
            VerifyPutCalls(store, Times.Once());
        }

        Assert.Equal(0, CountRows("core_asset"));
        Assert.Equal(0, CountRows("core_map_initial_state_revision", "WHERE revision_number > 0"));
    }

    [Fact]
    public async Task CorruptPublishedBytes_RejectedBeforeCoreRegistration()
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var bytes = EnvelopeBytes("point");
        await using var inner = CreateFileAssetStore();
        await using var store = new CorruptingAssetStore(inner);
        var useCase = new AuthorFirstSliceGeometryUseCase(_core, store);

        var error = await Assert.ThrowsAsync<CoreDomainDataException>(() => useCase.ExecuteAsync(
            Request(
                project.ProjectId, mapId, "point_of_interest", "location", "point",
                """{"canonical_name":"Spring","poi_category":"natural_feature"}""", bytes)));
        Assert.Contains("回读字节摘要", error.Message, StringComparison.Ordinal);

        Assert.Equal(0, CountRows("core_asset"));
        Assert.Equal(0, CountRows("core_map_initial_state_revision", "WHERE revision_number > 0"));
    }

    // ---- closure remediation: empty Multi geometry rejected before any publication ----

    [Theory]
    [InlineData("river", "centerline", "multi_line_string")]
    [InlineData("landmass", "extent", "multi_polygon")]
    public async Task EmptyMultiGeometry_RejectedBeforeAssetPublicationOrCoreWrites(
        string typeKey, string role, string family)
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var bytes = Encoding.UTF8.GetBytes(
            "{\"format_id\":\"" + GeometryAssetEnvelope.FormatId + "\",\"format_version\":1,"
            + "\"spatial_reference_id\":\"" + SpatialReferenceId + "\",\"axis_order\":\"XY\","
            + "\"unit\":\"world-unit\",\"coordinate_precision_profile_id\":\"" + ProfileId + "\","
            + "\"geometry_family\":\"" + family + "\",\"dimension\":2,\"body\":[]}");
        var store = StubAssetStore(AssetPutResult.Ok(new string('a', 64)));
        await using (store.Object)
        {
            var useCase = new AuthorFirstSliceGeometryUseCase(_core, store.Object);
            var error = await Assert.ThrowsAsync<CoreDomainDataException>(() => useCase.ExecuteAsync(
                Request(project.ProjectId, mapId, typeKey, role, family,
                    typeKey == "river"
                        ? """{"canonical_name":"River","river_class":"perennial"}"""
                        : """{"canonical_name":"Island","landform_class":"island"}""",
                    bytes)));
            Assert.Contains("空数组", error.Message);
            // Envelope validation runs before any byte publication or Core write.
            VerifyPutCalls(store, Times.Never());
        }

        Assert.Equal(0, CountRows("core_asset"));
        Assert.Equal(0, CountRows("core_asset_geometry_validation"));
        Assert.Equal(0, CountRows("core_map_initial_state_revision", "WHERE revision_number > 0"));
        Assert.Equal(0, CountRows("core_map_initial_state_revision_asset"));
    }

    [Theory]
    [InlineData("river", "centerline", "multi_line_string")]
    [InlineData("landmass", "extent", "multi_polygon")]
    public async Task NonEmptyMultiGeometry_PublishesBytesAndCommitsV2Revision(
        string typeKey, string role, string family)
    {
        var (project, mapId) = SeedMap(withPrecisionProfile: true);
        var bytes = Encoding.UTF8.GetBytes(
            "{\"format_id\":\"" + GeometryAssetEnvelope.FormatId + "\",\"format_version\":1,"
            + "\"spatial_reference_id\":\"" + SpatialReferenceId + "\",\"axis_order\":\"XY\","
            + "\"unit\":\"world-unit\",\"coordinate_precision_profile_id\":\"" + ProfileId + "\","
            + "\"geometry_family\":\"" + family + "\",\"dimension\":2,"
            + "\"body\":" + (family == "multi_line_string"
                ? "[[[1,2],[3,4]]]"
                : "[[[[0,0],[4,0],[4,4],[0,0]]]]") + "}");
        var componentId = GeometryRules.NewComponentId();
        await using var store = CreateFileAssetStore();
        var useCase = new AuthorFirstSliceGeometryUseCase(_core, store);

        var result = await useCase.ExecuteAsync(
            Request(project.ProjectId, mapId, typeKey, role, family,
                typeKey == "river"
                    ? """{"canonical_name":"River","river_class":"perennial"}"""
                    : """{"canonical_name":"Island","landform_class":"island"}""",
                bytes, componentId));

        var asset = _core.FindAssetByContentHash(project.ProjectId, "sha-256", AssetRules.Sha256Hex(bytes));
        Assert.NotNull(asset);
        Assert.Equal(AssetIntegrityState.Verified, asset.IntegrityState);
        Assert.Contains(asset.AssetId, result.AssetIds);

        var state = _core.FindMapInitialStateRevisionState(project.ProjectId, mapId)!;
        Assert.Equal(result.RevisionId, state.Cursor.ActiveRevisionId);
        Assert.Equal(2, state.Snapshot.Revision.BaselineSchemaVersion);
        Assert.Equal(
            new[] { $"{result.ObjectIdentityId:D}|{componentId:D}|{role}|{asset.AssetId:D}" },
            ReadLinks(result.RevisionId));
    }

    /// <summary>
    /// Moq mock of the Asset Store port (devlooped/moq per project decision). PutAsync keeps the
    /// stub's cancel-then-return contract; call counts assert via VerifyPutCalls.
    /// </summary>
    private static Mock<IAssetStore> StubAssetStore(AssetPutResult putResult)
    {
        var store = new Mock<IAssetStore>();
        store.Setup(s => s.PutAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .Returns((Stream _, CancellationToken cancellationToken) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(putResult);
            });
        return store;
    }

    private static void VerifyPutCalls(Mock<IAssetStore> store, Times times) =>
        store.Verify(s => s.PutAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()), times);

    private sealed class CorruptingAssetStore(FileAssetStore inner) : IAssetStore
    {
        public string RootPath => inner.RootPath;

        public Task<AssetPutResult> PutAsync(Stream content, CancellationToken cancellationToken = default) =>
            inner.PutAsync(content, cancellationToken);

        public async Task<Stream?> OpenReadAsync(string contentHash, CancellationToken cancellationToken = default)
        {
            var source = await inner.OpenReadAsync(contentHash, cancellationToken).ConfigureAwait(false);
            if (source is null)
            {
                return null;
            }

            await using (source)
            {
                using var buffer = new MemoryStream();
                await source.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
                var bytes = buffer.ToArray();
                bytes[^1] ^= 0xFF;
                return new MemoryStream(bytes, writable: false);
            }
        }

        public bool Exists(string contentHash) => inner.Exists(contentHash);

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }
}
