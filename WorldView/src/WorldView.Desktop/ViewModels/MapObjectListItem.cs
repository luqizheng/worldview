using System;

namespace WorldView.Desktop.ViewModels;

/// <summary>One row in the Map Editor content/navigation panel.</summary>
public sealed record MapObjectListItem(
    Guid ObjectIdentityId,
    string Name,
    string TypeKey,
    string TypeBadge,
    string TypeLabel,
    bool IsPoint);