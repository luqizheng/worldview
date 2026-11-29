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
    public void NoReuse_RejectsRepointingRetainedComponentToDifferentFamily()
    {
        // §3.5 (authoritative): a retained component may get a NEW immutable Asset/hash, but role
        // AND geometry family are the stable semantic identity — re-pointing a retained component
        // to a different family is a semantic re-pointing and is rejected.
        var objectId = Guid.NewGuid();
        var parent = Rows(Member.Payload(objectId, (newComponent, "centerline", "line_string", ValidHash, AssetId)));
        var child = Rows(Member.Payload(objectId, (newComponent, "centerline", "multi_line_string", OtherHash, AssetId)));
        var ex = Assert.Throws<CoreDomainConflictException>(() =>
            GeometryLinkProjection.ValidateComponentIdentityNoReuse(child, parent, [parent]));
        Assert.Contains("role/family", ex.Message);
    }

    [Fact]
    public void NoReuse_AcceptsRetainedComponentWithNewHashSameRoleAndFamily()
    {
        // §3.5: geometry change is a new immutable Asset under the same component ID — the hash
        // is explicitly NOT part of the retained-identity stability rule.
        var objectId = Guid.NewGuid();
        var parent = Rows(Member.Payload(objectId, (newComponent, "centerline", "multi_line_string", ValidHash, AssetId)));
        var child = Rows(Member.Payload(objectId, (newComponent, "centerline", "multi_line_string", OtherHash, AssetId)));
        GeometryLinkProjection.ValidateComponentIdentityNoReuse(child, parent, [parent]);
    }

    [Fact]
    public void NoReuse_RejectsReintroducedRemovedComponentAcrossBranches()
    {
        // §3.3 item 7: the no-reuse union spans ALL committed revisions of the baseline,
        // including abandoned branches. A component consumed by an abandoned sibling branch is
        // just as removed-and-protected as one consumed on the active line.
        var objectId = Guid.NewGuid();
        var parent = Rows(Member.Write(objectId, Guid.NewGuid())); // component absent from the parent
        var abandonedBranch = Rows(Member.Write(objectId, newComponent));
        var childOfOtherBranch = Rows(Member.Write(objectId, newComponent));
        Assert.Throws<CoreDomainConflictException>(() =>
            GeometryLinkProjection.ValidateComponentIdentityNoReuse(childOfOtherBranch, parent, [abandonedBranch, parent]));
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
    public void Fingerprint_V2ComponentArrayOrderDoesNotChangeFingerprint()
    {
        // Closure remediation (array-order semantics): geometry_components is a SET of uniquely
        // identified manifests. The same component set in a different array order must hash
        // identically — the normalization runs inside the production fingerprint computation,
        // not in the test.
        var objectId = Guid.NewGuid();
        var componentA = Guid.NewGuid();
        var componentB = Guid.NewGuid();
        var assetA = Guid.NewGuid();
        var assetB = Guid.NewGuid();

        var first = Member.Payload(objectId,
            (componentA, "centerline", "line_string", ValidHash, assetA),
            (componentB, "centerline", "multi_line_string", AltHash, assetB));
        var reordered = Member.Payload(objectId,
            (componentB, "centerline", "multi_line_string", AltHash, assetB),
            (componentA, "centerline", "line_string", ValidHash, assetA));

        Assert.Equal(
            InitialStateFingerprint.Compute(2, Rows(first)),
            InitialStateFingerprint.Compute(2, Rows(reordered)));
        Assert.NotEqual(first.MembershipPayloadJson, reordered.MembershipPayloadJson);
    }

    [Fact]
    public void Fingerprint_V2ChangesWhenComponentIdentityOrContentChanges()
    {
        var objectId = Guid.NewGuid();
        var component = Guid.NewGuid();
        var otherIdentity = Guid.NewGuid();
        var asset = Guid.NewGuid();

        var baseline = Member.Payload(objectId, (component, "centerline", "line_string", ValidHash, asset));
        var differentIdentity = Member.Payload(objectId, (otherIdentity, "centerline", "line_string", ValidHash, asset));
        var differentHash = Member.Payload(objectId, (component, "centerline", "line_string", AltHash, asset));
        var differentFamily = Member.Payload(objectId, (component, "centerline", "multi_line_string", ValidHash, asset));
        var differentRole = Member.Payload(objectId, (component, "extent", "multi_polygon", ValidHash, asset));

        var fingerprint = InitialStateFingerprint.Compute(2, Rows(baseline));
        Assert.NotEqual(fingerprint, InitialStateFingerprint.Compute(2, Rows(differentIdentity)));
        Assert.NotEqual(fingerprint, InitialStateFingerprint.Compute(2, Rows(differentHash)));
        Assert.NotEqual(fingerprint, InitialStateFingerprint.Compute(2, Rows(differentFamily)));
        Assert.NotEqual(fingerprint, InitialStateFingerprint.Compute(2, Rows(differentRole)));
    }

    [Fact]
    public void Fingerprint_V2KeepsOrderSemanticsOfBusinessArrays()
    {
        // Only geometry_components is a set. Another payload array (waypoints) carries business
        // order and MUST keep influencing the fingerprint; reordering it changes the hash while
        // reordering the component array does not.
        var objectId = Guid.NewGuid();
        var componentGuidA = Guid.NewGuid();
        var componentGuidB = Guid.NewGuid();

        var componentA =
            "{\"geometry_component_id\":\"" + componentGuidA.ToString("D") + "\",\"geometry_role\":\"centerline\","
            + "\"geometry_family\":\"line_string\",\"dimension\":2,\"spatial_reference_id\":\"sr-1\","
            + "\"geometry_schema_version\":1,\"asset_id\":\"" + AssetId.ToString("D") + "\","
            + "\"content_hash\":\"" + ValidHash + "\"}";
        var componentB =
            "{\"geometry_component_id\":\"" + componentGuidB.ToString("D") + "\",\"geometry_role\":\"centerline\","
            + "\"geometry_family\":\"multi_line_string\",\"dimension\":2,\"spatial_reference_id\":\"sr-1\","
            + "\"geometry_schema_version\":1,\"asset_id\":\"" + AssetId.ToString("D") + "\","
            + "\"content_hash\":\"" + AltHash + "\"}";

        string Build(string waypointArray, string first, string second) => CanonicalJson.Canonicalize(
            "{\"waypoints\":" + waypointArray + ",\"geometry_components\":[" + first + "," + second + "]}");

        // Same component set; only the array position of the two components differs.
        var canonicalA = Build("[[3,1],[1,2]]", componentA, componentB);
        var canonicalB = Build("[[3,1],[1,2]]", componentB, componentA);
        // Business-ordered array reordered → different content.
        var waypointsReordered = Build("[[1,2],[3,1]]", componentA, componentB);

        // Component array reordered, business array unchanged → same fingerprint.
        Assert.Equal(
            InitialStateFingerprint.Compute(2, Rows(Member.Raw(objectId, canonicalA))),
            InitialStateFingerprint.Compute(2, Rows(Member.Raw(objectId, canonicalB))));
        // Business array reordered → different fingerprint (order semantics preserved).
        Assert.NotEqual(
            InitialStateFingerprint.Compute(2, Rows(Member.Raw(objectId, canonicalA))),
            InitialStateFingerprint.Compute(2, Rows(Member.Raw(objectId, waypointsReordered))));
    }

    [Fact]
    public void Fingerprint_V2MultiComponentMixedInputOrderIsDeterministicAcrossRepeats()
    {
        var objectId = Guid.NewGuid();
        var components = Enumerable.Range(0, 6)
            .Select(_ => (Id: Guid.NewGuid(), Hash: Guid.NewGuid().ToString("N") + new string('a', 32)))
            .ToArray();

        // Same component set, rotated input order per round, repeated computations.
        var expected = InitialStateFingerprint.Compute(
            2, Rows(Member.Payload(objectId,
                components.Select(c => (c.Id, "centerline", "line_string", c.Hash, AssetId)).ToArray())));
        for (var round = 1; round <= 5; round++)
        {
            var rotated = components.Skip(round).Concat(components.Take(round))
                .Select(c => (c.Id, "centerline", "line_string", c.Hash, AssetId)).ToArray();
            Assert.Equal(expected, InitialStateFingerprint.Compute(2, Rows(Member.Payload(objectId, rotated))));
        }

        // Empty component array is also a deterministic set encoding.
        Assert.Equal(
            InitialStateFingerprint.Compute(2, Rows(Member.Raw(objectId, """{"geometry_components":[]}"""))),
            InitialStateFingerprint.Compute(2, Rows(Member.Raw(objectId, """{ "geometry_components" : [ ] }"""))));
    }

    [Fact]
    public void ComponentCanonicalization_MatchesCanonicalJson_WithoutComponentsField()
    {
        // The fingerprint canonicalization must be byte-identical to CanonicalJson.Canonicalize
        // for payloads without a geometry_components array (and for a null/empty one), so the
        // two writers cannot drift.
        Assert.Equal(
            CanonicalJson.Canonicalize("""{"a":[2,1],"b":{"z":1,"y":[3.5,"x",true,null]}}"""),
            GeometryComponentCollectionCanonicalization.CanonicalizeMembershipPayload(
                """{ "b" : { "y" : [3.5, "x", true, null], "z" : 1 }, "a" : [2, 1] }"""));
        Assert.Equal(
            CanonicalJson.Canonicalize("""{"geometry_components":null}"""),
            GeometryComponentCollectionCanonicalization.CanonicalizeMembershipPayload(
                """{ "geometry_components" : null }"""));
        Assert.Equal(
            CanonicalJson.Canonicalize("""{"geometry_components":[]}"""),
            GeometryComponentCollectionCanonicalization.CanonicalizeMembershipPayload(
                """{ "geometry_components" : [ ] }"""));
    }

    [Fact]
    public void ComponentCanonicalization_FailsClosedOnUnidentifiableComponent()
    {
        Assert.Throws<CoreDomainDataException>(() =>
            GeometryComponentCollectionCanonicalization.CanonicalizeMembershipPayload(
                """{"geometry_components":[{"geometry_role":"location"}]}"""));
        Assert.Throws<CoreDomainDataException>(() =>
            GeometryComponentCollectionCanonicalization.CanonicalizeMembershipPayload(
                """{"geometry_components":["not-an-object"]}"""));
        Assert.Throws<CoreDomainDataException>(() =>
            GeometryComponentCollectionCanonicalization.CanonicalizeMembershipPayload(
                """{"geometry_components":{}}"""));
        Assert.Throws<CoreDomainDataException>(() =>
            GeometryComponentCollectionCanonicalization.CanonicalizeMembershipPayload("{invalid"));
    }

    [Fact]
    public void Fingerprint_UnsupportedBaselineSchemaVersionFailsClosed()
    {
        var members = Rows(Member.Write(Guid.NewGuid(), newComponent));
        foreach (var version in new long[] { 0, -1, 3, 99 })
        {
            Assert.Throws<CoreDomainDataException>(() =>
                InitialStateFingerprint.Compute(version, members));
        }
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

    /// <summary>A second valid 64-char lowercase-hex hash distinct from <see cref="ValidHash"/>.</summary>
    private static readonly string AltHash = new string('e', 64);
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

        public static InitialObjectWrite Raw(Guid objectId, string membershipPayloadJson) => new()
        {
            ObjectIdentityId = objectId,
            MembershipPayloadJson = membershipPayloadJson,
        };

        public static InitialObjectWrite Payload(
            Guid objectId,
            params (Guid ComponentId, string Role, string Family, string Hash, Guid AssetId)[] components) => new()
        {
            ObjectIdentityId = objectId,
            MembershipPayloadJson = "{\"geometry_components\":[" + string.Join(",", components.Select(c =>
                "{\"geometry_component_id\":\"" + c.ComponentId.ToString("D") + "\","
                + "\"geometry_role\":\"" + c.Role + "\",\"geometry_family\":\"" + c.Family + "\","
                + "\"dimension\":2,\"spatial_reference_id\":\"sr-1\",\"geometry_schema_version\":1,"
                + "\"asset_id\":\"" + c.AssetId.ToString("D") + "\",\"content_hash\":\"" + c.Hash + "\"}")) + "]}",
        };

        public static IReadOnlyList<IInitialObjectContent> Rows(params InitialObjectWrite[] writes) => writes;
    }
}
