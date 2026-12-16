using System;

namespace WorldView.Presentation.Scene.Snapping;

/// <summary>
/// G4 V1 snap-kind 集合（合同 §4 请求字段「enabled snap-kind set」）。
/// V1 冻结范围：Point（正式 Point 规范坐标）与 Line（正式 Line 现存线段最近点）。
/// Polygon 顶点/边界是明确的产品排除决定（合同 §10），没有对应 kind 值——
/// 不给「尚未批准的候选族」预留枚举位。
/// </summary>
[Flags]
public enum SceneSnapKinds
{
    /// <summary>空集合（非法请求：查询必须至少启用一种 kind）。</summary>
    None = 0,

    /// <summary>吸附到正式 Point 目标的规范坐标。</summary>
    Point = 1,

    /// <summary>吸附到正式 Line 每一条现存线段的最近点（含端点钳制）。</summary>
    Line = 2,

    /// <summary>V1 全部 kind（Point | Line）。</summary>
    All = Point | Line,
}
