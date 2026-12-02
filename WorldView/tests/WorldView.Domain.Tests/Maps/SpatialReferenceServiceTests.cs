using System;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Domain.Projects;
using WorldView.Domain.Tests.TestDoubles;
using Xunit;

namespace WorldView.Domain.Tests.Maps;

public sealed class SpatialReferenceServiceTests
{
    private const long Now = 1_000;

    private static SpatialReferenceDefinitionRecord Candidate(Guid projectId, string id) => new()
    {
        ProjectId = projectId,
        SpatialReferenceId = id,
        DefinitionVersion = 1,
        Kind = SpatialReferenceKind.LocalCartesian,
        CoordinateUnit = "m",
        AxisOrder = SpatialAxisOrder.XY,
        Dimension = 2,
        ValidDomainJson = """{"max_x":"1000","max_y":"1000","min_x":"-1000","min_y":"-1000"}""",
        WrapBehavior = SpatialWrapBehavior.None,
        // r10：注册永远不是 Adoption 路径（Ownership V1 §11）——注册候选一律 profile-free。
        PrecisionProfile = null,
        DefinitionParametersJson = """{"origin_x":"0","origin_y":"0"}""",
        MeasurementCapabilitiesJson = """{"area":true,"distance":true}""",
        ProvenanceJson = """{"source":"user"}""",
        DefinitionFingerprint = "",
        CreatedAtUtcMs = Now,
    };

    [Fact]
    public void RegisterAndBind_UsesProjectScopedImmutableDefinition()
    {
        var database = new FakeCoreDomainDatabase();
        var project = ProjectRules.CreateProject("Spatial", Now);
        database.InsertProject(ProjectCreationPlan.Create(project));

        var definition = SpatialReferenceService.RegisterDefinition(
            database, Candidate(project.ProjectId, "local:world-v1"));
        var mapPlan = MapRules.CreateMap(project, "World", Now + 1);
        database.CreateMapStructure(mapPlan);

        var bound = database.FindMap(project.ProjectId, mapPlan.Map.MapId)!;
        var defaultDefinition = SpatialReferenceService.FindDefinition(
            database, project.ProjectId, bound.SpatialReferenceId!)!;

        Assert.True(Guid.TryParseExact(bound.MapSpaceId, "D", out _));
        Assert.Equal(mapPlan.DefaultSpatialReference.SpatialReferenceId, bound.SpatialReferenceId);
        Assert.Equal(SpatialReferenceKind.LocalCartesian, defaultDefinition.Kind);
        Assert.Equal("world-unit", defaultDefinition.CoordinateUnit);
        Assert.Null(defaultDefinition.PrecisionProfile);
        // Ownership V1 §10.2（r10）：BindInitial 严格 NULL-binding-only——正常 Map 创建已
        // 原子绑定内置默认定义，因此对已绑定 Map 的任何 BindInitial（即使目标 ID 不同）
        // 都拒绝；初始绑定只属于"故意未配置"的 Map。
        var boundMap = database.FindMap(project.ProjectId, mapPlan.Map.MapId)!;
        Assert.Equal(mapPlan.DefaultSpatialReference.SpatialReferenceId, boundMap.SpatialReferenceId);
        Assert.Throws<CoreDomainConflictException>(() =>
            MapSpatialReferenceService.BindInitial(
                database, project.ProjectId, mapPlan.Map.MapId, definition.SpatialReferenceId, Now + 2));
        Assert.Equal(mapPlan.DefaultSpatialReference.SpatialReferenceId,
            database.FindMap(project.ProjectId, mapPlan.Map.MapId)!.SpatialReferenceId);
        Assert.Equal(definition.DefinitionFingerprint,
            SpatialReferenceService.FindDefinition(database, project.ProjectId, definition.SpatialReferenceId)!.DefinitionFingerprint);
        // 重复身份（profile-free）拒绝；profile-bearing 候选在任何情况下都拒绝
        // （Ownership V1 §11：注册永远不是 Adoption 路径）。
        // 同身份不同内容：重复身份拒绝。
        Assert.Throws<CoreDomainConflictException>(() =>
            SpatialReferenceService.RegisterDefinition(database, Candidate(project.ProjectId, "local:world-v1") with
            {
                CoordinateUnit = "ft",
            }));
        // 新身份但携带 Precision Profile：注册入口在任何情况下拒绝（§11）。
        Assert.Throws<CoreDomainConflictException>(() =>
            SpatialReferenceService.RegisterDefinition(database, Candidate(project.ProjectId, "local:smuggled") with
            {
                PrecisionProfile = new CoordinatePrecisionProfileRecord
                {
                    ProfileId = "local-precision-v1",
                    Version = 1,
                    CoordinateUnit = "m",
                    AxisOrder = SpatialAxisOrder.XY,
                    NumericRepresentation = "decimal",
                    MaximumAbsoluteQuantizationError = 0.000001m,
                    RoundingMode = MidpointRounding.ToEven,
                    MinimumAuthoringTolerance = 0.001m,
                    SmallestMeaningfulFeatureSize = 0.01m,
                },
            }));
        Assert.Null(database.FindSpatialReferenceDefinition(project.ProjectId, "local:smuggled"));
    }

    [Fact]
    public void MapCreation_RejectsNonCanonicalDefaultCoordinateFrame()
    {
        var database = new FakeCoreDomainDatabase();
        var project = ProjectRules.CreateProject("Spatial", Now);
        database.InsertProject(ProjectCreationPlan.Create(project));
        var plan = MapRules.CreateMap(project, "World", Now + 1);
        var invalidDefinition = SpatialReferenceRules.Create(plan.DefaultSpatialReference with
        {
            CoordinateUnit = "m",
        });
        var invalidPlan = plan with
        {
            DefaultSpatialReference = invalidDefinition,
            Map = plan.Map with { SpatialReferenceId = invalidDefinition.SpatialReferenceId },
        };

        Assert.Throws<CoreDomainConflictException>(() => database.CreateMapStructure(invalidPlan));
        Assert.Empty(database.Maps);
        Assert.Empty(database.SpatialReferenceDefinitions);
    }

    [Fact]
    public void BindInitial_BindsOnlyADeliberatelyUnboundMap()
    {
        var database = new FakeCoreDomainDatabase();
        var project = ProjectRules.CreateProject("Spatial", Now);
        database.InsertProject(ProjectCreationPlan.Create(project));
        var first = SpatialReferenceService.RegisterDefinition(database, Candidate(project.ProjectId, "local:first"));
        var second = SpatialReferenceService.RegisterDefinition(database, Candidate(project.ProjectId, "local:second"));
        var map = MapRules.CreateMap(project, "World", Now + 1);
        database.CreateMapStructure(map);

        // Ownership V1 §10.2：正常创建的 Map 已绑定内置默认；BindInitial 只服务
        // "故意未配置"状态（测试中显式构造），且一旦绑定即不可再次 BindInitial。
        var bound = database.FindMap(project.ProjectId, map.Map.MapId)!;
        database.Maps.Remove(bound);
        database.Maps.Add(bound with { SpatialReferenceId = null });

        var initiallyBound = MapSpatialReferenceService.BindInitial(database, project.ProjectId, map.Map.MapId,
            first.SpatialReferenceId, Now + 2);
        Assert.Equal(first.SpatialReferenceId, initiallyBound.SpatialReferenceId);

        Assert.Throws<CoreDomainConflictException>(() =>
            MapSpatialReferenceService.BindInitial(database, project.ProjectId, map.Map.MapId, second.SpatialReferenceId, Now + 3));
        Assert.Throws<CoreDomainConflictException>(() =>
            MapSpatialReferenceService.BindInitial(database, project.ProjectId, map.Map.MapId, first.SpatialReferenceId, Now + 4));
    }

    [Fact]
    public void MapSpaceIdentity_IsDistinctAndStableForMapLifetime()
    {
        var project = ProjectRules.CreateProject("Spatial", Now);
        var first = MapRules.CreateMap(project, "A", Now + 1);
        var second = MapRules.CreateMap(project, "B", Now + 2);

        Assert.NotEqual(first.Map.MapId.ToString("D"), first.Map.MapSpaceId);
        Assert.NotEqual(first.Map.MapSpaceId, second.Map.MapSpaceId);
        Assert.Equal(first.Map.MapSpaceId, first.Map.MapSpaceId);
    }
}
