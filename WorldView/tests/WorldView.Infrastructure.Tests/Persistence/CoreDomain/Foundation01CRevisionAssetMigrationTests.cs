using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WorldView.Infrastructure.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain;
using WorldView.Infrastructure.Persistence.CoreDomain.EfCore;
using Xunit;

namespace WorldView.Infrastructure.Tests.Persistence.CoreDomain;

/// <summary>
/// FOUNDATION-01C Stage 2: the additive SQLite migration must introduce the revision-scoped
/// Geometry Asset link storage with database-enforced ownership, uniqueness, role vocabulary,
/// exact revision-member association and immutability, while leaving every committed v1
/// revision/member/cursor/asset row byte-for-byte unchanged.
/// </summary>
public sealed class Foundation01CRevisionAssetMigrationTests : IDisposable
{
    private const long Now = 1_000L;
    private const string Pre01CMigration = "20261128042050_CoreMapInitialStateConvergence";
    private const string TargetMigration = "20261128172603_CoreMapInitialStateRevisionAssets";

    private readonly string _root;
    private readonly SqlitePackageDatabase _database;

    public Foundation01CRevisionAssetMigrationTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"wv-01c-schema-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_root);
        _database = (SqlitePackageDatabase)new SqlitePackageDatabaseFactory()
            .CreateForFile(Path.Combine(_root, "project.sqlite"));
        _database.OpenAsync().GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        _database.DisposeAsync().AsTask().GetAwaiter().GetResult();
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { }
    }

    private SqliteConnectionAccess Access() => ((ISqliteConnectionProvider)_database).GetAccess();

    private CoreDomainEfSession Session() => new(((ISqliteConnectionProvider)_database).GetAccess());

    private void ExecuteRaw(string sql) =>
        Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        });

    private long CountRows(string table, string? where = null) =>
        Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT COUNT(*) FROM {table} {where ?? string.Empty};";
            return (long)command.ExecuteScalar()!;
        });

    private string[] ReadRows(string sql) =>
        Access().Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            using var reader = command.ExecuteReader();
            var rows = new List<string>();
            while (reader.Read())
            {
                var values = new string[reader.FieldCount];
                for (var i = 0; i < reader.FieldCount; i++)
                {
                    values[i] = reader.IsDBNull(i) ? "<null>" : Convert.ToString(reader.GetValue(i), Culture.Invariant)!;
                }
                rows.Add(string.Join("|", values));
            }
            return rows.ToArray();
        });

    private static class Culture
    {
        internal static System.Globalization.CultureInfo Invariant => System.Globalization.CultureInfo.InvariantCulture;
    }

    private V1Shape ReadV1Shape() => new(
        ReadRows("""
            SELECT revision_id, project_id, map_id, initial_state_id, revision_number,
                   parent_revision_id, baseline_schema_version, content_fingerprint,
                   operation_kind, operation_payload_json, created_at_utc_ms
            FROM core_map_initial_state_revision
            ORDER BY project_id, map_id, revision_number;
            """),
        ReadRows("""
            SELECT project_id, map_id, initial_state_id, revision_id, object_identity_id,
                   initial_membership_payload_json, initial_placement_payload_json,
                   initial_placement_schema_version, created_at_utc_ms
            FROM core_map_initial_state_revision_member
            ORDER BY project_id, map_id, revision_id, object_identity_id;
            """),
        ReadRows("""
            SELECT project_id, map_id, initial_state_id, active_revision_id,
                   selected_redo_child_revision_id, cursor_version, updated_at_utc_ms
            FROM core_map_initial_state_cursor
            ORDER BY project_id, map_id;
            """),
        ReadRows("""
            SELECT asset_id, project_id, content_hash, hash_algorithm, byte_length,
                   media_type, format_version, relative_path, publication_state,
                   integrity_state, created_at_utc_ms
            FROM core_asset
            ORDER BY project_id, asset_id;
            """));

    private sealed record V1Shape(
        string[] Revisions,
        string[] Members,
        string[] Cursors,
        string[] Assets);

    private Fixture SeedPre01CState()
    {
        Session().Execute(db => db.Database.Migrate(Pre01CMigration));
        Assert.Equal(0, CountRows("sqlite_master", "WHERE type = 'table' AND name = 'core_map_initial_state_revision_asset'"));

        var fixture = new Fixture(
            ProjectA: Guid.NewGuid(),
            ProjectB: Guid.NewGuid(),
            MapA1: Guid.NewGuid(),
            MapA2: Guid.NewGuid(),
            MapB1: Guid.NewGuid(),
            TypeA: Guid.NewGuid(),
            TypeB: Guid.NewGuid(),
            ObjectA1: Guid.NewGuid(),
            ObjectA2: Guid.NewGuid(),
            ObjectA3: Guid.NewGuid(),
            ObjectB1: Guid.NewGuid(),
            RegistrationA1: Guid.NewGuid(),
            RegistrationA2: Guid.NewGuid(),
            RegistrationA3: Guid.NewGuid(),
            RegistrationB1: Guid.NewGuid(),
            BaselineA1: Guid.NewGuid(),
            BaselineA2: Guid.NewGuid(),
            BaselineB1: Guid.NewGuid(),
            RevisionA1Zero: Guid.NewGuid(),
            RevisionA1Active: Guid.NewGuid(),
            RevisionA1Abandoned: Guid.NewGuid(),
            RevisionA2Zero: Guid.NewGuid(),
            RevisionB1Zero: Guid.NewGuid(),
            AssetVerifiedA: Guid.NewGuid(),
            AssetUnverifiedA: Guid.NewGuid(),
            AssetVerifiedB: Guid.NewGuid(),
            ComponentA1: Guid.NewGuid());

        var sql = new StringBuilder();
        sql.AppendLine($"""
            INSERT INTO core_project (project_id, project_name, project_format_version, created_at_utc_ms, updated_at_utc_ms)
            VALUES ('{fixture.ProjectA:D}', '01C project A', 1, {Now}, {Now});
            INSERT INTO core_project (project_id, project_name, project_format_version, created_at_utc_ms, updated_at_utc_ms)
            VALUES ('{fixture.ProjectB:D}', '01C project B', 1, {Now}, {Now});
            """);

        AppendMap(sql, fixture.ProjectA, fixture.MapA1, "A1");
        AppendMap(sql, fixture.ProjectA, fixture.MapA2, "A2");
        AppendMap(sql, fixture.ProjectB, fixture.MapB1, "B1");

        AppendObjectType(sql, fixture.ProjectA, fixture.TypeA, "point_of_interest");
        AppendObjectType(sql, fixture.ProjectB, fixture.TypeB, "river");

        AppendObject(sql, fixture.ProjectA, fixture.TypeA, fixture.ObjectA1, fixture.MapA1);
        AppendObject(sql, fixture.ProjectA, fixture.TypeA, fixture.ObjectA2, fixture.MapA1);
        AppendObject(sql, fixture.ProjectA, fixture.TypeA, fixture.ObjectA3, fixture.MapA2);
        AppendObject(sql, fixture.ProjectB, fixture.TypeB, fixture.ObjectB1, fixture.MapB1);

        AppendRegistration(sql, fixture.ProjectA, fixture.MapA1, fixture.ObjectA1, fixture.RegistrationA1);
        AppendRegistration(sql, fixture.ProjectA, fixture.MapA1, fixture.ObjectA2, fixture.RegistrationA2);
        AppendRegistration(sql, fixture.ProjectA, fixture.MapA2, fixture.ObjectA3, fixture.RegistrationA3);
        AppendRegistration(sql, fixture.ProjectB, fixture.MapB1, fixture.ObjectB1, fixture.RegistrationB1);

        sql.AppendLine($"""
            INSERT INTO core_map_initial_state (initial_state_id, project_id, map_id, created_at_utc_ms)
            VALUES ('{fixture.BaselineA1:D}', '{fixture.ProjectA:D}', '{fixture.MapA1:D}', {Now});
            INSERT INTO core_map_initial_state (initial_state_id, project_id, map_id, created_at_utc_ms)
            VALUES ('{fixture.BaselineA2:D}', '{fixture.ProjectA:D}', '{fixture.MapA2:D}', {Now});
            INSERT INTO core_map_initial_state (initial_state_id, project_id, map_id, created_at_utc_ms)
            VALUES ('{fixture.BaselineB1:D}', '{fixture.ProjectB:D}', '{fixture.MapB1:D}', {Now});
            """);

        AppendRevision(sql, fixture.RevisionA1Zero, fixture.ProjectA, fixture.MapA1, fixture.BaselineA1,
            0, null, 1, new string('1', 64), null, null);
        AppendRevision(sql, fixture.RevisionA1Active, fixture.ProjectA, fixture.MapA1, fixture.BaselineA1,
            1, fixture.RevisionA1Zero, 1, new string('2', 64), "object_added", "{\"kind\":\"object_added\"}");
        AppendRevision(sql, fixture.RevisionA1Abandoned, fixture.ProjectA, fixture.MapA1, fixture.BaselineA1,
            2, fixture.RevisionA1Zero, 1, new string('3', 64), "branch_abandoned", "{\"kind\":\"branch_abandoned\"}");
        AppendRevision(sql, fixture.RevisionA2Zero, fixture.ProjectA, fixture.MapA2, fixture.BaselineA2,
            0, null, 1, new string('4', 64), null, null);
        AppendRevision(sql, fixture.RevisionB1Zero, fixture.ProjectB, fixture.MapB1, fixture.BaselineB1,
            0, null, 1, new string('5', 64), null, null);

        AppendMember(sql, fixture.ProjectA, fixture.MapA1, fixture.BaselineA1, fixture.RevisionA1Zero, fixture.ObjectA1, "{\"geometry_components\":[]}");
        AppendMember(sql, fixture.ProjectA, fixture.MapA1, fixture.BaselineA1, fixture.RevisionA1Active, fixture.ObjectA1, "{\"geometry_components\":[]}");
        AppendMember(sql, fixture.ProjectA, fixture.MapA1, fixture.BaselineA1, fixture.RevisionA1Active, fixture.ObjectA2, "{\"side\":\"north\"}");
        AppendMember(sql, fixture.ProjectA, fixture.MapA1, fixture.BaselineA1, fixture.RevisionA1Abandoned, fixture.ObjectA1, "{\"side\":\"abandoned\"}");
        AppendMember(sql, fixture.ProjectA, fixture.MapA2, fixture.BaselineA2, fixture.RevisionA2Zero, fixture.ObjectA3, "{\"side\":\"east\"}");
        AppendMember(sql, fixture.ProjectB, fixture.MapB1, fixture.BaselineB1, fixture.RevisionB1Zero, fixture.ObjectB1, "{\"side\":\"west\"}");

        sql.AppendLine($"""
            INSERT INTO core_map_initial_state_cursor (project_id, map_id, initial_state_id, active_revision_id, selected_redo_child_revision_id, cursor_version, updated_at_utc_ms)
            VALUES ('{fixture.ProjectA:D}', '{fixture.MapA1:D}', '{fixture.BaselineA1:D}', '{fixture.RevisionA1Active:D}', NULL, 1, {Now});
            INSERT INTO core_map_initial_state_cursor (project_id, map_id, initial_state_id, active_revision_id, selected_redo_child_revision_id, cursor_version, updated_at_utc_ms)
            VALUES ('{fixture.ProjectA:D}', '{fixture.MapA2:D}', '{fixture.BaselineA2:D}', '{fixture.RevisionA2Zero:D}', NULL, 0, {Now});
            INSERT INTO core_map_initial_state_cursor (project_id, map_id, initial_state_id, active_revision_id, selected_redo_child_revision_id, cursor_version, updated_at_utc_ms)
            VALUES ('{fixture.ProjectB:D}', '{fixture.MapB1:D}', '{fixture.BaselineB1:D}', '{fixture.RevisionB1Zero:D}', NULL, 0, {Now});
            """);

        AppendAsset(sql, fixture.AssetVerifiedA, fixture.ProjectA, new string('a', 64), "verified");
        AppendAsset(sql, fixture.AssetUnverifiedA, fixture.ProjectA, new string('b', 64), "unverified");
        AppendAsset(sql, fixture.AssetVerifiedB, fixture.ProjectB, new string('c', 64), "verified");

        ExecuteRaw(sql.ToString());
        return fixture;
    }

    private sealed record Fixture(
        Guid ProjectA,
        Guid ProjectB,
        Guid MapA1,
        Guid MapA2,
        Guid MapB1,
        Guid TypeA,
        Guid TypeB,
        Guid ObjectA1,
        Guid ObjectA2,
        Guid ObjectA3,
        Guid ObjectB1,
        Guid RegistrationA1,
        Guid RegistrationA2,
        Guid RegistrationA3,
        Guid RegistrationB1,
        Guid BaselineA1,
        Guid BaselineA2,
        Guid BaselineB1,
        Guid RevisionA1Zero,
        Guid RevisionA1Active,
        Guid RevisionA1Abandoned,
        Guid RevisionA2Zero,
        Guid RevisionB1Zero,
        Guid AssetVerifiedA,
        Guid AssetUnverifiedA,
        Guid AssetVerifiedB,
        Guid ComponentA1);

    private static void AppendMap(StringBuilder sql, Guid projectId, Guid mapId, string name) =>
        sql.AppendLine($"""
            INSERT INTO core_map (map_id, project_id, map_space_id, map_name, lifecycle_status, created_at_utc_ms, updated_at_utc_ms)
            VALUES ('{mapId:D}', '{projectId:D}', '{Guid.NewGuid():D}', '01C {name}', 'active', {Now}, {Now});
            """);

    private static void AppendObjectType(StringBuilder sql, Guid projectId, Guid typeId, string typeKey) =>
        sql.AppendLine($"""
            INSERT INTO core_object_type (object_type_id, project_id, type_key, display_name, allocatable, allocation_format_json, allocation_format_version, created_at_utc_ms, updated_at_utc_ms)
            VALUES ('{typeId:D}', '{projectId:D}', '{typeKey}', '{typeKey}', 1, 'fmt', 1, {Now}, {Now});
            """);

    private static void AppendObject(StringBuilder sql, Guid projectId, Guid typeId, Guid objectId, Guid mapId) =>
        sql.AppendLine($"""
            INSERT INTO core_object (object_identity_id, project_id, object_type_id, object_type_schema_version, object_type_semantics_id, sharing_scope, owner_map_id, lifecycle_status, created_at_utc_ms, updated_at_utc_ms)
            VALUES ('{objectId:D}', '{projectId:D}', '{typeId:D}', 1, 'world-view.object-type.v1', 'map_local', '{mapId:D}', 'active', {Now}, {Now});
            """);

    private static void AppendRegistration(StringBuilder sql, Guid projectId, Guid mapId, Guid objectId, Guid registrationId) =>
        sql.AppendLine($"""
            INSERT INTO core_map_object_ref (map_object_ref_id, project_id, map_id, object_identity_id, created_at_utc_ms)
            VALUES ('{registrationId:D}', '{projectId:D}', '{mapId:D}', '{objectId:D}', {Now});
            """);

    private static void AppendRevision(
        StringBuilder sql,
        Guid revisionId,
        Guid projectId,
        Guid mapId,
        Guid baselineId,
        int number,
        Guid? parentId,
        long schemaVersion,
        string fingerprint,
        string? operationKind,
        string? operationPayload)
    {
        var parent = parentId.HasValue ? $"'{parentId.Value:D}'" : "NULL";
        var kind = operationKind is null ? "NULL" : $"'{operationKind}'";
        var payload = operationPayload is null ? "NULL" : $"'{operationPayload}'";
        sql.AppendLine($"""
            INSERT INTO core_map_initial_state_revision (revision_id, project_id, map_id, initial_state_id, revision_number, parent_revision_id, baseline_schema_version, content_fingerprint, operation_kind, operation_payload_json, created_at_utc_ms)
            VALUES ('{revisionId:D}', '{projectId:D}', '{mapId:D}', '{baselineId:D}', {number}, {parent}, {schemaVersion}, '{fingerprint}', {kind}, {payload}, {Now});
            """);
    }

    private static void AppendMember(
        StringBuilder sql,
        Guid projectId,
        Guid mapId,
        Guid baselineId,
        Guid revisionId,
        Guid objectId,
        string membershipPayload) =>
        sql.AppendLine($"""
            INSERT INTO core_map_initial_state_revision_member (project_id, map_id, initial_state_id, revision_id, object_identity_id, initial_membership_payload_json, initial_placement_payload_json, initial_placement_schema_version, created_at_utc_ms)
            VALUES ('{projectId:D}', '{mapId:D}', '{baselineId:D}', '{revisionId:D}', '{objectId:D}', '{membershipPayload}', NULL, NULL, {Now});
            """);

    private static void AppendAsset(StringBuilder sql, Guid assetId, Guid projectId, string hash, string integrityState) =>
        sql.AppendLine($"""
            INSERT INTO core_asset (asset_id, project_id, content_hash, hash_algorithm, byte_length, media_type, format_version, relative_path, publication_state, integrity_state, created_at_utc_ms)
            VALUES ('{assetId:D}', '{projectId:D}', '{hash}', 'sha-256', 16, 'application/octet-stream', '1', '{projectId:D}/{assetId:D}.bin', 'published', '{integrityState}', {Now});
            """);

    private void InsertLink(
        Guid linkId,
        Guid projectId,
        Guid mapId,
        Guid baselineId,
        Guid revisionId,
        Guid objectId,
        Guid componentId,
        string role,
        Guid assetId) =>
        ExecuteRaw($"""
            INSERT INTO core_map_initial_state_revision_asset (
                revision_asset_id, project_id, map_id, initial_state_id, revision_id,
                object_identity_id, geometry_component_id, geometry_role, asset_id, created_at_utc_ms)
            VALUES ('{linkId:D}', '{projectId:D}', '{mapId:D}', '{baselineId:D}', '{revisionId:D}',
                    '{objectId:D}', '{componentId:D}', '{role}', '{assetId:D}', {Now});
            """);

    [Fact]
    public void Migration_AddsRevisionAssetStorage_AndEnforcesDatabaseInvariants()
    {
        var fixture = SeedPre01CState();
        var before = ReadV1Shape();

        _ = new SqliteCoreDomainDatabase(_database);

        var applied = Session().Execute(db => db.Database.GetAppliedMigrations().ToArray());
        Assert.Contains(TargetMigration, applied);
        Assert.Equal(0, CountRows("core_map_initial_state_revision_asset"));

        var columns = ReadRows("PRAGMA table_info(core_map_initial_state_revision_asset);")
            .Select(row => row.Split('|')[1])
            .ToArray();
        Assert.Equal(
            new[]
            {
                "revision_asset_id", "project_id", "map_id", "initial_state_id", "revision_id",
                "object_identity_id", "geometry_component_id", "geometry_role", "asset_id", "created_at_utc_ms",
            },
            columns);

        var indexes = ReadRows("""
            SELECT name FROM sqlite_master
            WHERE type = 'index' AND tbl_name = 'core_map_initial_state_revision_asset'
            ORDER BY name;
            """);
        Assert.Contains("ix_core_map_initial_state_revision_asset_revision", indexes);
        Assert.Contains("ix_core_map_initial_state_revision_asset_asset", indexes);

        var triggers = ReadRows("""
            SELECT name FROM sqlite_master
            WHERE type = 'trigger' AND tbl_name = 'core_map_initial_state_revision_asset'
            ORDER BY name;
            """);
        Assert.Contains("trg_core_map_initial_state_revision_asset_no_update", triggers);
        Assert.Contains("trg_core_map_initial_state_revision_asset_no_delete", triggers);

        InsertLink(Guid.NewGuid(), fixture.ProjectA, fixture.MapA1, fixture.BaselineA1,
            fixture.RevisionA1Active, fixture.ObjectA1, fixture.ComponentA1,
            "location", fixture.AssetVerifiedA);
        Assert.Equal(1, CountRows("core_map_initial_state_revision_asset"));

        var duplicate = Assert.Throws<SqliteException>(() =>
            InsertLink(Guid.NewGuid(), fixture.ProjectA, fixture.MapA1, fixture.BaselineA1,
                fixture.RevisionA1Active, fixture.ObjectA1, fixture.ComponentA1,
                "location", fixture.AssetVerifiedA));
        Assert.Contains("UNIQUE constraint failed", duplicate.Message);

        var unsupportedRole = Assert.Throws<SqliteException>(() =>
            InsertLink(Guid.NewGuid(), fixture.ProjectA, fixture.MapA1, fixture.BaselineA1,
                fixture.RevisionA1Active, fixture.ObjectA1, Guid.NewGuid(),
                "reach", fixture.AssetVerifiedA));
        Assert.Contains("CHECK constraint failed", unsupportedRole.Message);

        var crossProjectAsset = Assert.Throws<SqliteException>(() =>
            InsertLink(Guid.NewGuid(), fixture.ProjectA, fixture.MapA1, fixture.BaselineA1,
                fixture.RevisionA1Active, fixture.ObjectA1, Guid.NewGuid(),
                "location", fixture.AssetVerifiedB));
        Assert.Contains("FOREIGN KEY constraint failed", crossProjectAsset.Message);

        var missingRevisionMember = Assert.Throws<SqliteException>(() =>
            InsertLink(Guid.NewGuid(), fixture.ProjectA, fixture.MapA1, fixture.BaselineA1,
                fixture.RevisionA1Active, Guid.NewGuid(), Guid.NewGuid(),
                "location", fixture.AssetVerifiedA));
        Assert.Contains("FOREIGN KEY constraint failed", missingRevisionMember.Message);

        // One immutable Asset may back multiple distinct components in the same revision.
        InsertLink(Guid.NewGuid(), fixture.ProjectA, fixture.MapA1, fixture.BaselineA1,
            fixture.RevisionA1Active, fixture.ObjectA1, Guid.NewGuid(),
            "location", fixture.AssetVerifiedA);

        // Component identity is scoped to its owning Object, not global.
        InsertLink(Guid.NewGuid(), fixture.ProjectA, fixture.MapA1, fixture.BaselineA1,
            fixture.RevisionA1Active, fixture.ObjectA2, fixture.ComponentA1,
            "location", fixture.AssetVerifiedA);

        var linkId = ReadRows("""
            SELECT revision_asset_id FROM core_map_initial_state_revision_asset
            WHERE geometry_role = 'location'
            ORDER BY revision_asset_id LIMIT 1;
            """).Single().Split('|')[0];

        var update = Assert.Throws<SqliteException>(() =>
            ExecuteRaw($"UPDATE core_map_initial_state_revision_asset SET asset_id = '{fixture.AssetUnverifiedA:D}' WHERE revision_asset_id = '{linkId}';"));
        Assert.Contains("baseline revision asset links are immutable", update.Message);

        var delete = Assert.Throws<SqliteException>(() =>
            ExecuteRaw($"DELETE FROM core_map_initial_state_revision_asset WHERE revision_asset_id = '{linkId}';"));
        Assert.Contains("baseline revision asset links are immutable", delete.Message);

        var after = ReadV1Shape();
        Assert.Equal(before.Revisions, after.Revisions);
        Assert.Equal(before.Members, after.Members);
        Assert.Equal(before.Cursors, after.Cursors);
        Assert.Equal(before.Assets, after.Assets);
    }

    [Fact]
    public void Migration_PreservesMultiProjectMultiMapMultiRevisionBranchAndAssetStates()
    {
        var fixture = SeedPre01CState();
        var before = ReadV1Shape();

        _ = new SqliteCoreDomainDatabase(_database);

        var after = ReadV1Shape();
        Assert.Equal(before.Revisions, after.Revisions);
        Assert.Equal(before.Members, after.Members);
        Assert.Equal(before.Cursors, after.Cursors);
        Assert.Equal(before.Assets, after.Assets);

        Assert.Equal(3, CountRows("core_map_initial_state"));
        Assert.Equal(5, CountRows("core_map_initial_state_revision"));
        Assert.Equal(6, CountRows("core_map_initial_state_revision_member"));
        Assert.Equal(3, CountRows("core_map_initial_state_cursor"));
        Assert.Equal(3, CountRows("core_asset"));
        Assert.Equal(1, CountRows("core_asset", "WHERE integrity_state = 'unverified'"));

        // The abandoned branch is still a committed revision after the additive migration.
        Assert.Equal(1, CountRows("core_map_initial_state_revision",
            $"WHERE revision_id = '{fixture.RevisionA1Abandoned:D}'"));
        Assert.Equal(0, CountRows("core_map_initial_state_cursor",
            $"WHERE selected_redo_child_revision_id = '{fixture.RevisionA1Abandoned:D}'"));
        Assert.Equal(0, CountRows("core_map_initial_state_revision_asset"));
    }
}
