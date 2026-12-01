using System;
using System.Linq;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Domain.Projects;
using WorldView.Domain.Tests.TestDoubles;
using Xunit;

namespace WorldView.Domain.Tests.Maps;

/// <summary>
/// PA-03 — Profile Adoption 的 Domain 服务与持久化端口契约测试（Ownership V1 §11/§12；
/// DESIGN-EXTENT §23/§24）：唯一 Adoption 入口、其余入口 fail-closed、直接端口调用
/// 与服务路径同判、计划与状态不一致时端口拒绝。
/// </summary>
public sealed class MapSpatialReferenceAdoptionTests
{
    private const long Now = 1_000;

    private static readonly MapExtent Extent = new(-100m, -50m, 100m, 50m);

    private static FakeCoreDomainDatabase CreateDatabaseWithMap(out Guid projectId, out Guid mapId)
    {
        var database = new FakeCoreDomainDatabase();
        var project = ProjectRules.CreateProject("Adoption", Now);
        database.InsertProject(ProjectCreationPlan.Create(project));
        var plan = MapRules.CreateMap(project, "World", Now + 1);
        database.CreateMapStructure(plan);
        projectId = project.ProjectId;
        mapId = plan.Map.MapId;
        return database;
    }

    private static void DeclareExtent(FakeCoreDomainDatabase database, Guid projectId, Guid mapId, MapExtent extent)
    {
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        MapInitialStateService.DeclareMapExtent(
            database, projectId, mapId,
            state.Cursor.ActiveRevisionId, state.Cursor.CursorVersion,
            extent, Now + 10);
    }

    private static MapRecord Adopt(FakeCoreDomainDatabase database, Guid projectId, Guid mapId, decimal s = 1m) =>
        MapSpatialReferenceService.AdoptDefinition(database, new MapSpatialReferenceAdoptionRequest
        {
            ProjectId = projectId,
            MapId = mapId,
            SmallestMeaningfulFeatureSize = s,
            NowUtcMs = Now + 20,
        });

    /// <summary>模拟内部测试专用 fixture seeding（Ownership V1 §11.1(5)）：绕过已封闭的
    /// 注册路径直接向隔离测试库放入 profile-bearing 定义；生产端口没有等价入口。</summary>
    private static SpatialReferenceDefinitionRecord SeedProfileBearingDefinition(
        FakeCoreDomainDatabase database, Guid projectId, string id) =>
        SpatialReferenceRules.Create(new SpatialReferenceDefinitionRecord
        {
            ProjectId = projectId,
            SpatialReferenceId = id,
            DefinitionVersion = 1,
            Kind = SpatialReferenceKind.LocalCartesian,
            CoordinateUnit = "world-unit",
            AxisOrder = SpatialAxisOrder.XY,
            Dimension = 2,
            ValidDomainJson = "{}",
            WrapBehavior = SpatialWrapBehavior.None,
            VerticalReferenceId = null,
            PrecisionProfile = new CoordinatePrecisionProfileRecord
            {
                ProfileId = $"profile-{id}",
                Version = 1,
                CoordinateUnit = "world-unit",
                AxisOrder = SpatialAxisOrder.XY,
                NumericRepresentation = "decimal-fixed/1",
                MaximumAbsoluteQuantizationError = 0.05m,
                RoundingMode = MidpointRounding.ToEven,
                MinimumAuthoringTolerance = 0.5m,
                SmallestMeaningfulFeatureSize = 1m,
            },
            DefinitionParametersJson = "{\"origin\":\"map-local\"}",
            MeasurementCapabilitiesJson = "{}",
            ProvenanceJson = "{\"kind\":\"fixture\"}",
            DefinitionFingerprint = "",
            CreatedAtUtcMs = Now,
        });

    [Fact]
    public void AdoptDefinition_CreatesProfileBearingDefinitionAndRebindsAtomically()
    {
        var database = CreateDatabaseWithMap(out var projectId, out var mapId);
        DeclareExtent(database, projectId, mapId, Extent);
        var before = database.FindMap(projectId, mapId)!;
        var beforeDefinitions = database.SpatialReferenceDefinitions.Select(x => x.SpatialReferenceId).ToArray();
        var defaultFingerprint = database.FindSpatialReferenceDefinition(
            projectId, before.SpatialReferenceId!)!.DefinitionFingerprint;

        var bound = Adopt(database, projectId, mapId, s: 1m);

        Assert.NotEqual(before.SpatialReferenceId, bound.SpatialReferenceId);
        var adopted = database.FindSpatialReferenceDefinition(projectId, bound.SpatialReferenceId)!;
        Assert.NotNull(adopted.PrecisionProfile);
        Assert.Equal(1m, adopted.PrecisionProfile!.SmallestMeaningfulFeatureSize);
        Assert.Equal("decimal-fixed/1", adopted.PrecisionProfile.NumericRepresentation);
        Assert.Contains("profile-adoption/v1", adopted.ProvenanceJson);
        // Prior definitions unchanged（含内置默认指纹 byte 不变）。
        Assert.Equal(
            beforeDefinitions,
            database.SpatialReferenceDefinitions
                .Where(x => !x.SpatialReferenceId.StartsWith("adopted-profile-", StringComparison.Ordinal))
                .Select(x => x.SpatialReferenceId).ToArray());
        Assert.Equal(defaultFingerprint,
            database.FindSpatialReferenceDefinition(projectId, before.SpatialReferenceId!)!.DefinitionFingerprint);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-0.001)]
    public void AdoptDefinition_RejectsInvalidS(decimal s)
    {
        var database = CreateDatabaseWithMap(out var projectId, out var mapId);
        DeclareExtent(database, projectId, mapId, Extent);

        var exception = Assert.Throws<CoreDomainConflictException>(() => Adopt(database, projectId, mapId, s));
        Assert.Contains("InvalidS", exception.Message);
        // 失败不改变绑定，也不留下任何 adopted 定义。
        Assert.Equal(1, database.SpatialReferenceDefinitions.Count(x =>
            !x.SpatialReferenceId.StartsWith("adopted-profile-", StringComparison.Ordinal)));
    }

    [Fact]
    public void AdoptDefinition_RejectsMissingMap()
    {
        var database = CreateDatabaseWithMap(out var projectId, out var mapId);
        DeclareExtent(database, projectId, mapId, Extent);

        Assert.Throws<CoreDomainConflictException>(() =>
            Adopt(database, projectId, Guid.NewGuid()));
        // 跨 Project 的 Map ID 同样不可见。
        Assert.Throws<CoreDomainConflictException>(() =>
            Adopt(database, Guid.NewGuid(), mapId));
    }

    [Fact]
    public void AdoptDefinition_RejectsUnboundMap()
    {
        var database = CreateDatabaseWithMap(out var projectId, out var mapId);
        DeclareExtent(database, projectId, mapId, Extent);
        var map = database.FindMap(projectId, mapId)!;
        database.Maps.Remove(map);
        database.Maps.Add(map with { SpatialReferenceId = null });

        Assert.Throws<CoreDomainConflictException>(() => Adopt(database, projectId, mapId));
    }

    [Fact]
    public void AdoptDefinition_RejectsMapWithoutDeclaredExtent()
    {
        var database = CreateDatabaseWithMap(out var projectId, out var mapId);

        var exception = Assert.Throws<CoreDomainConflictException>(() => Adopt(database, projectId, mapId));
        Assert.Contains("MissingExtent", exception.Message);
    }

    [Fact]
    public void AdoptDefinition_FailsClosedOnCorruptedCurrentDefinition()
    {
        var database = CreateDatabaseWithMap(out var projectId, out var mapId);
        DeclareExtent(database, projectId, mapId, Extent);
        var map = database.FindMap(projectId, mapId)!;
        var definition = database.FindSpatialReferenceDefinition(projectId, map.SpatialReferenceId!)!;
        database.SpatialReferenceDefinitions.Remove(definition);
        database.SpatialReferenceDefinitions.Add(definition with { DefinitionFingerprint = "corrupted" });

        Assert.ThrowsAny<ArgumentException>(() => Adopt(database, projectId, mapId));
    }

    [Fact]
    public void RegisterDefinition_RejectsProfileBearingCandidate()
    {
        var database = CreateDatabaseWithMap(out var projectId, out var mapId);
        var candidate = SeedProfileBearingDefinition(database, projectId, "smuggled");

        Assert.Throws<CoreDomainConflictException>(() =>
            SpatialReferenceService.RegisterDefinition(database, candidate));
        Assert.Null(database.FindSpatialReferenceDefinition(projectId, "smuggled"));
    }

    [Fact]
    public void DirectInsertSpatialReferenceDefinition_RejectsProfileBearingCandidate()
    {
        var database = CreateDatabaseWithMap(out var projectId, out var mapId);
        var candidate = SeedProfileBearingDefinition(database, projectId, "smuggled-insert");

        Assert.Throws<CoreDomainConflictException>(() =>
            database.InsertSpatialReferenceDefinition(candidate));
        Assert.Null(database.FindSpatialReferenceDefinition(projectId, "smuggled-insert"));
    }

    [Fact]
    public void BindInitial_RejectsProfileBearingTarget()
    {
        var database = CreateDatabaseWithMap(out var projectId, out var mapId);
        var map = database.FindMap(projectId, mapId)!;
        database.Maps.Remove(map);
        database.Maps.Add(map with { SpatialReferenceId = null });
        database.SpatialReferenceDefinitions.Add(SeedProfileBearingDefinition(database, projectId, "fixture-profile"));

        Assert.Throws<CoreDomainConflictException>(() =>
            MapSpatialReferenceService.BindInitial(database, projectId, mapId, "fixture-profile", Now + 1));
        Assert.Throws<CoreDomainConflictException>(() =>
            database.BindMapSpatialReference(projectId, mapId, "fixture-profile", Now + 1));
        Assert.Null(database.FindMap(projectId, mapId)!.SpatialReferenceId);
    }

    [Fact]
    public void BindInitial_RejectsAlreadyBoundMapEvenWithSameId()
    {
        var database = CreateDatabaseWithMap(out var projectId, out var mapId);
        var map = database.FindMap(projectId, mapId)!;
        var currentId = map.SpatialReferenceId!;

        var exception = Assert.Throws<CoreDomainConflictException>(() =>
            MapSpatialReferenceService.BindInitial(database, projectId, mapId, currentId, Now + 1));
        Assert.Contains("已绑定", exception.Message);
        // 直接端口调用同判。
        Assert.Throws<CoreDomainConflictException>(() =>
            database.BindMapSpatialReference(projectId, mapId, currentId, Now + 1));
        Assert.Equal(currentId, database.FindMap(projectId, mapId)!.SpatialReferenceId);
    }

    [Fact]
    public void AdoptionPort_RejectsInconsistentPlan()
    {
        var database = CreateDatabaseWithMap(out var projectId, out var mapId);
        DeclareExtent(database, projectId, mapId, Extent);
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        var map = database.FindMap(projectId, mapId)!;
        var current = database.FindSpatialReferenceDefinition(projectId, map.SpatialReferenceId!)!;

        var facts = new ProfileAdoptionFacts
        {
            MapId = mapId,
            CurrentDefinition = current,
            ActiveRevisionId = state.Cursor.ActiveRevisionId,
            CursorVersion = state.Cursor.CursorVersion,
            Extent = Extent,
            S = 1m,
        };
        var result = ProfileAdoptionValidator.Validate(facts);
        Assert.True(result.Accepted, result.RejectionDetail);
        var candidate = result.Candidate!;

        // Stale revision。
        Assert.Throws<CoreDomainConflictException>(() => database.AdoptMapSpatialReference(new SpatialReferenceAdoptionPlan
        {
            ProjectId = projectId,
            MapId = mapId,
            ExpectedCurrentSpatialReferenceId = current.SpatialReferenceId,
            ExpectedActiveRevisionId = Guid.NewGuid(),
            ExpectedCursorVersion = state.Cursor.CursorVersion,
            Extent = Extent,
            SmallestMeaningfulFeatureSize = 1m,
            Candidate = candidate,
            NowUtcMs = Now + 20,
        }));

        // Stale cursor。
        Assert.Throws<CoreDomainConflictException>(() => database.AdoptMapSpatialReference(new SpatialReferenceAdoptionPlan
        {
            ProjectId = projectId,
            MapId = mapId,
            ExpectedCurrentSpatialReferenceId = current.SpatialReferenceId,
            ExpectedActiveRevisionId = state.Cursor.ActiveRevisionId,
            ExpectedCursorVersion = state.Cursor.CursorVersion + 1,
            Extent = Extent,
            SmallestMeaningfulFeatureSize = 1m,
            Candidate = candidate,
            NowUtcMs = Now + 20,
        }));

        // Extent 边界与状态不一致。
        Assert.Throws<CoreDomainConflictException>(() => database.AdoptMapSpatialReference(new SpatialReferenceAdoptionPlan
        {
            ProjectId = projectId,
            MapId = mapId,
            ExpectedCurrentSpatialReferenceId = current.SpatialReferenceId,
            ExpectedActiveRevisionId = state.Cursor.ActiveRevisionId,
            ExpectedCursorVersion = state.Cursor.CursorVersion,
            Extent = Extent with { MaxX = 101m },
            SmallestMeaningfulFeatureSize = 1m,
            Candidate = candidate,
            NowUtcMs = Now + 20,
        }));

        // Stale binding。
        Assert.Throws<CoreDomainConflictException>(() => database.AdoptMapSpatialReference(new SpatialReferenceAdoptionPlan
        {
            ProjectId = projectId,
            MapId = mapId,
            ExpectedCurrentSpatialReferenceId = "local-cartesian-2d-world-unit-stale",
            ExpectedActiveRevisionId = state.Cursor.ActiveRevisionId,
            ExpectedCursorVersion = state.Cursor.CursorVersion,
            Extent = Extent,
            SmallestMeaningfulFeatureSize = 1m,
            Candidate = candidate,
            NowUtcMs = Now + 20,
        }));

        // 一切失败后零写入：无 adopted 定义、绑定不变。
        Assert.Empty(database.SpatialReferenceDefinitions.Where(x =>
            x.SpatialReferenceId.StartsWith("adopted-profile-", StringComparison.Ordinal)));
        Assert.Equal(current.SpatialReferenceId, database.FindMap(projectId, mapId)!.SpatialReferenceId);
    }

    [Fact]
    public void AdoptionPort_AcceptsWellFormedDirectPlan()
    {
        var database = CreateDatabaseWithMap(out var projectId, out var mapId);
        DeclareExtent(database, projectId, mapId, Extent);
        var state = MapInitialStateService.ReadActiveState(database, projectId, mapId);
        var map = database.FindMap(projectId, mapId)!;
        var current = database.FindSpatialReferenceDefinition(projectId, map.SpatialReferenceId!)!;

        var result = ProfileAdoptionValidator.Validate(new ProfileAdoptionFacts
        {
            MapId = mapId,
            CurrentDefinition = current,
            ActiveRevisionId = state.Cursor.ActiveRevisionId,
            CursorVersion = state.Cursor.CursorVersion,
            Extent = Extent,
            S = 2m,
        });
        Assert.True(result.Accepted, result.RejectionDetail);

        // 直接端口调用与 Domain 服务路径同判（成功路径）。
        var bound = database.AdoptMapSpatialReference(new SpatialReferenceAdoptionPlan
        {
            ProjectId = projectId,
            MapId = mapId,
            ExpectedCurrentSpatialReferenceId = current.SpatialReferenceId,
            ExpectedActiveRevisionId = state.Cursor.ActiveRevisionId,
            ExpectedCursorVersion = state.Cursor.CursorVersion,
            Extent = Extent,
            SmallestMeaningfulFeatureSize = 2m,
            Candidate = result.Candidate!,
            NowUtcMs = Now + 20,
        });

        Assert.Equal(result.Candidate!.SpatialReferenceId, bound.SpatialReferenceId);
        var persisted = database.FindSpatialReferenceDefinition(projectId, bound.SpatialReferenceId)!;
        Assert.NotNull(persisted.PrecisionProfile);
        Assert.Equal(2m, persisted.PrecisionProfile!.SmallestMeaningfulFeatureSize);
    }
}
