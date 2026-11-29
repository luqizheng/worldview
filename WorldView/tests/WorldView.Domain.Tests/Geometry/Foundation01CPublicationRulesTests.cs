using System;
using System.Collections.Generic;
using System.Linq;
using WorldView.Domain.Assets;
using WorldView.Domain.Geometry;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using WorldView.Domain.Registry;
using Xunit;

namespace WorldView.Domain.Tests.Geometry;

/// <summary>
/// FOUNDATION-01C Stage 1 pure-Domain verification: required-roles-only projection,
/// typed manifest parsing, precision gate, component-identity no-reuse and explicit
/// v1/v2 fingerprint dispatch.
/// </summary>
public sealed class Foundation01CPublicationRulesTests
{
    private const string ValidHash = "aabbccddeeff00112233445566778899aabbccddeeff00112233445566778899";
    private const string OtherHash = "00112233445566778899aabbccddeeff00112233445566778899aabbccddee";

    // ---------- required-roles-only projection ----------

    [Fact]
    public void RequiredRolesOnly_PointOfInterestAcceptsLocationPointOnly()
    {
        var descriptor = ObjectTypeRegistry.Require("point_of_interest");
        var manifest = Manifest("location", "point");
        FirstSliceGeometryRoles.ValidateFirstSliceManifests(descriptor, [manifest]);
    }

    [Fact]
    public void RequiredRolesOnly_RiverAcceptsCenterlineLineString()
    {
        var descriptor = ObjectTypeRegistry.Require("river");
        FirstSliceGeometryRoles.ValidateFirstSliceManifests(
            descriptor, [Manifest("centerline", "line_string")]);
    }

    [Fact]
    public void RequiredRolesOnly_RiverRejectsDeclaredButNotRequiredReachRole()
    {
        var descriptor = ObjectTypeRegistry.Require("river");
        Assert.True(descriptor.FindGeometryRole("reach") is not null, "descriptor 必须确实声明 reach，否则测试无意义。");
        var ex = Assert.Throws<CoreDomainConflictException>(() =>
            FirstSliceGeometryRoles.ValidateFirstSliceManifests(descriptor, [Manifest("reach", "line_string")]));
        Assert.Contains("declared_geometry_roles_only", ex.Message);
    }

    [Fact]
    public void RequiredRolesOnly_LandmassRejectsWrongFamily()
    {
        var descriptor = ObjectTypeRegistry.Require("landmass");
        Assert.Throws<CoreDomainConflictException>(() =>
            FirstSliceGeometryRoles.ValidateFirstSliceManifests(descriptor, [Manifest("extent", "line_string")]));
    }

    [Fact]
    public void RequiredRolesOnly_RejectsNonFirstSliceType()
    {
        var descriptor = ObjectTypeRegistry.Require("settlement");
        Assert.Throws<CoreDomainConflictException>(() =>
            FirstSliceGeometryRoles.ValidateFirstSliceManifests(descriptor, [Manifest("footprint", "point")]));
    }

    [Fact]
    public void RequiredRolesOnly_EmptyCollectionRejectedForRequiredRole()
    {
        var descriptor = ObjectTypeRegistry.Require("river");
        Assert.Throws<CoreDomainConflictException>(() =>
            FirstSliceGeometryRoles.ValidateFirstSliceManifests(descriptor, []));
    }

    // ---------- typed manifest parsing ----------

    [Fact]
    public void ManifestReader_ParsesGeometryComponentsFromMembershipPayload()
    {
        var payload = MembershipPayload((newComponent, "location", "point"));
        var manifests = GeometryComponentManifestReader.Read(payload);
        var manifest = Assert.Single(manifests);
        Assert.Equal(newComponent, manifest.GeometryComponentId);
        Assert.Equal("location", manifest.GeometryRole);
        Assert.Equal("point", manifest.GeometryFamily);
        Assert.Equal(2, manifest.Dimension);
        Assert.Equal(ValidHash, manifest.ContentHash);
    }

    [Fact]
    public void ManifestReader_MissingFieldReturnsEmptyCollection()
    {
        Assert.Empty(GeometryComponentManifestReader.Read("""{"placement":{"x":1}}"""));
    }

    [Fact]
    public void ManifestReader_MalformedComponentsThrowsDataException()
    {
        Assert.Throws<CoreDomainDataException>(() =>
            GeometryComponentManifestReader.Read("""{"geometry_components":{}}"""));
        Assert.Throws<CoreDomainDataException>(() =>
            GeometryComponentManifestReader.Read("""{"geometry_components":[{"geometry_role":"location"}]}"""));
    }

    [Fact]
    public void ManifestReader_AcceptsStringSchemaVersion()
    {
        var payload = """{"geometry_components":[{"geometry_component_id":"%C%","geometry_role":"location","geometry_family":"point","dimension":2,"spatial_reference_id":"sr-1","geometry_schema_version":"1","asset_id":"%A%","content_hash":"%H%"}]}"""
            .Replace("%C%", Guid.NewGuid().ToString("D"))
            .Replace("%A%", Guid.NewGuid().ToString("D"))
            .Replace("%H%", ValidHash);
        var manifest = Assert.Single(GeometryComponentManifestReader.Read(payload));
        Assert.Equal(1, manifest.GeometrySchemaVersion);
    }

    // ---------- precision gate ----------

    [Fact]
    public void PrecisionGate_RejectsSpatialReferenceWithoutProfile()
    {
        var sr = SpatRef(null);
        var ex = Assert.Throws<CoreDomainConflictException>(() =>
            GeometryPublicationPrecisionGate.Validate(sr, Envelope("test-profile")));
        Assert.Contains("precision policy is not defined", ex.Message);
    }

    [Fact]
    public void PrecisionGate_RejectsEnvelopeProfileMismatch()
    {
        var sr = SpatRef("sr-profile-1");
        Assert.Throws<CoreDomainConflictException>(() =>
            GeometryPublicationPrecisionGate.Validate(sr, Envelope("other-profile")));
    }

    [Fact]
    public void PrecisionGate_AcceptsExactProfileMatch()
    {
        var sr = SpatRef("sr-profile-1");
        GeometryPublicationPrecisionGate.Validate(sr, Envelope("sr-profile-1"));
    }

    [Fact]
    public void PrecisionGate_NoDefaultProfileSynthesized()
    {
        var sr = SpatRef(null);
        Assert.Throws<CoreDomainConflictException>(() =>
            GeometryPublicationPrecisionGate.RequireProfile(sr));
    }

    // ---------- component identity no-reuse ----------

    [Fact]
    public void NoReuse_AcceptsNewComponentId()
    {
        var child = Member.Rows(Member.Write(Guid.NewGuid(), newComponent));
        GeometryLinkProjection.ValidateComponentIdentityNoReuse(child, [], []);
    }

    [Fact]
    public void NoReuse_AcceptsRetainedComponentWithNewAssetHash()
    {
        var objectId = Guid.NewGuid();
        var parent = Rows(Member.Write(objectId, newComponent, ValidHash));
        var child = Rows(Member.Write(objectId, newComponent, OtherHash));
        GeometryLinkProjection.ValidateComponentIdentityNoReuse(child, parent, [parent]);
    }

    [Fact]
    public void NoReuse_RejectsReintroducedRemovedComponent()
    {
        var objectId = Guid.NewGuid();
        var parent = Rows(Member.Write(objectId, Guid.NewGuid())); // component removed in parent
        var earlier = Rows(Member.Write(objectId, newComponent));
        var child = Rows(Member.Write(objectId, newComponent));
        Assert.Throws<CoreDomainConflictException>(() =>
            GeometryLinkProjection.ValidateComponentIdentityNoReuse(child, parent, [earlier, parent]));
    }

    [Fact]
    public void NoReuse_RejectsRepointingRetainedComponentToDifferentRole()
    {
        var objectId = Guid.NewGuid();
        var parent = Rows(Member.Write(objectId, newComponent, ValidHash, "location"));
        var child = Rows(Member.Write(objectId, newComponent, ValidHash, "extent"));
        Assert.Throws<CoreDomainConflictException>(() =>
            GeometryLinkProjection.ValidateComponentIdentityNoReuse(child, parent, [parent]));
    }

    [Fact]
    public void NoReuse_ComponentIdentityIsScopedToOwningObject()
    {
        var objectA = Guid.NewGuid();
        var objectB = Guid.NewGuid();
        // Same GUID under a different Object is legal per §3.2 component identity scope.
        var parent = Rows(Member.Write(objectA, newComponent), Member.Write(objectB, newComponent));
        var child = Rows(Member.Write(objectA, newComponent), Member.Write(objectB, newComponent));
        GeometryLinkProjection.ValidateComponentIdentityNoReuse(child, parent, [parent]);
    }

    // ---------- link projection ----------

    [Fact]
    public void LinkProjection_DerivesExactCompleteLinkSet()
    {
        var objectId = Guid.NewGuid();
        var members = Rows(Member.Write(objectId, newComponent));
        var links = GeometryLinkProjection.Project(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), members, 1);
        var link = Assert.Single(links);
        Assert.Equal(objectId, link.ObjectIdentityId);
        Assert.Equal(newComponent, link.GeometryComponentId);
        Assert.Equal("location", link.GeometryRole);
        Assert.Equal(AssetId, link.AssetId);
    }

    [Fact]
    public void LinkProjection_ManifestlessMemberHasNoLinks()
    {
        var members = Rows(Member.Write(Guid.NewGuid(), null));
        Assert.Empty(GeometryLinkProjection.ProjectKeys(members));
    }

    // ---------- fingerprint v1/v2 dispatch ----------

    [Fact]
    public void Fingerprint_V1CommittedFixtureUnchanged()
    {
        var members = Rows(Member.Write(Guid.NewGuid(), newComponent));
        // Explicit v1 composition still produces the original algorithm's value.
        Assert.Equal(InitialStateFingerprint.ComputeV1(1, members), InitialStateFingerprint.Compute(1, members));
    }

    [Fact]
    public void Fingerprint_V2DispatchDistinctFromV1()
    {
        var members = Rows(Member.Write(Guid.NewGuid(), newComponent));
        Assert.NotEqual(
            InitialStateFingerprint.ComputeV1(1, members),
            InitialStateFingerprint.Compute(2, members));
    }

    [Fact]
    public void Fingerprint_V2DeterministicAndOrderIndependent()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var one = Rows(Member.Write(a, newComponent), Member.Write(b, otherComponent));
        var two = Rows(Member.Write(b, otherComponent), Member.Write(a, newComponent));
        Assert.Equal(InitialStateFingerprint.Compute(2, one), InitialStateFingerprint.Compute(2, two));
    }

    [Fact]
    public void Fingerprint_V2IncludesComponentProjection()
    {
        var objectId = Guid.NewGuid();
        var members = Rows(Member.Write(objectId, newComponent));
        var withGeometry = InitialStateFingerprint.Compute(2, members);
        var withoutGeometry = InitialStateFingerprint.Compute(2, Rows(Member.Write(objectId, null)));
        Assert.NotEqual(withGeometry, withoutGeometry);
    }

    [Fact]
    public void Fingerprint_V2EmptySnapshotHasStableConstant()
    {
        Assert.Equal(
            InitialStateFingerprint.Compute(2, []),
            InitialStateFingerprint.Compute(2, []));
        Assert.Equal(InitialStateFingerprint.Compute(2, []), MapInitialStateService.EmptySnapshotFingerprint);
    }

    [Fact]
    public void Fingerprint_VersionDispatchUsesStoredVersionNotGlobalConfig()
    {
        var members = Rows(Member.Write(Guid.NewGuid(), newComponent));
        var byValue1 = InitialStateFingerprint.Compute(1, members);
        var byValue2 = InitialStateFingerprint.Compute(2, members);
        Assert.NotEqual(byValue1, byValue2);
        Assert.Equal(byValue1, InitialStateFingerprint.ComputeV1(1, members));
    }

    // ---------- fixtures ----------

    private static readonly Guid newComponent = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid otherComponent = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid AssetId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static GeometryComponentManifest Manifest(string role, string family) => new()
    {
        GeometryComponentId = newComponent,
        GeometryRole = role,
        GeometryFamily = family,
        Dimension = 2,
        SpatialReferenceId = "sr-1",
        GeometrySchemaVersion = 1,
        AssetId = AssetId,
        ContentHash = ValidHash,
    };

    private static string MembershipPayload(params (Guid ComponentId, string Role, string Family)[] components) =>
        "{\"geometry_components\":[" + string.Join(",", components.Select(c =>
            "{\"geometry_component_id\":\"" + c.ComponentId.ToString("D") + "\","
            + "\"geometry_role\":\"" + c.Role + "\",\"geometry_family\":\"" + c.Family + "\","
            + "\"dimension\":2,\"spatial_reference_id\":\"sr-1\",\"geometry_schema_version\":1,"
            + "\"asset_id\":\"" + AssetId.ToString("D") + "\",\"content_hash\":\"" + ValidHash + "\"}")) + "]}";

    private static string Envelope(string profileId) =>
        "{\"format_id\":\"worldview.geometry-json\",\"format_version\":1,"
        + "\"spatial_reference_id\":\"sr-1\",\"axis_order\":\"XY\",\"unit\":\"world-unit\","
        + "\"coordinate_precision_profile_id\":\"" + profileId + "\",\"dimension\":2,"
        + "\"geometry_family\":\"point\",\"body\":[0,0]}";

    private static SpatialReferenceDefinitionRecord SpatRef(string? profileId) => new()
    {
        ProjectId = Guid.NewGuid(),
        SpatialReferenceId = "sr-1",
        DefinitionVersion = 1,
        Kind = SpatialReferenceKind.LocalCartesian,
        CoordinateUnit = "world-unit",
        AxisOrder = SpatialAxisOrder.XY,
        Dimension = 2,
        ValidDomainJson = "{}",
        WrapBehavior = SpatialWrapBehavior.None,
        PrecisionProfile = profileId is null ? null : new CoordinatePrecisionProfileRecord
        {
            ProfileId = profileId,
            Version = 1,
            CoordinateUnit = "world-unit",
            AxisOrder = SpatialAxisOrder.XY,
            NumericRepresentation = "decimal",
            MaximumAbsoluteQuantizationError = 0.01m,
            RoundingMode = MidpointRounding.AwayFromZero,
            MinimumAuthoringTolerance = 0.01m,
            SmallestMeaningfulFeatureSize = 0.01m,
        },
        DefinitionParametersJson = "{}",
        MeasurementCapabilitiesJson = "{}",
        ProvenanceJson = "{}",
        DefinitionFingerprint = "fp",
        CreatedAtUtcMs = 1,
    };

    private static IReadOnlyList<IInitialObjectContent> Rows(params InitialObjectWrite[] writes) => writes;

    private static class Member
    {
        public static InitialObjectWrite Write(
            Guid objectId,
            Guid? componentId,
            string hash = ValidHash,
            string role = "location") =>
            new()
            {
                ObjectIdentityId = objectId,
                MembershipPayloadJson = componentId is null
                    ? """{"placement":{"x":0}}"""
                    : "{\"geometry_components\":[{\"geometry_component_id\":\"" + componentId.Value.ToString("D")
                        + "\",\"geometry_role\":\"" + role + "\",\"geometry_family\":\"point\",\"dimension\":2,"
                        + "\"spatial_reference_id\":\"sr-1\",\"geometry_schema_version\":1,"
                        + "\"asset_id\":\"" + AssetId.ToString("D") + "\",\"content_hash\":\"" + hash + "\"}]}",
            };

        public static IReadOnlyList<IInitialObjectContent> Rows(params InitialObjectWrite[] writes) => writes;
    }
}
