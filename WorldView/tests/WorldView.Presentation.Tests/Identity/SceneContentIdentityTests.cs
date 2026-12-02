using System;
using System.Security.Cryptography;
using WorldView.Application.Abstractions;
using WorldView.Domain.Time;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Tests.TestSupport;
using Xunit;

namespace WorldView.Presentation.Tests.Identity;

public sealed class SceneContentIdentityTests
{
    private static readonly Guid ProjectId = new("20212223-2425-2627-2829-2a2b2c2d2e2f");
    private static readonly Guid MapId = new("00010203-0405-0607-0809-0a0b0c0d0e0f");
    private static readonly Guid RevisionId = new("30313233-3435-3637-3839-3a3b3c3d3e3f");
    private static readonly Guid RootHistoryId = new("10111213-1415-1617-1819-1a1b1c1d1e1f");
    private const string SpatialReferenceId = "test.spatial-reference/v2";
    private const string DefinitionFingerprint = "aabbccddeeff00112233445566778899aabbccddeeff00112233445566778899";

    private static MapInitialStateContentIdentity MapIdentity(Guid? mapId = null, Guid? revisionId = null)
        => MapInitialStateContentIdentity.FromAuthoritativeRead(ProjectId, mapId ?? MapId, revisionId ?? RevisionId);

    private static SpatialReferenceDefinitionIdentity SpatialIdentity(
        string spatialReferenceId = SpatialReferenceId,
        int version = 2,
        string fingerprint = DefinitionFingerprint,
        Guid? projectId = null)
        => SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            projectId ?? ProjectId, spatialReferenceId, version, fingerprint);

    private static PresentationContext Context(
        Guid? mapId = null,
        Guid? branchId = null,
        long viewportGeneration = 7,
        string? styleToken = null,
        string? fontToken = null,
        int assemblerVersion = PresentationAssemblerVersions.ContentProjection,
        HistoricalTime? historicalTime = null)
        => new(
            mapId ?? MapId,
            branchId,
            RootHistoryId,
            historicalTime ?? HistoricalTime.Epoch,
            WorldStateRevision.NotEvaluated.Instance,
            ProjectionDefinition.NotConfigured.Instance,
            styleToken ?? PresentationTokens.BuiltinNeutralStyle,
            fontToken ?? PresentationTokens.BuiltinFontBaseline,
            viewportGeneration,
            assemblerVersion);

    [Fact]
    public void Scid2V1_MatchesPinnedByteLengthAndSha256()
    {
        var bytes = SceneContentIdentityCanonicalizer.Serialize(Context(), MapIdentity(), SpatialIdentity());
        var identity = SceneContentIdentity.Compute(Context(), MapIdentity(), SpatialIdentity());

        Assert.Equal(208, bytes.Length);
        Assert.Equal("913be55b7f42a68aeaeeaab72f7de70c383569131074f4d2d0f8c22ce1e6c1ea",
            Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
        Assert.Equal("913be55b7f42a68aeaeeaab72f7de70c383569131074f4d2d0f8c22ce1e6c1ea", identity.ToHex());
        Assert.Equal(2, identity.IdentitySchemaVersion);
        Assert.True(identity.IsValid);
    }

    [Fact]
    public void ViewportGenerationChangesContextFingerprintButNotScid2()
    {
        var seven = Context(viewportGeneration: 7);
        var eight = Context(viewportGeneration: 8);

        Assert.NotEqual(seven.Fingerprint, eight.Fingerprint);
        Assert.Equal(
            SceneContentIdentity.Compute(seven, MapIdentity(), SpatialIdentity()),
            SceneContentIdentity.Compute(eight, MapIdentity(), SpatialIdentity()));
    }

    [Fact]
    public void ActiveRevisionAndSpatialReferenceChangesChangeScid2()
    {
        var baseline = SceneContentIdentity.Compute(Context(), MapIdentity(), SpatialIdentity());

        Assert.NotEqual(baseline,
            SceneContentIdentity.Compute(Context(), MapIdentity(revisionId: new Guid("40414243-4445-4647-4849-4a4b4c4d4e4f")), SpatialIdentity()));
        Assert.NotEqual(baseline,
            SceneContentIdentity.Compute(Context(), MapIdentity(), SpatialIdentity(fingerprint: "bbccddeeff00112233445566778899aabbccddeeff00112233445566778899aa")));
        Assert.NotEqual(baseline,
            SceneContentIdentity.Compute(Context(), MapIdentity(), SpatialIdentity(version: 3)));
        Assert.NotEqual(baseline,
            SceneContentIdentity.Compute(Context(), MapIdentity(), SpatialIdentity(spatialReferenceId: "test.spatial-reference/adopted")));
    }

    [Fact]
    public void ProjectAndMapIdentityMismatchesAreRejectedBeforeEncoding()
    {
        Assert.Throws<ArgumentException>(() =>
            SceneContentIdentityCanonicalizer.Serialize(Context(), MapIdentity(mapId: Guid.NewGuid()), SpatialIdentity()));
        Assert.Throws<ArgumentException>(() =>
            SceneContentIdentityCanonicalizer.Serialize(Context(), MapIdentity(), SpatialIdentity(projectId: Guid.NewGuid())));
    }

    [Fact]
    public void InvalidSpatialReferenceFingerprintIsRejectedByIdentityFactory()
    {
        Assert.Throws<ArgumentException>(() =>
            SpatialReferenceDefinitionIdentity.FromValidatedDefinition(ProjectId, SpatialReferenceId, 2, DefinitionFingerprint.ToUpperInvariant()));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SpatialReferenceDefinitionIdentity.FromValidatedDefinition(ProjectId, SpatialReferenceId, 0, DefinitionFingerprint));
    }

    [Fact]
    public void Scid2RejectsWrongAssemblerWorldStateAndHistoricalTime()
    {
        Assert.Throws<ArgumentException>(() =>
            SceneContentIdentity.Compute(Context(assemblerVersion: PresentationAssemblerVersions.BlankScene), MapIdentity(), SpatialIdentity()));

        var evaluated = new PresentationContext(
            MapId, null, RootHistoryId, HistoricalTime.Epoch,
            new WorldStateRevision.Evaluated("future-revision"),
            ProjectionDefinition.NotConfigured.Instance,
            PresentationTokens.BuiltinNeutralStyle, PresentationTokens.BuiltinFontBaseline,
            7, PresentationAssemblerVersions.ContentProjection);
        Assert.Throws<ArgumentException>(() =>
            SceneContentIdentity.Compute(evaluated, MapIdentity(), SpatialIdentity()));

        Assert.Throws<ArgumentException>(() =>
            SceneContentIdentity.Compute(Context(historicalTime: new HistoricalTime(1, 0)), MapIdentity(), SpatialIdentity()));
    }

    [Fact]
    public void IdentitySchemaVersionParticipatesInEquality()
    {
        var identity = SceneContentIdentity.Compute(Context(), MapIdentity(), SpatialIdentity());
        Assert.NotEqual(identity, default);
        Assert.NotEqual(identity.GetHashCode(), default(SceneContentIdentity).GetHashCode());
    }
}
