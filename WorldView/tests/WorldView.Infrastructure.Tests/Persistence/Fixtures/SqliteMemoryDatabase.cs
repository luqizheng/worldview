using System;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;

namespace WorldView.Infrastructure.Tests.Persistence.Fixtures;

/// <summary>
/// Owns one isolated SQLite :memory: database for a single test.
/// The physical connection remains open for the complete fixture lifetime.
/// </summary>
internal sealed class SqliteMemoryDatabase : IAsyncDisposable
{
    private readonly InMemorySqlitePackageDatabase _packageDatabase;

    private SqliteCoreDomainDatabase? _core;

    public IPackageDatabase PackageDatabase => _packageDatabase;
    public SqliteCoreDomainDatabase Core => _core ??= new SqliteCoreDomainDatabase(_packageDatabase);
    public SqliteConnectionAccess Access { get; }

    public SqliteMemoryDatabase()
    {
        _packageDatabase = new InMemorySqlitePackageDatabase();
        _packageDatabase.OpenAsync().GetAwaiter().GetResult();
        Access = ((ISqliteConnectionProvider)_packageDatabase).GetAccess();
    }

    public ValueTask DisposeAsync() => _packageDatabase.DisposeAsync();
}
