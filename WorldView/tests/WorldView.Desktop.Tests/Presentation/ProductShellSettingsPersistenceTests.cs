using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using WorldView.Application.Abstractions;
using WorldView.Application.Bootstrap;
using WorldView.Application.Packaging;
using WorldView.Application.Sessions;
using WorldView.Application.UseCases;
using WorldView.Desktop.Rendering;
using WorldView.Desktop.Settings;
using WorldView.Desktop.Ui;
using WorldView.Desktop.ViewModels;
using WorldView.Desktop.Views;
using WorldView.Domain.Maps;
using WorldView.Infrastructure.Assets;
using WorldView.Infrastructure.IO;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;
using Xunit;

namespace WorldView.Desktop.Tests.Presentation;

/// <summary>
/// Product-shell level smoke for the PRA-05 low-zoom performance preference:
/// real disk .wvproject package, real ProjectWindow settings controls, persisted settings
/// file, project close/reopen from disk and a fresh AppSettingsService instance.
/// </summary>
public sealed class ProductShellSettingsPersistenceTests
{
    private static readonly Lazy<HeadlessUnitTestSession> _session = new(
        () => HeadlessUnitTestSession.GetOrStartForAssembly(typeof(ProductShellSettingsPersistenceTests).Assembly),
        LazyThreadSafetyMode.ExecutionAndPublication);

    [Fact]
    public Task ProductWindow_SettingsToggleOnDiskPackage_AppliesPersistedBudgetOnReopen() =>
        _session.Value.Dispatch(async () =>
        {
            var root = Path.Combine(Path.GetTempPath(), $"wv-product-settings-{Guid.NewGuid():N}");
            var projectRoot = Path.Combine(root, "package");
            var settingsRoot = Path.Combine(root, "settings");
            Directory.CreateDirectory(projectRoot);
            ProjectSession? session = null;
            ProjectWorkspaceViewModel? viewModel = null;
            ProjectWindow? window = null;

            try
            {
                (session, var packageRoot) = await CreateAndOpenProjectAsync(projectRoot);
                var projectId = Assert.IsType<Guid>(session.ProjectId);
                var mapId = MapService.CreateMap(
                    new SqliteCoreDomainDatabase(session.Database), projectId, "Settings smoke map", nowUtcMs: 100)
                    .Map.MapId;
                var mapQuery = new CoreDomainMapQueryService(session.Database);
                var summary = await mapQuery.GetMapAsync(projectId, mapId);
                Assert.NotNull(summary);

                var appSettings = new AppSettingsService(new JsonAppSettingsStore(settingsRoot));
                viewModel = CreateWorkspaceViewModel(session, appSettings);
                window = new ProjectWindow
                {
                    DataContext = viewModel,
                    Width = 1440,
                    Height = 900,
                };
                window.Show();
                Pump();
                await viewModel.OpenMapAsync(summary!);
                await PumpUntilAsync(() => viewModel.SelectedWorkspace is not null, "地图打开后未创建工作区");
                Assert.NotNull(GetBinding(viewModel).PreparedSession);
                Assert.Null(viewModel.CreateEffectivePreparedConfig()!.OverviewVisibleSetPolicy);

                viewModel.SelectedProjectTabIndex = (int)ProjectWorkspaceTab.Settings;
                Pump();
                var toggle = window.FindControl<CheckBox>("LowZoomPerformanceModeCheckBox");
                var budget = window.FindControl<ComboBox>("LowZoomBudgetComboBox");
                var status = window.FindControl<TextBlock>("SettingsStatusText");
                Assert.NotNull(toggle);
                Assert.NotNull(budget);
                Assert.NotNull(status);
                Assert.True(toggle!.IsEffectivelyVisible);
                Assert.False(toggle.IsChecked == true);
                Assert.False(budget!.IsEffectivelyEnabled);

                toggle.IsChecked = true;
                Pump();
                budget.SelectedItem = viewModel.LowZoomBudgetOptions.Single(option => option.MaxDrawItems == 20_000);
                Pump();
                Assert.True(viewModel.IsLowZoomPerformanceModeEnabled);
                Assert.Equal(20_000, viewModel.SelectedLowZoomBudget.MaxDrawItems);
                Assert.Contains("重新打开地图后生效", status!.Text);
                var persistedFile = Path.Combine(settingsRoot, "preferences", "app-settings.json");
                Assert.True(File.Exists(persistedFile));

                // Close the workspace window/session, then reopen the same on-disk package with
                // a fresh settings service — the persisted preference must reach the new binding.
                await viewModel.CloseProjectLifetimeAsync().ConfigureAwait(true);
                if (session.State != ProjectSessionState.Closed)
                {
                    await session.CloseAsync().ConfigureAwait(true);
                }
                window.Close();
                window = null;
                viewModel = null;
                session = null;

                (session, _) = await OpenProjectAsync(projectRoot, packageRoot);
                var reopenedProjectId = Assert.IsType<Guid>(session.ProjectId);
                var reopenedQuery = new CoreDomainMapQueryService(session.Database);
                var reopenedSummary = await reopenedQuery.GetMapAsync(reopenedProjectId, mapId);
                Assert.NotNull(reopenedSummary);
                var reopenedSettings = new AppSettingsService(new JsonAppSettingsStore(settingsRoot));
                viewModel = CreateWorkspaceViewModel(session, reopenedSettings);
                window = new ProjectWindow
                {
                    DataContext = viewModel,
                    Width = 1440,
                    Height = 900,
                };
                window.Show();
                Pump();
                await viewModel.OpenMapAsync(reopenedSummary!);
                await PumpUntilAsync(() => viewModel.SelectedWorkspace is not null, "重新打开地图后未创建工作区");
                Assert.True(viewModel.IsLowZoomPerformanceModeEnabled);
                Assert.Equal(20_000, viewModel.SelectedLowZoomBudget.MaxDrawItems);
                var effectivePolicy = viewModel.CreateEffectivePreparedConfig()!.OverviewVisibleSetPolicy;
                Assert.NotNull(effectivePolicy);
                Assert.Equal(20_000, effectivePolicy.MaxDrawItems);
                Assert.Equal("pra05-overview-visible-set-v2", effectivePolicy.PolicyVersion);
                Assert.NotNull(GetBinding(viewModel).PreparedSession);

                viewModel.SelectedProjectTabIndex = (int)ProjectWorkspaceTab.Settings;
                Pump();
                var reopenedToggle = window.FindControl<CheckBox>("LowZoomPerformanceModeCheckBox");
                var reopenedBudget = window.FindControl<ComboBox>("LowZoomBudgetComboBox");
                Assert.NotNull(reopenedToggle);
                Assert.NotNull(reopenedBudget);
                Assert.True(reopenedToggle!.IsChecked == true);
                Assert.True(reopenedBudget!.IsEffectivelyEnabled);
                Assert.Equal(20_000, Assert.IsType<LowZoomBudgetOption>(reopenedBudget.SelectedItem).MaxDrawItems);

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

    private static ProjectWorkspaceViewModel CreateWorkspaceViewModel(
        ProjectSession session,
        AppSettingsService appSettings) =>
        new(
            session,
            new CoreDomainMapQueryService(session.Database),
            new CoreDomainWorkspaceContextResolver(session.Database),
            new CreateMapUseCase(session, new CoreDomainMapCreationService(session.Database)),
            uiDispatcher: InlineUiDispatcher.Instance,
            contentPreparationFactory: DesktopContentScenePreparationFactory.Create(session),
            preparedPresentationConfig: PreparedViewportRuntimeConfig.BenchmarkCandidate,
            appSettings: appSettings);

    private static MapViewportBinding GetBinding(ProjectWorkspaceViewModel viewModel)
    {
        var workspace = Assert.Single(viewModel.Workspaces);
        return Assert.IsType<MapViewportBinding>(viewModel.GetViewportBinding(workspace));
    }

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
        var created = await createProject.ExecuteAsync(root, "Settings smoke", "Settings smoke");
        Assert.Equal(CreateProjectOutcome.Succeeded, created.Outcome);
        var opened = await OpenProjectAsync(root, created.PackageRootPath!);
        return (opened.Session, created.PackageRootPath!);
    }

    private static async Task<(ProjectSession Session, string PackageRoot)> OpenProjectAsync(
        string root,
        string? packageRoot = null)
    {
        var openProject = new OpenProjectUseCase(
            new FileSystem(),
            new SqlitePackageDatabaseFactory(),
            new ApplicationBootstrapper(),
            new FileAssetStoreFactory(),
            new ProjectSessionRegistry(),
            new CoreDomainProjectIdentityReader());
        var opened = await openProject.ExecuteAsync(packageRoot ?? root);
        Assert.Equal(OpenProjectOutcome.Succeeded, opened.Outcome);
        var session = Assert.IsType<ProjectSession>(opened.Session);
        Assert.True(session.IsReady);
        return (session, packageRoot ?? root);
    }
}
