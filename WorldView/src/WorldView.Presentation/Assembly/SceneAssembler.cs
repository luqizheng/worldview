using System;
using System.Collections.Generic;
using WorldView.Application.Abstractions;
using WorldView.Domain.Time;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Results;
using WorldView.Presentation.Scene;
using WorldView.Presentation.Text;
using WorldView.Presentation.Projection;

namespace WorldView.Presentation.Assembly;

/// <summary>
/// 场景装配器（PRA-01 契约 §5 / M1 Profile §6.1）：接收经校验的
/// PresentationContext 与上下文印记的子系统结果，整体校验后产出完整
/// 不可变 SceneSnapshot。不访问数据库、不做隐式 Domain 查询、不创建
/// 地图业务数据、不承担绘制。混合上下文、缺失必填、不支持的 schema
/// 或装配版本一律整体拒绝（拒绝是错误，不是可忽略的警告）。
///
/// M1 只组装空白场景：背景图层（Order 0）+ 显式可选图层（按输入列表的
/// 显式顺序依次编排序号；与完成顺序无关）。
///
/// 实现程序集内部装配抽象 <see cref="ISceneAssembler"/>（对程序集外不可见）；
/// sealed 类——不提供公共继承/重写扩展点。
/// </summary>
public sealed class SceneAssembler : ISceneAssembler
{
    /// <summary>本装配器支持的装配语义版本（与上下文 SceneAssemblerVersion 必须一致）。</summary>
    public const int SupportedSceneAssemblerVersion = PresentationAssemblerVersions.BlankScene;

    /// <summary>
    /// 装配 M1 空白场景快照。
    /// </summary>
    /// <param name="context">经校验的呈现上下文（快照身份来源）。</param>
    /// <param name="requiredBlankScene">必填的空白场景子系统结果（必须与上下文同指纹、Completed、schema 受支持）。</param>
    /// <param name="explicitlyOptionalLayers">显式声明为可选的图层结果；null = 显式缺省（合法）。
    /// 出现的元素仍必须完整、同指纹、schema 受支持——可选豁免的是缺失，不是损坏。</param>
    /// <param name="candidateSnapshotVersion">发布器预分配的候选快照版本（≥ 1）。</param>
    public SceneAssemblyResult Assemble(
        PresentationContext context,
        PresentationResult<BlankSceneContent> requiredBlankScene,
        IReadOnlyList<PresentationResult<SceneLayerDescriptor>>? explicitlyOptionalLayers,
        long candidateSnapshotVersion)
    {
        if (context is null)
        {
            return SceneAssemblyResult.Rejected("context_missing", "缺少 PresentationContext，无法装配。");
        }

        if (candidateSnapshotVersion < 1)
        {
            return SceneAssemblyResult.Rejected(
                "invalid_snapshot_version",
                $"候选快照版本非法（{candidateSnapshotVersion}）；版本必须由发布器分配（≥ 1）。");
        }

        if (context.SceneAssemblerVersion != SupportedSceneAssemblerVersion)
        {
            return SceneAssemblyResult.Rejected(
                "scene_assembler_version_unsupported",
                $"上下文装配版本 v{context.SceneAssemblerVersion} 不受本装配器（v{SupportedSceneAssemblerVersion}）支持。");
        }

        if (requiredBlankScene is null)
        {
            return SceneAssemblyResult.Rejected("required_input_missing", "缺少必填的空白场景子系统结果。");
        }

        if (requiredBlankScene.Status != PresentationResultStatus.Completed || requiredBlankScene.Payload is null)
        {
            return SceneAssemblyResult.Rejected(
                "required_input_incomplete",
                $"空白场景子系统结果不完整（{requiredBlankScene.Status}）：{requiredBlankScene.Diagnostic}。");
        }

        if (requiredBlankScene.Fingerprint != context.Fingerprint)
        {
            return SceneAssemblyResult.Rejected(
                "required_input_context_mismatch",
                $"空白场景结果指纹（{requiredBlankScene.Fingerprint}）与上下文指纹（{context.Fingerprint}）不一致。");
        }

        if (requiredBlankScene.SchemaVersion != PresentationResultSchemas.BlankScene)
        {
            return SceneAssemblyResult.Rejected(
                "required_input_schema_unsupported",
                $"空白场景 schema v{requiredBlankScene.SchemaVersion} 不受支持（期望 v{PresentationResultSchemas.BlankScene}）。");
        }

        if (!string.Equals(requiredBlankScene.SubsystemName, PresentationSubsystems.BlankScene, StringComparison.Ordinal))
        {
            return SceneAssemblyResult.Rejected(
                "required_input_subsystem_unexpected",
                $"子系统名 \"{requiredBlankScene.SubsystemName}\" 非空白场景子系统（期望 \"{PresentationSubsystems.BlankScene}\"）。");
        }

        // 顺序权威：背景 Order 固定为 0；可选图层按输入列表的显式顺序依次编号，
        // 与任何任务完成顺序无关（PRA-01 §4.3）。
        var layers = new List<SceneLayer>
        {
            new(SceneLayerIds.Background, order: 0, new SceneItem[] { requiredBlankScene.Payload.Background }),
        };

        if (explicitlyOptionalLayers is not null)
        {
            for (var i = 0; i < explicitlyOptionalLayers.Count; i++)
            {
                var optional = explicitlyOptionalLayers[i];
                if (optional is null)
                {
                    return SceneAssemblyResult.Rejected(
                        "optional_input_null_element",
                        $"显式可选图层列表第 {i} 项为 null（缺失必须以省略表达，不得以 null 占位）。");
                }

                if (optional.Status != PresentationResultStatus.Completed || optional.Payload is null)
                {
                    return SceneAssemblyResult.Rejected(
                        "optional_input_incomplete",
                        $"显式可选图层 \"{optional.SubsystemName}\" 不完整（{optional.Status}）：{optional.Diagnostic}。");
                }

                if (optional.Fingerprint != context.Fingerprint)
                {
                    return SceneAssemblyResult.Rejected(
                        "optional_input_context_mismatch",
                        $"显式可选图层 \"{optional.SubsystemName}\" 指纹（{optional.Fingerprint}）与上下文指纹（{context.Fingerprint}）不一致。");
                }

                if (optional.SchemaVersion != PresentationResultSchemas.SceneLayerDescriptor)
                {
                    return SceneAssemblyResult.Rejected(
                        "optional_input_schema_unsupported",
                        $"显式可选图层 \"{optional.SubsystemName}\" schema v{optional.SchemaVersion} 不受支持。");
                }

                layers.Add(new SceneLayer(optional.Payload.LayerId, order: i + 1, optional.Payload.Items));
            }
        }

        var snapshot = new SceneSnapshot(
            context,
            candidateSnapshotVersion,
            layers,
            SceneContentIdentity.ComputeBlankScene(context));
        return SceneAssemblyResult.Ok(snapshot);
    }

    /// <summary>
    /// Assemble a complete content snapshot (background + one deterministic geometry layer).
    /// This is distinct from the source-free blank-scene v1 / SCID1 path above.
    /// </summary>
    public SceneAssemblyResult AssembleContent(
        PresentationContext context,
        PresentationResult<BlankSceneContent> requiredBackground,
        PresentationResult<ContentSceneProjection> requiredContent,
        MapInitialStateContentIdentity expectedMapInitialState,
        SpatialReferenceDefinitionIdentity expectedSpatialReference,
        long candidateSnapshotVersion,
        IReadOnlyList<PresentationResult<SceneLayerDescriptor>>? explicitlyOptionalLayers = null)
    {
        if (context is null)
            return SceneAssemblyResult.Rejected("context_missing", "缺少 PresentationContext，无法装配内容场景。");
        if (candidateSnapshotVersion < 1)
            return SceneAssemblyResult.Rejected("invalid_snapshot_version", "候选快照版本必须为正整数。");
        if (context.SceneAssemblerVersion != PresentationAssemblerVersions.ContentProjection)
            return SceneAssemblyResult.Rejected("scene_assembler_version_unsupported", "内容场景必须使用 assembler v3。");
        if (context.WorldStateRevision is not WorldStateRevision.NotEvaluated)
            return SceneAssemblyResult.Rejected("world_state_not_supported", "当前 M1 内容场景只允许 NotEvaluated。");
        if (!HistoricalTime.Epoch.Equals(context.HistoricalTime))
            return SceneAssemblyResult.Rejected("historical_time_unsupported", "当前 M1 内容场景只支持 Epoch。");
        if (context.Projection is not ProjectionDefinition.NotConfigured)
            return SceneAssemblyResult.Rejected("projection_unsupported", "当前 M1 内容场景只支持 NotConfigured 投影状态。");
        if (!string.Equals(context.StyleToken, PresentationTokens.BuiltinNeutralStyle, StringComparison.Ordinal))
            return SceneAssemblyResult.Rejected("style_token_unsupported", "当前 M1 内容场景只支持已批准的 BuiltinNeutralStyle/v1。");
        if (expectedMapInitialState is null || expectedSpatialReference is null)
            return SceneAssemblyResult.Rejected("source_identity_missing", "内容装配必须提供两种权威来源身份。");

        if (requiredBackground is null || requiredBackground.Status != PresentationResultStatus.Completed
            || requiredBackground.Payload is null)
            return SceneAssemblyResult.Rejected("background_input_incomplete", "必需的背景结果缺失或未完成。");
        if (requiredBackground.Fingerprint != context.Fingerprint)
            return SceneAssemblyResult.Rejected("background_context_mismatch", "背景结果不是由当前内容请求上下文产生。");
        if (requiredBackground.SchemaVersion != PresentationResultSchemas.BlankScene
            || !string.Equals(requiredBackground.SubsystemName, PresentationSubsystems.BlankScene, StringComparison.Ordinal))
            return SceneAssemblyResult.Rejected("background_schema_unsupported", "背景结果必须为 scene.blank schema v1。");
        if (!string.Equals(requiredBackground.Payload.Background.ItemId, SceneItemIds.BlankBackground, StringComparison.Ordinal)
            || !string.Equals(requiredBackground.Payload.Background.NeutralBackgroundToken,
                NeutralBackgroundTokens.BuiltinNeutralV1, StringComparison.Ordinal))
            return SceneAssemblyResult.Rejected("background_payload_invalid", "背景结果不符合唯一内置中性背景契约。");

        if (requiredContent is null || requiredContent.Status != PresentationResultStatus.Completed
            || requiredContent.Payload is null)
            return SceneAssemblyResult.Rejected("content_input_incomplete", "内容投影结果缺失或未完成。");
        if (requiredContent.Fingerprint != context.Fingerprint)
            return SceneAssemblyResult.Rejected("content_context_mismatch", "内容结果 ContextFingerprint 与当前请求不一致。");
        if (requiredContent.SchemaVersion != PresentationResultSchemas.ContentScene
            || !string.Equals(requiredContent.SubsystemName, PresentationSubsystems.ContentScene, StringComparison.Ordinal))
            return SceneAssemblyResult.Rejected("content_schema_unsupported", "内容结果必须为 scene.content schema v2。");

        var payload = requiredContent.Payload;
        if (!payload.MapInitialStateIdentity.Equals(expectedMapInitialState)
            || !payload.SpatialReferenceIdentity.Equals(expectedSpatialReference))
            return SceneAssemblyResult.Rejected("content_source_identity_mismatch", "内容结果携带的来源身份与当前请求的权威来源身份不一致。");
        if (payload.LabelContent is null)
            return SceneAssemblyResult.Rejected("label_content_missing", "内容结果缺少 PRA-04 标签内容。");

        SceneContentIdentity expectedContentIdentity;
        try
        {
            expectedContentIdentity = SceneContentIdentity.Compute(
                context, expectedMapInitialState, expectedSpatialReference);
        }
        catch (ArgumentException ex)
        {
            return SceneAssemblyResult.Rejected("content_identity_invalid", ex.Message);
        }

        if (payload.ContentIdentity != expectedContentIdentity
            || !payload.ContentIdentity.IsValid
            || payload.ContentIdentity.IdentitySchemaVersion != SceneContentIdentity.CurrentSchemaVersion)
            return SceneAssemblyResult.Rejected("content_identity_mismatch", "内容结果未携带当前请求对应的有效 SCID/2。");

        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        (int Kind, string ObjectId, string ComponentId)? previous = null;
        foreach (var item in payload.Items)
        {
            if (item is not SceneContentItem contentItem || !contentItem.ContentFingerprint.IsValid)
                return SceneAssemblyResult.Rejected("content_item_invalid", "内容结果包含未知 SceneItem 或无效 ContentFingerprint。");

            var source = contentItem.Source;
            if (source.MapId != expectedMapInitialState.MapId
                || source.RevisionId != expectedMapInitialState.RevisionId)
                return SceneAssemblyResult.Rejected("content_item_provenance_mismatch",
                    $"SceneItem {contentItem.ItemId} 的 Map/Revision provenance 与 Map Initial State 不一致。");

            var (kind, expectedType) = contentItem switch
            {
                ScenePolygonItem => (0, "landmass"),
                SceneLineItem => (1, "river"),
                ScenePointItem => (2, "point_of_interest"),
                _ => (-1, string.Empty),
            };
            if (kind < 0 || !string.Equals(source.ObjectTypeKey, expectedType, StringComparison.Ordinal))
                return SceneAssemblyResult.Rejected("content_item_type_mismatch", $"SceneItem {contentItem.ItemId} 的类型与 provenance 不一致。");
            var expectedStyle = contentItem switch
            {
                ScenePolygonItem => BuiltinNeutralSceneStyles.LandmassPolygon,
                SceneLineItem => BuiltinNeutralSceneStyles.RiverLine,
                ScenePointItem => BuiltinNeutralSceneStyles.PoiPoint,
                _ => null,
            };
            if (expectedStyle is null || !contentItem.Style.Equals(expectedStyle))
                return SceneAssemblyResult.Rejected("content_item_style_invalid", $"SceneItem {contentItem.ItemId} 未使用 STYLE-01 的精确样式值。");

            var expectedItemId = contentItem switch
            {
                ScenePolygonItem => $"scene.item.polygon.v1/{source.MapId:D}/{source.ObjectIdentityId:D}/{source.GeometryComponentId:D}",
                SceneLineItem => $"scene.item.line.v1/{source.MapId:D}/{source.ObjectIdentityId:D}/{source.GeometryComponentId:D}",
                ScenePointItem => $"scene.item.point.v1/{source.MapId:D}/{source.ObjectIdentityId:D}/{source.GeometryComponentId:D}",
                _ => string.Empty,
            };
            if (!string.Equals(contentItem.ItemId, expectedItemId, StringComparison.Ordinal)
                || !seenIds.Add(contentItem.ItemId))
                return SceneAssemblyResult.Rejected("content_item_identity_invalid", $"SceneItem ID 非规范或重复：{contentItem.ItemId}。");

            var current = (kind, source.ObjectIdentityId.ToString("D"), source.GeometryComponentId.ToString("D"));
            if (previous is { } prior
                && (current.kind < prior.Kind
                    || (current.kind == prior.Kind && string.CompareOrdinal(current.Item2, prior.ObjectId) < 0)
                    || (current.kind == prior.Kind && string.Equals(current.Item2, prior.ObjectId, StringComparison.Ordinal)
                        && string.CompareOrdinal(current.Item3, prior.ComponentId) < 0)))
                return SceneAssemblyResult.Rejected("content_item_order_invalid", "内容项未按 Polygon → Line → Point、ObjectId、ComponentId 确定性排序。");
            previous = current;
        }

        var layers = new List<SceneLayer>
        {
            new(SceneLayerIds.Background, order: 0, new SceneItem[] { requiredBackground.Payload.Background }),
            new(SceneLayerIds.MapGeometry, order: 1, payload.Items),
        };
        var layerIds = new HashSet<string>(StringComparer.Ordinal)
        {
            SceneLayerIds.Background,
            SceneLayerIds.MapGeometry,
        };
        if (explicitlyOptionalLayers is not null)
        {
            for (var i = 0; i < explicitlyOptionalLayers.Count; i++)
            {
                var optional = explicitlyOptionalLayers[i];
                if (optional is null)
                    return SceneAssemblyResult.Rejected("optional_input_null_element", $"显式可选图层列表第 {i} 项为 null。");
                if (optional.Status != PresentationResultStatus.Completed || optional.Payload is null)
                    return SceneAssemblyResult.Rejected("optional_input_incomplete",
                        $"显式可选图层 {optional.SubsystemName} 不完整：{optional.Diagnostic}。");
                if (optional.Fingerprint != context.Fingerprint)
                    return SceneAssemblyResult.Rejected("optional_input_context_mismatch",
                        $"显式可选图层 {optional.SubsystemName} 的 ContextFingerprint 与内容请求不一致。");
                if (optional.SchemaVersion != PresentationResultSchemas.SceneLayerDescriptor)
                    return SceneAssemblyResult.Rejected("optional_input_schema_unsupported",
                        $"显式可选图层 {optional.SubsystemName} schema 不受支持。");
                if (!layerIds.Add(optional.Payload.LayerId))
                    return SceneAssemblyResult.Rejected("duplicate_layer_id",
                        $"显式可选图层 {optional.Payload.LayerId} 与已装配图层 ID 重复。");
                layers.Add(new SceneLayer(optional.Payload.LayerId, order: i + 2, optional.Payload.Items));
            }
        }
        // PRA-04: every label candidate must be backed by an eligible source entry of the same
        // projection payload; the LabelSourceFingerprint must match the canonical recomputation.
        var payloadLabels = payload.LabelContent
            ?? throw new InvalidOperationException("Content projection payload is missing label content.");
        if (!string.Equals(payloadLabels.LabelSourceFingerprint,
                MapLabelContent.ComputeFingerprint(payloadLabels.Sources), StringComparison.Ordinal))
            return SceneAssemblyResult.Rejected("label_source_fingerprint_mismatch",
                "内容结果的 LabelSourceFingerprint 与逐条来源不一致。");
        foreach (var candidate in payloadLabels.Candidates)
        {
            if (candidate is null || !double.IsFinite(candidate.AnchorX) || !double.IsFinite(candidate.AnchorY))
                return SceneAssemblyResult.Rejected("label_candidate_invalid", "内容结果包含无效标签候选。");
        }

        return SceneAssemblyResult.Ok(new SceneSnapshot(
            context, candidateSnapshotVersion, layers, payload.ContentIdentity,
            expectedMapInitialState, expectedSpatialReference, payloadLabels));
    }

}
