using System;
using System.Threading.Tasks;
using Xunit;

namespace WorldView.Infrastructure.Tests.Persistence.Fixtures;

public sealed class SqliteMemoryDatabaseFixtureTests
{
    [Fact]
    public async Task FixtureUsesMemoryDatabaseAndProductionConnectionPragmas()
    {
        await using var database = new SqliteMemoryDatabase();

        var settings = database.Access.Execute(connection =>
        {
            static string Scalar(Microsoft.Data.Sqlite.SqliteConnection connection, string sql)
            {
                using var command = connection.CreateCommand();
                command.CommandText = sql;
                return Convert.ToString(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture)!;
            }

            string mainDatabaseFile;
            using (var list = connection.CreateCommand())
            {
                list.CommandText = "PRAGMA database_list;";
                using var reader = list.ExecuteReader();
                Assert.True(reader.Read());
                mainDatabaseFile = reader.GetString(2);
            }

            return (
                ForeignKeys: Scalar(connection, "PRAGMA foreign_keys;"),
                BusyTimeout: Scalar(connection, "PRAGMA busy_timeout;"),
                JournalMode: Scalar(connection, "PRAGMA journal_mode;"),
                MainDatabaseFile: mainDatabaseFile);
        });

        Assert.Equal("1", settings.ForeignKeys);
        Assert.Equal("5000", settings.BusyTimeout);
        Assert.NotEqual("wal", settings.JournalMode.ToLowerInvariant());
        Assert.Equal(string.Empty, settings.MainDatabaseFile);
    }

    [Fact]
    public async Task EachFixtureOwnsAnIsolatedDatabase()
    {
        await using var first = new SqliteMemoryDatabase();
        await using var second = new SqliteMemoryDatabase();

        first.Access.Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = "CREATE TABLE fixture_private_data (value TEXT NOT NULL); INSERT INTO fixture_private_data VALUES ('first');";
            command.ExecuteNonQuery();
        });

        var secondCount = second.Access.Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'fixture_private_data';";
            return Convert.ToInt32(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
        });

        Assert.Equal(0, secondCount);
    }
}
