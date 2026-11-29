using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorldView.Infrastructure.Persistence.CoreDomain.EfCore.Migrations;

/// <summary>
/// FOUNDATION-01C-R2 / R2.1: create the immutable geometry envelope validation evidence table.
///
/// The table is created from the repository's explicit SQLite DDL rather than from generated
/// <c>CreateTable</c> calls, because the provider cannot express the CHECK vocabulary, the
/// composite foreign key to <c>core_asset</c> and the write-once triggers through the EF model.
/// The DDL is a single forward-only statement batch; there is no downgrade path (evidence is
/// immutable domain data, and dropping it would silently revoke publication authority).
/// </summary>
public partial class _20261129014816_CoreAssetGeometryValidation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(CoreDomainInitialSql.CoreAssetGeometryValidationTableSql);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException(
            "FOUNDATION-01C migrations are forward-only: core_asset_geometry_validation evidence is immutable and cannot be dropped.");
}
