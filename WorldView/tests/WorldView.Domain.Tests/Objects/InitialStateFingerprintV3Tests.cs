using System;
using System.Collections.Generic;
using WorldView.Domain.Maps;
using WorldView.Domain.Objects;
using WorldView.Domain.Persistence;
using Xunit;

namespace WorldView.Domain.Tests.Objects;

public sealed class InitialStateFingerprintV3Tests
{
    private static InitialObjectRecord Member(Guid id) => new()
    {
        ProjectId = Guid.NewGuid(),
        MapId = Guid.NewGuid(),
        InitialStateId = Guid.NewGuid(),
        RevisionId = Guid.NewGuid(),
        ObjectIdentityId = id,
        MembershipPayloadJson = """{"role":"anchor"}""",
        CreatedAtUtcMs = 1,
    };

    [Fact]
    public void EmptyV3Fingerprint_HasPinnedExactCompositionGolden()
    {
        Assert.Equal(
            "98523962c120dcd0e71d56a41bef9d7e0da0b41d9b41aeff283b0c14c52347fb",
            InitialStateFingerprint.Compute(3, Array.Empty<InitialObjectRecord>(), new MapExtent(0m, 0m, 1m, 1m)));
        Assert.Equal(
            "37f507984e560cfe616eb65703c52061c65228d8ec1e858a7abbca913a8af50e",
            InitialStateFingerprint.Compute(2, Array.Empty<InitialObjectRecord>()));
    }

    [Fact]
    public void V3_ChangesWhenExactExtentChanges()
    {
        var members = new List<InitialObjectRecord> { Member(Guid.Parse("00000000-0000-0000-0000-000000000001")) };
        var a = new MapExtent(0m, 0m, 100m, 200m);
        var b = new MapExtent(0m, 0m, 100.0000000000000000000000001m, 200m);

        Assert.NotEqual(
            InitialStateFingerprint.Compute(3, members, a),
            InitialStateFingerprint.Compute(3, members, b));
    }

    [Fact]
    public void V3_IsIndependentOfMemberOrder()
    {
        var first = Member(Guid.Parse("00000000-0000-0000-0000-000000000001"));
        var second = Member(Guid.Parse("00000000-0000-0000-0000-000000000002"));
        var extent = new MapExtent(-1m, -2m, 3m, 4m);

        Assert.Equal(
            InitialStateFingerprint.Compute(3, new[] { first, second }, extent),
            InitialStateFingerprint.Compute(3, new[] { second, first }, extent));
    }

    [Fact]
    public void V1AndV2DispatchRemainUnchangedAndRejectExtentShapeMismatch()
    {
        var members = new List<InitialObjectRecord> { Member(Guid.NewGuid()) };

        Assert.Equal(
            InitialStateFingerprint.Compute(2, members),
            InitialStateFingerprint.Compute(2, members, null));
        Assert.Throws<CoreDomainDataException>(() =>
            InitialStateFingerprint.Compute(2, members, new MapExtent(0m, 0m, 1m, 1m)));
        Assert.Throws<CoreDomainDataException>(() =>
            InitialStateFingerprint.Compute(3, members, null));
    }
}
