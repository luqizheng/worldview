using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorldView.Infrastructure.Persistence.CoreDomain.EfCore.Migrations;

/// <summary>
/// FOUNDATION-01C-R2 §4: immutable Asset geometry envelope validation evidence. Additive only —
/// no existing core_asset / revision / member / link row is rewritten, and no backfill is
/// attempted: an Asset published before R2 simply has no evidence and therefore stays closed to
/// formal geometry publication until it is re-validated.
/// </summary>
public partial class _20261129012212_CoreAssetGeometryValidation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(CoreDomainInitialSql.CoreAssetGeometryValidationTableSql);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        throw new NotSupportedException(
            "WorldView 1.0 schema is forward-only. Recreate an unreleased development database instead of downgrading.");
    }
}
