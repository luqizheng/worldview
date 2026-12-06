using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Application.UseCases;
using WorldView.Domain.Assets;
using WorldView.Domain.Geometry;
using WorldView.Domain.Maps;
using WorldView.Domain.Persistence;
using Xunit;

namespace WorldView.Application.Tests.UseCases;

public sealed class MapSceneGeometryAssetLoaderTests
{
    [Fact]
    public async Task LoadsPointGeometryAfterVerifyingActualBytesAndExactDecimalCoordinates()
    {
        var projectId = Guid.NewGuid();
        var mapId = Guid.NewGuid();
        var objectId = Guid.NewGuid();
        var assetId = Guid.NewGuid();
        var definition = CreateSpatialReference(projectId);
        var envelope = CreatePointEnvelope(definition.SpatialReferenceId, definition.PrecisionProfile!.ProfileId);
        var bytes = System.Text.Encoding.UTF8.GetBytes(envelope);
        var hash = AssetRules.Sha256Hex(bytes);
        var descriptor = CreateDescriptor(definition.SpatialReferenceId, assetId, hash, bytes.LongLength);
        var source = CreateSource(projectId, mapId, objectId, definition, descriptor);
        var store = new MemoryAssetStore(bytes);

        var loaded = await LoadMapSceneGeometryAssetsUseCase.ExecuteAsync(source, store);

        var item = Assert.Single(loaded);
        Assert.Equal(objectId, item.ObjectIdentityId);
        Assert.Equal("point_of_interest", item.TypeKey);
        var point = Assert.IsType<ExactPointGeometryPayload>(item.ValidatedGeometry.Geometry);
        Assert.Equal(12.34m, point.Position.X);
        Assert.Equal(-56.78m, point.Position.Y);
        Assert.Equal(hash, item.Descriptor.ContentHash);
    }

    [Fact]
    public async Task RejectsActualBytesWhoseHashDoesNotMatchManifestAndAssetMetadata()
    {
        var projectId = Guid.NewGuid();
        var mapId = Guid.NewGuid();
        var objectId = Guid.NewGuid();
        var assetId = Guid.NewGuid();
        var definition = CreateSpatialReference(projectId);
        var bytes = System.Text.Encoding.UTF8.GetBytes(
            CreatePointEnvelope(definition.SpatialReferenceId, definition.PrecisionProfile!.ProfileId));
        var wrongHash = new string('a', 64);
        var descriptor = CreateDescriptor(definition.SpatialReferenceId, assetId, wrongHash, bytes.LongLength);
        var source = CreateSource(projectId, mapId, objectId, definition, descriptor);

        await Assert.ThrowsAsync<CoreDomainDataException>(
            () => LoadMapSceneGeometryAssetsUseCase.ExecuteAsync(source, new MemoryAssetStore(bytes)));
    }

    [Fact]
    public async Task RejectsTruncatedAssetStreamBeforeParsingEnvelope()
    {
        var projectId = Guid.NewGuid();
        var mapId = Guid.NewGuid();
        var objectId = Guid.NewGuid();
        var assetId = Guid.NewGuid();
        var definition = CreateSpatialReference(projectId);
        var bytes = System.Text.Encoding.UTF8.GetBytes(
            CreatePointEnvelope(definition.SpatialReferenceId, definition.PrecisionProfile!.ProfileId));
        var descriptor = CreateDescriptor(definition.SpatialReferenceId, assetId, AssetRules.Sha256Hex(bytes), bytes.LongLength + 1);
        var source = CreateSource(projectId, mapId, objectId, definition, descriptor);

        await Assert.ThrowsAsync<CoreDomainDataException>(
            () => LoadMapSceneGeometryAssetsUseCase.ExecuteAsync(source, new MemoryAssetStore(bytes)));
    }

    [Fact]
    public async Task RejectsInvalidUtf8EvenWhenByteHashAndLengthAreCorrect()
    {
        var projectId = Guid.NewGuid();
        var mapId = Guid.NewGuid();
        var objectId = Guid.NewGuid();
        var assetId = Guid.NewGuid();
        var definition = CreateSpatialReference(projectId);
        var bytes = new byte[] { 0xff, 0xfe, 0xfd };
        var descriptor = CreateDescriptor(definition.SpatialReferenceId, assetId, AssetRules.Sha256Hex(bytes), bytes.LongLength);
        var source = CreateSource(projectId, mapId, objectId, definition, descriptor);

        await Assert.ThrowsAsync<CoreDomainDataException>(
            () => LoadMapSceneGeometryAssetsUseCase.ExecuteAsync(source, new MemoryAssetStore(bytes)));
    }


    [Fact]
    public void MapInitialStateIdentityUsesRevisionNotCursorVersion()
    {
        var projectId = Guid.NewGuid();
        var mapId = Guid.NewGuid();
        var revisionId = Guid.NewGuid();

        var firstRead = MapInitialStateContentIdentity.FromAuthoritativeRead(projectId, mapId, revisionId);
        // CursorVersion is deliberately not an input to this semantic identity factory.
        var laterReadWithSameActiveRevision = MapInitialStateContentIdentity.FromAuthoritativeRead(projectId, mapId, revisionId);
        var differentActiveRevision = MapInitialStateContentIdentity.FromAuthoritativeRead(projectId, mapId, Guid.NewGuid());

        Assert.Equal(firstRead, laterReadWithSameActiveRevision);
        Assert.NotEqual(firstRead, differentActiveRevision);
    }

    [Fact]
    public void SpatialReferenceIdentityIncludesDefinitionVersionAndFingerprint()
    {
        var projectId = Guid.NewGuid();
        var fingerprint = new string('a', 64);
        var identity = SpatialReferenceDefinitionIdentity.FromValidatedDefinition(projectId, "sr-local", 1, fingerprint);

        Assert.Equal(identity, SpatialReferenceDefinitionIdentity.FromValidatedDefinition(projectId, "sr-local", 1, fingerprint));
        Assert.NotEqual(identity, SpatialReferenceDefinitionIdentity.FromValidatedDefinition(projectId, "sr-local", 2, fingerprint));
        Assert.NotEqual(identity, SpatialReferenceDefinitionIdentity.FromValidatedDefinition(projectId, "sr-local", 1, new string('b', 64)));
    }

    [Fact]
    public async Task RejectsSourceSnapshotWhoseSpatialReferenceIdentityBelongsToAnotherProject()
    {
        var projectId = Guid.NewGuid();
        var mapId = Guid.NewGuid();
        var objectId = Guid.NewGuid();
        var assetId = Guid.NewGuid();
        var otherProjectId = Guid.NewGuid();
        var definition = CreateSpatialReference(otherProjectId);
        var bytes = System.Text.Encoding.UTF8.GetBytes(
            CreatePointEnvelope(definition.SpatialReferenceId, definition.PrecisionProfile!.ProfileId));
        var descriptor = CreateDescriptor(definition.SpatialReferenceId, assetId, AssetRules.Sha256Hex(bytes), bytes.LongLength);
        var source = CreateSource(projectId, mapId, objectId, definition, descriptor);

        await Assert.ThrowsAsync<CoreDomainConflictException>(
            () => LoadMapSceneGeometryAssetsUseCase.ExecuteAsync(source, new MemoryAssetStore(bytes)));
    }

    [Fact]
    public async Task RejectsMissingAssetStream()
    {
        var projectId = Guid.NewGuid();
        var mapId = Guid.NewGuid();
        var objectId = Guid.NewGuid();
        var assetId = Guid.NewGuid();
        var definition = CreateSpatialReference(projectId);
        var bytes = System.Text.Encoding.UTF8.GetBytes(
            CreatePointEnvelope(definition.SpatialReferenceId, definition.PrecisionProfile!.ProfileId));
        var descriptor = CreateDescriptor(definition.SpatialReferenceId, assetId, AssetRules.Sha256Hex(bytes), bytes.LongLength);
        var source = CreateSource(projectId, mapId, objectId, definition, descriptor);

        await Assert.ThrowsAsync<CoreDomainDataException>(
            () => LoadMapSceneGeometryAssetsUseCase.ExecuteAsync(source, new MemoryAssetStore(bytes, missing: true)));
    }

    [Fact]
    public async Task RejectsMalformedEnvelopeEvenWhenActualHashAndLengthMatch()
    {
        var projectId = Guid.NewGuid();
        var mapId = Guid.NewGuid();
        var objectId = Guid.NewGuid();
        var assetId = Guid.NewGuid();
        var definition = CreateSpatialReference(projectId);
        var bytes = System.Text.Encoding.UTF8.GetBytes("{not-json");
        var descriptor = CreateDescriptor(definition.SpatialReferenceId, assetId, AssetRules.Sha256Hex(bytes), bytes.LongLength);
        var source = CreateSource(projectId, mapId, objectId, definition, descriptor);

        await Assert.ThrowsAsync<CoreDomainDataException>(
            () => LoadMapSceneGeometryAssetsUseCase.ExecuteAsync(source, new MemoryAssetStore(bytes)));
    }

    [Fact]
    public async Task RejectsEnvelopeBoundToDifferentSpatialReference()
    {
        var projectId = Guid.NewGuid();
        var mapId = Guid.NewGuid();
        var objectId = Guid.NewGuid();
        var assetId = Guid.NewGuid();
        var definition = CreateSpatialReference(projectId);
        var bytes = System.Text.Encoding.UTF8.GetBytes(
            CreatePointEnvelope("other-spatial-reference", definition.PrecisionProfile!.ProfileId));
        var descriptor = CreateDescriptor(definition.SpatialReferenceId, assetId, AssetRules.Sha256Hex(bytes), bytes.LongLength);
        var source = CreateSource(projectId, mapId, objectId, definition, descriptor);

        await Assert.ThrowsAsync<CoreDomainDataException>(
            () => LoadMapSceneGeometryAssetsUseCase.ExecuteAsync(source, new MemoryAssetStore(bytes)));
    }

    private static SpatialReferenceDefinitionRecord CreateSpatialReference(Guid projectId) =>
        SpatialReferenceRules.Create(new SpatialReferenceDefinitionRecord
        {
            ProjectId = projectId,
            SpatialReferenceId = "test-local-sr",
            DefinitionVersion = 1,
            Kind = SpatialReferenceKind.LocalCartesian,
            CoordinateUnit = "world-unit",
            AxisOrder = SpatialAxisOrder.XY,
            Dimension = 2,
            ValidDomainJson = "{}",
            WrapBehavior = SpatialWrapBehavior.None,
            VerticalReferenceId = null,
            PrecisionProfile = new CoordinatePrecisionProfileRecord
            {
                ProfileId = "test-precision",
                Version = 1,
                CoordinateUnit = "world-unit",
                AxisOrder = SpatialAxisOrder.XY,
                NumericRepresentation = "decimal-fixed/2",
                MaximumAbsoluteQuantizationError = 0.000001m,
                RoundingMode = MidpointRounding.ToEven,
                MinimumAuthoringTolerance = 0.01m,
                SmallestMeaningfulFeatureSize = 0.01m,
            },
            DefinitionParametersJson = "{\"origin\":\"test\"}",
            MeasurementCapabilitiesJson = "{}",
            ProvenanceJson = "{\"kind\":\"test\"}",
            DefinitionFingerprint = string.Empty,
            CreatedAtUtcMs = 1,
        });

    private static string CreatePointEnvelope(string spatialReferenceId, string precisionProfileId) =>
        $$"""{"format_id":"worldview.geometry-json","format_version":1,"spatial_reference_id":"{{spatialReferenceId}}","axis_order":"XY","unit":"world-unit","coordinate_precision_profile_id":"{{precisionProfileId}}","geometry_family":"point","dimension":2,"body":[12.34,-56.78]}""";

    private static MapSceneGeometryAssetDescriptor CreateDescriptor(
        string spatialReferenceId, Guid assetId, string hash, long byteLength) =>
        new(
            Guid.NewGuid(), "location", "point", 2, spatialReferenceId, 1, assetId, hash,
            null, null, byteLength, "sha-256", "application/json", "1",
            AssetRules.ContentAddressedRelativePath(hash));

    private static MapSceneProjectionSourceSnapshot CreateSource(
        Guid projectId, Guid mapId, Guid objectId,
        SpatialReferenceDefinitionRecord definition,
        MapSceneGeometryAssetDescriptor descriptor)
    {
        var profile = definition.PrecisionProfile!;
        var sr = new MapSceneSpatialReferenceSnapshot(
            definition.ProjectId,
            definition.SpatialReferenceId,
            definition.DefinitionVersion,
            definition.Kind.ToString(),
            definition.CoordinateUnit,
            definition.AxisOrder.ToString(),
            definition.Dimension,
            definition.ValidDomainJson,
            definition.WrapBehavior.ToString(),
            definition.VerticalReferenceId,
            new MapScenePrecisionProfileSnapshot(
                profile.ProfileId, profile.Version, profile.CoordinateUnit, profile.AxisOrder.ToString(),
                profile.NumericRepresentation, profile.MaximumAbsoluteQuantizationError,
                profile.RoundingMode.ToString(), profile.MinimumAuthoringTolerance, profile.SmallestMeaningfulFeatureSize),
            definition.DefinitionParametersJson,
            definition.MeasurementCapabilitiesJson,
            definition.ProvenanceJson,
            definition.DefinitionFingerprint,
            definition.CreatedAtUtcMs);

        return new MapSceneProjectionSourceSnapshot(
            projectId,
            mapId,
            Guid.NewGuid().ToString("D"),
            1,
            MapInitialStateContentIdentity.FromAuthoritativeRead(projectId, mapId, Guid.NewGuid()),
            SpatialReferenceDefinitionIdentity.FromValidatedDefinition(
                projectId, definition.SpatialReferenceId, definition.DefinitionVersion, definition.DefinitionFingerprint),
            SpatialReferenceAdmissionBranch.BranchB,
            sr,
            null,
            new[]
            {
                new MapSceneProjectionMemberSnapshot(
                    objectId,
                    "point_of_interest",
                    "world-view.object-type.point_of_interest.v1",
                    2,
                    new[] { descriptor }),
            });
    }

    private sealed class MemoryAssetStore(byte[] bytes, bool missing = false) : IAssetStore
    {
        public string RootPath => "memory://assets";

        public Task<AssetPutResult> PutAsync(Stream content, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Stream?> OpenReadAsync(string contentHash, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<Stream?>(missing ? null : new MemoryStream(bytes, writable: false));
        }

        public bool Exists(string contentHash) => true;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
