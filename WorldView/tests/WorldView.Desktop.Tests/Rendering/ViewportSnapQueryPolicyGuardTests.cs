using System;
using WorldView.Application.Abstractions;
using WorldView.Desktop.Rendering;
using WorldView.Domain.Time;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Scene.Snapping;
using Xunit;

namespace WorldView.Desktop.Tests.Rendering;

/// <summary>
/// G4-IR-03 修复测试（R3）：policy 校验（null、受支持版本、enabled kinds 有效性）
/// 必须发生在适配层全部提前返回分支（malformed frame / demo frame / null snapshot）
/// 之前——否则不支持的版本可能以 NoCandidate/Indeterminate「成功」返回，绕过
/// InvalidRequest/ArgumentException 契约。校验走与核心层共享的单一入口
/// （<see cref="SceneSnapPolicy"/> 的引擎校验），适配层与核心不会漂移。
///
/// enabled-kinds 无效性在现有合同下由 <see cref="SceneSnapPolicy"/> 构造器强制
/// （非空 Point|Line 子集，构造期 ArgumentException——见 Presentation
/// FreshnessTests.EmptyKindsPolicy_IsInvalidRequest），查询边界不存在能构造出的
/// 非法 kinds 实例；共享校验入口仍保留防御性复检。
/// </summary>
public sealed class ViewportSnapQueryPolicyGuardTests
{
    private static readonly Guid ProjectId = new("20212223-2425-2627-2829-2a2b2c2d2e2f");
    private static readonly Guid RevisionId = new("30313233-3435-3637-3839-3a3b3c3d3e3f");
    private const string DefinitionFingerprint = "aabbccddeeff00112233445566778899aabbccddeeff00112233445566778899";

    private static SceneSnapshot ContentSnapshot(params SceneItem[] items)
    {
        var mapId = Guid.NewGuid();
        var initialState = MapInitialStateContentIdentity.FromAuthoritativeRead(ProjectId, mapId, RevisionId);
        var spatialReference = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            ProjectId, "test.spatial-reference/v2", 2, DefinitionFingerprint);
        var context = PresentationContextFactory.ForContentProjection(
            PresentationContextFactory.FromValidatedWorkspace(
                new ValidatedWorkspaceContext
                {
                    MapId = mapId,
                    BranchId = null,
                    RootHistoryId = Guid.NewGuid(),
                    HistoricalTime = HistoricalTime.Epoch,
                },
                viewportGeneration: 1));
        var identity = SceneContentIdentity.Compute(context, initialState, spatialReference);
        return new SceneSnapshot(context, snapshotVersion: 1,
            new[] { new SceneLayer(SceneLayerIds.MapGeometry, 1, items) }, identity, initialState, spatialReference);
    }

    private static ViewportFrameInput Frame(SceneSnapshot? snapshot,
        double width = 800, double height = 800, double scaling = 1.0,
        double cameraX = 0, double cameraY = 0, double zoom = 1.0, long generation = 1,
        ViewportDemoScene? demoScene = null)
        => new(snapshot, width, height, scaling, cameraX, cameraY, zoom, generation, demoScene);

    private static ViewportLogicalPixel Center => new(400, 400);

    private static SceneSnapPolicy UnsupportedPolicy => new("not-a-supported-version", SceneSnapKinds.All);

    // ---------- 三个提前返回路径上的不支持版本 ⇒ InvalidRequest ----------

    [Fact]
    public void UnsupportedVersion_NullSnapshot_Throws()
    {
        // null 快照（空态帧）分支：修复前返回合法 NoCandidate，绕过版本校验。
        var frame = Frame(snapshot: null);
        Assert.Throws<ArgumentException>(
            () => ViewportSnapQuery.Query(in frame, null, Center, 8.0, UnsupportedPolicy));
    }

    [Fact]
    public void UnsupportedVersion_MalformedFrame_Throws()
    {
        // malformed frame（宽/高/zoom/相机非法）分支：修复前返回 InvalidFrameFields
        // Indeterminate（回声 policy.Version），绕过版本校验。
        var snapshot = ContentSnapshot();
        var frame = Frame(snapshot, width: double.NaN);
        Assert.Throws<ArgumentException>(
            () => ViewportSnapQuery.Query(in frame, null, Center, 8.0, UnsupportedPolicy));
    }

    [Fact]
    public void UnsupportedVersion_DemoFrame_Throws()
    {
        // demo frame 分支：修复前返回 InvalidFrameFields Indeterminate，绕过版本校验。
        var snapshot = ContentSnapshot();
        var frame = Frame(snapshot, demoScene: ViewportDemoScene.Create());
        Assert.Throws<ArgumentException>(
            () => ViewportSnapQuery.Query(in frame, null, Center, 8.0, UnsupportedPolicy));
    }

    // ---------- 修复不得改变合法策略的帧/空场景语义 ----------

    [Fact]
    public void SupportedPolicy_NullSnapshot_StillVacuousNoCandidate()
    {
        var frame = Frame(snapshot: null);
        var result = ViewportSnapQuery.Query(in frame, null, Center, 8.0, SceneSnapPolicy.V1);
        Assert.Equal(SceneSnapStatus.NoCandidate, result.Status);
    }

    [Fact]
    public void SupportedPolicy_MalformedFrame_StillInvalidFrameFieldsIndeterminate()
    {
        var snapshot = ContentSnapshot();
        var frame = Frame(snapshot, width: double.NaN);
        var result = ViewportSnapQuery.Query(in frame, null, Center, 8.0, SceneSnapPolicy.V1);
        Assert.Equal(SceneSnapStatus.Indeterminate, result.Status);
        Assert.Equal(SceneSnapIndeterminateReason.InvalidFrameFields, result.IndeterminateReason);
    }

    [Fact]
    public void SupportedPolicy_DemoFrame_StillInvalidFrameFieldsIndeterminate()
    {
        var snapshot = ContentSnapshot();
        var frame = Frame(snapshot, demoScene: ViewportDemoScene.Create());
        var result = ViewportSnapQuery.Query(in frame, null, Center, 8.0, SceneSnapPolicy.V1);
        Assert.Equal(SceneSnapStatus.Indeterminate, result.Status);
        Assert.Equal(SceneSnapIndeterminateReason.InvalidFrameFields, result.IndeterminateReason);
    }
}
