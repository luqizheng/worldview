using System;
using WorldView.Domain.Geometry;

namespace WorldView.Application.Abstractions;

/// <summary>One Asset whose real bytes passed hash/length and exact geometry-envelope validation.</summary>
public sealed record MapSceneLoadedGeometryAsset
{
    internal MapSceneLoadedGeometryAsset(
        Guid objectIdentityId,
        string typeKey,
        MapSceneGeometryAssetDescriptor descriptor,
        ValidatedGeometryAsset validatedGeometry)
    {
        ObjectIdentityId = objectIdentityId;
        TypeKey = typeKey;
        Descriptor = descriptor;
        ValidatedGeometry = validatedGeometry;
    }

    public Guid ObjectIdentityId { get; }
    public string TypeKey { get; }
    public MapSceneGeometryAssetDescriptor Descriptor { get; }
    public ValidatedGeometryAsset ValidatedGeometry { get; }
}
