using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WorldView.Domain.Assets;
using WorldView.Domain.Geometry;
using WorldView.Domain.Persistence;
using WorldView.Infrastructure.Persistence.CoreDomain.EfCore;

namespace WorldView.Infrastructure.Persistence.CoreDomain;

/// <summary>
/// Asset authoritative metadata and typed definition links, persisted through the
/// Core Domain EF model. Asset bytes remain in the external content-addressed store.
/// Every compound write is serialized by the package connection coordinator and committed
/// as one SQLite transaction.
/// </summary>
public sealed partial class SqliteCoreDomainDatabase
{
    public AssetRecord? FindAsset(Guid projectId, Guid assetId) =>
        _ef.Execute(db =>
        {
            var entity = db.Assets.AsNoTracking()
                .SingleOrDefault(x => x.ProjectId == projectId && x.AssetId == assetId);
            return entity is null ? null : MapAsset(entity);
        });

    public AssetRecord? FindAssetByContentHash(Guid projectId, string hashAlgorithm, string contentHash)
    {
        var normalizedHash = AssetRules.NormalizeContentHash(contentHash);
        return _ef.Execute(db =>
        {
            var entity = db.Assets.AsNoTracking().SingleOrDefault(x =>
                x.ProjectId == projectId
                && x.HashAlgorithm == hashAlgorithm
                && x.ContentHash == normalizedHash);
            return entity is null ? null : MapAsset(entity);
        });
    }

    public IReadOnlyList<AssetRecord> ListAssets(Guid projectId) =>
        _ef.Execute(db => (IReadOnlyList<AssetRecord>)db.Assets.AsNoTracking()
            .Where(x => x.ProjectId == projectId)
            .OrderBy(x => x.AssetId)
            .AsEnumerable()
            .Select(MapAsset)
            .ToArray());

    public AssetRecord RegisterAsset(RegisterAssetPlan plan)
    {
        return _ef.Execute(db =>
        {
            using var transaction = db.Database.BeginTransaction();
            try
            {
                var entity = new CoreAssetEntity
                {
                    AssetId = plan.AssetId,
                    ProjectId = plan.ProjectId,
                    ContentHash = AssetRules.NormalizeContentHash(plan.ContentHash),
                    HashAlgorithm = "sha-256",
                    ByteLength = plan.ByteLength,
                    MediaType = plan.MediaType,
                    FormatVersion = plan.FormatVersion,
                    RelativePath = AssetRules.ContentAddressedRelativePath(plan.ContentHash),
                    PublicationState = "published",
                    IntegrityState = "unverified",
                    CreatedAtUtcMs = plan.CreatedAtUtcMs,
                };

                db.Assets.Add(entity);
                SaveChangesOrThrowSqlite(db);
                transaction.Commit();
                return MapAsset(entity);
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqliteException sqlite)
            {
                transaction.Rollback();
                throw sqlite;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        });
    }

    public void RecordAssetIntegrityFailure(
        Guid projectId,
        Guid assetId,
        AssetIntegrityState integrityState,
        long nowUtcMs)
    {
        _ = nowUtcMs; // The V1 asset metadata schema intentionally has no updated_at column.
        var stateText = integrityState switch
        {
            AssetIntegrityState.Corrupt => "corrupt",
            AssetIntegrityState.Missing => "missing",
            _ => throw new CoreDomainConflictException(
                "完整性失败接口只接受 Corrupt 或 Missing，Verified 必须通过字节验证证据写入。"),
        };

        _ef.Execute(db =>
        {
            using var transaction = db.Database.BeginTransaction();
            try
            {
                var entity = db.Assets.SingleOrDefault(x =>
                    x.ProjectId == projectId && x.AssetId == assetId);
                if (entity is null)
                {
                    throw new CoreDomainConflictException(
                        $"Asset {assetId} 不存在或不属于项目 {projectId}，无法记录完整性失败。");
                }

                entity.IntegrityState = stateText;
                SaveChangesOrThrowSqlite(db);
                transaction.Commit();
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqliteException sqlite)
            {
                transaction.Rollback();
                throw sqlite;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        });
    }

    public void MarkAssetVerified(
        Guid projectId,
        Guid assetId,
        AssetByteDigest digest,
        long nowUtcMs)
    {
        _ = nowUtcMs; // The V1 asset metadata schema intentionally has no updated_at column.
        ArgumentNullException.ThrowIfNull(digest);

        _ef.Execute(db =>
        {
            using var transaction = db.Database.BeginTransaction();
            try
            {
                var entity = db.Assets.SingleOrDefault(x =>
                    x.ProjectId == projectId && x.AssetId == assetId);
                if (entity is null)
                {
                    throw new CoreDomainConflictException(
                        $"Asset {assetId} 不存在或不属于项目 {projectId}，无法标记 Verified。");
                }

                // 写事务内重读当前元数据：只接受与当前 content_hash/byte_length 完全一致的
                // 实测摘要（摘要本身只能来自真实字节流测量，无法凭空构造——Task 002-A）。
                if (!string.Equals(entity.HashAlgorithm, "sha-256", StringComparison.Ordinal)
                    || !string.Equals(entity.ContentHash, digest.ContentHash, StringComparison.Ordinal)
                    || entity.ByteLength != digest.ByteLength)
                {
                    throw new CoreDomainConflictException(
                        "Asset 实测字节摘要与当前元数据不匹配（metadata 已变化或摘要过期），拒绝写入 Verified。");
                }

                entity.IntegrityState = "verified";
                SaveChangesOrThrowSqlite(db);
                transaction.Commit();
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqliteException sqlite)
            {
                transaction.Rollback();
                throw sqlite;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        });
    }

    /// <summary>
    /// FOUNDATION-01C §5: every committed revision-scoped link is a formal Asset reference,
    /// regardless of branch, active cursor or Map lifecycle. Definition links and historical
    /// revision links therefore both protect bytes from orphan cleanup; only an Asset with no
    /// Definition link and no revision link in any committed revision is an orphan.
    /// </summary>
    public IReadOnlyList<Guid> FindOrphanAssetIds(Guid projectId) =>
        _ef.Execute(db => (IReadOnlyList<Guid>)db.Assets.AsNoTracking()
            .Where(asset => asset.ProjectId == projectId
                && !db.ObjectDefinitionAssets.Any(link =>
                    link.project_id == asset.ProjectId && link.asset_id == asset.AssetId)
                && !db.MapInitialStateRevisionAssets.Any(link =>
                    link.project_id == asset.ProjectId && link.asset_id == asset.AssetId))
            .OrderBy(asset => asset.AssetId)
            .Select(asset => asset.AssetId)
            .ToArray());

    public ObjectDefinitionAssetLinkRecord? FindDefinitionAssetLink(
        Guid projectId,
        Guid objectIdentityId,
        Guid assetId,
        string role) =>
        _ef.Execute(db =>
        {
            var entity = db.ObjectDefinitionAssets.AsNoTracking().SingleOrDefault(x =>
                x.project_id == projectId
                && x.object_identity_id == objectIdentityId
                && x.asset_id == assetId
                && x.role == role);
            return entity is null ? null : MapDefinitionAssetLink(entity);
        });

    public IReadOnlyList<ObjectDefinitionAssetLinkRecord> ListDefinitionAssetLinks(
        Guid projectId,
        Guid objectIdentityId) =>
        _ef.Execute(db => (IReadOnlyList<ObjectDefinitionAssetLinkRecord>)db.ObjectDefinitionAssets
            .AsNoTracking()
            .Where(x => x.project_id == projectId && x.object_identity_id == objectIdentityId)
            .OrderBy(x => x.asset_id)
            .ThenBy(x => x.role)
            .AsEnumerable()
            .Select(MapDefinitionAssetLink)
            .ToArray());

    public void LinkDefinitionAsset(LinkDefinitionAssetPlan plan)
    {
        _ef.Execute(db =>
        {
            using var transaction = db.Database.BeginTransaction();
            try
            {
                db.ObjectDefinitionAssets.Add(new CoreObjectDefinitionAssetEntity
                {
                    object_definition_asset_id = plan.ObjectDefinitionAssetId,
                    project_id = plan.ProjectId,
                    object_identity_id = plan.ObjectIdentityId,
                    asset_id = plan.AssetId,
                    role = plan.Role,
                    created_at_utc_ms = plan.CreatedAtUtcMs,
                });

                SaveChangesOrThrowSqlite(db);
                transaction.Commit();
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqliteException sqlite)
            {
                transaction.Rollback();
                throw sqlite;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        });
    }

    public void UnlinkDefinitionAsset(Guid projectId, Guid objectIdentityId, Guid assetId, string role)
    {
        _ef.Execute(db =>
        {
            using var transaction = db.Database.BeginTransaction();
            try
            {
                var entity = db.ObjectDefinitionAssets.SingleOrDefault(x =>
                    x.project_id == projectId
                    && x.object_identity_id == objectIdentityId
                    && x.asset_id == assetId
                    && x.role == role);
                if (entity is null)
                {
                    throw new CoreDomainConflictException("definition Asset link 不存在，无法移除。");
                }

                db.ObjectDefinitionAssets.Remove(entity);
                SaveChangesOrThrowSqlite(db);
                transaction.Commit();
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqliteException sqlite)
            {
                transaction.Rollback();
                throw sqlite;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        });
    }

    private static AssetRecord MapAsset(CoreAssetEntity entity)
    {
        var integrity = entity.IntegrityState switch
        {
            "verified" => AssetIntegrityState.Verified,
            "unverified" => AssetIntegrityState.Unverified,
            "corrupt" => AssetIntegrityState.Corrupt,
            "missing" => AssetIntegrityState.Missing,
            _ => throw new CoreDomainDataException(
                $"integrity_state \"{entity.IntegrityState}\" 不可识别。"),
        };

        if (!AssetRules.IsSha256Hex(entity.ContentHash))
        {
            throw new CoreDomainDataException(
                $"content_hash \"{entity.ContentHash}\" 不是规范 SHA-256 表示（数据损坏）。");
        }

        if (entity.PublicationState != "published")
        {
            throw new CoreDomainDataException(
                $"publication_state \"{entity.PublicationState}\" 不可识别。");
        }

        return new AssetRecord
        {
            AssetId = entity.AssetId,
            ProjectId = entity.ProjectId,
            ContentHash = entity.ContentHash,
            HashAlgorithm = entity.HashAlgorithm,
            ByteLength = entity.ByteLength,
            MediaType = entity.MediaType,
            FormatVersion = entity.FormatVersion,
            RelativePath = AssetRules.NormalizeRelativePath(entity.RelativePath),
            PublicationState = AssetPublicationState.Published,
            IntegrityState = integrity,
            CreatedAtUtcMs = entity.CreatedAtUtcMs,
        };
    }

    /// <summary>
    /// FOUNDATION-01C-R2 §4.3: persist envelope semantic validation evidence. This is a separate
    /// fact from integrity: the transaction re-reads the Asset row and only accepts a proof that
    /// was measured from bytes whose hash/length equal the current immutable metadata. Evidence is
    /// write-once; an identical replay is idempotent, any difference is a conflict.
    /// </summary>
    public void RecordAssetEnvelopeValidation(
        Guid projectId,
        Guid assetId,
        EnvelopeValidationProof proof,
        long nowUtcMs)
    {
        ArgumentNullException.ThrowIfNull(proof);

        _ef.Execute(db =>
        {
            using var transaction = db.Database.BeginTransaction();
            try
            {
                var asset = db.Assets.SingleOrDefault(x =>
                    x.ProjectId == projectId && x.AssetId == assetId)
                    ?? throw new CoreDomainConflictException(
                        $"Asset {assetId} 不存在或不属于项目 {projectId}，无法记录 envelope 验证证据。");

                if (!string.Equals(asset.IntegrityState, "verified", StringComparison.Ordinal))
                {
                    throw new CoreDomainConflictException(
                        $"Asset {assetId} integrity_state 为 {asset.IntegrityState}；envelope 语义验证只能针对已 Verified 的不可变字节。");
                }

                if (!string.Equals(asset.HashAlgorithm, "sha-256", StringComparison.Ordinal)
                    || !string.Equals(asset.ContentHash, proof.ContentHash, StringComparison.Ordinal)
                    || asset.ByteLength != proof.ByteLength)
                {
                    throw new CoreDomainConflictException(
                        "envelope 验证凭证与当前 Asset content_hash / byte_length 不匹配（metadata 已变化或凭证过期），拒绝写入证据。");
                }

                // PA-05：证据身份是 (project, asset, validator_version)。同一版本内幂等重放；
                // 不同版本（如历史 v1 与当前 v2）作为不可变行共存，互不覆盖。
                var existing = db.AssetEnvelopeValidations.SingleOrDefault(x =>
                    x.project_id == projectId
                    && x.asset_id == assetId
                    && x.validator_version == proof.ValidatorVersion);
                if (existing is not null)
                {
                    if (!EnvelopeEvidenceMatches(existing, proof))
                    {
                        throw new CoreDomainConflictException(
                            $"Asset {assetId} 已存在相同 validator version 的不同 envelope 验证证据；证据不可改写，内容变化必须发布新 Asset 并重新验证。");
                    }

                    transaction.Commit();
                    return;
                }

                db.AssetEnvelopeValidations.Add(new CoreAssetEnvelopeValidationEntity
                {
                    project_id = projectId,
                    asset_id = assetId,
                    content_hash = proof.ContentHash,
                    byte_length = proof.ByteLength,
                    envelope_schema_id = proof.EnvelopeSchemaId,
                    envelope_schema_version = proof.EnvelopeSchemaVersion,
                    geometry_family = proof.GeometryFamily,
                    dimension = proof.Dimension,
                    axis_order = proof.AxisOrder,
                    unit = proof.Unit,
                    coordinate_precision_profile_id = proof.CoordinatePrecisionProfileId,
                    spatial_reference_id = proof.SpatialReferenceId,
                    validator_version = proof.ValidatorVersion,
                    validated_at_utc_ms = nowUtcMs,
                });

                SaveChangesOrThrowSqlite(db);
                transaction.Commit();
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqliteException sqlite)
            {
                transaction.Rollback();
                throw sqlite;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        });
    }

    /// <summary>
    /// PA-05：当前读取只选择当前受支持的 validator version（v2）。历史 v1 行保留为
    /// 不可变非授权记录，永远不会由本读取返回，因此旧验证结果不能授权新规则发布。
    /// </summary>
    public AssetEnvelopeValidationRecord? FindAssetEnvelopeValidation(Guid projectId, Guid assetId) =>
        _ef.Execute(db =>
        {
            var entity = db.AssetEnvelopeValidations.AsNoTracking().SingleOrDefault(x =>
                x.project_id == projectId
                && x.asset_id == assetId
                && x.validator_version == AssetEnvelopeValidationRules.ValidatorVersion);
            return entity is null ? null : MapEnvelopeValidation(entity);
        });

    private static bool EnvelopeEvidenceMatches(
        CoreAssetEnvelopeValidationEntity entity,
        EnvelopeValidationProof proof) =>
        string.Equals(entity.content_hash, proof.ContentHash, StringComparison.Ordinal)
        && entity.byte_length == proof.ByteLength
        && string.Equals(entity.envelope_schema_id, proof.EnvelopeSchemaId, StringComparison.Ordinal)
        && entity.envelope_schema_version == proof.EnvelopeSchemaVersion
        && string.Equals(entity.geometry_family, proof.GeometryFamily, StringComparison.Ordinal)
        && entity.dimension == proof.Dimension
        && string.Equals(entity.axis_order, proof.AxisOrder, StringComparison.Ordinal)
        && string.Equals(entity.unit, proof.Unit, StringComparison.Ordinal)
        && string.Equals(
            entity.coordinate_precision_profile_id, proof.CoordinatePrecisionProfileId, StringComparison.Ordinal)
        && string.Equals(entity.spatial_reference_id, proof.SpatialReferenceId, StringComparison.Ordinal)
        && string.Equals(entity.validator_version, proof.ValidatorVersion, StringComparison.Ordinal);

    private static AssetEnvelopeValidationRecord MapEnvelopeValidation(
        CoreAssetEnvelopeValidationEntity entity)
    {
        if (!AssetRules.IsSha256Hex(entity.content_hash))
        {
            throw new CoreDomainDataException(
                $"envelope validation evidence 的 content_hash \"{entity.content_hash}\" 不是规范 SHA-256（数据损坏）。");
        }

        if (!string.Equals(entity.envelope_schema_id, AssetEnvelopeValidationRules.EnvelopeSchemaId, StringComparison.Ordinal))
        {
            throw new CoreDomainDataException(
                $"envelope validation evidence 的 schema \"{entity.envelope_schema_id}\" 不受支持（数据损坏）。");
        }

        if (!GeometryAssetEnvelope.IsSupportedFormatVersion(entity.envelope_schema_version))
        {
            throw new CoreDomainDataException(
                $"envelope validation evidence 的 schema version {entity.envelope_schema_version} 不受支持（数据损坏）。");
        }

        if (!GeometryRules.KnownFamilies.Contains(entity.geometry_family, StringComparer.Ordinal))
        {
            throw new CoreDomainDataException(
                $"envelope validation evidence 的 geometry_family \"{entity.geometry_family}\" 不在 V1 词汇内（数据损坏）。");
        }

        // FOUNDATION-01C-R2.1: axis order and unit are semantic facts. A row that carries an
        // unsupported axis order or a malformed unit cannot be read as authorization evidence.
        if (!GeometryAssetEnvelope.IsSupportedAxisOrder(entity.axis_order))
        {
            throw new CoreDomainDataException(
                $"envelope validation evidence 的 axis_order \"{entity.axis_order}\" 不在受支持词汇内（数据损坏）。");
        }

        if (!GeometryAssetEnvelope.IsSupportedUnit(entity.unit))
        {
            throw new CoreDomainDataException(
                $"envelope validation evidence 的 unit \"{entity.unit}\" 不在受支持词汇内（数据损坏）。");
        }

        return new AssetEnvelopeValidationRecord
        {
            ProjectId = entity.project_id,
            AssetId = entity.asset_id,
            ContentHash = entity.content_hash,
            ByteLength = entity.byte_length,
            EnvelopeSchemaId = entity.envelope_schema_id,
            EnvelopeSchemaVersion = entity.envelope_schema_version,
            GeometryFamily = entity.geometry_family,
            Dimension = entity.dimension,
            AxisOrder = entity.axis_order,
            Unit = entity.unit,
            CoordinatePrecisionProfileId = entity.coordinate_precision_profile_id,
            SpatialReferenceId = entity.spatial_reference_id,
            ValidatorVersion = entity.validator_version,
            ValidatedAtUtcMs = entity.validated_at_utc_ms,
        };
    }

    private static ObjectDefinitionAssetLinkRecord MapDefinitionAssetLink(
        CoreObjectDefinitionAssetEntity entity) => new()
        {
            ObjectDefinitionAssetId = entity.object_definition_asset_id,
            ProjectId = entity.project_id,
            ObjectIdentityId = entity.object_identity_id,
            AssetId = entity.asset_id,
            Role = entity.role,
            CreatedAtUtcMs = entity.created_at_utc_ms,
        };

    private static void SaveChangesOrThrowSqlite(CoreDomainDbContext db)
    {
        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException sqlite)
        {
            throw sqlite;
        }
    }
}
