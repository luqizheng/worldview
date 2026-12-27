using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using Avalonia.Media;
using Avalonia.Media.Fonts;
using WorldView.Presentation.Text;

namespace WorldView.Desktop.Rendering.Text;

/// <summary>Resolved pinned face: value identity plus the live Avalonia handles used for shaping.</summary>
internal sealed record ResolvedMapTypeface(
    string ResolverKey,
    FontFamily Family,
    TypefaceIdentity Identity,
    GlyphTypeface GlyphTypeface);

/// <summary>
/// Pinned PRA-04 font resolver (font-set pra04-fontset-v1). All shaping and glyph rendering uses
/// exactly these embedded faces; any face outside the pinned set is a shaping failure and never a
/// silent OS fallback. Font bytes are hashed (SHA-256) and version strings are read from the
/// OpenType name table (nameID 5).
/// </summary>
internal sealed class PinnedMapFonts
{
    public const string FontSetVersion = "pra04-fontset-v1";
    public const string FontCollectionKey = "fonts:pra04";
    public const string InterFamilyUri = "fonts:Inter#Inter";
    public const string CjkFamilyUri = "fonts:pra04#Noto Sans CJK SC";
    public const string ArabicFamilyUri = "fonts:pra04#Noto Sans Arabic";

    private static readonly object RegistrationGate = new();
    private static FontManager? _registeredManager;

    private readonly Dictionary<string, ResolvedMapTypeface> _byContentSha;

    // Shaping asks for a run's typeface identity on every run; hashing the whole font file
    // per run (16 MB for CJK) made shaping tens of milliseconds. The live GlyphTypeface
    // instances are cached weakly so each distinct face is content-hashed once.
    private readonly ConditionalWeakTable<GlyphTypeface, TypefaceIdentity> _identityByGlyphTypeface = new();

    private PinnedMapFonts(ResolvedMapTypeface inter, ResolvedMapTypeface cjk, ResolvedMapTypeface arabic)
    {
        Inter = inter;
        Cjk = cjk;
        Arabic = arabic;
        _byContentSha = new Dictionary<string, ResolvedMapTypeface>(StringComparer.Ordinal)
        {
            [inter.Identity.ContentSha256] = inter,
            [cjk.Identity.ContentSha256] = cjk,
            [arabic.Identity.ContentSha256] = arabic,
        };
        _identityByGlyphTypeface.Add(inter.GlyphTypeface, inter.Identity);
        _identityByGlyphTypeface.Add(cjk.GlyphTypeface, cjk.Identity);
        _identityByGlyphTypeface.Add(arabic.GlyphTypeface, arabic.Identity);
    }

    public ResolvedMapTypeface Inter { get; }
    public ResolvedMapTypeface Cjk { get; }
    public ResolvedMapTypeface Arabic { get; }
    public Typeface PrimaryTypeface => new(Inter.Family, FontStyle.Normal, FontWeight.Normal, FontStretch.Normal);
    public string FontSetIdentity => FontSetVersion;

    /// <summary>Font manager options pinning the default family and the ordered fallback chain.</summary>
    public static FontManagerOptions CreateFontManagerOptions()
        => new()
        {
            DefaultFamilyName = InterFamilyUri,
            FontFallbacks = new[]
            {
                new FontFallback { FontFamily = new FontFamily(CjkFamilyUri) },
                new FontFallback { FontFamily = new FontFamily(ArabicFamilyUri) },
            },
        };

    /// <summary>
    /// Registers the embedded Noto font collection once per live FontManager instance.
    /// Headless test sessions can rebuild their Application (and FontManager) between tests,
    /// so the registration is keyed on the manager instance instead of a process-wide flag.
    /// </summary>
    public static void EnsureCollectionsRegistered()
    {
        lock (RegistrationGate)
        {
            var manager = FontManager.Current;
            if (ReferenceEquals(_registeredManager, manager))
                return;
            manager.AddFontCollection(new EmbeddedFontCollection(
                new Uri(FontCollectionKey, UriKind.Absolute),
                new Uri($"avares://WorldView.Desktop/Assets/Fonts", UriKind.Absolute)));
            _registeredManager = manager;
        }
    }

    /// <summary>
    /// Resolves the pinned faces from the current FontManager. Throws InvalidOperationException
    /// when the font manager does not provide the pinned collection (fail closed).
    /// </summary>
    public static PinnedMapFonts Create()
    {
        EnsureCollectionsRegistered();
        var inter = Resolve("pra04:inter-regular", InterFamilyUri, "Inter");
        var cjk = Resolve("pra04:noto-sans-cjk-sc-regular", CjkFamilyUri, "Noto Sans CJK SC");
        var arabic = Resolve("pra04:noto-sans-arabic-regular", ArabicFamilyUri, "Noto Sans Arabic");
        return new PinnedMapFonts(inter, cjk, arabic);
    }

    /// <summary>Maps a live Avalonia glyph typeface back to its pinned value identity (content hash keyed).</summary>
    public TypefaceIdentity Identify(GlyphTypeface glyphTypeface)
    {
        ArgumentNullException.ThrowIfNull(glyphTypeface);
        if (_identityByGlyphTypeface.TryGetValue(glyphTypeface, out var known))
            return known;
        var sha = ComputeSha256(ReadFontBytes(glyphTypeface));
        if (!_byContentSha.TryGetValue(sha, out var resolved))
            throw new InvalidOperationException(
                $"Shaping resolved typeface '{glyphTypeface.FamilyName}' outside the pinned font set {FontSetVersion}.");
        _identityByGlyphTypeface.AddOrUpdate(glyphTypeface, resolved.Identity);
        return resolved.Identity;
    }

    private static ResolvedMapTypeface Resolve(string resolverKey, string familyUri, string expectedFamilyName)
    {
        var family = new FontFamily(familyUri);
        var typeface = new Typeface(family, FontStyle.Normal, FontWeight.Normal, FontStretch.Normal);
        if (!FontManager.Current.TryGetGlyphTypeface(typeface, out var glyphTypeface) || glyphTypeface is null)
            throw new InvalidOperationException($"Pinned font '{familyUri}' could not be resolved from the font manager.");
        if (!string.Equals(glyphTypeface.FamilyName, expectedFamilyName, StringComparison.Ordinal))
            throw new InvalidOperationException(
                $"Pinned font '{familyUri}' resolved to unexpected family '{glyphTypeface.FamilyName}'.");

        var bytes = ReadFontBytes(glyphTypeface);
        var sha = ComputeSha256(bytes);
        var version = OpenTypeNameTable.TryReadVersion(bytes) ?? string.Empty;
        var typographic = string.IsNullOrWhiteSpace(glyphTypeface.TypographicFamilyName)
            ? glyphTypeface.FamilyName
            : glyphTypeface.TypographicFamilyName;
        var identity = new TypefaceIdentity(
            glyphTypeface.FamilyName,
            typographic,
            TypefaceWeight.Regular,
            TypefaceSlant.Normal,
            TypefaceWidth.Normal,
            sha,
            version,
            resolverKey);
        return new ResolvedMapTypeface(resolverKey, family, identity, glyphTypeface);
    }

    internal static byte[] ReadFontBytes(GlyphTypeface glyphTypeface)
    {
        if (!glyphTypeface.PlatformTypeface.TryGetStream(out var stream) || stream is null)
            throw new InvalidOperationException($"Pinned font '{glyphTypeface.FamilyName}' exposes no stable font stream.");
        using (stream)
        using (var memory = new MemoryStream())
        {
            stream.Position = 0;
            stream.CopyTo(memory);
            if (memory.Length == 0)
                throw new InvalidOperationException($"Pinned font '{glyphTypeface.FamilyName}' stream is empty.");
            return memory.ToArray();
        }
    }

    private static string ComputeSha256(byte[] bytes)
        => Convert.ToHexStringLower(SHA256.HashData(bytes));
}

/// <summary>Minimal OpenType 'name' table reader for the font version string (nameID 5).</summary>
internal static class OpenTypeNameTable
{
    public static string? TryReadVersion(byte[] fontBytes)
        => TryReadName(fontBytes, 5);

    public static string? TryReadName(byte[] fontBytes, int wantedNameId)
    {
        try
        {
            if (fontBytes.Length < 12)
                return null;
            var tableCount = ReadUInt16(fontBytes, 4);
            var nameOffset = -1;
            var nameLength = 0;
            for (var i = 0; i < tableCount; i++)
            {
                var record = 12 + i * 16;
                if (record + 16 > fontBytes.Length)
                    return null;
                if (fontBytes[record] == (byte)'n' && fontBytes[record + 1] == (byte)'a'
                    && fontBytes[record + 2] == (byte)'m' && fontBytes[record + 3] == (byte)'e')
                {
                    nameOffset = (int)ReadUInt32(fontBytes, record + 8);
                    nameLength = (int)ReadUInt32(fontBytes, record + 12);
                    break;
                }
            }

            if (nameOffset < 0 || nameOffset + 6 > fontBytes.Length || nameOffset + nameLength > fontBytes.Length)
                return null;

            var count = ReadUInt16(fontBytes, nameOffset + 2);
            var stringOffset = nameOffset + ReadUInt16(fontBytes, nameOffset + 4);
            string? fallback = null;
            for (var i = 0; i < count; i++)
            {
                var rec = nameOffset + 6 + i * 12;
                if (rec + 12 > fontBytes.Length)
                    break;
                var platformId = ReadUInt16(fontBytes, rec);
                var languageId = ReadUInt16(fontBytes, rec + 4);
                var nameId = ReadUInt16(fontBytes, rec + 6);
                var length = ReadUInt16(fontBytes, rec + 8);
                var offset = ReadUInt16(fontBytes, rec + 10);
                if (nameId != wantedNameId)
                    continue;
                var start = stringOffset + offset;
                if (start + length > fontBytes.Length || length == 0)
                    continue;

                string text;
                if (platformId == 3 || platformId == 0)
                    text = DecodeUtf16BigEndian(fontBytes, start, length);
                else
                    text = Encoding.Latin1.GetString(fontBytes, start, length);

                text = text.TrimEnd('\0').Trim();
                if (text.Length == 0)
                    continue;
                if (platformId == 3 && (languageId == 0x0409 || languageId == 0x0809))
                    return text;
                fallback ??= text;
            }

            return fallback;
        }
        catch (Exception exception) when (exception is IndexOutOfRangeException or ArgumentException or OverflowException)
        {
            return null;
        }
    }

    private static string DecodeUtf16BigEndian(byte[] bytes, int start, int length)
    {
        var chars = new char[length / 2];
        for (var i = 0; i < chars.Length; i++)
        {
            var hi = bytes[start + i * 2];
            var lo = bytes[start + i * 2 + 1];
            chars[i] = (char)((hi << 8) | lo);
        }

        return new string(chars);
    }

    private static ushort ReadUInt16(byte[] bytes, int offset)
        => (ushort)((bytes[offset] << 8) | bytes[offset + 1]);

    private static uint ReadUInt32(byte[] bytes, int offset)
        => ((uint)bytes[offset] << 24) | ((uint)bytes[offset + 1] << 16) | ((uint)bytes[offset + 2] << 8) | bytes[offset + 3];
}