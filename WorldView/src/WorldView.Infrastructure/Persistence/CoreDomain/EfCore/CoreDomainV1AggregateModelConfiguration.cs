using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WorldView.Infrastructure.Persistence.CoreDomain.EfCore;

/// <summary>
/// Explicit relational mappings for the Core Domain aggregates that were previously
/// represented only by SQLite DDL. Column names are already snake_case on storage shapes.
/// Database-only CHECK/trigger invariants remain authored by the initial migration.
/// </summary>
internal static class CoreDomainV1AggregateModelConfiguration
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        ConfigureInitialStateRevisionModel(modelBuilder);

        modelBuilder.Entity<CoreHistoryEntity>(e =>
        {
            ConfigureGuidText(e);
            e.ToTable("core_history", t =>
            {
                t.HasCheckConstraint("CK_core_history_kind", "history_kind IN ('map_root', 'branch_owned')");
                t.HasCheckConstraint("CK_core_history_owner_kind",
                    "(history_kind = 'map_root' AND owner_map_id IS NOT NULL) OR (history_kind = 'branch_owned' AND owner_map_id IS NULL)");
            });
            e.HasKey(x => x.history_id);
            e.HasAlternateKey(x => new { x.project_id, x.history_id });
            e.HasIndex(x => new { x.project_id, x.owner_map_id }).IsUnique();
            e.Property(x => x.history_id).HasColumnType("TEXT");
            e.Property(x => x.project_id).HasColumnType("TEXT");
            e.Property(x => x.history_kind).HasColumnType("TEXT");
            e.Property(x => x.owner_map_id).HasColumnType("TEXT");
            e.HasOne<CoreProjectEntity>().WithMany().HasForeignKey(x => x.project_id).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<CoreMapEntity>().WithMany().HasForeignKey(x => new { x.project_id, x.owner_map_id })
                .HasPrincipalKey(x => new { x.ProjectId, x.MapId }).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<CoreBranchEntity>(e =>
        {
            ConfigureGuidText(e);
            e.ToTable("core_branch", t =>
            {
                t.HasCheckConstraint("CK_core_branch_parent_time", "parent_day_number >= 0 AND parent_offset_seconds BETWEEN 0 AND 86399");
                t.HasCheckConstraint("CK_core_branch_distinct_histories", "parent_history_id <> own_history_id");
            });
            e.HasKey(x => x.branch_id);
            e.HasAlternateKey(x => new { x.project_id, x.branch_id });
            e.HasAlternateKey(x => new { x.project_id, x.own_history_id });
            e.HasOne<CoreProjectEntity>().WithMany().HasForeignKey(x => x.project_id).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<CoreHistoryEntity>().WithMany().HasForeignKey(x => new { x.project_id, x.parent_history_id })
                .HasPrincipalKey(x => new { x.project_id, x.history_id }).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<CoreHistoryEntity>().WithMany().HasForeignKey(x => new { x.project_id, x.own_history_id })
                .HasPrincipalKey(x => new { x.project_id, x.history_id }).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<CoreCalendarEntity>(e =>
        {
            ConfigureGuidText(e);
            e.ToTable("core_calendar", t => t.HasCheckConstraint("CK_core_calendar_role", "calendar_role IN ('default', 'auxiliary')"));
            e.HasKey(x => x.calendar_id);
            e.HasAlternateKey(x => new { x.project_id, x.calendar_id });
            e.HasAlternateKey(x => new { x.project_id, x.map_id, x.calendar_id });
            e.HasIndex(x => new { x.project_id, x.map_id }).IsUnique()
                .HasFilter("calendar_role = 'default'").HasDatabaseName("ux_core_calendar_default_per_map");
            e.HasOne<CoreMapEntity>().WithMany().HasForeignKey(x => new { x.project_id, x.map_id })
                .HasPrincipalKey(x => new { x.ProjectId, x.MapId }).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<CoreCalendarConfigurationEntity>(e =>
        {
            ConfigureGuidText(e);
            e.ToTable("core_calendar_configuration", t =>
            {
                t.HasCheckConstraint("CK_core_calendar_configuration_origin",
                    "(configuration_origin = 'user_created' AND source_command_id IS NULL) OR (configuration_origin = 'command_managed' AND source_command_id IS NOT NULL)");
                t.HasCheckConstraint("CK_core_calendar_configuration_until_pair",
                    "(effective_until_day_number IS NULL AND effective_until_offset_seconds IS NULL) OR (effective_until_day_number IS NOT NULL AND effective_until_offset_seconds IS NOT NULL)");
                t.HasCheckConstraint("CK_core_calendar_configuration_from",
                    "effective_from_day_number >= 0 AND effective_from_offset_seconds BETWEEN 0 AND 86399");
                t.HasCheckConstraint("CK_core_calendar_configuration_until",
                    "effective_until_day_number IS NULL OR (effective_until_day_number >= 0 AND effective_until_offset_seconds BETWEEN 0 AND 86399)");
            });
            e.HasKey(x => x.calendar_configuration_id);
            e.HasAlternateKey(x => new { x.project_id, x.calendar_configuration_id });
            e.HasAlternateKey(x => new { x.project_id, x.map_id, x.calendar_id, x.owner_history_id, x.effective_from_day_number, x.effective_from_offset_seconds });
            e.HasOne<CoreCalendarEntity>().WithMany()
                .HasForeignKey(x => new { x.project_id, x.map_id, x.calendar_id })
                .HasPrincipalKey(x => new { x.project_id, x.map_id, x.calendar_id }).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<CoreHistoryEntity>().WithMany()
                .HasForeignKey(x => new { x.project_id, x.owner_history_id })
                .HasPrincipalKey(x => new { x.project_id, x.history_id }).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<CoreObjectTypeEntity>(e =>
        {
            ConfigureGuidText(e);
            e.ToTable("core_object_type", t => t.HasCheckConstraint("CK_core_object_type_allocatable", "allocatable IN (0, 1)"));
            e.HasKey(x => x.object_type_id);
            e.HasAlternateKey(x => new { x.project_id, x.object_type_id });
            e.HasAlternateKey(x => new { x.project_id, x.type_key });
            e.HasOne<CoreProjectEntity>().WithMany().HasForeignKey(x => x.project_id).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<CoreObjectEntity>(e =>
        {
            ConfigureGuidText(e);
            e.ToTable("core_object", t =>
            {
                t.HasCheckConstraint("CK_core_object_scope", "sharing_scope IN ('project_shared', 'map_local')");
                t.HasCheckConstraint("CK_core_object_lifecycle", "lifecycle_status IN ('draft', 'active', 'abandoned', 'retired')");
                t.HasCheckConstraint("CK_core_object_scope_owner",
                    "(sharing_scope = 'project_shared' AND owner_map_id IS NULL) OR (sharing_scope = 'map_local' AND owner_map_id IS NOT NULL)");
            });
            e.HasKey(x => x.object_identity_id);
            e.HasAlternateKey(x => new { x.project_id, x.object_identity_id });
            e.HasAlternateKey(x => new { x.project_id, x.object_type_id, x.object_identity_id });
            e.HasOne<CoreProjectEntity>().WithMany().HasForeignKey(x => x.project_id).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<CoreObjectTypeEntity>().WithMany()
                .HasForeignKey(x => new { x.project_id, x.object_type_id })
                .HasPrincipalKey(x => new { x.project_id, x.object_type_id }).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<CoreMapEntity>().WithMany()
                .HasForeignKey(x => new { x.project_id, x.owner_map_id })
                .HasPrincipalKey(x => new { x.ProjectId, x.MapId }).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<CoreObjectDefinitionEntity>(e =>
        {
            ConfigureGuidText(e);
            e.ToTable("core_object_definition");
            e.HasKey(x => new { x.project_id, x.object_identity_id });
            e.HasOne<CoreObjectEntity>().WithMany()
                .HasForeignKey(x => new { x.project_id, x.object_identity_id })
                .HasPrincipalKey(x => new { x.project_id, x.object_identity_id }).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<CoreObjectIdAllocatorEntity>(e =>
        {
            ConfigureGuidText(e);
            e.ToTable("core_object_id_allocator", t => t.HasCheckConstraint("CK_core_object_id_allocator_sequence", "next_sequence >= 1"));
            e.HasKey(x => new { x.project_id, x.object_type_id });
            e.HasOne<CoreObjectTypeEntity>().WithMany()
                .HasForeignKey(x => new { x.project_id, x.object_type_id })
                .HasPrincipalKey(x => new { x.project_id, x.object_type_id }).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<CoreObjectIdReservationEntity>(e =>
        {
            ConfigureGuidText(e);
            e.ToTable("core_object_id_reservation", t =>
            {
                t.HasCheckConstraint("CK_core_object_id_reservation_sequence", "allocated_sequence >= 1");
                t.HasCheckConstraint("CK_core_object_id_reservation_state",
                    "(reservation_state = 'Reserved' AND object_identity_id IS NULL) OR (reservation_state IN ('Bound', 'Inserted') AND object_identity_id IS NOT NULL) OR reservation_state = 'Abandoned'");
                t.HasCheckConstraint("CK_core_object_id_reservation_abandon_reason", "abandon_reason IS NULL OR reservation_state = 'Abandoned'");
            });
            e.HasKey(x => x.reservation_id);
            e.HasAlternateKey(x => new { x.project_id, x.reservation_id });
            e.HasAlternateKey(x => new { x.project_id, x.object_type_id, x.allocated_sequence });
            e.HasAlternateKey(x => new { x.project_id, x.object_type_id, x.allocated_id_value });
            e.HasIndex(x => new { x.project_id, x.request_key }).IsUnique();
            e.HasIndex(x => new { x.project_id, x.object_type_id, x.object_identity_id }).IsUnique();
            e.HasOne<CoreProjectEntity>().WithMany().HasForeignKey(x => x.project_id).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<CoreObjectTypeEntity>().WithMany()
                .HasForeignKey(x => new { x.project_id, x.object_type_id })
                .HasPrincipalKey(x => new { x.project_id, x.object_type_id }).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<CoreObjectEntity>().WithMany()
                .HasForeignKey(x => new { x.project_id, x.object_type_id, x.object_identity_id })
                .HasPrincipalKey(x => new { x.project_id, x.object_type_id, x.object_identity_id }).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<CoreMapObjectRefEntity>(e =>
        {
            ConfigureGuidText(e);
            e.ToTable("core_map_object_ref");
            e.HasKey(x => x.map_object_ref_id);
            e.HasAlternateKey(x => new { x.project_id, x.map_object_ref_id });
            e.HasAlternateKey(x => new { x.project_id, x.map_id, x.object_identity_id });
            e.HasOne<CoreMapEntity>().WithMany().HasForeignKey(x => new { x.project_id, x.map_id })
                .HasPrincipalKey(x => new { x.ProjectId, x.MapId }).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<CoreObjectEntity>().WithMany().HasForeignKey(x => new { x.project_id, x.object_identity_id })
                .HasPrincipalKey(x => new { x.project_id, x.object_identity_id }).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<CoreMapInitialStateEntity>(e =>
        {
            ConfigureGuidText(e);
            e.ToTable("core_map_initial_state");
            e.HasKey(x => x.initial_state_id);
            e.HasAlternateKey(x => new { x.project_id, x.initial_state_id });
            e.HasAlternateKey(x => new { x.project_id, x.map_id, x.initial_state_id });
            e.HasAlternateKey(x => new { x.project_id, x.map_id });
            e.HasOne<CoreMapEntity>().WithMany().HasForeignKey(x => new { x.project_id, x.map_id })
                .HasPrincipalKey(x => new { x.ProjectId, x.MapId }).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<CoreObjectDefinitionAssetEntity>(e =>
        {
            ConfigureGuidText(e);
            e.ToTable("core_object_definition_asset");
            e.HasKey(x => x.object_definition_asset_id);
            e.HasAlternateKey(x => new { x.project_id, x.object_definition_asset_id });
            e.HasAlternateKey(x => new { x.project_id, x.object_identity_id, x.asset_id, x.role });
            e.HasOne<CoreProjectEntity>().WithMany().HasForeignKey(x => x.project_id).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<CoreObjectEntity>().WithMany()
                .HasForeignKey(x => new { x.project_id, x.object_identity_id })
                .HasPrincipalKey(x => new { x.project_id, x.object_identity_id }).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<CoreAssetEntity>().WithMany()
                .HasForeignKey(x => new { x.project_id, x.asset_id })
                .HasPrincipalKey(x => new { x.ProjectId, x.AssetId }).OnDelete(DeleteBehavior.NoAction);
        });
    }


    private static void ConfigureInitialStateRevisionModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CoreMapInitialStateRevisionEntity>(e =>
        {
            ConfigureGuidText(e);
            e.ToTable("core_map_initial_state_revision", t =>
            {
                t.HasCheckConstraint("CK_core_map_initial_state_revision_number", "revision_number >= 0");
                t.HasCheckConstraint("CK_core_map_initial_state_revision_fingerprint",
                    "length(content_fingerprint) = 64 AND content_fingerprint NOT GLOB '*[^0-9a-f]*'");
                t.HasCheckConstraint("CK_core_map_initial_state_revision_operation_pair",
                    "(operation_kind IS NULL AND operation_payload_json IS NULL) OR (operation_kind IS NOT NULL AND operation_payload_json IS NOT NULL)");
                t.HasCheckConstraint("CK_core_map_initial_state_revision_root",
                    "(revision_number = 0 AND parent_revision_id IS NULL AND operation_kind IS NULL) OR (revision_number > 0 AND parent_revision_id IS NOT NULL AND operation_kind IS NOT NULL)");
                t.HasCheckConstraint("CK_core_map_initial_state_revision_extent_pair",
                    "(extent_min_x IS NULL AND extent_min_y IS NULL AND extent_max_x IS NULL AND extent_max_y IS NULL) OR (extent_min_x IS NOT NULL AND extent_min_y IS NOT NULL AND extent_max_x IS NOT NULL AND extent_max_y IS NOT NULL)");
                t.HasCheckConstraint("CK_core_map_initial_state_revision_extent_version",
                    "(baseline_schema_version IN (1, 2) AND extent_min_x IS NULL AND extent_min_y IS NULL AND extent_max_x IS NULL AND extent_max_y IS NULL) OR (baseline_schema_version = 3 AND extent_min_x IS NOT NULL AND extent_min_y IS NOT NULL AND extent_max_x IS NOT NULL AND extent_max_y IS NOT NULL)");
                t.HasCheckConstraint("CK_core_map_initial_state_revision_schema_version",
                    "baseline_schema_version IN (1, 2, 3)");
            });
            e.HasKey(x => x.revision_id);
            e.HasAlternateKey(x => new { x.project_id, x.map_id, x.initial_state_id, x.revision_id });
            e.HasAlternateKey(x => new { x.project_id, x.map_id, x.initial_state_id, x.revision_number });
            e.HasOne<CoreMapInitialStateEntity>().WithMany()
                .HasForeignKey(x => new { x.project_id, x.map_id, x.initial_state_id })
                .HasPrincipalKey(x => new { x.project_id, x.map_id, x.initial_state_id })
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne<CoreMapInitialStateRevisionEntity>().WithMany()
                .HasForeignKey(x => new { x.project_id, x.map_id, x.initial_state_id, x.parent_revision_id })
                .HasPrincipalKey(x => new { x.project_id, x.map_id, x.initial_state_id, x.revision_id })
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<CoreMapInitialStateRevisionMemberEntity>(e =>
        {
            ConfigureGuidText(e);
            e.ToTable("core_map_initial_state_revision_member", t =>
                t.HasCheckConstraint("CK_core_map_initial_state_revision_member_placement_pair",
                    "(initial_placement_payload_json IS NULL AND initial_placement_schema_version IS NULL) OR (initial_placement_payload_json IS NOT NULL AND initial_placement_schema_version IS NOT NULL)"));
            e.HasKey(x => new { x.revision_id, x.object_identity_id });
            // 01C §3.2: principal for the exact revision-member FK of the typed Asset link.
            e.HasAlternateKey(x => new { x.project_id, x.map_id, x.initial_state_id, x.revision_id, x.object_identity_id });
            e.HasOne<CoreMapInitialStateRevisionEntity>().WithMany()
                .HasForeignKey(x => new { x.project_id, x.map_id, x.initial_state_id, x.revision_id })
                .HasPrincipalKey(x => new { x.project_id, x.map_id, x.initial_state_id, x.revision_id })
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne<CoreMapObjectRefEntity>().WithMany()
                .HasForeignKey(x => new { x.project_id, x.map_id, x.object_identity_id })
                .HasPrincipalKey(x => new { x.project_id, x.map_id, x.object_identity_id })
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne<CoreObjectEntity>().WithMany()
                .HasForeignKey(x => new { x.project_id, x.object_identity_id })
                .HasPrincipalKey(x => new { x.project_id, x.object_identity_id })
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<CoreMapInitialStateRevisionAssetEntity>(e =>
        {
            ConfigureGuidText(e);
            e.ToTable("core_map_initial_state_revision_asset", t =>
            {
                t.HasCheckConstraint("CK_core_map_initial_state_revision_asset_role",
                    "geometry_role IN ('location', 'centerline', 'extent')");
            });
            e.HasKey(x => x.revision_asset_id);
            e.HasAlternateKey(x => new { x.project_id, x.revision_asset_id });
            // revision + Object identity + component identity uniqueness (§3.2); component
            // identity is per-Owner so the same GUID under two Objects is legal.
            e.HasAlternateKey(x => new { x.revision_id, x.object_identity_id, x.geometry_component_id });
            e.HasOne<CoreMapInitialStateRevisionMemberEntity>().WithMany()
                .HasForeignKey(x => new { x.project_id, x.map_id, x.initial_state_id, x.revision_id, x.object_identity_id })
                .HasPrincipalKey(x => new { x.project_id, x.map_id, x.initial_state_id, x.revision_id, x.object_identity_id })
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne<CoreAssetEntity>().WithMany()
                .HasForeignKey(x => new { x.project_id, x.asset_id })
                .HasPrincipalKey(x => new { x.ProjectId, x.AssetId })
                .OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => new { x.project_id, x.map_id, x.initial_state_id, x.revision_id });
            e.HasIndex(x => new { x.project_id, x.asset_id });
        });

        modelBuilder.Entity<CoreAssetEnvelopeValidationEntity>(e =>
        {
            ConfigureGuidText(e);
            e.ToTable("core_asset_geometry_validation", t =>
            {
                t.HasCheckConstraint("CK_core_asset_geometry_validation_hash",
                    "length(content_hash) = 64 AND content_hash NOT GLOB '*[^0-9a-f]*'");
                t.HasCheckConstraint("CK_core_asset_geometry_validation_byte_length", "byte_length >= 0");
                t.HasCheckConstraint("CK_core_asset_geometry_validation_schema_id",
                    "envelope_schema_id = 'worldview.geometry-json'");
                t.HasCheckConstraint("CK_core_asset_geometry_validation_schema_version",
                    "envelope_schema_version IN (1)");
                t.HasCheckConstraint("CK_core_asset_geometry_validation_family",
                    "geometry_family IN ('point', 'line_string', 'polygon', 'multi_point', 'multi_line_string', 'multi_polygon', 'curve')");
                t.HasCheckConstraint("CK_core_asset_geometry_validation_dimension", "dimension = 2");
                // FOUNDATION-01C-R2.1: the axis order and the unit are closed vocabularies. They
                // mirror the validator's supported sets exactly; widening either requires a new
                // envelope schema version plus this constraint (they advance together).
                t.HasCheckConstraint("CK_core_asset_geometry_validation_axis_order",
                    GeometryEnvelopeVocabularySql.AxisOrderCheck("axis_order"));
                t.HasCheckConstraint("CK_core_asset_geometry_validation_unit",
                    GeometryEnvelopeVocabularySql.UnitCheck("unit"));
                t.HasCheckConstraint("CK_core_asset_geometry_validation_profile",
                    "length(coordinate_precision_profile_id) > 0");
                t.HasCheckConstraint("CK_core_asset_geometry_validation_spatial_reference",
                    "length(spatial_reference_id) > 0");
                t.HasCheckConstraint("CK_core_asset_geometry_validation_validator",
                    GeometryEnvelopeVocabularySql.ValidatorVersionCheck("validator_version"));
            });
            // PA-05: one immutable evidence row per (Asset, validator version); v1 rows remain
            // as historical non-authorizing evidence, v2 is the only publication authorization.
            e.HasKey(x => new { x.project_id, x.asset_id, x.validator_version });
            e.HasOne<CoreAssetEntity>().WithMany()
                .HasForeignKey(x => new { x.project_id, x.asset_id })
                .HasPrincipalKey(x => new { x.ProjectId, x.AssetId })
                .OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => new { x.project_id, x.content_hash });
        });

        modelBuilder.Entity<CoreMapInitialStateCursorEntity>(e =>
        {
            ConfigureGuidText(e);
            e.ToTable("core_map_initial_state_cursor", t =>
                t.HasCheckConstraint("CK_core_map_initial_state_cursor_version", "cursor_version >= 0"));
            e.HasKey(x => new { x.project_id, x.map_id });
            e.HasOne<CoreMapInitialStateEntity>().WithMany()
                .HasForeignKey(x => new { x.project_id, x.map_id, x.initial_state_id })
                .HasPrincipalKey(x => new { x.project_id, x.map_id, x.initial_state_id })
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne<CoreMapInitialStateRevisionEntity>().WithMany()
                .HasForeignKey(x => new { x.project_id, x.map_id, x.initial_state_id, x.active_revision_id })
                .HasPrincipalKey(x => new { x.project_id, x.map_id, x.initial_state_id, x.revision_id })
                .OnDelete(DeleteBehavior.NoAction);
        });
    }

    private static void ConfigureGuidText<TEntity>(EntityTypeBuilder<TEntity> entity)
        where TEntity : class
    {
        foreach (var property in typeof(TEntity).GetProperties())
        {
            var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            if (type == typeof(Guid))
            {
                entity.Property(property.Name)
                    .HasColumnType("TEXT")
                    .HasConversion(CoreDomainValueConverters.GuidToText);
            }
        }
    }

}
