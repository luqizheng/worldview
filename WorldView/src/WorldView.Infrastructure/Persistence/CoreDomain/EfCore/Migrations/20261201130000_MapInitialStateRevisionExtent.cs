using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorldView.Infrastructure.Persistence.CoreDomain.EfCore.Migrations;

/// <summary>
/// Adds exact invariant-decimal Map Extent coordinates to immutable Initial State revisions.
/// SQLite ALTER TABLE ADD COLUMN is used deliberately so the existing revision immutability
/// triggers and all revision/member rows remain in place; the final column carries the
/// row-wide CHECK constraints after all four coordinate columns exist.
/// </summary>
public partial class _20261201130000_MapInitialStateRevisionExtent : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("ALTER TABLE core_map_initial_state_revision ADD COLUMN extent_min_x TEXT NULL;");
        migrationBuilder.Sql("ALTER TABLE core_map_initial_state_revision ADD COLUMN extent_min_y TEXT NULL;");
        migrationBuilder.Sql("ALTER TABLE core_map_initial_state_revision ADD COLUMN extent_max_x TEXT NULL;");
        migrationBuilder.Sql(
            "ALTER TABLE core_map_initial_state_revision ADD COLUMN extent_max_y TEXT NULL "
            + "CONSTRAINT CK_core_map_initial_state_revision_extent_pair CHECK ("
            + "(extent_min_x IS NULL AND extent_min_y IS NULL AND extent_max_x IS NULL AND extent_max_y IS NULL) "
            + "OR (extent_min_x IS NOT NULL AND extent_min_y IS NOT NULL AND extent_max_x IS NOT NULL AND extent_max_y IS NOT NULL)) "
            + "CONSTRAINT CK_core_map_initial_state_revision_extent_version CHECK ("
            + "(baseline_schema_version IN (1, 2) AND extent_min_x IS NULL AND extent_min_y IS NULL AND extent_max_x IS NULL AND extent_max_y IS NULL) "
            + "OR (baseline_schema_version = 3 AND extent_min_x IS NOT NULL AND extent_min_y IS NOT NULL AND extent_max_x IS NOT NULL AND extent_max_y IS NOT NULL)) "
            + "CONSTRAINT CK_core_map_initial_state_revision_schema_version CHECK (baseline_schema_version IN (1, 2, 3));");
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException(
            "MAP-EXTENT-01 migrations are forward-only; extent is part of immutable revision content.");
}
