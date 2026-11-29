using Microsoft.EntityFrameworkCore.Migrations;
using WorldView.Domain.Objects;
using WorldView.Infrastructure.Persistence.CoreDomain.EfCore;

#nullable disable

namespace WorldView.Infrastructure.Persistence.CoreDomain.EfCore.Migrations;

/// <summary>
/// FOUNDATION-01B §9 convergence: retires the mutable baseline/member storage and
/// converts existing development data into the immutable revision/cursor model.
/// Executed in three ordered scripts: preparation (preserve + drop mutable storage,
/// rebuild the baseline identity table to its stable shape), revision storage creation
/// (<see cref="CoreDomainInitialSql.CoreMapInitialStateRevisionTablesSql"/>, identical
/// DDL to the interim migration so fresh and existing databases converge on one shape),
/// and backfill (<see cref="CoreDomainInitialSql.CoreMapInitialStateConvergenceBackfillSql"/>).
/// The backfill fingerprint for a Map without a preserved baseline must match the SQL's
/// default <c>baseline_schema_version = 1</c>: the empty revision-zero constant is computed
/// with the v1 composition (FOUNDATION-01C-CLOSURE — since the read path re-derives the
/// fingerprint from the row's own stored version, a v2-constant/v1-version combination
/// would be rejected as data corruption).
/// </summary>
public partial class _20261128042050_CoreMapInitialStateConvergence : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(CoreDomainInitialSql.CoreMapInitialStateConvergencePreparationSql);
        migrationBuilder.Sql(CoreDomainInitialSql.CoreMapInitialStateRevisionTablesSql);
        migrationBuilder.Sql(string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            CoreDomainInitialSql.CoreMapInitialStateConvergenceBackfillSql,
            InitialStateFingerprint.Compute(MapInitialStateService.LegacyV1BaselineSchemaVersion, [])));
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        throw new NotSupportedException(
            "WorldView 1.0 schema is forward-only. Recreate an unreleased development database instead of downgrading.");
    }
}
