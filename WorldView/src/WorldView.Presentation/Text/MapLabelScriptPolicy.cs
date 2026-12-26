using System;
using System.Collections.Generic;

namespace WorldView.Presentation.Text;

/// <summary>
/// Deterministic pre-shaping script metadata policy (pra04-script-v1). Scripts are assigned from
/// pinned Unicode core ranges (not from backend-internal ICU/Avalonia guesses). Common/Inherited
/// code points take the neighbour strong script when the nearest strong-script context on both
/// sides agrees (or only one side exists); otherwise they stay Zyyy.
/// </summary>
public static class MapLabelScriptPolicy
{
    public const string PolicyVersion = "pra04-script-v1";
    public const string Common = "Zyyy";
    public const string Inherited = "Zinh";
    public const string Unknown = "Zzzz";

    public static string ResolveScript(string text, int start, int length)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (start < 0 || length <= 0 || start > text.Length - length)
            throw new ArgumentOutOfRangeException(nameof(start));

        // First pass: raw scripts per code point in the run.
        var raw = new List<(int Offset, int Length, string Script)>();
        var index = start;
        var end = start + length;
        while (index < end)
        {
            var codePoint = ReadCodePoint(text, index, out var width);
            raw.Add((index, width, Classify(codePoint)));
            index += width;
        }

        // Second pass: resolve Common/Inherited by neighbour strong script.
        var resolved = new List<string>(raw.Count);
        for (var i = 0; i < raw.Count; i++)
        {
            var script = raw[i].Script;
            if (script is not (Common or Inherited))
            {
                resolved.Add(script);
                continue;
            }

            var before = FindNeighbour(raw, i, -1);
            var after = FindNeighbour(raw, i, 1);
            string? chosen = null;
            if (before is not null && after is not null && string.Equals(before, after, StringComparison.Ordinal))
                chosen = before;
            else if (before is not null && after is null)
                chosen = before;
            else if (before is null && after is not null)
                chosen = after;
            resolved.Add(chosen ?? Common);
        }

        // Return the dominant non-Common script; if all are Common, Zyyy; mixed strong scripts use
        // the script of the first strong code point (deterministic run-level provenance only).
        string? firstStrong = null;
        foreach (var script in resolved)
        {
            if (script is Common or Inherited) continue;
            if (firstStrong is null) firstStrong = script;
            if (!string.Equals(firstStrong, script, StringComparison.Ordinal))
            {
                // Mixed strong scripts inside a single shaped run: keep the first strong script
                // as the run-level provenance label (documented V1 policy).
                return firstStrong;
            }
        }

        return firstStrong ?? Common;
    }

    private static string? FindNeighbour(List<(int Offset, int Length, string Script)> raw, int index, int direction)
    {
        for (var i = index + direction; i >= 0 && i < raw.Count; i += direction)
        {
            var script = raw[i].Script;
            if (script is Common or Inherited) continue;
            return script;
        }

        return null;
    }

    /// <summary>First strong character bidi direction policy (pra04-bidi-v1, UAX#9 P2/P3 simplified).</summary>
    public static TextDirection DetectParagraphDirection(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var i = 0;
        while (i < text.Length)
        {
            var cp = ReadCodePoint(text, i, out var width);
            i += width;
            if (IsStrongRtl(cp)) return TextDirection.RightToLeft;
            if (IsStrongLtr(cp)) return TextDirection.LeftToRight;
        }

        return TextDirection.LeftToRight;
    }

    public static bool IsStrongRtl(int cp)
        => (cp >= 0x0590 && cp <= 0x05FF)   // Hebrew
           || (cp >= 0x0600 && cp <= 0x06FF) // Arabic
           || (cp >= 0x0700 && cp <= 0x074F) // Syriac
           || (cp >= 0x0750 && cp <= 0x077F) // Arabic Supplement
           || (cp >= 0x0780 && cp <= 0x07BF) // Thaana
           || (cp >= 0x07C0 && cp <= 0x07FF) // NKo
           || (cp >= 0x0800 && cp <= 0x083F) // Samaritan
           || (cp >= 0x0840 && cp <= 0x085F) // Mandaic
           || (cp >= 0x08A0 && cp <= 0x08FF) // Arabic Extended-A
           || (cp >= 0xFB1D && cp <= 0xFDFF) // Hebrew/Arabic presentation forms
           || (cp >= 0xFE70 && cp <= 0xFEFF)
           || (cp >= 0x10800 && cp <= 0x10FFF)
           || (cp >= 0x1E800 && cp <= 0x1EFFF);

    public static bool IsStrongLtr(int cp)
        => (cp >= 0x0041 && cp <= 0x005A) || (cp >= 0x0061 && cp <= 0x007A)
           || (cp >= 0x00C0 && cp <= 0x02B8)
           || (cp >= 0x0370 && cp <= 0x058F)
           || (cp >= 0x0900 && cp <= 0x1FFF)
           || (cp >= 0x2C00 && cp <= 0xD7FF)
           || (cp >= 0xF900 && cp <= 0xFAFF)
           || (cp >= 0xFE30 && cp <= 0xFE6F)
           || (cp >= 0xFF21 && cp <= 0xFF3A) || (cp >= 0xFF41 && cp <= 0xFF5A)
           || (cp >= 0x10000 && cp <= 0x1E7FF)
           || (cp >= 0x1F000 && cp <= 0x1FFFF)
           || (cp >= 0x20000 && cp <= 0x3FFFF);

    private static int ReadCodePoint(string text, int index, out int width)
    {
        var c = text[index];
        if (char.IsHighSurrogate(c) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
        {
            width = 2;
            return char.ConvertToUtf32(c, text[index + 1]);
        }

        width = 1;
        return c;
    }

    private static string Classify(int cp)
    {
        // Inherited: common combining mark blocks.
        if ((cp >= 0x0300 && cp <= 0x036F) || (cp >= 0x1AB0 && cp <= 0x1AFF) || (cp >= 0x1DC0 && cp <= 0x1DFF)
            || (cp >= 0x20D0 && cp <= 0x20FF) || (cp >= 0xFE20 && cp <= 0xFE2F))
            return Inherited;

        if (IsStrongRtl(cp))
        {
            if ((cp >= 0x0590 && cp <= 0x05FF) || (cp >= 0xFB1D && cp <= 0xFB4F)) return "Hebr";
            return "Arab";
        }

        if ((cp >= 0xAC00 && cp <= 0xD7AF) || (cp >= 0x1100 && cp <= 0x11FF) || (cp >= 0x3130 && cp <= 0x318F)) return "Hang";
        if (cp >= 0x3040 && cp <= 0x309F) return "Hira";
        if ((cp >= 0x30A0 && cp <= 0x30FF) || (cp >= 0x31F0 && cp <= 0x31FF)) return "Kana";
        if ((cp >= 0x4E00 && cp <= 0x9FFF) || (cp >= 0x3400 && cp <= 0x4DBF)
            || (cp >= 0xF900 && cp <= 0xFAFF) || (cp >= 0x20000 && cp <= 0x3FFFF)) return "Hani";
        if ((cp >= 0x0041 && cp <= 0x005A) || (cp >= 0x0061 && cp <= 0x007A) || (cp >= 0x00C0 && cp <= 0x02B8)
            || (cp >= 0x1E00 && cp <= 0x1EFF)) return "Latn";

        if ((cp >= 0x0030 && cp <= 0x0039) || (cp >= 0x0020 && cp <= 0x002F) || (cp >= 0x003A && cp <= 0x0040)
            || (cp >= 0x005B && cp <= 0x0060) || (cp >= 0x007B && cp <= 0x00BF)
            || (cp >= 0x2000 && cp <= 0x206F) || (cp >= 0x3000 && cp <= 0x303F)
            || (cp >= 0xFF00 && cp <= 0xFF20) || (cp >= 0xFF3B && cp <= 0xFF40) || (cp >= 0xFF5B && cp <= 0xFF65))
            return Common;

        return Unknown;
    }
}