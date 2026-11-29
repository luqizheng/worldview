using System;
using System.Collections.Generic;
using System.Linq;
using WorldView.Domain.Geometry;

namespace WorldView.Infrastructure.Persistence.CoreDomain.EfCore;

/// <summary>
/// One vocabulary-to-SQL projection for the geometry envelope validator's closed sets.
/// EF model checks and the executable SQLite migration DDL must use these same values.
/// The migration snapshot remains a frozen historical artifact and is guarded by model-diff tests.
/// </summary>
internal static class GeometryEnvelopeVocabularySql
{
    internal static string AxisOrderCheck(string columnName) =>
        CreateCheckConstraint(columnName, GeometryAssetEnvelope.SupportedAxisOrders);

    internal static string UnitCheck(string columnName) =>
        CreateCheckConstraint(columnName, GeometryAssetEnvelope.SupportedUnits);

    internal static string CreateCheckConstraint(string columnName, IEnumerable<string> values)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(columnName);
        ArgumentNullException.ThrowIfNull(values);

        var literals = values
            .OrderBy(value => value, StringComparer.Ordinal)
            .Select(ToSqlLiteral)
            .ToArray();

        if (literals.Length == 0)
        {
            throw new InvalidOperationException("A persisted vocabulary CHECK cannot be empty.");
        }

        return literals.Length == 1
            ? $"{columnName} = {literals[0]}"
            : $"{columnName} IN ({string.Join(", ", literals)})";
    }

    private static string ToSqlLiteral(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        return "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
    }
}
