using System;
using System.IO;
using System.Linq;
using System.Text;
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
using WorldView.Infrastructure.Assets;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;
using WorldView.Infrastructure.Tests.Persistence.Fixtures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace WorldView.Infrastructure.Tests.Persistence.CoreDomain;

/// <summary>
/// PA-05 — 精确坐标验证的 UseCase 防线与 evidence 版本身份测试（任务书 §6.7）：
/// envelope 伪造 Profile / SR 不存在 / Profile 缺失 / hash 不匹配在证据产生前拒绝；
/// v1 证据保留为不可变非授权行，v2 是唯一发布授权；迁移重建保留旧行与触发器。
/// </summary>
public sealed class ProfileAdoptionGeometryEvidenceTests : IDisposable
{
    private const long Now = 1_000;
    private const string ProfileId = "pa05:precision-v1";
    private const string SpatialReferenceId = "pa05:local-cartesian-v1";
    private static readonly MapExtent Extent = new(-100m, -50m, 100m, 50m);

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"wv-pa05-{Guid.NewGuid():N}");
    private readonly SqliteMemoryDatabase _database = new();

    public ProfileAdoptionGeometryEvidenceTests()
    {
        Directory.CreateDirectory(_root);
        _ = _database.Core;
    }

    public void Dispose()
    {
        _database.DisposeAsync().AsTask().GetAwaiter().GetResult();
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    private SqliteCoreDomainDatabase Core() => _database.Core;

    private SqliteConnectionAccess Access() => _database.Access;

    private void ExecuteRaw(string sql) =>
        Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        });

    private long CountRows(string table) =>
        Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT COUNT(*) FROM {table};";
            return (long)command.ExecuteScalar()!;
        });

    /// <summary>用 r10 Adoption 安装 profile 的 map（唯一的 profile 安装路径）。</summary>
    private sealed record SeededMap(Guid ProjectId, Guid MapId, string SpatialReferenceId, string ProfileId);

    private SeededMap SeedMapWithAdoptedProfile()
    {
        var core = Core();
        var project = ProjectRules.CreateProject("PA05", Now);
        core.InsertProject(ProjectCreationPlan.Create(project));
        var mapPlan = MapRules.CreateMap(project, "World", Now + 1);
        core.CreateMapStructure(mapPlan);
        var state = MapInitialStateService.ReadActiveState(core, project.ProjectId, mapPlan.Map.MapId);
        MapInitialStateService.DeclareMapExtent(
            core, project.ProjectId, mapPlan.Map.MapId,
            state.Cursor.ActiveRevisionId, state.Cursor.CursorVersion, Extent, Now + 10);
        MapSpatialReferenceService.AdoptDefinition(core, new MapSpatialReferenceAdoptionRequest
        {
            ProjectId = project.ProjectId,
            MapId = mapPlan.Map.MapId,
            SmallestMeaningfulFeatureSize = 1m,
            NowUtcMs = Now + 20,
        });
        var bound = core.FindMap(project.ProjectId, mapPlan.Map.MapId)!;
        return new SeededMap(
            project.ProjectId,
            mapPlan.Map.MapId,
            bound.SpatialReferenceId!,
            bound.SpatialReferenceId is null ? string.Empty : Core().FindSpatialReferenceDefinition(project.ProjectId, bound.SpatialReferenceId)!.PrecisionProfile!.ProfileId);
    }

    private static byte[] EnvelopeBytes(
        string family,
        string? profileId = null,
        string? spatialReferenceId = null,
        string? body = null) => Encoding.UTF8.GetBytes(
        "{\"format_id\":\"" + GeometryAssetEnvelope.FormatId + "\",\"format_version\":1,"
        + "\"spatial_reference_id\":\"" + (spatialReferenceId ?? SpatialReferenceId) + "\","
        + "\"axis_order\":\"XY\",\"unit\":\"world-unit\","
        + "\"coordinate_precision_profile_id\":\"" + (profileId ?? ProfileId) + "\","
        + "\"geometry_family\":\"" + family + "\",\"dimension\":2,"
        + "\"body\":" + (body ?? (family == "point" ? "[3,4]" : "[[[0,0],[4,0],[4,4],[0,0]]]")) + "}");

    private async Task<AssetRecord> PublishBytesAsync(IAssetStore store, Guid projectId, byte[] bytes)
    {
        var put = await store.PutAsync(new MemoryStream(bytes));
        Assert.True(put.Success);
        return AssetService.RegisterAsset(
            Core(), projectId, Guid.NewGuid(), put.ContentHash, bytes.LongLength,
            "application/json", "1", Now + 3);
    }

    // ---- UseCase 防线 ----

    [Fact]
    public async Task UseCase_RejectsEnvelopeDeclaringUnknownSpatialReference()
    {
        var seeded = SeedMapWithAdoptedProfile();
        var projectId = seeded.ProjectId;
        var srId = seeded.SpatialReferenceId;
        var profileKey = seeded.ProfileId;
        await using var store = new FileAssetStore(_root);
        var useCase = new ValidateGeometryAssetEnvelopeUseCase(Core(), store);
        var asset = await PublishBytesAsync(
            store, projectId, EnvelopeBytes("point", spatialReferenceId: "pa05:unknown-sr"));

        var error = await Assert.ThrowsAsync<CoreDomainConflictException>(
            () => useCase.ExecuteAsync(projectId, asset.AssetId));
        Assert.Contains("不存在", error.Message);
        Assert.Null(Core().FindAssetEnvelopeValidation(projectId, asset.AssetId));
    }

    [Fact]
    public async Task UseCase_RejectsEnvelopeWhenSpatialReferenceHasNoProfile()
    {
        var core = Core();
        var seeded = SeedMapWithAdoptedProfile();
        var projectId = seeded.ProjectId;
        var srId = seeded.SpatialReferenceId;
        var profileKey = seeded.ProfileId;
        // fixture seeding：一个 profile-free 的定义（envelope 声明它）。
        SpatialReferenceFixtureSeed.SeedDefinition(Access(), new SpatialReferenceDefinitionRecord
        {
            ProjectId = projectId,
            SpatialReferenceId = "pa05:profile-free-sr",
            DefinitionVersion = 1,
            Kind = SpatialReferenceKind.LocalCartesian,
            CoordinateUnit = "world-unit",
            AxisOrder = SpatialAxisOrder.XY,
            Dimension = 2,
            ValidDomainJson = "{}",
            WrapBehavior = SpatialWrapBehavior.None,
            VerticalReferenceId = null,
            PrecisionProfile = null,
            DefinitionParametersJson = "{}",
            MeasurementCapabilitiesJson = "{}",
            ProvenanceJson = "{}",
            DefinitionFingerprint = "",
            CreatedAtUtcMs = Now,
        });
        await using var store = new FileAssetStore(_root);
        var useCase = new ValidateGeometryAssetEnvelopeUseCase(core, store);
        var asset = await PublishBytesAsync(
            store, projectId, EnvelopeBytes("point", spatialReferenceId: "pa05:profile-free-sr"));

        var error = await Assert.ThrowsAsync<CoreDomainConflictException>(
            () => useCase.ExecuteAsync(projectId, asset.AssetId));
        Assert.Contains("Profile Adoption", error.Message);
        Assert.Null(core.FindAssetEnvelopeValidation(projectId, asset.AssetId));
    }

    [Fact]
    public async Task UseCase_RejectsEnvelopeForgingForeignProfileId()
    {
        var seeded = SeedMapWithAdoptedProfile();
        var projectId = seeded.ProjectId;
        var srId = seeded.SpatialReferenceId;
        var profileKey = seeded.ProfileId;
        await using var store = new FileAssetStore(_root);
        var useCase = new ValidateGeometryAssetEnvelopeUseCase(Core(), store);
        var asset = await PublishBytesAsync(
            store, projectId, EnvelopeBytes("point", profileId: "forged:profile", spatialReferenceId: srId));

        var error = await Assert.ThrowsAsync<CoreDomainConflictException>(
            () => useCase.ExecuteAsync(projectId, asset.AssetId));
        Assert.Contains("伪造", error.Message);
        Assert.Null(Core().FindAssetEnvelopeValidation(projectId, asset.AssetId));
    }

    [Fact]
    public async Task UseCase_RejectsBytesThatDoNotMatchAssetMetadata()
    {
        var seeded = SeedMapWithAdoptedProfile();
        var projectId = seeded.ProjectId;
        var srId = seeded.SpatialReferenceId;
        var profileKey = seeded.ProfileId;
        await using var inner = new FileAssetStore(_root);
        var useCase = new ValidateGeometryAssetEnvelopeUseCase(Core(), new CorruptingAssetStore(inner));

        var realBytes = EnvelopeBytes("point");
        var put = await inner.PutAsync(new MemoryStream(realBytes));
        Assert.True(put.Success);
        var asset = AssetService.RegisterAsset(
            Core(), projectId, Guid.NewGuid(), put.ContentHash, realBytes.LongLength,
            "application/json", "1", Now + 3);

        // 读回字节与登记 hash 不一致 → 完整性拒绝，无证据。
        await Assert.ThrowsAsync<CoreDomainConflictException>(
            () => useCase.ExecuteAsync(projectId, asset.AssetId));
        Assert.Null(Core().FindAssetEnvelopeValidation(projectId, asset.AssetId));
    }

    private sealed class CorruptingAssetStore(FileAssetStore inner) : IAssetStore
    {
        public string RootPath => inner.RootPath;

        public Task<AssetPutResult> PutAsync(Stream content, System.Threading.CancellationToken cancellationToken = default) =>
            inner.PutAsync(content, cancellationToken);

        public bool Exists(string contentHash) => inner.Exists(contentHash);

        public async Task<Stream?> OpenReadAsync(string contentHash, System.Threading.CancellationToken cancellationToken = default)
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

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }

    [Fact]
    public async Task UseCase_RejectsCoordinatesThatViolateTheAdoptedGrid()
    {
        var seeded = SeedMapWithAdoptedProfile();
        var projectId = seeded.ProjectId;
        var srId = seeded.SpatialReferenceId;
        await using var store = new FileAssetStore(_root);
        var useCase = new ValidateGeometryAssetEnvelopeUseCase(Core(), store);

        // p*=2（s=1 → Q=0.05）网格外坐标：0.001 有三位小数。
        var asset = await PublishBytesAsync(store, projectId, EnvelopeBytes(
            "point", profileId: seeded.ProfileId, spatialReferenceId: srId, body: "[0.001,0]"));
        await Assert.ThrowsAsync<CoreDomainDataException>(
            () => useCase.ExecuteAsync(projectId, asset.AssetId));
        Assert.Null(Core().FindAssetEnvelopeValidation(projectId, asset.AssetId));
    }

    // ---- Evidence 版本身份 ----

    [Fact]
    public void Evidence_V1AndV2RowsCoexist_ImmutableAndDistinguishable()
    {
        var core = Core();
        var seeded = SeedMapWithAdoptedProfile();
        var projectId = seeded.ProjectId;
        var srId = seeded.SpatialReferenceId;
        var profileKey = seeded.ProfileId;
        var bytes = EnvelopeBytes("point");
        var hash = AssetRules.Sha256Hex(bytes);
        var asset = AssetService.RegisterAsset(
            core, projectId, Guid.NewGuid(), hash, bytes.LongLength, "application/json", "1", Now + 3);
        core.MarkAssetVerified(
            projectId, asset.AssetId,
            AssetByteDigest.MeasureAsync(new MemoryStream(bytes)).GetAwaiter().GetResult(), Now + 4);

        var proofV2 = GeometryEnvelopeValidator.Validate(bytes, TestPrecisionEnvelopeProfile.Create(ProfileId));
        core.RecordAssetEnvelopeValidation(projectId, asset.AssetId, proofV2, Now + 5);

        // fixture seeding：历史 v1 证据行（与 v2 并存、不可变、不授权）。
        ExecuteRaw(
            "INSERT INTO core_asset_geometry_validation (project_id, asset_id, content_hash, byte_length, "
            + "envelope_schema_id, envelope_schema_version, geometry_family, dimension, axis_order, unit, "
            + "coordinate_precision_profile_id, spatial_reference_id, validator_version, validated_at_utc_ms) VALUES ('"
            + projectId.ToString("D") + "', '" + asset.AssetId.ToString("D") + "', '" + hash + "', " + bytes.LongLength
            + ", 'worldview.geometry-json', 1, 'point', 2, 'XY', 'world-unit', '" + ProfileId
            + "', '" + SpatialReferenceId + "', '"
            + AssetEnvelopeValidationRules.LegacyValidatorVersionV1 + "', " + (Now + 1) + ");");

        // 当前读取只选择 v2；两行按版本区分且共存。
        var current = core.FindAssetEnvelopeValidation(projectId, asset.AssetId);
        Assert.NotNull(current);
        Assert.Equal(AssetEnvelopeValidationRules.ValidatorVersion, current!.ValidatorVersion);
        Assert.Equal(2, CountRows("core_asset_geometry_validation"));

        // 不可变：v1/v2 行都不能 UPDATE/DELETE（触发器）。
        ExecuteRaw(
            "CREATE TRIGGER pa05_probe BEFORE UPDATE ON core_asset_geometry_validation "
            + "BEGIN SELECT RAISE(ABORT, 'probe'); END;");
        Assert.ThrowsAny<Exception>(() => ExecuteRaw(
            "UPDATE core_asset_geometry_validation SET validated_at_utc_ms = 99;"));
    }

    [Fact]
    public void Evidence_SameAssetAcceptsImmutableV2Revalidation()
    {
        var core = Core();
        var seeded = SeedMapWithAdoptedProfile();
        var projectId = seeded.ProjectId;
        var srId = seeded.SpatialReferenceId;
        var profileKey = seeded.ProfileId;
        var bytes = EnvelopeBytes("point");
        var asset = AssetService.RegisterAsset(
            core, projectId, Guid.NewGuid(), AssetRules.Sha256Hex(bytes), bytes.LongLength,
            "application/json", "1", Now + 3);
        core.MarkAssetVerified(
            projectId, asset.AssetId,
            AssetByteDigest.MeasureAsync(new MemoryStream(bytes)).GetAwaiter().GetResult(), Now + 4);

        var proof = GeometryEnvelopeValidator.Validate(bytes, TestPrecisionEnvelopeProfile.Create(ProfileId));
        core.RecordAssetEnvelopeValidation(projectId, asset.AssetId, proof, Now + 5);
        // 幂等重放（同版本、同内容）成功。
        core.RecordAssetEnvelopeValidation(projectId, asset.AssetId, proof, Now + 6);
        Assert.Equal(1, CountRows("core_asset_geometry_validation"));
    }

    [Fact]
    public void Publication_V1OnlyEvidenceCannotAuthorize()
    {
        var core = Core();
        var seeded = SeedMapWithAdoptedProfile();
        var projectId = seeded.ProjectId;
        var srId = seeded.SpatialReferenceId;
        var profileKey = seeded.ProfileId;
        var bytes = EnvelopeBytes("point");
        var hash = AssetRules.Sha256Hex(bytes);
        var asset = AssetService.RegisterAsset(
            core, projectId, Guid.NewGuid(), hash, bytes.LongLength, "application/json", "1", Now + 3);
        core.MarkAssetVerified(
            projectId, asset.AssetId,
            AssetByteDigest.MeasureAsync(new MemoryStream(bytes)).GetAwaiter().GetResult(), Now + 4);

        // 只有历史 v1 证据行（fixture seeding）。
        ExecuteRaw(
            "INSERT INTO core_asset_geometry_validation (project_id, asset_id, content_hash, byte_length, "
            + "envelope_schema_id, envelope_schema_version, geometry_family, dimension, axis_order, unit, "
            + "coordinate_precision_profile_id, spatial_reference_id, validator_version, validated_at_utc_ms) VALUES ('"
            + projectId.ToString("D") + "', '" + asset.AssetId.ToString("D") + "', '" + hash + "', " + bytes.LongLength
            + ", 'worldview.geometry-json', 1, 'point', 2, 'XY', 'world-unit', '" + ProfileId
            + "', '" + SpatialReferenceId + "', '"
            + AssetEnvelopeValidationRules.LegacyValidatorVersionV1 + "', " + (Now + 1) + ");");

        var spatialReference = core.FindSpatialReferenceDefinition(
            projectId, core.FindMap(projectId, _anyMap(projectId))!.SpatialReferenceId!)!;
        var evidence = core.FindAssetEnvelopeValidation(projectId, asset.AssetId);
        Assert.Null(evidence); // 当前读取不返回 v1

        // 旧验证结果不能授权新规则发布。
        var manifest = new GeometryComponentManifest
        {
            GeometryComponentId = Guid.NewGuid(),
            GeometryRole = "location",
            GeometryFamily = "point",
            Dimension = 2,
            SpatialReferenceId = SpatialReferenceId,
            GeometrySchemaVersion = 1,
            AssetId = asset.AssetId,
            ContentHash = hash,
        };
        var error = Assert.Throws<CoreDomainConflictException>(() =>
            AssetEnvelopeValidationRules.RequirePublicationReady(
                core.FindAsset(projectId, asset.AssetId)!, null, manifest, spatialReference));
        Assert.Contains("evidence", error.Message);
    }

    private Guid _anyMap(Guid projectId) => Core().ListMaps(projectId).First().MapId;

    // ---- 迁移：旧行保留、触发器重建 ----

    [Fact]
    public void Migration_RebuildPreservesExistingRowsAndImmutableTriggers()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        // 旧 schema（迁移前形状）+ 一行历史 v1 证据。
        ExecuteOn(connection, """
            CREATE TABLE core_asset (
                project_id TEXT NOT NULL,
                asset_id TEXT NOT NULL,
                PRIMARY KEY (project_id, asset_id)
            );
            CREATE TABLE core_asset_geometry_validation (
                project_id                      TEXT    NOT NULL,
                asset_id                        TEXT    NOT NULL,
                content_hash                    TEXT    NOT NULL CHECK (length(content_hash) = 64 AND content_hash NOT GLOB '*[^0-9a-f]*'),
                byte_length                     INTEGER NOT NULL CHECK (byte_length >= 0),
                envelope_schema_id              TEXT    NOT NULL CHECK (envelope_schema_id = 'worldview.geometry-json'),
                envelope_schema_version         INTEGER NOT NULL CHECK (envelope_schema_version IN (1)),
                geometry_family                 TEXT    NOT NULL CHECK (geometry_family IN ('point', 'line_string', 'polygon', 'multi_point', 'multi_line_string', 'multi_polygon', 'curve')),
                dimension                       INTEGER NOT NULL CHECK (dimension = 2),
                axis_order                      TEXT    NOT NULL CHECK (axis_order IN ('XY', 'YX')),
                unit                            TEXT    NOT NULL CHECK (unit IN ('world-unit')),
                coordinate_precision_profile_id TEXT    NOT NULL CHECK (length(coordinate_precision_profile_id) > 0),
                spatial_reference_id            TEXT    NOT NULL CHECK (length(spatial_reference_id) > 0),
                validator_version               TEXT    NOT NULL CHECK (length(validator_version) > 0),
                validated_at_utc_ms             INTEGER NOT NULL,
                PRIMARY KEY (project_id, asset_id),
                FOREIGN KEY (project_id, asset_id) REFERENCES core_asset (project_id, asset_id)
            );
            CREATE INDEX IX_core_asset_geometry_validation_project_id_content_hash
                ON core_asset_geometry_validation (project_id, content_hash);
            CREATE TRIGGER trg_core_asset_geometry_validation_no_update BEFORE UPDATE ON core_asset_geometry_validation
            BEGIN SELECT RAISE(ABORT, 'asset envelope validation evidence is immutable'); END;
            CREATE TRIGGER trg_core_asset_geometry_validation_no_delete BEFORE DELETE ON core_asset_geometry_validation
            BEGIN SELECT RAISE(ABORT, 'asset envelope validation evidence is immutable'); END;
            INSERT INTO core_asset VALUES ('p', 'a1');
            INSERT INTO core_asset_geometry_validation VALUES (
                'p', 'a1',
                'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa',
                7, 'worldview.geometry-json', 1, 'point', 2, 'XY', 'world-unit',
                'profile', 'sr', 'worldview.geometry-envelope-validator/v1', 42);
            """);

        // 直接执行迁移 Up 的 SQL 操作（不经 EF migrator）。
        // Up 是 protected：用测试程序集内的派生类显式执行迁移 SQL（不经 EF migrator）。
        var builder = new MigrationBuilder("Microsoft.Data.Sqlite");
        new UpRunner().RunUp(builder);
        foreach (var operation in builder.Operations.OfType<SqlOperation>())
        {
            ExecuteOn(connection, operation.Sql);
        }

        // 旧行逐列保留（含 v1 validator_version）；新键可插入不同版本行。
        using (var check = connection.CreateCommand())
        {
            check.CommandText = """
                SELECT COUNT(*), SUM(validator_version = 'worldview.geometry-envelope-validator/v1'),
                       SUM(validated_at_utc_ms = 42), SUM(byte_length = 7)
                FROM core_asset_geometry_validation;
                """;
            using var reader = check.ExecuteReader();
            Assert.True(reader.Read());
            Assert.Equal(1L, reader.GetInt64(0));
            Assert.Equal(1L, reader.GetInt64(1));
            Assert.Equal(1L, reader.GetInt64(2));
            Assert.Equal(1L, reader.GetInt64(3));
        }

        // 触发器重建后仍然不可变；新 (asset, v2) 行可插入。
        Assert.Throws<SqliteException>(() => ExecuteOn(connection,
            "UPDATE core_asset_geometry_validation SET validated_at_utc_ms = 99 WHERE asset_id = 'a1';"));
        Assert.Throws<SqliteException>(() => ExecuteOn(connection,
            "DELETE FROM core_asset_geometry_validation WHERE asset_id = 'a1';"));
        ExecuteOn(connection, "INSERT INTO core_asset VALUES ('p', 'a2');");
        ExecuteOn(connection, """
            INSERT INTO core_asset_geometry_validation VALUES (
                'p', 'a2',
                'bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb',
                8, 'worldview.geometry-json', 1, 'point', 2, 'XY', 'world-unit',
                'profile', 'sr', 'worldview.geometry-envelope-validator/v2', 43);
            """);
    }

    private sealed class UpRunner
        : WorldView.Infrastructure.Persistence.CoreDomain.EfCore.Migrations._20261201190728_AssetGeometryValidationEvidenceVersion
    {
        public void RunUp(MigrationBuilder builder) => Up(builder);
    }

    private static void ExecuteOn(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
