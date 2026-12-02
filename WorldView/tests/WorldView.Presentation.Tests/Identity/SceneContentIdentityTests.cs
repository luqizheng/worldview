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
    public void Scid1BlankV1_MatchesPinnedByteLengthAndSha256_AndIsDistinctFromScid2()
    {
        var context = Context(assemblerVersion: PresentationAssemblerVersions.BlankScene);
        var bytes = SceneContentIdentityCanonicalizer.SerializeBlankScene(context);
        var identity = SceneContentIdentity.ComputeBlankScene(context);

        Assert.Equal(111, bytes.Length);
        Assert.Equal("4e7c99ebd2dc17b8201a868ffbe0151c57dc8249fd486260a3dcdcb34350d8e0",
            Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
        Assert.Equal("4e7c99ebd2dc17b8201a868ffbe0151c57dc8249fd486260a3dcdcb34350d8e0", identity.ToHex());
        Assert.Equal(1, identity.IdentitySchemaVersion);
        Assert.NotEqual(identity, SceneContentIdentity.Compute(Context(), MapIdentity(), SpatialIdentity()));
    }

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
    public void ContextFingerprintSchema1_V7AndV8RemainPinnedAndViewportSensitive()
    {
        Assert.Equal("d6125f3019d4520d7a232de6c2591abc7d0690250bc87e41e7973becb33e02b7",
            Context(viewportGeneration: 7).Fingerprint.ToHex());
        Assert.Equal("342cc12fc3c9fee8d6b1d49407a57c2bc58158d0a5729044365a724d0bbf0749",
            Context(viewportGeneration: 8).Fingerprint.ToHex());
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
    public void Scid2V2ToV8_MatchPinnedDigestVectors()
    {
        Assert.Equal("af06bc760b27a23fd6120cb2c9caf2490ef08299bda72272b06abd0af1f286af",
            SceneContentIdentity.Compute(Context(), MapIdentity(revisionId: new Guid("40414243-4445-4647-4849-4a4b4c4d4e4f")), SpatialIdentity()).ToHex());
        Assert.Equal("e90b3852ad8381dddbca10dd68674bdaf577ddeeabd25d7ec65eed28c05dae3d",
            SceneContentIdentity.Compute(Context(), MapIdentity(), SpatialIdentity(fingerprint: "bbccddeeff00112233445566778899aabbccddeeff00112233445566778899aa")).ToHex());
        Assert.Equal("a812e9a58d2cab16f384b3cc23f4535af6f77ed63e27590eeab2ded1c1f3ae38",
            SceneContentIdentity.Compute(Context(), MapIdentity(), SpatialIdentity(version: 3)).ToHex());
        Assert.Equal("b47a3d5a7946d5727a0c21ce60182779825643a768c475f3e6f9f899ec290562",
            SceneContentIdentity.Compute(Context(), MapIdentity(), SpatialIdentity(spatialReferenceId: "test.spatial-reference/adopted")).ToHex());

        var alternateProject = new Guid("50515253-5455-5657-5859-5a5b5c5d5e5f");
        var projectIdentity = MapInitialStateContentIdentity.FromAuthoritativeRead(
            alternateProject, MapId, RevisionId);
        var projectSpatial = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
            alternateProject, SpatialReferenceId, 2, DefinitionFingerprint);
        Assert.Equal("cf906f0fd6b1c92d5ce9489357a2dcd45bade6cea3eff67f4df2f270f73adce4",
            SceneContentIdentity.Compute(Context(), projectIdentity, projectSpatial).ToHex());

        var alternateMap = new Guid("60616263-6465-6667-6869-6a6b6c6d6e6f");
        Assert.Equal("f2f695e38b25a746da54bee1f8695106235d15539812be5e155671ebac6dc1c2",
            SceneContentIdentity.Compute(Context(mapId: alternateMap), MapIdentity(mapId: alternateMap), SpatialIdentity()).ToHex());

        var branch = new Guid("70717273-7475-7677-7879-7a7b7c7d7e7f");
        Assert.Equal("6dc01bb732891f12c35828a8733cbc01c4977be03d08ee4a62ce928f019675ce",
            SceneContentIdentity.Compute(Context(branchId: branch), MapIdentity(), SpatialIdentity()).ToHex());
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
