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
    public void HistoricalScid1V1ToV4_ReferenceFixturesRemainByteIdentical()
    {
        var evaluated = new WorldStateRevision.Evaluated("aabbccdd-eeff-0011-2233-445566778899");
        var baseMap = MapId;
        var reverseMap = new Guid("0f0e0d0c-0b0a-0908-0706-050403020100");

        var v1Gen7 = LegacyContext(baseMap, evaluated, ProjectionDefinition.NotConfigured.Instance, 7);
        var v1Gen8 = LegacyContext(baseMap, evaluated, ProjectionDefinition.NotConfigured.Instance, 8);
        AssertLegacyVector(v1Gen7, 151, "239e8413d27bc5bd048faa08e5ea43757c4f51d70be202d64389f09dad1c434c");
        AssertLegacyVector(v1Gen8, 151, "239e8413d27bc5bd048faa08e5ea43757c4f51d70be202d64389f09dad1c434c");
        Assert.Equal("9363eb9a150f92c461bb7508d9217e389a5aa480da6be64878da247a39858808", v1Gen7.Fingerprint.ToHex());
        Assert.Equal("061985195a686b1b1cc27c57a1bc403bd66fd9c0e42d8a51aa7a3ba349063e6f", v1Gen8.Fingerprint.ToHex());

        AssertLegacyVector(
            LegacyContext(reverseMap, evaluated, ProjectionDefinition.NotConfigured.Instance, 7),
            151,
            "a11b298269392a15cf87c81fafb4cd6a59ca809c4c116ab9d39d058d68ebd1b3");
        AssertLegacyVector(
            LegacyContext(baseMap, WorldStateRevision.NotEvaluated.Instance, ProjectionDefinition.NotConfigured.Instance, 7),
            111,
            "d9f3b305579927b60d69ea70d8938f2c8f37e42191167175f89fa027f3852b22");
        AssertLegacyVector(
            LegacyContext(baseMap, evaluated, new ProjectionDefinition.Configured("map.projection.identity/v1", "1"), 7),
            186,
            "0908b9d31372dc7ad808d4cedaec1ef8cde08e9e897931c7dd078013f2bb62a1");
    }

    private static PresentationContext LegacyContext(
        Guid mapId,
        WorldStateRevision worldStateRevision,
        ProjectionDefinition projection,
        long viewportGeneration)
        => new(
            mapId,
            null,
            RootHistoryId,
            HistoricalTime.Epoch,
            worldStateRevision,
            projection,
            PresentationTokens.BuiltinNeutralStyle,
            PresentationTokens.BuiltinFontBaseline,
            viewportGeneration,
            sceneAssemblerVersion: 2);

    private static void AssertLegacyVector(PresentationContext context, int expectedLength, string expectedDigest)
    {
        var bytes = SerializeHistoricalScid1(context);
        Assert.Equal(expectedLength, bytes.Length);
        Assert.Equal(expectedDigest, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
    }

    // Test-only reference encoder for the four superseded SCID/1 fixtures. Production
    // SCID/1 admission remains restricted to the current source-free blank-scene path.
    private static byte[] SerializeHistoricalScid1(PresentationContext context)
    {
        var bytes = new System.Collections.Generic.List<byte>();
        bytes.AddRange(System.Text.Encoding.ASCII.GetBytes("SCID"));
        WriteInt32(bytes, 1);
        bytes.AddRange(context.MapId.ToByteArray());
        if (context.BranchId is { } branch)
        {
            bytes.Add(1);
            bytes.AddRange(branch.ToByteArray());
        }
        else
        {
            bytes.Add(0);
        }
        bytes.AddRange(context.RootHistoryId.ToByteArray());
        WriteInt64(bytes, context.HistoricalTime.DayNumber);
        WriteInt32(bytes, context.HistoricalTime.OffsetSeconds);
        switch (context.WorldStateRevision)
        {
            case WorldStateRevision.NotEvaluated:
                bytes.Add(1);
                break;
            case WorldStateRevision.Evaluated evaluated:
                bytes.Add(2);
                WriteString(bytes, evaluated.RevisionIdentity);
                break;
            default:
                throw new ArgumentException("Unknown historical WorldStateRevision.", nameof(context));
        }
        switch (context.Projection)
        {
            case ProjectionDefinition.NotConfigured:
                bytes.Add(1);
                break;
            case ProjectionDefinition.Configured configured:
                bytes.Add(2);
                WriteString(bytes, configured.DefinitionId);
                WriteString(bytes, configured.DefinitionVersion);
                break;
            default:
                throw new ArgumentException("Unknown historical ProjectionDefinition.", nameof(context));
        }
        WriteString(bytes, context.StyleToken);
        WriteString(bytes, context.FontToken);
        WriteInt32(bytes, context.SceneAssemblerVersion);
        return bytes.ToArray();
    }

    private static void WriteInt32(System.Collections.Generic.List<byte> bytes, int value)
    {
        var number = unchecked((uint)value);
        bytes.Add((byte)number);
        bytes.Add((byte)(number >> 8));
        bytes.Add((byte)(number >> 16));
        bytes.Add((byte)(number >> 24));
    }

    private static void WriteInt64(System.Collections.Generic.List<byte> bytes, long value)
    {
        var number = unchecked((ulong)value);
        for (var shift = 0; shift < 64; shift += 8)
            bytes.Add((byte)(number >> shift));
    }

    private static void WriteString(System.Collections.Generic.List<byte> bytes, string value)
    {
        var encoded = new System.Text.UTF8Encoding(false, true).GetBytes(value);
        WriteInt32(bytes, encoded.Length);
        bytes.AddRange(encoded);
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
    public void ScidEncoders_RejectEmptyOversizedAndInvalidUtf8Strings()
    {
        Assert.Throws<ArgumentException>(() =>
            SceneContentIdentity.Compute(Context(styleToken: ""), MapIdentity(), SpatialIdentity()));
        Assert.Throws<ArgumentException>(() =>
            SceneContentIdentity.Compute(Context(styleToken: new string('x', 65_536)), MapIdentity(), SpatialIdentity()));
        Assert.Throws<System.Text.EncoderFallbackException>(() =>
            SceneContentIdentity.Compute(Context(styleToken: "\ud800"), MapIdentity(), SpatialIdentity()));

        Assert.Throws<ArgumentException>(() =>
            SceneContentIdentity.ComputeBlankScene(Context(assemblerVersion: PresentationAssemblerVersions.BlankScene, fontToken: "")));
        Assert.Throws<ArgumentException>(() =>
            SceneContentIdentity.ComputeBlankScene(Context(assemblerVersion: PresentationAssemblerVersions.BlankScene, fontToken: new string('y', 65_536))));
        Assert.Throws<System.Text.EncoderFallbackException>(() =>
            SceneContentIdentity.ComputeBlankScene(Context(assemblerVersion: PresentationAssemblerVersions.BlankScene, fontToken: "\ud800")));
    }

    [Fact]
    public void ScidEncoders_DoNotNormalizeUnicodeStrings()
    {
        var composed = SceneContentIdentity.Compute(Context(styleToken: "\u00e9"), MapIdentity(), SpatialIdentity());
        var decomposed = SceneContentIdentity.Compute(Context(styleToken: "e\u0301"), MapIdentity(), SpatialIdentity());
        Assert.NotEqual(composed, decomposed);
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
    public void Scid2RejectsWrongAssemblerAndWorldStateButIncludesHistoricalTimeAndProjection()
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

        var baseline = SceneContentIdentity.Compute(Context(), MapIdentity(), SpatialIdentity());
        var historical = SceneContentIdentity.Compute(
            Context(historicalTime: new HistoricalTime(1, 0)), MapIdentity(), SpatialIdentity());
        Assert.NotEqual(baseline, historical);

        var configuredProjection = new PresentationContext(
            MapId, null, RootHistoryId, HistoricalTime.Epoch,
            WorldStateRevision.NotEvaluated.Instance,
            new ProjectionDefinition.Configured("map.projection.identity/v1", "1"),
            PresentationTokens.BuiltinNeutralStyle, PresentationTokens.BuiltinFontBaseline,
            7, PresentationAssemblerVersions.ContentProjection);
        Assert.NotEqual(baseline,
            SceneContentIdentity.Compute(configuredProjection, MapIdentity(), SpatialIdentity()));
    }

    [Fact]
    public void IdentitySchemaVersionParticipatesInEquality()
    {
        var identity = SceneContentIdentity.Compute(Context(), MapIdentity(), SpatialIdentity());
        Assert.NotEqual(identity, default);
        Assert.NotEqual(identity.GetHashCode(), default(SceneContentIdentity).GetHashCode());
    }
}
