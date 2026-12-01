using Microsoft.EntityFrameworkCore.Migrations;
using WorldView.Infrastructure.Persistence.CoreDomain.EfCore;

#nullable disable

namespace WorldView.Infrastructure.Persistence.CoreDomain.EfCore.Migrations;

/// <summary>
/// PROFILE-ADOPTION-01 PA-05: re-keys the immutable geometry envelope validation evidence by
/// (project_id, asset_id, validator_version) and freezes the validator-version vocabulary to
/// the v1 (historical, non-authorizing) + v2 (current) pair. SQLite cannot alter a primary key
/// in place, so this is an explicit rebuild: every existing row is copied verbatim, the old
/// table (and its immutability triggers, dropped with it) is replaced, and the index plus the
/// two immutability triggers are recreated with identical semantics. Old rows are never
/// updated or deleted; they simply stop authorizing publication because current reads select
/// only the supported validator version.
/// </summary>
public partial class _20261201190728_AssetGeometryValidationEvidenceVersion : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql($"""
            CREATE TABLE core_asset_geometry_validation_evidence_version (
                project_id                      TEXT    NOT NULL,
                asset_id                        TEXT    NOT NULL,
                content_hash                    TEXT    NOT NULL CHECK (length(content_hash) = 64 AND content_hash NOT GLOB '*[^0-9a-f]*'),
                byte_length                     INTEGER NOT NULL CHECK (byte_length >= 0),
                envelope_schema_id              TEXT    NOT NULL CHECK (envelope_schema_id = 'worldview.geometry-json'),
                envelope_schema_version         INTEGER NOT NULL CHECK (envelope_schema_version IN (1)),
                geometry_family                 TEXT    NOT NULL CHECK (geometry_family IN ('point', 'line_string', 'polygon', 'multi_point', 'multi_line_string', 'multi_polygon', 'curve')),
                dimension                       INTEGER NOT NULL CHECK (dimension = 2),
                axis_order                      TEXT    NOT NULL CHECK ({GeometryEnvelopeVocabularySql.AxisOrderCheck("axis_order")}),
                unit                            TEXT    NOT NULL CHECK ({GeometryEnvelopeVocabularySql.UnitCheck("unit")}),
                coordinate_precision_profile_id TEXT    NOT NULL CHECK (length(coordinate_precision_profile_id) > 0),
                spatial_reference_id            TEXT    NOT NULL CHECK (length(spatial_reference_id) > 0),
                validator_version               TEXT    NOT NULL CHECK ({GeometryEnvelopeVocabularySql.ValidatorVersionCheck("validator_version")}),
                validated_at_utc_ms             INTEGER NOT NULL,
                PRIMARY KEY (project_id, asset_id, validator_version),
                FOREIGN KEY (project_id, asset_id) REFERENCES core_asset (project_id, asset_id)
            );

            INSERT INTO core_asset_geometry_validation_evidence_version
                (project_id, asset_id, content_hash, byte_length, envelope_schema_id,
                 envelope_schema_version, geometry_family, dimension, axis_order, unit,
                 coordinate_precision_profile_id, spatial_reference_id, validator_version,
                 validated_at_utc_ms)
            SELECT project_id, asset_id, content_hash, byte_length, envelope_schema_id,
                   envelope_schema_version, geometry_family, dimension, axis_order, unit,
                   coordinate_precision_profile_id, spatial_reference_id, validator_version,
                   validated_at_utc_ms
            FROM core_asset_geometry_validation;

            DROP TABLE core_asset_geometry_validation;

            ALTER TABLE core_asset_geometry_validation_evidence_version
                RENAME TO core_asset_geometry_validation;

            CREATE INDEX IX_core_asset_geometry_validation_project_id_content_hash
                ON core_asset_geometry_validation (project_id, content_hash);

            CREATE TRIGGER trg_core_asset_geometry_validation_no_update BEFORE UPDATE ON core_asset_geometry_validation
            BEGIN SELECT RAISE(ABORT, 'asset envelope validation evidence is immutable'); END;
            CREATE TRIGGER trg_core_asset_geometry_validation_no_delete BEFORE DELETE ON core_asset_geometry_validation
            BEGIN SELECT RAISE(ABORT, 'asset envelope validation evidence is immutable'); END;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException(
            "PROFILE-ADOPTION-01 migrations are forward-only; the evidence-version key is part of immutable evidence identity.");
}
