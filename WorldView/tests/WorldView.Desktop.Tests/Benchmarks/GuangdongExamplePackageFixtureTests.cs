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
using Xunit;

namespace WorldView.Desktop.Tests.Benchmarks;

public sealed class GuangdongExamplePackageFixtureTests
{
    [Fact]
    public async Task GuangdongDemo_MaterializesFormalPackage_WithProvinceIslandsAndCities()
    {
        var root = Path.Combine(Path.GetTempPath(), $"wv-guangdong-example-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        ProjectSession? session = null;
        string? packageRoot = null;
        try
        {
            var summary = await GuangdongExamplePackageFixture.MaterializeAsync(root);
            packageRoot = summary.PackageRootPath;
            Assert.EndsWith(".wvproject", packageRoot, StringComparison.OrdinalIgnoreCase);
            Assert.True(Directory.Exists(packageRoot));
            Assert.Equal("广东省示意地图", summary.DisplayName);
            Assert.Equal(44, summary.ObjectCount);
            Assert.Equal(23, summary.LandmassCount);
            Assert.Equal(21, summary.PointCount);
            Assert.Equal(-1000m, summary.Extent.MinX);
            Assert.Equal(-1000m, summary.Extent.MinY);
            Assert.Equal(1000m, summary.Extent.MaxX);
            Assert.Equal(1000m, summary.Extent.MaxY);

            session = await OpenAsync(packageRoot);
            var core = new SqliteCoreDomainDatabase(session.Database);
            var projection = ReadMapSceneProjectionSourceUseCase.Execute(
                core, summary.ProjectId, summary.MapId);
            Assert.Equal(44, projection.Members.Count);
            Assert.Equal(23, projection.Members.Count(member => member.TypeKey == "landmass"));
            Assert.Equal(21, projection.Members.Count(member => member.TypeKey == "point_of_interest"));
            Assert.Equal(44, projection.Members.Count(
                member => member.LabelStatus == MapSceneLabelSourceStatus.Available));
            var names = projection.Members.Select(member => member.CanonicalName).ToArray();
            Assert.Contains("广东省轮廓", names);
            Assert.Contains("广东岛屿 01", names);
            Assert.Contains("广东岛屿 22", names);
            Assert.Contains("广州市", names);
            Assert.Contains("深圳市", names);
            Assert.Contains("珠海市", names);
            Assert.Contains("湛江市", names);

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
        var output = Environment.GetEnvironmentVariable("WV_GUANGDONG_EXAMPLE_OUT");
        if (string.IsNullOrWhiteSpace(output))
        {
            return;
        }

        var outputPath = Path.GetFullPath(output);
        if (!outputPath.EndsWith(ProjectPackageFormat.PackageSuffix, StringComparison.OrdinalIgnoreCase))
        {
            outputPath += ProjectPackageFormat.PackageSuffix;
        }

        if (Directory.Exists(outputPath) || File.Exists(outputPath))
        {
            throw new IOException($"Guangdong example output already exists: {outputPath}");
        }

        var parent = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }

        CopyDirectory(packageRoot, outputPath);
        Console.WriteLine($"Guangdong demo fixture created: {outputPath}");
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
