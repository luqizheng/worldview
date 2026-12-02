using System;
using System.Threading.Tasks;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Domain.Projects;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;
using WorldView.Infrastructure.Tests.Persistence.Fixtures;
using Xunit;

namespace WorldView.Infrastructure.Tests.Persistence.CoreDomain;

/// <summary>
/// FIX1 — P2：Profile Decimal TEXT 读取必须精确且规范（真实 SQLite）。
/// 读取侧不再 <c>decimal.TryParse(NumberStyles.Float)</c>（接受 exponent、对
/// 29 位以上有效数字静默舍入），统一经 Domain 共享精确解析器
/// <see cref="ExactDecimalText.Parse"/>：只接受规范的 invariant fixed-point TEXT
/// 且可被精确表示；任何损坏 fail-closed（<see cref="CoreDomainDataException"/>），
/// 绝不静默修正、舍入或截断。
/// </summary>
public sealed class SpatialReferenceProfileTextIntegrityTests : IDisposable
{
    private const long Now = 1_000;
    private static readonly MapExtent Extent = new(-100m, -50m, 100m, 50m);

    private readonly SqliteMemoryDatabase _database = new();

    public SpatialReferenceProfileTextIntegrityTests() => _ = _database.Core;

    public void Dispose() => _database.DisposeAsync().AsTask().GetAwaiter().GetResult();

    private SqliteCoreDomainDatabase Core() => _database.Core;

    private SqliteConnectionAccess Access() => _database.Access;

    private (Guid ProjectId, Guid MapId) SeedMapWithExtent()
    {
        var core = Core();
        var project = ProjectRules.CreateProject("World", Now);
        core.InsertProject(ProjectCreationPlan.Create(project));
        var mapPlan = MapRules.CreateMap(project, "World", Now + 1);
        core.CreateMapStructure(mapPlan);
        var state = MapInitialStateService.ReadActiveState(core, project.ProjectId, mapPlan.Map.MapId);
        MapInitialStateService.DeclareMapExtent(
            core, project.ProjectId, mapPlan.Map.MapId,
            state.Cursor.ActiveRevisionId, state.Cursor.CursorVersion, Extent, Now + 10);
        return (project.ProjectId, mapPlan.Map.MapId);
    }

    /// <summary>经唯一生产路径（Adoption 事务）获得一条合法 profile-bearing 定义行。</summary>
    private (Guid ProjectId, Guid MapId, string AdoptedId) AdoptRealProfile()
    {
        var (projectId, mapId) = SeedMapWithExtent();
        var bound = MapSpatialReferenceService.AdoptDefinition(Core(), new MapSpatialReferenceAdoptionRequest
        {
            ProjectId = projectId,
            MapId = mapId,
            SmallestMeaningfulFeatureSize = 1m, // t=0.5, Q=0.05, p*=1
            NowUtcMs = Now + 20,
        });
        return (projectId, mapId, bound.SpatialReferenceId!);
    }

    private void TamperProfileColumn(Guid projectId, string spatialReferenceId, string column, string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(column);
        Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"UPDATE core_spatial_reference SET {column} = $value "
                + "WHERE project_id = $project_id AND spatial_reference_id = $spatial_reference_id;";
            command.Parameters.AddWithValue("$value", value);
            command.Parameters.AddWithValue("$project_id", projectId.ToString("D"));
            command.Parameters.AddWithValue("$spatial_reference_id", spatialReferenceId);
            Assert.Equal(1, command.ExecuteNonQuery());
        });
    }

    private string ReadProfileColumn(Guid projectId, string spatialReferenceId, string column) =>
        Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT {column} FROM core_spatial_reference "
                + "WHERE project_id = $project_id AND spatial_reference_id = $spatial_reference_id;";
            command.Parameters.AddWithValue("$project_id", projectId.ToString("D"));
            command.Parameters.AddWithValue("$spatial_reference_id", spatialReferenceId);
            return (string)command.ExecuteScalar()!;
        });

    // ---- 合法 canonical TEXT 读取成功且精确 ----

    [Fact]
    public void AdoptedProfile_TextReadsBackExactly_CanonicalFixedPoint()
    {
        var core = Core();
        var (projectId, mapId, adoptedId) = AdoptRealProfile();

        var read = core.FindSpatialReferenceDefinition(projectId, adoptedId);
        var profile = Assert.IsType<CoordinatePrecisionProfileRecord>(read!.PrecisionProfile);

        // s=1 → t=0.5、Q=0.05、p*=1：三个 Decimal 字段与推导值逐字段精确相等。
        Assert.Equal(0.05m, profile.MaximumAbsoluteQuantizationError);
        Assert.Equal(0.5m, profile.MinimumAuthoringTolerance);
        Assert.Equal(1m, profile.SmallestMeaningfulFeatureSize);
        Assert.Equal(2, profile.Version); // 内置默认 v1 之后的首个 Adoption 版本 = 2
        Assert.Equal("decimal-fixed/1", profile.NumericRepresentation);

        // 持久化 TEXT 与共享 formatter 的 canonical 输出逐字符一致（无 exponent/冗余零）。
        Assert.Equal("0.05", ReadProfileColumn(projectId, adoptedId, "maximum_absolute_quantization_error"));
        Assert.Equal("0.5", ReadProfileColumn(projectId, adoptedId, "minimum_authoring_tolerance"));
        Assert.Equal("1", ReadProfileColumn(projectId, adoptedId, "smallest_meaningful_feature_size"));

        // 读回值经共享 formatter 再格式化逐字符还原（精确往返）。
        Assert.Equal("0.05", ExactDecimalText.Format(profile.MaximumAbsoluteQuantizationError));
        Assert.Equal("0.5", ExactDecimalText.Format(profile.MinimumAuthoringTolerance));
        Assert.Equal("1", ExactDecimalText.Format(profile.SmallestMeaningfulFeatureSize));
    }

    // ---- 损坏/非规范 TEXT 读取 fail-closed（三字段 × 词法矩阵）----

    [Theory]
    [InlineData("maximum_absolute_quantization_error", "1E-5")]                          // exponent
    [InlineData("minimum_authoring_tolerance", "1e-1")]                                  // exponent（小写）
    [InlineData("smallest_meaningful_feature_size", "5E+1")]                             // exponent（带正号）
    [InlineData("maximum_absolute_quantization_error", "0.0500000000000000000000000000001")] // 超精度；旧实现舍入成 0.05
    [InlineData("minimum_authoring_tolerance", "0.1000000000000000000000000000001")]     // 超精度；旧实现舍入成 0.1
    [InlineData("smallest_meaningful_feature_size", "1.000000000000000000000000000001")] // scale 29：不可精确表示
    [InlineData("maximum_absolute_quantization_error", "1.2300")]                        // 非规范尾随小数零
    [InlineData("minimum_authoring_tolerance", "00.5")]                                  // 前导零
    [InlineData("smallest_meaningful_feature_size", "+1")]                               // 前导正号
    [InlineData("maximum_absolute_quantization_error", " 0.05")]                         // 前导空白
    [InlineData("minimum_authoring_tolerance", "0.5 ")]                                  // 尾随空白
    [InlineData("smallest_meaningful_feature_size", "-0")]                               // 负零非规范
    [InlineData("maximum_absolute_quantization_error", "")]                              // 空串
    [InlineData("minimum_authoring_tolerance", "garbage")]                               // 非数字
    [InlineData("smallest_meaningful_feature_size", "1.2.3")]                            // 第二分隔符
    public void TamperedProfileText_FailsClosed_WithoutSilentRepair(string column, string value)
    {
        var core = Core();
        var (projectId, mapId, adoptedId) = AdoptRealProfile();

        TamperProfileColumn(projectId, adoptedId, column, value);

        var error = Assert.Throws<CoreDomainDataException>(() =>
            core.FindSpatialReferenceDefinition(projectId, adoptedId));
        Assert.Contains("incomplete or invalid precision profile", error.Message);

        // 读取路径绝不静默修正数据：损坏原样保留，再读依旧 fail-closed。
        Assert.Equal(value, ReadProfileColumn(projectId, adoptedId, column));
        Assert.Throws<CoreDomainDataException>(() =>
            core.FindSpatialReferenceDefinition(projectId, adoptedId));
    }

    [Fact]
    public void RoundedCorruption_CannotBeSilentlyReadAsValidProfile()
    {
        // P2 回归核心：Q 列写入 29 位有效数字的损坏 TEXT（0.05 + 10^-29）。
        // 旧实现 decimal.TryParse 舍入成 0.05 并把舍入值当有效 Profile Q 使用；
        // 精确读取 fail-closed——损坏字段不得经舍入变成可用 Profile。
        var core = Core();
        var (projectId, mapId, adoptedId) = AdoptRealProfile();

        TamperProfileColumn(
            projectId, adoptedId,
            "maximum_absolute_quantization_error", "0.0500000000000000000000000000001");

        Assert.Throws<CoreDomainDataException>(() =>
            core.FindSpatialReferenceDefinition(projectId, adoptedId));
    }

    // ---- 恰好可表示的 29 位有效数字 canonical TEXT：精确读取成功（不误拒）----

    [Fact]
    public void ExactlyRepresentableTwentyNineSignificantDigitCanonicalText_ReadsExactly()
    {
        // 28 位小数（29 位有效数字，系数 10^28+1 @ scale 28）：恰好可表示且拼写规范。
        // 规范 TEXT 的可读取性只由数学值决定，有效数字位数不构成拒绝理由。
        // 经 fixture 种子整行构造（Create 重算指纹，行内自洽），读取必须精确逐位无损。
        var (projectId, _) = SeedMapWithExtent();
        var definition = SpatialReferenceFixtureSeed.SeedDefinition(Access(), new SpatialReferenceDefinitionRecord
        {
            ProjectId = projectId,
            SpatialReferenceId = "fixture:profile-text-exact-29-sig",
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
                ProfileId = "fixture:profile-text-exact-29-sig:profile-v1",
                Version = 1,
                CoordinateUnit = "world-unit",
                AxisOrder = SpatialAxisOrder.XY,
                NumericRepresentation = "decimal-fixed/28",
                MaximumAbsoluteQuantizationError = 0.05m,
                RoundingMode = MidpointRounding.ToEven,
                MinimumAuthoringTolerance = 0.5m,
                SmallestMeaningfulFeatureSize = 1m + 0.0000000000000000000000000001m, // 精确 = 1+10^-28（scale 28）
            },
            DefinitionParametersJson = "{}",
            MeasurementCapabilitiesJson = "{}",
            ProvenanceJson = "{}",
            DefinitionFingerprint = "", // SpatialReferenceRules.Create 重算权威指纹
            CreatedAtUtcMs = Now,
        });
        Assert.Equal("1.0000000000000000000000000001",
            ExactDecimalText.Format(definition.PrecisionProfile!.SmallestMeaningfulFeatureSize));

        var read = Core().FindSpatialReferenceDefinition(definition.ProjectId, definition.SpatialReferenceId);
        var profile = Assert.IsType<CoordinatePrecisionProfileRecord>(read!.PrecisionProfile);
        Assert.Equal("1.0000000000000000000000000001",
            ExactDecimalText.Format(profile.SmallestMeaningfulFeatureSize));
        Assert.Equal(0.05m, profile.MaximumAbsoluteQuantizationError);
        Assert.Equal(0.5m, profile.MinimumAuthoringTolerance);
    }
}
