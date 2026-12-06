using System;

namespace WorldView.Presentation.Projection;

/// <summary>
/// Exact Domain-space coordinate paired with the authoritative Spatial Reference identity.
/// The constructor is internal: production instances are created only from validated geometry
/// inside the Presentation projection pipeline.
/// </summary>
internal readonly record struct DomainCoordinate
{
    internal DomainCoordinate(decimal x, decimal y, string spatialReferenceId)
    {
        if (string.IsNullOrWhiteSpace(spatialReferenceId))
            throw new ArgumentException("Domain coordinate requires a Spatial Reference identity.", nameof(spatialReferenceId));
        X = x;
        Y = y;
        SpatialReferenceId = spatialReferenceId;
    }

    internal decimal X { get; }
    internal decimal Y { get; }
    internal string SpatialReferenceId { get; }
}
