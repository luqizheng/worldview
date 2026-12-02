using System;
using WorldView.Domain.Persistence;

namespace WorldView.Domain.Maps;

/// <summary>
/// Registers immutable project-scoped Spatial Reference definitions. Production registration is
/// never an adoption path (Ownership V1 §11.1/§24): a candidate with a non-null precision profile
/// is rejected — the only production profile-installation path is the atomic Profile Adoption
/// transaction behind <see cref="MapSpatialReferenceService.AdoptDefinition"/>.
/// </summary>
public static class SpatialReferenceService
{
    public static SpatialReferenceDefinitionRecord RegisterDefinition(
        ICoreDomainDatabase database,
        SpatialReferenceDefinitionRecord candidate)
    {
        ArgumentNullException.ThrowIfNull(database);
        if (candidate.PrecisionProfile is not null)
            throw new CoreDomainConflictException(
                "RegisterDefinition 不接受 Precision Profile；Precision Profile 只能通过 MapSpatialReferenceService.AdoptDefinition 的原子 Adoption 事务安装（Ownership V1 §11/§24）。");

        var definition = SpatialReferenceRules.Create(candidate);
        if (database.FindProject(definition.ProjectId) is null)
            throw new CoreDomainConflictException(
                $"Project {definition.ProjectId:D} does not exist; Spatial Reference cannot be registered.");

        database.InsertSpatialReferenceDefinition(definition);
        return definition;
    }

    public static SpatialReferenceDefinitionRecord? FindDefinition(
        ICoreDomainDatabase database,
        Guid projectId,
        string spatialReferenceId)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentException.ThrowIfNullOrWhiteSpace(spatialReferenceId);
        var definition = database.FindSpatialReferenceDefinition(projectId, spatialReferenceId);
        return definition is null ? null : SpatialReferenceRules.Validate(definition);
    }
}
