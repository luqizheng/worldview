using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using WorldView.Application.Abstractions;
using WorldView.Application.Bootstrap;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;

namespace WorldView.Infrastructure.Tests.Persistence.Fixtures;

/// <summary>
/// Test-only package-database owner backed by a real SQLite in-memory connection.
/// It deliberately reuses the production connection coordinator and PRAGMA setup;
/// only the datasource differs from the file-backed package implementation.
/// </summary>
internal sealed class InMemorySqlitePackageDatabase : IPackageDatabase, ISqliteConnectionProvider
{
    private readonly SqliteConnectionAccess _access = new(":memory:");

    public string DatabasePath => ":memory:";

    public Task OpenAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _access.Open();
        return Task.CompletedTask;
    }

    public Task<bool> IntegrityCheckAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = _access.Execute(static connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA quick_check;";
            return command.ExecuteScalar() is string value
                && value.Equals("ok", StringComparison.OrdinalIgnoreCase);
        });
        return Task.FromResult(result);
    }

    public Task<BootstrapMetadata?> ReadMetadataAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var metadata = _access.Execute(connection =>
        {
            using (var exists = connection.CreateCommand())
            {
                exists.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = $name;";
                exists.Parameters.AddWithValue("$name", SqliteBootstrapSchema.MetadataTableName);
                if (exists.ExecuteScalar() is null)
                    return null;
            }

            using var command = connection.CreateCommand();
            command.CommandText =
                $"SELECT key, value FROM {SqliteBootstrapSchema.MetadataTableName} WHERE key IN ($format, $created);";
            command.Parameters.AddWithValue("$format", ApplicationBootstrapper.MetadataKeyDatabaseFormatVersion);
            command.Parameters.AddWithValue("$created", ApplicationBootstrapper.MetadataKeyCreatedAtUtc);

            int? formatVersion = null;
            string? createdAtRaw = null;
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var key = reader.GetString(0);
                var value = reader.GetString(1);
                if (key == ApplicationBootstrapper.MetadataKeyDatabaseFormatVersion
                    && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                {
                    formatVersion = parsed;
                }
                else if (key == ApplicationBootstrapper.MetadataKeyCreatedAtUtc)
                {
                    createdAtRaw = value;
                }
            }

            if (formatVersion is null || createdAtRaw is null
                || !DateTimeOffset.TryParse(
                    createdAtRaw,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var createdAt))
            {
                return null;
            }

            return new BootstrapMetadata
            {
                DatabaseFormatVersion = formatVersion.Value,
                CreatedAtUtc = createdAt,
            };
        });
        return Task.FromResult(metadata);
    }

    public Task WriteMetadataAsync(BootstrapMetadata metadata, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        cancellationToken.ThrowIfCancellationRequested();
        _access.Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText =
                $"""
                CREATE TABLE IF NOT EXISTS {SqliteBootstrapSchema.MetadataTableName} (
                    key TEXT NOT NULL PRIMARY KEY,
                    value TEXT NOT NULL
                );
                INSERT OR REPLACE INTO {SqliteBootstrapSchema.MetadataTableName} (key, value) VALUES
                    ('{ApplicationBootstrapper.MetadataKeyDatabaseFormatVersion}', $format),
                    ('{ApplicationBootstrapper.MetadataKeyCreatedAtUtc}', $created);
                """;
            command.Parameters.AddWithValue(
                "$format",
                metadata.DatabaseFormatVersion.ToString(CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$created", metadata.CreatedAtUtc.ToString("O", CultureInfo.InvariantCulture));
            command.ExecuteNonQuery();
        });
        return Task.CompletedTask;
    }

    SqliteConnectionAccess ISqliteConnectionProvider.GetAccess() => _access;

    public ValueTask DisposeAsync() => _access.DisposeAsync();
}
