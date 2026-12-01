using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using WorldView.Application.Bootstrap;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Projects;
using WorldView.Domain.Persistence;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;
using Xunit;

namespace WorldView.Infrastructure.Tests.Persistence.CoreDomain;

/// <summary>Real database-file reopen behavior retained as an infrastructure integration test.</summary>
public sealed class Cd02ObjectPersistenceFileLifecycleTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"wv-cd02-object-reopen-{Guid.NewGuid():N}");
    private readonly SqlitePackageDatabaseFactory _factory = new();
    private readonly ApplicationBootstrapper _bootstrapper = new();
    private readonly SqlitePackageDatabase _database;

    public Cd02ObjectPersistenceFileLifecycleTests()
    {
        Directory.CreateDirectory(_root);
        _database = (SqlitePackageDatabase)_factory.CreateForFile(Path.Combine(_root, "project.sqlite"));
        _database.OpenAsync().GetAwaiter().GetResult();
        _bootstrapper.InitializeNewDatabaseAsync(_database, DateTimeOffset.UtcNow).GetAwaiter().GetResult();
        _ = new SqliteCoreDomainDatabase(_database);
    }

    public void Dispose()
    {
        _database.DisposeAsync().AsTask().GetAwaiter().GetResult();
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { }
    }

    [Fact]
    public async Task Reopen_AfterProjectCreation_ValidationPasses()
    {
        var core = new SqliteCoreDomainDatabase(_database);
        var project = ProjectRules.CreateProject("Reopen", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        core.InsertProject(ProjectCreationPlan.Create(project));
        _ = MapService.CreateMap(core, project.ProjectId, "Map", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

        var second = (SqlitePackageDatabase)_factory.CreateForFile(_database.DatabasePath);
        await using (second.ConfigureAwait(false))
        {
            await second.OpenAsync();
            var result = await _bootstrapper.ValidateExistingDatabaseAsync(second);
            Assert.True(result.Success, string.Join("; ", result.Issues.Select(i => i.Message)));
        }
    }
}
