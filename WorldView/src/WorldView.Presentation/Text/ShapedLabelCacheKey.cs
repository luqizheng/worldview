using System;

namespace WorldView.Presentation.Text;

/// <summary>
/// Shaped-label cache key (PRA-04 P2 §6.1): stable source identity, exact source text, text length,
/// script/direction policy version, font-set version, shaping engine version and style class.
/// The exact text string is the cache-owned copy; the cache is account-bounded by key + payload.
/// </summary>
public readonly record struct ShapedLabelCacheKey(
    Guid SourceId,
    string Text,
    string ScriptDirectionPolicyVersion,
    string FontSetVersion,
    string EngineVersion,
    string StyleClass,
    double EmSizeLogicalPx)
{
    public static ShapedLabelCacheKey Create(Guid sourceId, string text, string fontSetVersion, string engineVersion)
        => new(
            sourceId,
            text,
            MapLabelScriptPolicy.PolicyVersion,
            fontSetVersion,
            engineVersion,
            MapLabelPolicy.StyleVersion,
            MapLabelPolicy.FontSizeLogicalPx);
}