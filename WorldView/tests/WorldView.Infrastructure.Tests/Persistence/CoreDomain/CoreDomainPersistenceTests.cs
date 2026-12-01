using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Application.Bootstrap;
using WorldView.Application.Packaging;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Domain.Projects;
using WorldView.Domain.Time;
using WorldView.Domain.Workspace;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;
using Xunit;

namespace WorldView.Infrastructure.Tests.Persistence.CoreDomain;

/// <summary>
/// CD-01 真实持久化集成测试：真实 Microsoft.Data.Sqlite + 真实文件 + 真实 core-domain
/// 迁移与适配器（不使用测试替身冒充集成，CD-01 §8.2）。
/// </summary>
public sealed class CoreDomainPersistenceTests : IDisposable
{
    private readonly string _root;
    private readonly SqlitePackageDatabaseFactory _factory = new();
    private readonly ApplicationBootstrapper _bootstrapper = new();
    private readonly SqlitePackageDatabase _database;

    public CoreDomainPersistenceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"wv-cd01-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_root);
        _database = (SqlitePackageDatabase)_factory.CreateForFile(Path.Combine(_root, "project.sqlite"));
        _database.OpenAsync().GetAwaiter().GetResult();
        _bootstrapper.InitializeNewDatabaseAsync(_database, DateTimeOffset.UtcNow).GetAwaiter().GetResult();
        _ = new SqliteCoreDomainDatabase(_database);
    }

    public void Dispose()
    {
        _database.DisposeAsync().AsTask().GetAwaiter().GetResult();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private SqliteCoreDomainDatabase Core() => new(_database);

    private void ExecuteRaw(string sql)
    {
        ((ISqliteConnectionProvider)_database).GetAccess().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        });
    }

    private long CountRows(string table)
    {
        return ((ISqliteConnectionProvider)_database).GetAccess().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT COUNT(*) FROM {table};";
            return (long)command.ExecuteScalar()!;
        });
    }

    // ---- 迁移 ----

    [Fact]
    public async Task Reopen_IsIdempotentAndPassesValidation()
    {
        var second = (SqlitePackageDatabase)_factory.CreateForFile(_database.DatabasePath);
        await using (second.ConfigureAwait(false))
        {
            await second.OpenAsync();
            var result = await _bootstrapper.ValidateExistingDatabaseAsync(second);
            Assert.True(result.Success, string.Join("; ", result.Issues.Select(i => i.Message)));
        }
    }

    // ---- Project 身份 ----

    [Fact]
    public async Task ProjectIdentity_CreateThenReopen_ReadsSameIdentity()
    {
        var creation = new CoreDomainProjectCreationService(_factory);
        var created = await creation.CreateAsync(new ProjectCreationRequest
        {
            PackageRootPath = _root,
            DatabaseRelativePath = "project.sqlite",
            DisplayName = "  Alpha World  ",
        });
        Assert.True(created.Success, created.Diagnostic);
        Assert.Equal("Alpha World", created.Identity!.DisplayName);

        // 重开新句柄读取：身份一致（持久化证据，非内存回显）。
        var second = (SqlitePackageDatabase)_factory.CreateForFile(_database.DatabasePath);
        await using (second.ConfigureAwait(false))
        {
            await second.OpenAsync();
            var reader = new CoreDomainProjectIdentityReader();
            var identity = await reader.ReadAsync(second);
            Assert.True(identity.Success, identity.Diagnostic);
            Assert.Equal(created.Identity.ProjectId, identity.Identity!.ProjectId);
        }
    }

    [Fact]
    public async Task ProjectIdentity_SecondCreate_IsRejected()
    {
        var creation = new CoreDomainProjectCreationService(_factory);
        Assert.True((await creation.CreateAsync(new ProjectCreationRequest
        {
            PackageRootPath = _root,
            DatabaseRelativePath = "project.sqlite",
            DisplayName = "Alpha",
        })).Success);

        var second = await creation.CreateAsync(new ProjectCreationRequest
        {
            PackageRootPath = _root,
            DatabaseRelativePath = "project.sqlite",
            DisplayName = "Beta",
        });
        Assert.False(second.Success);
        Assert.Null(second.Identity);
    }

    [Fact]
    public async Task ProjectIdentity_EscapeRelativePath_IsRejected()
    {
        var creation = new CoreDomainProjectCreationService(_factory);
        var result = await creation.CreateAsync(new ProjectCreationRequest
        {
            PackageRootPath = _root,
            DatabaseRelativePath = "../outside.sqlite",
            DisplayName = "Alpha",
        });
        Assert.False(result.Success);
        Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(_root)!, "outside.sqlite")));
    }

    [Fact]
    public async Task ProjectIdentity_BlankName_IsRejected()
    {
        var creation = new CoreDomainProjectCreationService(_factory);
        var result = await creation.CreateAsync(new ProjectCreationRequest
        {
            PackageRootPath = _root,
            DatabaseRelativePath = "project.sqlite",
            DisplayName = "   ",
        });
        Assert.False(result.Success);
    }

    [Fact]
    public async Task ProjectIdentity_NotEstablished_WhenNoRow()
    {
        var reader = new CoreDomainProjectIdentityReader();
        var identity = await reader.ReadAsync(_database);
        Assert.False(identity.Success);
        Assert.Equal(ProjectIdentityFailure.NotEstablished, identity.Failure);
    }

    [Fact]
    public async Task ProjectIdentity_MultipleRows_FailsClosed()
    {
        ExecuteRaw("""
            INSERT INTO core_project (project_id, project_name, project_format_version, created_at_utc_ms, updated_at_utc_ms)
            VALUES ('11111111-1111-1111-1111-111111111111', 'A', 1, 1, 1),
                   ('22222222-2222-2222-2222-222222222222', 'B', 1, 1, 1);
            """);
        var reader = new CoreDomainProjectIdentityReader();
        var identity = await reader.ReadAsync(_database);
        Assert.False(identity.Success);
        Assert.Equal(ProjectIdentityFailure.MultipleProjects, identity.Failure);
    }

    [Fact]
    public async Task ProjectIdentity_InvalidUuidText_FailsClosed()
    {
        ExecuteRaw("""
            INSERT INTO core_project (project_id, project_name, project_format_version, created_at_utc_ms, updated_at_utc_ms)
            VALUES ('not-a-uuid', 'A', 1, 1, 1);
            """);
        var reader = new CoreDomainProjectIdentityReader();
        var identity = await reader.ReadAsync(_database);
        Assert.False(identity.Success);
        Assert.Equal(ProjectIdentityFailure.Invalid, identity.Failure);
    }

}
