using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Application.Bootstrap;
using WorldView.Application.Packaging;
using WorldView.Application.Sessions;
using WorldView.Application.UseCases;
using WorldView.Domain.Objects;
using WorldView.Infrastructure.Assets;
using WorldView.Infrastructure.IO;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;
using WorldView.TestFixtures.Pra05;
using Xunit;

namespace WorldView.Desktop.Tests.Benchmarks;

public sealed class Pra05AuthoredPackageFixtureTests
{
    [Fact]
    public async Task AuthoredDenseCity_MaterializesFormalProjectPackage_AndProjectsAllObjects()
    {
        var root = Path.Combine(Path.GetTempPath(), $"wv-authored-fixture-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        ProjectSession? session = null;
        string? packageRoot = null;
        try
        {
            var summary = await Pra05AuthoredPackageFixture.MaterializeAsync(root);
            packageRoot = summary.PackageRootPath;
            Assert.EndsWith(".wvproject", packageRoot, StringComparison.OrdinalIgnoreCase);
            Assert.True(Directory.Exists(packageRoot));
            Assert.Equal(1_200, summary.ObjectCount);
            Assert.Equal(1_017, summary.LandmassCount);
            Assert.Equal(123, summary.RiverCount);
            Assert.Equal(60, summary.PointCount);
            Assert.Equal(-600m, summary.Extent.MinX);
            Assert.Equal(-400m, summary.Extent.MinY);
            Assert.Equal(600m, summary.Extent.MaxX);
            Assert.Equal(400m, summary.Extent.MaxY);

            session = await OpenAsync(packageRoot);
            var core = new SqliteCoreDomainDatabase(session.Database);
            var projection = ReadMapSceneProjectionSourceUseCase.Execute(
                core, summary.ProjectId, summary.MapId);
            Assert.Equal(1_200, projection.Members.Count);
            Assert.Equal(1_017, projection.Members.Count(member => member.TypeKey == "landmass"));
            Assert.Equal(123, projection.Members.Count(member => member.TypeKey == "river"));
            Assert.Equal(60, projection.Members.Count(member => member.TypeKey == "point_of_interest"));
            // V1 registry requires canonical_name on every formal object; therefore every
            // materialized object is a label source (the frozen recipe's 77 labels cannot be
            // produced without bypassing formal definition validation).
            Assert.Equal(1_200, projection.Members.Count(
                member => member.LabelStatus == MapSceneLabelSourceStatus.Available));
            Assert.All(projection.Members, member => Assert.False(string.IsNullOrWhiteSpace(member.CanonicalName)));

            await session.CloseAsync();
            session = null;
            CopyIfRequested(packageRoot);
        }
        finally
        {
            if (session is not null && session.State != ProjectSessionState.Closed)
            {
                await session.CloseAsync();
            }

            if (packageRoot is not null && Directory.Exists(packageRoot))
            {
                Directory.Delete(packageRoot, recursive: true);
            }

            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private static async Task<ProjectSession> OpenAsync(string packageRoot)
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
        return session;
    }

    private static void CopyIfRequested(string packageRoot)
    {
        var fixtureOutput = Environment.GetEnvironmentVariable("WV_PRA05_AUTHORED_FIXTURE_OUT");
        if (string.IsNullOrWhiteSpace(fixtureOutput))
        {
            return;
        }

        var outputPath = Path.GetFullPath(fixtureOutput);
        if (!outputPath.EndsWith(ProjectPackageFormat.PackageSuffix, StringComparison.OrdinalIgnoreCase))
        {
            outputPath += ProjectPackageFormat.PackageSuffix;
        }

        if (Directory.Exists(outputPath) || File.Exists(outputPath))
        {
            throw new IOException($"Authored fixture output already exists: {outputPath}");
        }

        var parent = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }

        CopyDirectory(packageRoot, outputPath);
        Console.WriteLine($"PRA-05 authored dense-city fixture created: {outputPath}");
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
        {
            Directory.CreateDirectory(Path.Combine(destination, Path.GetRelativePath(source, directory)));
        }

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            File.Copy(file, Path.Combine(destination, Path.GetRelativePath(source, file)), overwrite: false);
        }
    }
}
