using System;
using System.Threading.Tasks;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;

namespace WorldView.Infrastructure.Tests.Persistence.Fixtures;

/// <summary>
/// Owns one isolated SQLite :memory: database for a single test.
/// The physical connection remains open for the complete fixture lifetime.
/// </summary>
internal sealed class SqliteMemoryDatabase : IAsyncDisposable
{
    private readonly SqliteConnectionAccess _access = new(":memory:");
    private SqliteCoreDomainDatabase? _core;

    public SqliteConnectionAccess Access => _access;
    public SqliteCoreDomainDatabase Core => _core ??= new SqliteCoreDomainDatabase(_access);

    public SqliteMemoryDatabase() => _access.Open();

    public ValueTask DisposeAsync() => _access.DisposeAsync();
}
