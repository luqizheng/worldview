using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SkiaSharp;
using WorldView.Application.Abstractions;
using WorldView.Application.Bootstrap;
using WorldView.Application.Packaging;
using WorldView.Application.Sessions;
using WorldView.Application.UseCases;
using WorldView.Desktop.Rendering;
using WorldView.Desktop.Ui;
using WorldView.Desktop.ViewModels;
using WorldView.Desktop.Views;
using WorldView.Domain.Maps;
using WorldView.Infrastructure.Assets;
using WorldView.Infrastructure.IO;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;
using WorldView.Presentation.Scene;
using Xunit;

namespace WorldView.Desktop.Tests.Presentation;

/// <summary>
/// End-to-end headless ProjectWindow interaction flow for the minimal map editor:
/// real toolbar/button clicks, viewport draft clicks/keyboard commit, content-list
/// selection, Inspector rename, Inspector delete and Undo buttons, all wired through
/// the production XAML/code-behind event handlers and a real SQLite project session.
/// </summary>
public sealed class MapEditorWindowInteractionTests
{
    private static readonly Lazy<HeadlessUnitTestSession> _session = new(
        () => HeadlessUnitTestSession.GetOrStartForAssembly(typeof(MapEditorWindowInteractionTests).Assembly),
        LazyThreadSafetyMode.ExecutionAndPublication);

    [Fact]
    public Task ProjectWindow_ClickFlow_CreatesLineAndPolygon_SelectsRenamesDeletesAndUndoes() =>
        _session.Value.Dispatch(async () =>
        {
            var root = Path.Combine(Path.GetTempPath(), $"wv-editor-window-{Guid.NewGuid():N}");
            Directory.CreateDirectory(root);
            ProjectSession? session = null;
            ProjectWorkspaceViewModel? viewModel = null;
            ProjectWindow? window = null;

            try
            {
                (session, _) = await CreateAndOpenProjectAsync(root);
                var projectId = Assert.IsType<Guid>(session.ProjectId);
                var core = new SqliteCoreDomainDatabase(session.Database);
                var mapId = MapService.CreateMap(core, projectId, "Window flow map", nowUtcMs: 100).Map.MapId;
                var mapQuery = new CoreDomainMapQueryService(session.Database);
                var contextResolver = new CoreDomainWorkspaceContextResolver(session.Database);
                var mapCreation = new CoreDomainMapCreationService(session.Database);
                var createMap = new CreateMapUseCase(session, mapCreation);
                viewModel = new ProjectWorkspaceViewModel(
                    session,
                    mapQuery,
                    contextResolver,
                    createMap,
                    uiDispatcher: InlineUiDispatcher.Instance,
                    contentPreparationFactory: DesktopContentScenePreparationFactory.Create(session));

                window = new ProjectWindow
                {
                    DataContext = viewModel,
                    Width = 1440,
                    Height = 900,
                };
                window.Show();
                Pump();

                var summary = await mapQuery.GetMapAsync(projectId, mapId);
                Assert.NotNull(summary);
                await viewModel.OpenMapAsync(summary!);
                await PumpUntilAsync(
                    () => viewModel.SelectedWorkspace is not null && window.ViewportHost.Content is MapViewportControl,
                    "地图打开后视口控件未挂载");
                Assert.True(viewModel.IsEditingSetupRequired);
                Assert.True(window.InitializeEditingButton.IsVisible);

                var viewport = Assert.IsType<MapViewportControl>(window.ViewportHost.Content);
                var objectList = window.FindControl<ListBox>("MapObjectList");
                Assert.NotNull(objectList);
                Assert.True(window.FindControl<TextBlock>("MapObjectListEmptyText")!.IsVisible);

                // Click the real "初始化编辑" button.
                ClickControl(window, window.InitializeEditingButton);
                await PumpUntilAsync(() => viewModel.IsEditingReady, "初始化编辑未完成");
                Assert.False(viewModel.CanInitializeEditing);
                Assert.Empty(viewModel.MapObjects);

                // Click the real "+ 线" toolbar button, add vertices on canvas, remove one with Backspace, commit with Enter.
                ClickControl(window, window.CreateLineToolButton);
                Pump();
                Assert.Equal(MapEditTool.CreateLine, viewport.EditTool);
                Assert.Contains("创建线", viewModel.WorkspaceStatusText);
                ClickViewportPoint(window, viewport, 0.25, 0.25);
                ClickViewportPoint(window, viewport, 0.50, 0.25);
                ClickViewportPoint(window, viewport, 0.50, 0.50);
                Assert.Equal(3, viewport.DraftVertexCount);
                window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
                Pump();
                Assert.Equal(2, viewport.DraftVertexCount);
                ClickViewportPoint(window, viewport, 0.60, 0.55);
                Assert.Equal(3, viewport.DraftVertexCount);
                window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                await PumpUntilAsync(
                    () => viewModel.SelectedObjectName == "River 1" && viewport.EditTool == MapEditTool.Select,
                    "线提交后未选中新建对象");
                Assert.Contains("已创建线", viewModel.WorkspaceStatusText);
                Assert.Equal(MapEditTool.Select, viewport.EditTool);
                Assert.Equal("线（river）", window.InspectorTypeText.Text);
                Assert.Contains("包围盒中心", window.InspectorCoordinatesText.Text);
                Assert.StartsWith("范围 ", window.InspectorGeometrySummaryText.Text);
                Assert.True(window.InspectorGeometrySummaryText.IsEffectivelyVisible);
                Assert.True(window.TranslateGeometryButton.IsEffectivelyVisible);
                Assert.True(window.TranslateGeometryButton.IsEffectivelyEnabled);
                Assert.True(window.MapObjectListEmptyText.IsEffectivelyVisible == false);
                var lineId = viewModel.SelectedObjectId!.Value;
                var lineRow = Assert.Single(viewModel.MapObjects);
                Assert.Equal("River 1", lineRow.Name);
                Assert.Equal("River 1", window.InspectorNameText.Text);
                Assert.Equal("共 1 个对象：点 0 · 线 1 · 面 0", window.MapObjectSummaryText.Text);

                var dragWorkspace = Assert.Single(viewModel.Workspaces);
                var dragBinding = Assert.IsType<MapViewportBinding>(viewModel.GetViewportBinding(dragWorkspace));
                var lineBeforeDrag = Assert.Single(dragBinding.CaptureFrame().Snapshot!.Layers
                    .SelectMany(layer => layer.Items).OfType<SceneLineItem>());

                var lineVerticesBeforeFocus = lineBeforeDrag.Parts[0].Vertices;
                var lineBoundsBeforeFocus = SceneBounds.FromCorners(
                    lineVerticesBeforeFocus.Min(vertex => vertex.X),
                    lineVerticesBeforeFocus.Min(vertex => vertex.Y),
                    lineVerticesBeforeFocus.Max(vertex => vertex.X),
                    lineVerticesBeforeFocus.Max(vertex => vertex.Y));
                var zoomBeforeFocus = dragBinding.Camera.Zoom;
                Assert.True(window.FocusSelectionButton.IsEffectivelyEnabled);
                ClickControl(window, window.FocusSelectionButton);
                Pump();
                Assert.True(MapViewportBinding.TryComputeFocusCamera(
                    viewport.Bounds.Width,
                    viewport.Bounds.Height,
                    lineBoundsBeforeFocus,
                    zoomBeforeFocus,
                    out var expectedFocusCamera));
                Assert.Equal(expectedFocusCamera.CenterX, dragBinding.Camera.CenterX, 6);
                Assert.Equal(expectedFocusCamera.CenterY, dragBinding.Camera.CenterY, 6);
                Assert.Equal(expectedFocusCamera.Zoom, dragBinding.Camera.Zoom, 6);
                Assert.True(dragBinding.Camera.Zoom > zoomBeforeFocus);
                Assert.Contains("已按选中对象范围聚焦", viewModel.WorkspaceStatusText);

                // Apply, validate, and reverse a numeric whole-object translation through the real
                // Inspector delta TextBoxes and button before pointer dragging.
                Assert.Equal("0", window.InspectorGeometryDeltaXTextBox.Text);
                Assert.Equal("0", window.InspectorGeometryDeltaYTextBox.Text);
                window.InspectorGeometryDeltaXTextBox.Text = "2";
                window.InspectorGeometryDeltaYTextBox.Text = "-1";
                Pump();
                ClickControl(window, window.TranslateGeometryButton);
                await PumpUntilAsync(() => viewModel.WorkspaceStatusText.Contains("已平移线"), "输入平移量后未完成整体平移");
                var lineAfterInputTranslate = Assert.Single(dragBinding.CaptureFrame().Snapshot!.Layers
                    .SelectMany(layer => layer.Items).OfType<SceneLineItem>());
                Assert.Equal(lineBeforeDrag.Parts[0].Vertices[0].X + 2d, lineAfterInputTranslate.Parts[0].Vertices[0].X, 6);
                Assert.Equal(lineBeforeDrag.Parts[0].Vertices[0].Y - 1d, lineAfterInputTranslate.Parts[0].Vertices[0].Y, 6);
                Assert.Equal("0", window.InspectorGeometryDeltaXTextBox.Text);
                Assert.Equal("0", window.InspectorGeometryDeltaYTextBox.Text);

                window.InspectorGeometryDeltaXTextBox.Text = "bad";
                Pump();
                ClickControl(window, window.TranslateGeometryButton);
                Pump();
                Assert.Contains("平移量格式无效", viewModel.WorkspaceStatusText);
                Assert.Equal("bad", window.InspectorGeometryDeltaXTextBox.Text);
                var lineAfterInvalidDelta = Assert.Single(dragBinding.CaptureFrame().Snapshot!.Layers
                    .SelectMany(layer => layer.Items).OfType<SceneLineItem>());
                Assert.Equal(lineAfterInputTranslate.Parts[0].Vertices[0].X, lineAfterInvalidDelta.Parts[0].Vertices[0].X, 6);
                Assert.Equal(lineAfterInputTranslate.Parts[0].Vertices[0].Y, lineAfterInvalidDelta.Parts[0].Vertices[0].Y, 6);

                window.InspectorGeometryDeltaXTextBox.Text = "-2";
                window.InspectorGeometryDeltaYTextBox.Text = "1";
                Pump();
                ClickControl(window, window.TranslateGeometryButton);
                await PumpUntilAsync(
                    () =>
                    {
                        var current = dragBinding.CaptureFrame().Snapshot!.Layers
                            .SelectMany(layer => layer.Items).OfType<SceneLineItem>().Single();
                        return Math.Abs(current.Parts[0].Vertices[0].X - lineBeforeDrag.Parts[0].Vertices[0].X) < 1e-6
                               && Math.Abs(current.Parts[0].Vertices[0].Y - lineBeforeDrag.Parts[0].Vertices[0].Y) < 1e-6;
                    },
                    "反向输入平移量未恢复线位置");

                // Drag the selected line on the canvas: the whole line translates by the
                // pointer delta through MapViewportControl -> ProjectWindow -> VM -> use case.
                var dragStartWorld = new ScenePoint(
                    (lineBeforeDrag.Parts[0].Vertices[0].X + lineBeforeDrag.Parts[0].Vertices[1].X) / 2d,
                    (lineBeforeDrag.Parts[0].Vertices[0].Y + lineBeforeDrag.Parts[0].Vertices[1].Y) / 2d);
                var dragTransform = new ViewportTransform(dragBinding.Camera, viewport.Bounds.Width, viewport.Bounds.Height);
                var dragScreen = dragTransform.WorldToScreen(dragStartWorld);
                var dragStart = viewport.TranslatePoint(new Point(dragScreen.X, dragScreen.Y), window)!.Value;
                var dragEnd = new Point(dragStart.X + 24d, dragStart.Y);
                window.MouseMove(dragStart);
                window.MouseDown(dragStart, MouseButton.Left);
                window.MouseMove(dragEnd);
                window.MouseUp(dragEnd, MouseButton.Left);
                await PumpUntilAsync(
                    () => dragBinding.CaptureFrame().Snapshot!.Layers
                        .SelectMany(layer => layer.Items).OfType<SceneLineItem>()
                        .Single().Parts[0].Vertices[0].X > lineBeforeDrag.Parts[0].Vertices[0].X + 1e-6,
                    "拖动线后未完成整体平移");
                Assert.Contains("已平移线", viewModel.WorkspaceStatusText);
                var lineAfterDrag = Assert.Single(dragBinding.CaptureFrame().Snapshot!.Layers
                    .SelectMany(layer => layer.Items).OfType<SceneLineItem>());
                Assert.True(lineAfterDrag.Parts[0].Vertices[0].X > lineBeforeDrag.Parts[0].Vertices[0].X);
                Assert.Equal(lineId, viewModel.SelectedObjectId);

                // Drag the second vertex handle of the selected line to edit one vertex.
                var vertexBeforeDrag = lineAfterDrag.Parts[0].Vertices[1];
                var vertexScreen = dragTransform.WorldToScreen(vertexBeforeDrag);
                var vertexStart = viewport.TranslatePoint(new Point(vertexScreen.X, vertexScreen.Y), window)!.Value;
                var vertexEnd = new Point(vertexStart.X + 18d, vertexStart.Y + 12d);
                window.MouseMove(vertexStart);
                window.MouseDown(vertexStart, MouseButton.Left);
                window.MouseMove(vertexEnd);
                Assert.Equal(1, viewport.SelectedGeometryVertexIndex);
                Assert.True(viewport.GeometryPreviewVertices[1].X > vertexBeforeDrag.X);
                Assert.Equal(
                    vertexBeforeDrag,
                    Assert.Single(dragBinding.CaptureFrame().Snapshot!.Layers
                        .SelectMany(layer => layer.Items).OfType<SceneLineItem>())
                        .Parts[0].Vertices[1]);
                window.MouseUp(vertexEnd, MouseButton.Left);
                await PumpUntilAsync(() => viewModel.WorkspaceStatusText.Contains("已移动线顶点"), "拖动顶点后未完成顶点编辑");
                var lineAfterVertexDrag = Assert.Single(dragBinding.CaptureFrame().Snapshot!.Layers
                    .SelectMany(layer => layer.Items).OfType<SceneLineItem>());
                Assert.True(lineAfterVertexDrag.Parts[0].Vertices[1].X > vertexBeforeDrag.X);
                Assert.Equal(lineId, viewModel.SelectedObjectId);

                // Double-click the midpoint of the first segment: insert a vertex there.
                var currentTransform = new ViewportTransform(
                    dragBinding.Camera, viewport.Bounds.Width, viewport.Bounds.Height);
                var segmentStart = lineAfterVertexDrag.Parts[0].Vertices[0];
                var segmentEnd = lineAfterVertexDrag.Parts[0].Vertices[1];
                var segmentMid = new ScenePoint(
                    (segmentStart.X + segmentEnd.X) / 2d, (segmentStart.Y + segmentEnd.Y) / 2d);
                var segmentMidScreen = currentTransform.WorldToScreen(segmentMid);
                var segmentMidPoint = viewport.TranslatePoint(
                    new Point(segmentMidScreen.X, segmentMidScreen.Y), window)!.Value;
                window.MouseMove(segmentMidPoint);
                window.MouseDown(segmentMidPoint, MouseButton.Left);
                window.MouseUp(segmentMidPoint, MouseButton.Left);
                window.MouseDown(segmentMidPoint, MouseButton.Left);
                window.MouseUp(segmentMidPoint, MouseButton.Left);
                await PumpUntilAsync(
                    () => viewModel.WorkspaceStatusText.Contains("已添加线顶点"), "双击边线后未添加顶点");
                var lineAfterInsert = Assert.Single(dragBinding.CaptureFrame().Snapshot!.Layers
                    .SelectMany(layer => layer.Items).OfType<SceneLineItem>());
                Assert.Equal(4, lineAfterInsert.Parts[0].Vertices.Count);

                // Double-click an existing vertex handle (the first vertex, away from the
                // just-inserted point so the headless pointer starts a fresh click count).
                var insertedVertex = lineAfterInsert.Parts[0].Vertices[0];
                var insertedScreen = currentTransform.WorldToScreen(insertedVertex);
                var insertedPoint = viewport.TranslatePoint(
                    new Point(insertedScreen.X, insertedScreen.Y), window)!.Value;
                window.MouseMove(insertedPoint);
                window.MouseDown(insertedPoint, MouseButton.Left);
                window.MouseUp(insertedPoint, MouseButton.Left);
                window.MouseDown(insertedPoint, MouseButton.Left);
                window.MouseUp(insertedPoint, MouseButton.Left);
                await PumpUntilAsync(
                    () => viewModel.WorkspaceStatusText.Contains("已删除线顶点"), "双击顶点后未删除顶点");
                var lineAfterVertexDelete = Assert.Single(dragBinding.CaptureFrame().Snapshot!.Layers
                    .SelectMany(layer => layer.Items).OfType<SceneLineItem>());
                Assert.Equal(3, lineAfterVertexDelete.Parts[0].Vertices.Count);

                // Single-click a vertex handle to select it, then press Delete to remove it.
                var keyboardDeleteVertex = lineAfterVertexDelete.Parts[0].Vertices[0];
                var keyboardDeleteScreen = currentTransform.WorldToScreen(keyboardDeleteVertex);
                var keyboardDeletePoint = viewport.TranslatePoint(
                    new Point(keyboardDeleteScreen.X, keyboardDeleteScreen.Y), window)!.Value;
                window.MouseMove(keyboardDeletePoint);
                window.MouseDown(keyboardDeletePoint, MouseButton.Left);
                window.MouseUp(keyboardDeletePoint, MouseButton.Left);
                Pump();
                Assert.Equal(0, viewport.SelectedGeometryVertexIndex);
                window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
                await PumpUntilAsync(
                    () => dragBinding.CaptureFrame().Snapshot!.Layers
                        .SelectMany(layer => layer.Items).OfType<SceneLineItem>()
                        .Single().Parts[0].Vertices.Count == 2,
                    "键盘 Delete 未删除选中顶点");
                var lineAfterKeyboardDelete = Assert.Single(dragBinding.CaptureFrame().Snapshot!.Layers
                    .SelectMany(layer => layer.Items).OfType<SceneLineItem>());
                Assert.Equal(2, lineAfterKeyboardDelete.Parts[0].Vertices.Count);
                Assert.Contains("已删除线顶点", viewModel.WorkspaceStatusText);
                Assert.Equal(-1, viewport.SelectedGeometryVertexIndex);

                // Create a polygon through real toolbar + canvas clicks + Enter.
                ClickControl(window, window.CreatePolygonToolButton);
                Pump();
                Assert.Equal(MapEditTool.CreatePolygon, viewport.EditTool);
                ClickViewportPoint(window, viewport, 0.25, 0.65);
                ClickViewportPoint(window, viewport, 0.40, 0.65);
                ClickViewportPoint(window, viewport, 0.33, 0.82);
                window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                await PumpUntilAsync(
                    () => viewModel.SelectedObjectName == "Island 1" && viewport.EditTool == MapEditTool.Select,
                    "面提交后未选中新建对象");
                Assert.Contains("已创建面", viewModel.WorkspaceStatusText);
                Assert.Equal(MapEditTool.Select, viewport.EditTool);
                Assert.Equal("面（landmass）", window.InspectorTypeText.Text);
                Assert.Equal("共 2 个对象：点 0 · 线 1 · 面 1", window.MapObjectSummaryText.Text);
                var polygonId = viewModel.SelectedObjectId!.Value;

                // Drag a selected polygon vertex: the closed preview ring follows the pointer
                // while the authoritative snapshot stays unchanged until release.
                var polygonTransform = new ViewportTransform(
                    dragBinding.Camera, viewport.Bounds.Width, viewport.Bounds.Height);
                var polygonBeforeVertexDrag = Assert.Single(dragBinding.CaptureFrame().Snapshot!.Layers
                    .SelectMany(layer => layer.Items).OfType<ScenePolygonItem>());
                Assert.Equal(3, polygonBeforeVertexDrag.Polygons[0].Rings[0].Vertices.Count);
                var polygonVertexBeforeDrag = polygonBeforeVertexDrag.Polygons[0].Rings[0].Vertices[0];
                var polygonVertexScreen = polygonTransform.WorldToScreen(polygonVertexBeforeDrag);
                var polygonVertexStart = viewport.TranslatePoint(
                    new Point(polygonVertexScreen.X, polygonVertexScreen.Y), window)!.Value;
                var polygonVertexEnd = new Point(polygonVertexStart.X + 16d, polygonVertexStart.Y - 10d);
                window.MouseMove(polygonVertexStart);
                window.MouseDown(polygonVertexStart, MouseButton.Left);
                window.MouseMove(polygonVertexEnd);
                Assert.Equal(0, viewport.SelectedGeometryVertexIndex);
                Assert.Equal(3, viewport.GeometryPreviewVertices.Count);
                Assert.True(viewport.GeometryPreviewVertices[0].Y < polygonVertexBeforeDrag.Y);
                Assert.Equal(
                    polygonVertexBeforeDrag,
                    Assert.Single(dragBinding.CaptureFrame().Snapshot!.Layers
                        .SelectMany(layer => layer.Items).OfType<ScenePolygonItem>())
                        .Polygons[0].Rings[0].Vertices[0]);
                window.MouseUp(polygonVertexEnd, MouseButton.Left);
                await PumpUntilAsync(
                    () => viewModel.WorkspaceStatusText.Contains("已移动面顶点"), "拖动面顶点后未完成顶点编辑");
                var polygonAfterVertexDrag = Assert.Single(dragBinding.CaptureFrame().Snapshot!.Layers
                    .SelectMany(layer => layer.Items).OfType<ScenePolygonItem>());
                Assert.True(polygonAfterVertexDrag.Polygons[0].Rings[0].Vertices[0].Y < polygonVertexBeforeDrag.Y);
                Assert.Equal(polygonId, viewModel.SelectedObjectId);

                // A polygon already at its minimum of three vertices must keep all vertices
                // when Delete is pressed on a selected vertex.
                var polygonDeleteVertex = polygonAfterVertexDrag.Polygons[0].Rings[0].Vertices[1];
                var polygonDeleteScreen = polygonTransform.WorldToScreen(polygonDeleteVertex);
                var polygonDeletePoint = viewport.TranslatePoint(
                    new Point(polygonDeleteScreen.X, polygonDeleteScreen.Y), window)!.Value;
                window.MouseMove(polygonDeletePoint);
                window.MouseDown(polygonDeletePoint, MouseButton.Left);
                window.MouseUp(polygonDeletePoint, MouseButton.Left);
                Pump();
                Assert.Equal(1, viewport.SelectedGeometryVertexIndex);
                window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
                await PumpUntilAsync(
                    () => viewModel.WorkspaceStatusText.Contains("面至少保留 3 个顶点"),
                    "面顶点删除下限未生效");
                Assert.Equal(
                    3,
                    Assert.Single(dragBinding.CaptureFrame().Snapshot!.Layers
                        .SelectMany(layer => layer.Items).OfType<ScenePolygonItem>())
                        .Polygons[0].Rings[0].Vertices.Count);
                Assert.Equal(-1, viewport.SelectedGeometryVertexIndex);

                // Click the line row in the content list: Inspector and authoritative selection follow.
                ClickMapObjectRow(window, objectList!, lineId);
                Pump();
                Assert.Equal(lineId, viewModel.SelectedObjectId);
                Assert.Equal("River 1", viewModel.SelectedObjectName);
                Assert.Equal("线（river）", window.InspectorTypeText.Text);
                Assert.Contains(viewModel.MapObjects, item => item.ObjectIdentityId == lineId);

                // Rename through the real Inspector TextBox + Save button.
                window.InspectorNameTextBox.Text = "Nile";
                Pump();
                ClickControl(window, window.SaveObjectNameButton);
                await PumpUntilAsync(() => viewModel.SelectedObjectName == "Nile", "名称保存未刷新");
                Assert.Contains("已重命名", viewModel.WorkspaceStatusText);
                Assert.Equal("Nile", window.InspectorNameText.Text);
                Assert.Equal("Nile", viewModel.MapObjects.Single(item => item.ObjectIdentityId == lineId).Name);

                // Edit the type-specific attribute through the real Inspector ComboBox + button.
                Assert.Equal("河流类型", viewModel.SelectedAttributeLabel);
                Assert.Equal(new[] { "perennial", "seasonal", "intermittent", "other" }, viewModel.EditableAttributeOptions);
                Assert.Equal("perennial", window.InspectorAttributeComboBox.SelectedItem);
                window.InspectorAttributeComboBox.SelectedItem = "seasonal";
                Pump();
                ClickControl(window, window.SaveAttributeButton);
                await PumpUntilAsync(() => viewModel.SelectedAttributeValue == "seasonal", "属性保存未刷新");
                Assert.Contains("已更新河流类型", viewModel.WorkspaceStatusText);
                Assert.Equal("seasonal", window.InspectorAttributeComboBox.SelectedItem);
                var persistedLine = new MapEditingUseCase(
                    new SqliteCoreDomainDatabase(session!.Database),
                    session.AssetStore).ReadObjectInfo(
                        Assert.IsType<Guid>(session.ProjectId),
                        viewModel.SelectedWorkspace!.Context.MapId,
                        lineId);
                Assert.Equal("Nile", persistedLine?.CanonicalName);
                Assert.Equal("seasonal", persistedLine?.EditableAttributeValue);

                // Filter the content list through the real Inspector TextBox. Filtering must not
                // drop the authoritative selected object, even while that row is hidden.
                window.MapObjectFilterTextBox.Text = "island";
                Pump();
                Assert.Equal("island", viewModel.MapObjectFilterText);
                Assert.Equal("显示 1 / 共 2 个对象", window.MapObjectSummaryText.Text);
                Assert.Equal(polygonId, Assert.Single(viewModel.MapObjects).ObjectIdentityId);
                Assert.True(viewModel.HasMapObjects);
                Assert.True(viewModel.HasFilteredMapObjects);
                Assert.False(viewModel.HasMapObjectFilterNoMatches);
                Assert.Equal(lineId, viewModel.SelectedObjectId);
                Assert.Equal("Nile", viewModel.SelectedObjectName);
                Assert.Null(viewModel.SelectedMapObjectListItem);
                Assert.Equal("Nile", window.InspectorNameText.Text);

                window.MapObjectFilterTextBox.Text = "river";
                Pump();
                Assert.Equal(lineId, Assert.Single(viewModel.MapObjects).ObjectIdentityId);
                Assert.Equal("显示 1 / 共 2 个对象", viewModel.MapObjectSummaryText);
                Assert.Equal(lineId, viewModel.SelectedMapObjectListItem?.ObjectIdentityId);

                window.MapObjectFilterTextBox.Text = "no-such-object";
                Pump();
                Assert.Empty(viewModel.MapObjects);
                Assert.True(viewModel.HasMapObjects);
                Assert.False(viewModel.HasFilteredMapObjects);
                Assert.True(viewModel.HasMapObjectFilterNoMatches);
                Assert.True(window.MapObjectFilterNoMatchesText.IsVisible);
                Assert.Equal("显示 0 / 共 2 个对象", viewModel.MapObjectSummaryText);
                Assert.Equal(lineId, viewModel.SelectedObjectId);

                window.MapObjectFilterTextBox.Text = string.Empty;
                Pump();
                Assert.Equal(2, viewModel.MapObjects.Count);
                Assert.Equal("共 2 个对象：点 0 · 线 1 · 面 1", window.MapObjectSummaryText.Text);
                Assert.False(viewModel.HasMapObjectFilterNoMatches);
                Assert.False(window.MapObjectFilterNoMatchesText.IsVisible);
                Assert.Equal(lineId, viewModel.SelectedMapObjectListItem?.ObjectIdentityId);

                // Type filter ComboBox narrows rows by point/line/polygon and composes with text filter.
                Assert.Equal(0, window.MapObjectTypeFilterComboBox.SelectedIndex);
                window.MapObjectTypeFilterComboBox.SelectedIndex = 3;
                Pump();
                Assert.Equal(3, viewModel.MapObjectTypeFilterIndex);
                Assert.Equal("显示 1 / 共 2 个对象", window.MapObjectSummaryText.Text);
                Assert.Equal(polygonId, Assert.Single(viewModel.MapObjects).ObjectIdentityId);
                Assert.Null(viewModel.SelectedMapObjectListItem);
                Assert.Equal(lineId, viewModel.SelectedObjectId);
                window.MapObjectFilterTextBox.Text = "Nile";
                Pump();
                Assert.Empty(viewModel.MapObjects);
                Assert.True(viewModel.HasMapObjectFilterNoMatches);
                Assert.Equal("显示 0 / 共 2 个对象", window.MapObjectSummaryText.Text);
                window.MapObjectTypeFilterComboBox.SelectedIndex = 2;
                Pump();
                Assert.Equal(lineId, Assert.Single(viewModel.MapObjects).ObjectIdentityId);
                Assert.Equal("显示 1 / 共 2 个对象", window.MapObjectSummaryText.Text);
                Assert.False(viewModel.HasMapObjectFilterNoMatches);
                window.MapObjectTypeFilterComboBox.SelectedIndex = 1;
                window.MapObjectFilterTextBox.Text = string.Empty;
                Pump();
                Assert.Empty(viewModel.MapObjects);
                Assert.True(viewModel.HasMapObjectFilterNoMatches);
                Assert.Equal("显示 0 / 共 2 个对象", window.MapObjectSummaryText.Text);
                window.MapObjectTypeFilterComboBox.SelectedIndex = 0;
                Pump();
                Assert.Equal(2, viewModel.MapObjects.Count);
                Assert.Equal("共 2 个对象：点 0 · 线 1 · 面 1", window.MapObjectSummaryText.Text);
                Assert.Equal(lineId, viewModel.SelectedMapObjectListItem?.ObjectIdentityId);
                Assert.False(viewModel.HasMapObjectFilterNoMatches);

                // Delete through the Inspector button, then Undo through the toolbar button.
                ClickControl(window, window.InspectorDeleteButton);
                await PumpUntilAsync(() => viewModel.MapObjects.Count == 1, "Inspector 删除未生效");
                Assert.Null(viewModel.SelectedObjectId);
                Assert.Equal("Island 1", Assert.Single(viewModel.MapObjects).Name);
                var workspace = Assert.Single(viewModel.Workspaces);
                var binding = Assert.IsType<MapViewportBinding>(viewModel.GetViewportBinding(workspace));
                Assert.Empty(binding.CaptureFrame().Snapshot!.Layers
                    .SelectMany(layer => layer.Items).OfType<SceneLineItem>());

                ClickControl(window, window.UndoButton);
                await PumpUntilAsync(() => viewModel.MapObjects.Count == 2, "撤销删除未恢复对象");
                Assert.Contains(viewModel.MapObjects, item => item.ObjectIdentityId == lineId && item.Name == "Nile");
                Assert.Contains(viewModel.MapObjects, item => item.ObjectIdentityId == polygonId && item.Name == "Island 1");
                Assert.Single(binding.CaptureFrame().Snapshot!.Layers
                    .SelectMany(layer => layer.Items).OfType<SceneLineItem>());

                // Export the current viewport to PNG through the same ViewModel path the
                // toolbar "导出 PNG" button uses after the save picker returns a local path.
                var exportPath = Path.Combine(root, "current-viewport.png");
                var exportResult = viewModel.ExportSelectedViewportPng(exportPath);
                Assert.True(File.Exists(exportPath));
                var pngBytes = File.ReadAllBytes(exportPath);
                Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, pngBytes[..8]);
                using (var decoded = SKBitmap.Decode(exportPath))
                {
                    Assert.NotNull(decoded);
                    Assert.Equal(exportResult.PixelWidth, decoded.Width);
                    Assert.Equal(exportResult.PixelHeight, decoded.Height);
                    var background = decoded.GetPixel(0, 0);
                    var foundFeaturePixel = false;
                    for (var y = 0; y < decoded.Height && !foundFeaturePixel; y += 8)
                    {
                        for (var x = 0; x < decoded.Width; x += 8)
                        {
                            if (decoded.GetPixel(x, y) != background)
                            {
                                foundFeaturePixel = true;
                                break;
                            }
                        }
                    }

                    Assert.True(foundFeaturePixel, "导出的 PNG 只包含背景色，没有地图内容。");
                }

                Assert.Contains("已导出当前视口 PNG", viewModel.WorkspaceStatusText);

                await viewModel.CloseProjectLifetimeAsync().ConfigureAwait(true);
                viewModel = null;
                session = null;
            }
            finally
            {
                if (window is not null)
                {
                    try { window.Close(); } catch { /* preserve the primary failure */ }
                }

                if (session is not null && session.State != ProjectSessionState.Closed)
                {
                    try { await session.CloseAsync(); } catch { /* preserve the primary failure */ }
                }

                if (Directory.Exists(root))
                {
                    Directory.Delete(root, recursive: true);
                }
            }

            return true;
        }, CancellationToken.None);

    [Fact]
    public Task ProjectWindow_PointCoordinateInspector_AppliesValidatesAndRejectsInvalidInput() =>
        _session.Value.Dispatch(async () =>
        {
            var root = Path.Combine(Path.GetTempPath(), $"wv-coordinate-window-{Guid.NewGuid():N}");
            Directory.CreateDirectory(root);
            ProjectSession? session = null;
            ProjectWorkspaceViewModel? viewModel = null;
            ProjectWindow? window = null;

            try
            {
                (session, _) = await CreateAndOpenProjectAsync(root);
                var projectId = Assert.IsType<Guid>(session.ProjectId);
                var core = new SqliteCoreDomainDatabase(session.Database);
                var mapId = MapService.CreateMap(core, projectId, "Coordinate flow map", nowUtcMs: 100).Map.MapId;
                var mapQuery = new CoreDomainMapQueryService(session.Database);
                var contextResolver = new CoreDomainWorkspaceContextResolver(session.Database);
                var mapCreation = new CoreDomainMapCreationService(session.Database);
                var createMap = new CreateMapUseCase(session, mapCreation);
                viewModel = new ProjectWorkspaceViewModel(
                    session,
                    mapQuery,
                    contextResolver,
                    createMap,
                    uiDispatcher: InlineUiDispatcher.Instance,
                    contentPreparationFactory: DesktopContentScenePreparationFactory.Create(session));

                window = new ProjectWindow
                {
                    DataContext = viewModel,
                    Width = 1440,
                    Height = 900,
                };
                window.Show();
                Pump();

                var summary = await mapQuery.GetMapAsync(projectId, mapId);
                Assert.NotNull(summary);
                await viewModel.OpenMapAsync(summary!);
                await PumpUntilAsync(
                    () => viewModel.SelectedWorkspace is not null && window.ViewportHost.Content is MapViewportControl,
                    "地图打开后视口控件未挂载");
                ClickControl(window, window.InitializeEditingButton);
                await PumpUntilAsync(() => viewModel.IsEditingReady, "初始化编辑未完成");

                var viewport = Assert.IsType<MapViewportControl>(window.ViewportHost.Content);
                ClickControl(window, window.CreatePointToolButton);
                Pump();
                ClickViewportPoint(window, viewport, 0.5, 0.5);
                await PumpUntilAsync(
                    () => viewModel.SelectedObjectName == "Point 1" && window.InspectorPointXTextBox.Text.Length > 0,
                    "创建点后未选中且未填充坐标输入框");

                Assert.True(viewModel.IsSelectedPoint);
                Assert.True(viewModel.CanSavePointCoordinates);
                Assert.True(window.InspectorPointXTextBox.IsEffectivelyEnabled);
                Assert.True(window.InspectorPointYTextBox.IsEffectivelyEnabled);
                Assert.True(window.SavePointCoordinatesButton.IsEffectivelyEnabled);

                var focusWorkspace = Assert.Single(viewModel.Workspaces);
                var focusBinding = Assert.IsType<MapViewportBinding>(viewModel.GetViewportBinding(focusWorkspace));
                var createdPoint = Assert.Single(focusBinding.CaptureFrame().Snapshot!.Layers
                    .SelectMany(layer => layer.Items).OfType<ScenePointItem>()).Position;
                var pointFocusZoomBefore = focusBinding.Camera.Zoom;
                Assert.True(window.FocusSelectionButton.IsEffectivelyEnabled);
                ClickControl(window, window.FocusSelectionButton);
                Pump();
                Assert.Equal(createdPoint.X, focusBinding.Camera.CenterX, 6);
                Assert.Equal(createdPoint.Y, focusBinding.Camera.CenterY, 6);
                Assert.Equal(pointFocusZoomBefore, focusBinding.Camera.Zoom, 8);
                Assert.Contains("点保持当前缩放", viewModel.WorkspaceStatusText);

                window.InspectorPointXTextBox.Text = "15.5";
                window.InspectorPointYTextBox.Text = "-25.5";
                Pump();
                ClickControl(window, window.SavePointCoordinatesButton);
                await PumpUntilAsync(
                    () => viewModel.WorkspaceStatusText.Contains("已移动点"),
                    "应用坐标后未保存");
                var workspace = Assert.Single(viewModel.Workspaces);
                var binding = Assert.IsType<MapViewportBinding>(viewModel.GetViewportBinding(workspace));
                var moved = Assert.Single(binding.CaptureFrame().Snapshot!.Layers
                    .SelectMany(layer => layer.Items).OfType<ScenePointItem>());
                Assert.Equal(new ScenePoint(15.5d, -25.5d), moved.Position);
                Assert.Equal("15.5", window.InspectorPointXTextBox.Text);
                Assert.Equal("-25.5", window.InspectorPointYTextBox.Text);

                window.InspectorPointXTextBox.Text = "not-a-number";
                Pump();
                ClickControl(window, window.SavePointCoordinatesButton);
                Pump();
                Assert.Contains("坐标格式无效", viewModel.WorkspaceStatusText);
                Assert.Equal("not-a-number", window.InspectorPointXTextBox.Text);
                var unchanged = Assert.Single(binding.CaptureFrame().Snapshot!.Layers
                    .SelectMany(layer => layer.Items).OfType<ScenePointItem>());
                Assert.Equal(new ScenePoint(15.5d, -25.5d), unchanged.Position);

                window.InspectorPointXTextBox.Text = "5000";
                window.InspectorPointYTextBox.Text = "0";
                Pump();
                ClickControl(window, window.SavePointCoordinatesButton);
                await PumpUntilAsync(
                    () => viewModel.WorkspaceStatusText.Contains("移动点失败"),
                    "超出地图范围的坐标未给出失败提示");
                Assert.Equal("15.5", window.InspectorPointXTextBox.Text);
                Assert.Equal("-25.5", window.InspectorPointYTextBox.Text);

                await viewModel.CloseProjectLifetimeAsync().ConfigureAwait(true);
                viewModel = null;
                session = null;
            }
            finally
            {
                if (window is not null)
                {
                    try { window.Close(); } catch { /* preserve the primary failure */ }
                }

                if (session is not null && session.State != ProjectSessionState.Closed)
                {
                    try { await session.CloseAsync(); } catch { /* preserve the primary failure */ }
                }

                if (Directory.Exists(root))
                {
                    Directory.Delete(root, recursive: true);
                }
            }

            return true;
        }, CancellationToken.None);

    private static void Pump()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick(1);
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task PumpUntilAsync(Func<bool> condition, string failureMessage)
    {
        for (var i = 0; i < 500; i++)
        {
            Pump();
            if (condition())
            {
                return;
            }

            await Task.Delay(5);
        }

        Pump();
        Assert.True(condition(), failureMessage);
    }

    private static void ClickControl(Window window, Control control)
    {
        Pump();
        Assert.True(control.IsEffectivelyVisible, $"{control.Name} 不可见");
        Assert.True(control.IsEffectivelyEnabled, $"{control.Name} 不可用");
        if (control is Button button)
        {
            // The headless test host intentionally has no Fluent theme/control templates,
            // so a themed Button cannot be hit-tested through its template. Raising the
            // Button.Click routed event still runs the production XAML Click handler.
            button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Pump();
            return;
        }

        var center = new Point(control.Bounds.Width / 2, control.Bounds.Height / 2);
        var point = control.TranslatePoint(center, window);
        Assert.True(point.HasValue, $"{control.Name} 未完成布局");
        window.MouseMove(point.Value);
        window.MouseDown(point.Value, MouseButton.Left);
        window.MouseUp(point.Value, MouseButton.Left);
        Pump();
    }

    private static void ClickViewportPoint(Window window, Control viewport, double fractionX, double fractionY)
    {
        Pump();
        var local = new Point(viewport.Bounds.Width * fractionX, viewport.Bounds.Height * fractionY);
        var point = viewport.TranslatePoint(local, window);
        Assert.True(point.HasValue, "视口未完成布局");
        window.MouseDown(point.Value, MouseButton.Left);
        window.MouseUp(point.Value, MouseButton.Left);
        Pump();
    }

    private static void ClickMapObjectRow(Window window, ListBox objectList, Guid objectIdentityId)
    {
        Pump();
        var item = objectList.GetVisualDescendants()
            .OfType<ListBoxItem>()
            .FirstOrDefault(container => container.DataContext is MapObjectListItem row
                && row.ObjectIdentityId == objectIdentityId);
        if (item is null)
        {
            // The theme-less headless host gives a ListBox no control template, so no
            // ListBoxItem visuals are realized. Assigning SelectedItem drives the same
            // two-way binding + VM selection path a row click performs in the real app.
            var row = objectList.Items.OfType<MapObjectListItem>()
                .Single(entry => entry.ObjectIdentityId == objectIdentityId);
            objectList.SelectedItem = row;
            Pump();
            return;
        }

        var center = new Point(item.Bounds.Width / 2, item.Bounds.Height / 2);
        var point = item.TranslatePoint(center, window);
        Assert.True(point.HasValue, "对象列表行未完成布局");
        window.MouseDown(point.Value, MouseButton.Left);
        window.MouseUp(point.Value, MouseButton.Left);
        Pump();
    }

    private static async Task<(ProjectSession Session, string PackageRoot)> CreateAndOpenProjectAsync(string root)
    {
        var fileSystem = new FileSystem();
        var databaseFactory = new SqlitePackageDatabaseFactory();
        var bootstrapper = new ApplicationBootstrapper();
        var createProject = new CreateProjectUseCase(
            fileSystem,
            databaseFactory,
            bootstrapper,
            new CoreDomainProjectCreationService(databaseFactory));
        var created = await createProject.ExecuteAsync(root, "Window flow", "Window flow");
        Assert.Equal(CreateProjectOutcome.Succeeded, created.Outcome);
        var opened = await OpenProjectAsync(root, created.PackageRootPath!);
        return (opened.Session, created.PackageRootPath!);
    }

    private static async Task<(ProjectSession Session, string PackageRoot)> OpenProjectAsync(string root, string packageRoot)
    {
        var openProject = new OpenProjectUseCase(
            new FileSystem(),
            new SqlitePackageDatabaseFactory(),
            new ApplicationBootstrapper(),
            new FileAssetStoreFactory(),
            new ProjectSessionRegistry(),
            new CoreDomainProjectIdentityReader());
        var opened = await openProject.ExecuteAsync(packageRoot);
        Assert.Equal(OpenProjectOutcome.Succeeded, opened.Outcome);
        var session = Assert.IsType<ProjectSession>(opened.Session);
        Assert.True(session.IsReady);
        return (session, packageRoot);
    }
}