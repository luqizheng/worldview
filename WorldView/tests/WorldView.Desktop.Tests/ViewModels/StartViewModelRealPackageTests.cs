using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Application.Bootstrap;
using WorldView.Application.Packaging;
using WorldView.Application.Sessions;
using WorldView.Application.UseCases;
using WorldView.Desktop.ViewModels;
using WorldView.Infrastructure.Assets;
using WorldView.Infrastructure.IO;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;
using Xunit;

namespace WorldView.Desktop.Tests.ViewModels;

/// <summary>
/// Product start-surface opening flow against a real on-disk .wvproject package:
/// StartViewModel -> CreateProjectUseCase / OpenProjectUseCase -> ProjectOpened,
/// including duplicate-open reuse of the already-open session.
/// </summary>
public sealed class StartViewModelRealPackageTests
{
    [Fact]
    public async Task StartViewModel_OpensRealDiskPackage_RaisesProjectOpened_AndReusesDuplicateSession()
    {
        var root = Path.Combine(Path.GetTempPath(), $"wv-start-package-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        ProjectSession? session = null;
        try
        {
            var fileSystem = new FileSystem();
            var databaseFactory = new SqlitePackageDatabaseFactory();
            var bootstrapper = new ApplicationBootstrapper();
            var createProject = new CreateProjectUseCase(
                fileSystem,
                databaseFactory,
                bootstrapper,
                new CoreDomainProjectCreationService(databaseFactory));
            var created = await createProject.ExecuteAsync(root, "Startup smoke", "Startup smoke");
            Assert.Equal(CreateProjectOutcome.Succeeded, created.Outcome);
            var packageRoot = created.PackageRootPath!;

            var openProject = new OpenProjectUseCase(
                new FileSystem(),
                new SqlitePackageDatabaseFactory(),
                new ApplicationBootstrapper(),
                new FileAssetStoreFactory(),
                new ProjectSessionRegistry(),
                new CoreDomainProjectIdentityReader());
            var recentStore = new RecordingRecentProjectsStore();
            var viewModel = new StartViewModel(createProject, openProject, recentStore);
            var opened = new List<ProjectSession>();
            viewModel.ProjectOpened += opened.Add;

            await viewModel.OpenProjectPackageAsync(packageRoot);

            Assert.Equal(OpenLoadingState.Idle, viewModel.OpenLoadingState);
            Assert.False(viewModel.IsInFlightOperation);
            var first = Assert.Single(opened);
            session = first;
            Assert.True(first.IsReady);
            Assert.Equal("Startup smoke", first.ProjectDisplayName);
            Assert.StartsWith("已打开：", viewModel.StatusText);
            Assert.Equal(first.CanonicalPackagePath, Assert.Single(recentStore.RecordedPaths));

            // Opening the same package again reports the existing session instead of
            // creating a second ProjectSession.
            await viewModel.OpenProjectPackageAsync(packageRoot);
            Assert.Equal(2, opened.Count);
            Assert.Same(first, opened[1]);
            Assert.Equal(OpenLoadingState.Idle, viewModel.OpenLoadingState);
        }
        finally
        {
            if (session is not null && session.State != ProjectSessionState.Closed)
            {
                await session.CloseAsync();
            }

            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private sealed class RecordingRecentProjectsStore : IRecentProjectsStore
    {
        public List<string> RecordedPaths { get; } = new();

        public Task<IReadOnlyList<RecentProjectEntry>> LoadAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<RecentProjectEntry>>(Array.Empty<RecentProjectEntry>());

        public Task RecordOpenedAsync(
            string packagePath,
            DateTimeOffset openedAtUtc,
            CancellationToken cancellationToken = default)
        {
            RecordedPaths.Add(packagePath);
            return Task.CompletedTask;
        }
    }
}
