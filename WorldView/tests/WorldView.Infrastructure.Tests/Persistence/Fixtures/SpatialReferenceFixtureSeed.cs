using System;
using Microsoft.Data.Sqlite;
using WorldView.Domain.Maps;
using WorldView.Domain.Persistence;
using WorldView.Infrastructure.Persistence;

namespace WorldView.Infrastructure.Tests.Persistence.Fixtures;

/// <summary>
/// Ownership V1 §11.1(5)/§24(5) 的唯一例外：测试程序集内部的 fixture seeding，仅作用于
/// 隔离的 SQLite 测试库。经原始 SQL 写入（可能 profile-bearing 的）定义行与 Map 绑定行，
/// 不在任何生产端口/服务上暴露等价能力；此类 fixture 行同样无法经任何生产操作绑定
/// （<c>BindMapSpatialReference</c> 独立拒绝 profile-bearing 目标）。r10 之前通过
/// RegisterDefinition + BindInitial 完成的历史 fixture 布线一律改走本帮助类。
/// </summary>
internal static class SpatialReferenceFixtureSeed
{
    /// <summary>按 Ownership V1 §3 的不可变行形状插入一条 Spatial Reference 定义。</summary>
    public static SpatialReferenceDefinitionRecord SeedDefinition(
        SqliteConnectionAccess access,
        SpatialReferenceDefinitionRecord candidate)
    {
        ArgumentNullException.ThrowIfNull(access);
        // Create 计算权威指纹并规范化 JSON 字段——fixture 行与生产行满足同一行内契约，
        // 读路径（MapSpatialReference + SpatialReferenceRules.Validate）原样可用。
        var definition = SpatialReferenceRules.Create(candidate);
        access.Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO core_spatial_reference (
                    project_id, spatial_reference_id, definition_version, reference_kind,
                    coordinate_unit, axis_order, dimension, valid_domain_json, wrap_behavior,
                    vertical_reference_id, precision_profile_id, precision_profile_version,
                    precision_coordinate_unit, precision_axis_order, numeric_representation,
                    maximum_absolute_quantization_error, rounding_mode, minimum_authoring_tolerance,
                    smallest_meaningful_feature_size, definition_parameters_json,
                    measurement_capabilities_json, provenance_json, definition_fingerprint,
                    created_at_utc_ms)
                VALUES (
                    $project_id, $spatial_reference_id, $definition_version, $reference_kind,
                    $coordinate_unit, $axis_order, $dimension, $valid_domain_json, $wrap_behavior,
                    $vertical_reference_id, $precision_profile_id, $precision_profile_version,
                    $precision_coordinate_unit, $precision_axis_order, $numeric_representation,
                    $maximum_absolute_quantization_error, $rounding_mode, $minimum_authoring_tolerance,
                    $smallest_meaningful_feature_size, $definition_parameters_json,
                    $measurement_capabilities_json, $provenance_json, $definition_fingerprint,
                    $created_at_utc_ms);
                """;
            command.Parameters.AddWithValue("$project_id", definition.ProjectId.ToString("D"));
            command.Parameters.AddWithValue("$spatial_reference_id", definition.SpatialReferenceId);
            command.Parameters.AddWithValue("$definition_version", definition.DefinitionVersion);
            command.Parameters.AddWithValue("$reference_kind", definition.Kind.ToString());
            command.Parameters.AddWithValue("$coordinate_unit", definition.CoordinateUnit);
            command.Parameters.AddWithValue("$axis_order", definition.AxisOrder.ToString());
            command.Parameters.AddWithValue("$dimension", definition.Dimension);
            command.Parameters.AddWithValue("$valid_domain_json", definition.ValidDomainJson);
            command.Parameters.AddWithValue("$wrap_behavior", definition.WrapBehavior.ToString());
            command.Parameters.AddWithValue("$vertical_reference_id",
                (object?)definition.VerticalReferenceId ?? DBNull.Value);

            var profile = definition.PrecisionProfile;
            command.Parameters.AddWithValue("$precision_profile_id", (object?)profile?.ProfileId ?? DBNull.Value);
            command.Parameters.AddWithValue("$precision_profile_version", (object?)profile?.Version ?? DBNull.Value);
            command.Parameters.AddWithValue("$precision_coordinate_unit", (object?)profile?.CoordinateUnit ?? DBNull.Value);
            command.Parameters.AddWithValue("$precision_axis_order",
                profile is null ? DBNull.Value : profile.AxisOrder.ToString());
            command.Parameters.AddWithValue("$numeric_representation", (object?)profile?.NumericRepresentation ?? DBNull.Value);
            command.Parameters.AddWithValue("$maximum_absolute_quantization_error",
                profile is null ? DBNull.Value : ExactDecimalText.Format(profile.MaximumAbsoluteQuantizationError));
            command.Parameters.AddWithValue("$rounding_mode",
                profile is null ? DBNull.Value : profile.RoundingMode.ToString());
            command.Parameters.AddWithValue("$minimum_authoring_tolerance",
                profile is null ? DBNull.Value : ExactDecimalText.Format(profile.MinimumAuthoringTolerance));
            command.Parameters.AddWithValue("$smallest_meaningful_feature_size",
                profile is null ? DBNull.Value : ExactDecimalText.Format(profile.SmallestMeaningfulFeatureSize));

            command.Parameters.AddWithValue("$definition_parameters_json", definition.DefinitionParametersJson);
            command.Parameters.AddWithValue("$measurement_capabilities_json", definition.MeasurementCapabilitiesJson);
            command.Parameters.AddWithValue("$provenance_json", definition.ProvenanceJson);
            command.Parameters.AddWithValue("$definition_fingerprint", definition.DefinitionFingerprint);
            command.Parameters.AddWithValue("$created_at_utc_ms", definition.CreatedAtUtcMs);
            command.ExecuteNonQuery();
        });
        return definition;
    }

    /// <summary>直接写入 Map 的绑定（fixture 专用；绕过已封闭的生产绑定入口）。</summary>
    public static void SeedBinding(
        SqliteConnectionAccess access,
        Guid projectId,
        Guid mapId,
        string spatialReferenceId,
        long nowUtcMs)
    {
        ArgumentNullException.ThrowIfNull(access);
        ArgumentException.ThrowIfNullOrWhiteSpace(spatialReferenceId);
        access.Execute(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                UPDATE core_map
                SET spatial_reference_id = $spatial_reference_id, updated_at_utc_ms = $updated_at_utc_ms
                WHERE project_id = $project_id AND map_id = $map_id;
                """;
            command.Parameters.AddWithValue("$spatial_reference_id", spatialReferenceId);
            command.Parameters.AddWithValue("$updated_at_utc_ms", nowUtcMs);
            command.Parameters.AddWithValue("$project_id", projectId.ToString("D"));
            command.Parameters.AddWithValue("$map_id", mapId.ToString("D"));
            var updated = command.ExecuteNonQuery();
            if (updated != 1)
            {
                throw new InvalidOperationException(
                    $"Fixture binding seed expected exactly one core_map row, updated {updated}.");
            }
        });
    }
}
