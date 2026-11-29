using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorldView.Infrastructure.Persistence.CoreDomain.EfCore.Migrations;

/// <summary>
/// FOUNDATION-01C §3.2 additive migration: the revision-scoped typed Geometry Asset link table,
/// its composite FKs (exact revision member + same-Project Core Asset), unique key, indexes and
/// immutability triggers. It does not rewrite any committed v1 revision/member/fingerprint/
/// operation payload and carries no backfill (existing revisions have an empty geometry-link set).
/// </summary>
public partial class _20261128172603_CoreMapInitialStateRevisionAssets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(CoreDomainInitialSql.CoreMapInitialStateRevisionAssetTableSql);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        throw new NotSupportedException(
            "WorldView 1.0 schema is forward-only. Recreate an unreleased development database instead of downgrading.");
    }
}
