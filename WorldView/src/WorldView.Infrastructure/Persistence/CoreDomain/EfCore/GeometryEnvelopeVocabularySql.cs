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

    /// <summary>
    /// PA-05：证据表的 validator_version 闭集——历史 v1（非授权保留行）+ 当前 v2。
    /// EF model CHECK 与可执行 DDL 使用同一投影，二者不得漂移。
    /// </summary>
    internal static string ValidatorVersionCheck(string columnName) =>
        CreateCheckConstraint(
            columnName,
            new[] { AssetEnvelopeValidationRules.LegacyValidatorVersionV1, AssetEnvelopeValidationRules.ValidatorVersion });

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
