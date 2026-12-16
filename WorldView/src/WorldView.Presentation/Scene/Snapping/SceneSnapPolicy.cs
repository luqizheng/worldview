using System;

namespace WorldView.Presentation.Scene.Snapping;

/// <summary>
/// G4 snap 策略（合同 §4 请求字段「explicit policy version」+ §6 容差策略载体）。
///
/// V1 唯一受支持策略：<see cref="V1"/>（版本 <see cref="V1Version"/>，启用
/// Point + Line）。8 逻辑像素是「建议的初始产品默认值」——它是交互策略层的
/// 候选默认，不是引擎常量，也不是已接受的产品决定（合同 §6）；几何引擎永远
/// 接受显式容差，后续用户偏好不改变几何语义。
/// 显式传入任何其它版本（含 null/空白）都是 InvalidRequest（API 契约违约，
/// 以 <see cref="ArgumentException"/> 拒绝——消费方必须使用它被告知的版本）。
/// </summary>
public sealed record SceneSnapPolicy
{
    /// <summary>G4 V1 策略版本字符串（进入 proposal 身份编码）。</summary>
    public const string V1Version = "pra-03.g4.snap-policy.v1";

    /// <summary>
    /// 建议的初始产品默认容差 = 8 逻辑像素（DIP）（合同 §6 recommendation）。
    /// 仅作为交互策略层的候选默认值公开；引擎从不内嵌此常量。
    /// </summary>
    public const double V1RecommendedDefaultToleranceLogicalPixels = 8.0;

    /// <summary>G4 V1 唯一受支持策略：Point + Line，冻结 Polygon 排除范围。</summary>
    public static SceneSnapPolicy V1 { get; } = new(V1Version, SceneSnapKinds.Point | SceneSnapKinds.Line);

    public string Version { get; }

    /// <summary>启用的 snap-kind 集合（必须是 V1 范围内的非空子集）。</summary>
    public SceneSnapKinds EnabledKinds { get; }

    public SceneSnapPolicy(string version, SceneSnapKinds enabledKinds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        if (enabledKinds is SceneSnapKinds.None || (enabledKinds & ~SceneSnapKinds.All) != 0)
            throw new ArgumentException("Enabled snap kinds must be a non-empty subset of Point|Line.", nameof(enabledKinds));
        Version = version;
        EnabledKinds = enabledKinds;
    }

    /// <summary>
    /// 引擎侧统一校验（G4-IR-03 修复）：Desktop 适配层与 Presentation 核心共用本公开入口，
    /// 杜绝规则漂移；必须在<b>任何</b>帧守卫/demo/null-快照提前返回分支之前调用——
    /// 版本不受支持（含 kinds 防御性复检，构造器已强制非空 Point|Line 子集）时一律
    /// InvalidRequest（<see cref="ArgumentException"/>），绝不以 NoCandidate/Indeterminate
    /// 「成功」返回。
    /// </summary>
    public void EnsureValidForEngine()
    {
        if (!string.Equals(Version, V1Version, StringComparison.Ordinal))
            throw new ArgumentException(
                $"Snap policy version '{Version}' is not supported by this engine; expected '{V1Version}'.",
                nameof(Version));
        if (EnabledKinds is SceneSnapKinds.None || (EnabledKinds & ~SceneSnapKinds.All) != 0)
            throw new ArgumentException(
                "Enabled snap kinds must be a non-empty subset of Point|Line (engine re-check).",
                nameof(EnabledKinds));
    }
}
