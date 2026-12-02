using System;
using WorldView.Domain.Geometry;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using Xunit;

namespace WorldView.Domain.Tests.Geometry;

public sealed class InitialStateGeometryMemberValidatorTests
{
    private static readonly Guid ProjectId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static ObjectRecord Identity(
        string typeKey,
        ObjectLifecycleStatus status = ObjectLifecycleStatus.Active,
        long? schemaVersion = null,
        string? semanticsId = null) => new()
    {
        ObjectIdentityId = Guid.NewGuid(),
        ProjectId = ProjectId,
        ObjectTypeId = Guid.NewGuid(),
        ObjectTypeSchemaVersion = schemaVersion ?? BuiltinObjectTypes.DescriptorSchemaVersionFor(typeKey),
        ObjectTypeSemanticsId = semanticsId ?? BuiltinObjectTypes.SemanticsIdFor(typeKey),
        SharingScope = ObjectSharingScope.ProjectShared,
        OwnerMapId = null,
        LifecycleStatus = status,
        CreatedAtUtcMs = 1,
        UpdatedAtUtcMs = 1,
    };

    private static string Membership(string role, string family) =>
        $$"""{"geometry_components":[{"geometry_component_id":"{{Guid.NewGuid():D}}","geometry_role":"{{role}}","geometry_family":"{{family}}","dimension":2,"spatial_reference_id":"scene-test-sr","geometry_schema_version":1,"asset_id":"{{Guid.NewGuid():D}}","content_hash":"{{new string('a', 64)}}"}]}""";

    [Fact]
    public void Validate_AcceptsPinnedPoiWithRequiredLocationManifest()
    {
        var manifests = InitialStateGeometryMemberValidator.Validate(
            Identity("point_of_interest"), "point_of_interest", Membership("location", "point"));

        var manifest = Assert.Single(manifests);
        Assert.Equal("location", manifest.GeometryRole);
        Assert.Equal("point", manifest.GeometryFamily);
    }

    [Fact]
    public void Validate_RejectsRiverReachEvenThoughRawDescriptorDeclaresIt()
    {
        Assert.Throws<CoreDomainConflictException>(() =>
            InitialStateGeometryMemberValidator.Validate(
                Identity("river"), "river", Membership("reach", "line_string")));
    }

    [Fact]
    public void Validate_RejectsUnsupportedObjectTypePin()
    {
        Assert.Throws<CoreDomainConflictException>(() =>
            InitialStateGeometryMemberValidator.Validate(
                Identity("river", schemaVersion: 999), "river", Membership("centerline", "line_string")));
    }

    [Fact]
    public void Validate_RejectsUnknownTypeKey()
    {
        Assert.Throws<CoreDomainConflictException>(() =>
            InitialStateGeometryMemberValidator.Validate(
                Identity("river"), "unknown_type", Membership("centerline", "line_string")));
    }

    [Fact]
    public void Validate_RejectsNonCanonicalTypeKeyBeforeRequiredRoleProjection()
    {
        Assert.Throws<CoreDomainDataException>(() =>
            InitialStateGeometryMemberValidator.Validate(
                Identity("river"), " river ", Membership("reach", "line_string")));
    }

    [Fact]
    public void Validate_RejectsNonActiveObjectIdentity()
    {
        Assert.Throws<CoreDomainConflictException>(() =>
            InitialStateGeometryMemberValidator.Validate(
                Identity("river", ObjectLifecycleStatus.Draft), "river", Membership("centerline", "line_string")));
    }

    [Fact]
    public void Validate_RejectsMalformedMembershipPayload()
    {
        Assert.Throws<CoreDomainDataException>(() =>
            InitialStateGeometryMemberValidator.Validate(
                Identity("point_of_interest"), "point_of_interest", """{"geometry_components":[null]}"""));
    }
}
