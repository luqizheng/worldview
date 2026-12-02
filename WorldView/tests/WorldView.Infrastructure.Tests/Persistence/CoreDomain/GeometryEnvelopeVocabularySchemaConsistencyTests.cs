using System;
using System.Collections.Frozen;
using System.Linq;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using WorldView.Domain.Geometry;
using WorldView.Domain.Maps;
using WorldView.Infrastructure.Persistence.CoreDomain.EfCore;
using Xunit;

namespace WorldView.Infrastructure.Tests.Persistence.CoreDomain;

public sealed class GeometryEnvelopeVocabularySchemaConsistencyTests
{
    [Fact]
    public void SupportedVocabularies_AreImmutableAndAxisOrderMirrorsDomainEnum()
    {
        Assert.IsAssignableFrom<FrozenSet<string>>(GeometryAssetEnvelope.SupportedAxisOrders);
        Assert.IsAssignableFrom<FrozenSet<string>>(GeometryAssetEnvelope.SupportedUnits);
        Assert.IsAssignableFrom<FrozenSet<long>>(GeometryAssetEnvelope.SupportedFormatVersions);

        Assert.Equal(
            Enum.GetNames<SpatialAxisOrder>().OrderBy(value => value, StringComparer.Ordinal),
            GeometryAssetEnvelope.SupportedAxisOrders.OrderBy(value => value, StringComparer.Ordinal));
        Assert.Equal(new[] { GeometryAssetEnvelope.WorldUnit }, GeometryAssetEnvelope.SupportedUnits);
    }

    [Fact]
    public void EfModel_CheckConstraints_AreProjectedFromTheValidatorVocabulary()
    {
        var options = new DbContextOptionsBuilder<CoreDomainDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;

        using var context = new CoreDomainDbContext(options);
        // EF Core's read-optimized runtime model deliberately omits check constraints: they only
        // exist in the design-time model that migrations and CREATE TABLE generation read. Asking
        // context.Model for them throws InvalidOperationException, so the design-time model is the
        // correct authority for the persisted schema shape (same pattern as
        // CoreDomainModelSnapshotDiagnosticsTests).
        var designTimeModel = context.GetService<IDesignTimeModel>().Model;
        var entity = designTimeModel.GetEntityTypes()
            .Single(type => type.GetTableName() == "core_asset_geometry_validation");
        var checks = entity.GetCheckConstraints().ToDictionary(check => check.Name, check => check.Sql);

        Assert.Equal(
            GeometryEnvelopeVocabularySql.AxisOrderCheck("axis_order"),
            checks["CK_core_asset_geometry_validation_axis_order"]);
        Assert.Equal(
            GeometryEnvelopeVocabularySql.UnitCheck("unit"),
            checks["CK_core_asset_geometry_validation_unit"]);
    }

    [Fact]
    public void ExecutableSqliteDdl_AcceptsExactlyTheValidatorAxisAndUnitVocabularies()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        Execute(connection, """
            CREATE TABLE core_asset (
                project_id TEXT NOT NULL,
                asset_id TEXT NOT NULL,
                PRIMARY KEY (project_id, asset_id)
            );
            """);
        Execute(connection, CoreDomainInitialSql.CoreAssetGeometryValidationTableSql);

        var index = 0;
        foreach (var axisOrder in GeometryAssetEnvelope.SupportedAxisOrders)
        {
            Assert.True(GeometryAssetEnvelope.IsSupportedAxisOrder(axisOrder));
            InsertAssetAndEvidence(connection, ++index, axisOrder, GeometryAssetEnvelope.WorldUnit);
        }

        foreach (var unit in GeometryAssetEnvelope.SupportedUnits)
        {
            Assert.True(GeometryAssetEnvelope.IsSupportedUnit(unit));
            InsertAssetAndEvidence(connection, ++index, GeometryAssetEnvelope.SupportedAxisOrders.First(), unit);
        }

        Assert.False(GeometryAssetEnvelope.IsSupportedAxisOrder("xy"));
        Assert.False(GeometryAssetEnvelope.IsSupportedAxisOrder("ZYX"));
        Assert.False(GeometryAssetEnvelope.IsSupportedUnit("meters"));
        Assert.False(GeometryAssetEnvelope.IsSupportedUnit("World-Unit"));

        // PA-05: the validator version is a closed persisted vocabulary - the historical v1
        // (non-authorizing) and the current v2 rows coexist; anything else is rejected.
        Assert.True(InsertAssetAndEvidence(connection, ++index,
            GeometryAssetEnvelope.SupportedAxisOrders.First(), GeometryAssetEnvelope.WorldUnit,
            AssetEnvelopeValidationRules.LegacyValidatorVersionV1));
        Assert.True(InsertAssetAndEvidence(connection, ++index,
            GeometryAssetEnvelope.SupportedAxisOrders.First(), GeometryAssetEnvelope.WorldUnit,
            AssetEnvelopeValidationRules.ValidatorVersion));

        // Exercise every unsupported value against the actual SQLite CHECK constraints,
        // not only against the Domain validator. Each attempt uses a distinct Asset identity so
        // the expected failure can only come from the envelope evidence row's CHECK constraint.
        Assert.Throws<SqliteException>(() =>
            InsertAssetAndEvidence(connection, ++index, "xy", GeometryAssetEnvelope.WorldUnit));
        Assert.Throws<SqliteException>(() =>
            InsertAssetAndEvidence(connection, ++index, "ZYX", GeometryAssetEnvelope.WorldUnit));
        Assert.Throws<SqliteException>(() =>
            InsertAssetAndEvidence(connection, ++index, GeometryAssetEnvelope.SupportedAxisOrders.First(), "meters"));
        Assert.Throws<SqliteException>(() =>
            InsertAssetAndEvidence(connection, ++index, GeometryAssetEnvelope.SupportedAxisOrders.First(), "World-Unit"));
        Assert.Throws<SqliteException>(() =>
            InsertAssetAndEvidence(connection, ++index,
                GeometryAssetEnvelope.SupportedAxisOrders.First(), GeometryAssetEnvelope.WorldUnit,
                "validator-v3"));
    }

    private static bool InsertAssetAndEvidence(
        SqliteConnection connection,
        int index,
        string axisOrder,
        string unit,
        string? validatorVersion = null)
    {
        var assetId = $"asset-{index}";
        using (var asset = connection.CreateCommand())
        {
            asset.CommandText = "INSERT INTO core_asset (project_id, asset_id) VALUES ('project', $asset);";
            asset.Parameters.AddWithValue("$asset", assetId);
            asset.ExecuteNonQuery();
        }

        using var evidence = connection.CreateCommand();
        evidence.CommandText = """
            INSERT INTO core_asset_geometry_validation (
                project_id, asset_id, content_hash, byte_length, envelope_schema_id,
                envelope_schema_version, geometry_family, dimension, axis_order, unit,
                coordinate_precision_profile_id, spatial_reference_id, validator_version,
                validated_at_utc_ms
            ) VALUES (
                'project', $asset, 'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa',
                1, 'worldview.geometry-json', 1, 'point', 2, $axis, $unit,
                'profile', 'spatial-reference', $version, 1
            );
            """;
        evidence.Parameters.AddWithValue("$asset", assetId);
        evidence.Parameters.AddWithValue("$axis", axisOrder);
        evidence.Parameters.AddWithValue("$unit", unit);
        evidence.Parameters.AddWithValue("$version", validatorVersion ?? AssetEnvelopeValidationRules.ValidatorVersion);
        evidence.ExecuteNonQuery();
        return true;
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
