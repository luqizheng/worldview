using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Domain.Assets;
using WorldView.Domain.Geometry;
using WorldView.Domain.Persistence;

namespace WorldView.Application.UseCases;

/// <summary>Result of a successful envelope validation pass (facts come from the actual bytes).</summary>
public sealed record ValidateGeometryAssetEnvelopeResult
{
    public required Guid AssetId { get; init; }
    public required string ContentHash { get; init; }
    public required long ByteLength { get; init; }
    public required string EnvelopeSchemaId { get; init; }
    public required long EnvelopeSchemaVersion { get; init; }
    public required string GeometryFamily { get; init; }
    public required int Dimension { get; init; }
    public required string AxisOrder { get; init; }
    public required string Unit { get; init; }
    public required string CoordinatePrecisionProfileId { get; init; }
    public required string SpatialReferenceId { get; init; }
}

/// <summary>
/// FOUNDATION-01C-R2 §4.3 — the trusted generation flow for geometry envelope validation
/// evidence. It is deliberately separate from <see cref="VerifyAssetIntegrityUseCase"/>: integrity
/// verification answers "do these bytes hash to the declared hash?", envelope validation answers
/// "are these bytes a valid worldview.geometry-json envelope, and what do they describe?".
///
/// All expensive work (file read, UTF-8 decode, JSON parse, hashing) happens outside any SQLite
/// write transaction. Only the short evidence write is transactional, and it re-checks the proof
/// against the persisted Asset row.
/// </summary>
public sealed class ValidateGeometryAssetEnvelopeUseCase
{
    private readonly ICoreDomainDatabase _database;
    private readonly IAssetStore _assetStore;
    private readonly TimeProvider _timeProvider;

    public ValidateGeometryAssetEnvelopeUseCase(
        ICoreDomainDatabase database,
        IAssetStore assetStore,
        TimeProvider? timeProvider = null)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _assetStore = assetStore ?? throw new ArgumentNullException(nameof(assetStore));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<ValidateGeometryAssetEnvelopeResult> ExecuteAsync(
        Guid projectId,
        Guid assetId,
        CancellationToken cancellationToken = default)
    {
        var asset = _database.FindAsset(projectId, assetId)
            ?? throw new CoreDomainConflictException(
                $"Asset {assetId} 不存在或不属于项目 {projectId}，无法执行 envelope 语义验证。");

        var nowUtcMs = _timeProvider.GetUtcNow().ToUnixTimeMilliseconds();
        byte[] bytes;
        try
        {
            await using var content = await _assetStore.OpenReadAsync(asset.ContentHash, cancellationToken)
                .ConfigureAwait(false);
            if (content is null)
            {
                _database.RecordAssetIntegrityFailure(
                    projectId, assetId, AssetIntegrityState.Missing, nowUtcMs);
                throw new CoreDomainConflictException(
                    $"Asset {assetId} 的字节在 Asset Store 中缺失，无法执行 envelope 语义验证。");
            }

            using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
            bytes = buffer.ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _database.RecordAssetIntegrityFailure(
                projectId, assetId, AssetIntegrityState.Corrupt, nowUtcMs);
            throw new CoreDomainConflictException(
                $"Asset {assetId} 的字节读取失败：{ex.Message}", ex);
        }

        var digest = await AssetByteDigest.MeasureAsync(
            new MemoryStream(bytes, writable: false), cancellationToken).ConfigureAwait(false);
        if (!string.Equals(digest.ContentHash, asset.ContentHash, StringComparison.Ordinal)
            || digest.ByteLength != asset.ByteLength)
        {
            _database.RecordAssetIntegrityFailure(
                projectId, assetId, AssetIntegrityState.Corrupt, nowUtcMs);
            throw new CoreDomainConflictException(
                $"Asset {assetId} 的实际字节与元数据不一致（预期 hash {asset.ContentHash} / 长度 {asset.ByteLength}，"
                + $"实际 hash {digest.ContentHash} / 长度 {digest.ByteLength}）；拒绝 envelope 语义验证。");
        }

        if (asset.IntegrityState != AssetIntegrityState.Verified)
        {
            _database.MarkAssetVerified(projectId, assetId, digest, nowUtcMs);
        }

        // Bytes are proven to be exactly the Asset's immutable content, so the semantic facts can
        // now be bound to the Asset identity without any caller-supplied claim.
        var proof = GeometryEnvelopeValidator.Validate(bytes);
        _database.RecordAssetEnvelopeValidation(projectId, assetId, proof, nowUtcMs);

        return new ValidateGeometryAssetEnvelopeResult
        {
            AssetId = assetId,
            ContentHash = proof.ContentHash,
            ByteLength = proof.ByteLength,
            EnvelopeSchemaId = proof.EnvelopeSchemaId,
            EnvelopeSchemaVersion = proof.EnvelopeSchemaVersion,
            GeometryFamily = proof.GeometryFamily,
            Dimension = proof.Dimension,
            AxisOrder = proof.AxisOrder,
            Unit = proof.Unit,
            CoordinatePrecisionProfileId = proof.CoordinatePrecisionProfileId,
            SpatialReferenceId = proof.SpatialReferenceId,
        };
    }
}
