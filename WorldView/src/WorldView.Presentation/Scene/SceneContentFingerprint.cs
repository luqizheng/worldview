using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace WorldView.Presentation.Scene;

/// <summary>
/// SHA-256 fingerprint of exactly one item's renderable content. The digest is copied on
/// construction and never exposed as a mutable array.
/// </summary>
public readonly struct SceneContentFingerprint : IEquatable<SceneContentFingerprint>
{
    private readonly byte[]? _bytes;

    private SceneContentFingerprint(byte[] bytes) => _bytes = (byte[])bytes.Clone();

    public bool IsValid => _bytes is { Length: 32 };

    public static SceneContentFingerprint Compute(in SceneFingerprintInput input)
        => input.Kind switch
        {
            SceneFingerprintKind.Point => ComputePoint(input.Position, input.Style
                ?? throw new ArgumentException("Point fingerprint input requires a style.", nameof(input))),
            SceneFingerprintKind.Line => ComputeLine(input.Parts, input.Style
                ?? throw new ArgumentException("Line fingerprint input requires a style.", nameof(input))),
            SceneFingerprintKind.Polygon => ComputePolygon(input.Polygons, input.Style
                ?? throw new ArgumentException("Polygon fingerprint input requires a style.", nameof(input))),
            SceneFingerprintKind.Background => ComputeBackground(input.BackgroundToken
                ?? throw new ArgumentException("Background fingerprint input requires a token.", nameof(input))),
            _ => throw new ArgumentOutOfRangeException(nameof(input), "Unknown scene fingerprint input kind."),
        };

    public static SceneContentFingerprint ComputePoint(ScenePoint position, SceneStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        if (style.MarkerRadius <= 0)
            throw new ArgumentException("Point fingerprint requires a positive marker radius.", nameof(style));
        if (style.FillColor is null && style.StrokeColor is null)
            throw new ArgumentException("Point fingerprint requires fill or stroke paint.", nameof(style));
        var bytes = new List<byte>();
        WriteHeader(bytes, 1);
        WritePoint(bytes, position);
        WriteStyle(bytes, style);
        return Finish(bytes);
    }

    public static SceneContentFingerprint ComputeLine(IReadOnlyList<ScenePolyline> parts, SceneStyle style)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(style);
        if (style.FillColor is not null || style.MarkerRadius != 0)
            throw new ArgumentException("Line fingerprint style cannot have fill or marker radius.", nameof(style));
        if (style.StrokeColor is null)
            throw new ArgumentException("Line fingerprint requires a stroke.", nameof(style));
        if (parts.Count == 0)
            throw new ArgumentException("A line item requires at least one part.", nameof(parts));
        var bytes = new List<byte>();
        WriteHeader(bytes, 2);
        WriteUInt32(bytes, checked((uint)parts.Count));
        foreach (var part in parts)
        {
            ArgumentNullException.ThrowIfNull(part);
            WriteUInt32(bytes, checked((uint)part.Vertices.Count));
            foreach (var point in part.Vertices)
                WritePoint(bytes, point);
        }
        WriteStyle(bytes, style);
        return Finish(bytes);
    }

    public static SceneContentFingerprint ComputePolygon(IReadOnlyList<ScenePolygonRings> polygons, SceneStyle style)
    {
        ArgumentNullException.ThrowIfNull(polygons);
        ArgumentNullException.ThrowIfNull(style);
        if (style.MarkerRadius != 0 || (style.FillColor is null && style.StrokeColor is null))
            throw new ArgumentException("Polygon fingerprint requires fill or stroke and no marker radius.", nameof(style));
        if (polygons.Count == 0)
            throw new ArgumentException("A polygon item requires at least one polygon.", nameof(polygons));
        var bytes = new List<byte>();
        WriteHeader(bytes, 3);
        WriteUInt32(bytes, checked((uint)polygons.Count));
        foreach (var polygon in polygons)
        {
            ArgumentNullException.ThrowIfNull(polygon);
            WriteUInt32(bytes, checked((uint)polygon.Rings.Count));
            foreach (var ring in polygon.Rings)
            {
                WriteUInt32(bytes, checked((uint)ring.Vertices.Count));
                foreach (var point in ring.Vertices)
                    WritePoint(bytes, point);
            }
        }
        WriteStyle(bytes, style);
        return Finish(bytes);
    }

    public static SceneContentFingerprint ComputeBackground(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            throw new ArgumentException("Background token cannot be blank.", nameof(token));
        var tokenBytes = new UTF8Encoding(false, true).GetBytes(token);
        var bytes = new List<byte>();
        WriteHeader(bytes, 16);
        WriteUInt32(bytes, checked((uint)tokenBytes.Length));
        bytes.AddRange(tokenBytes);
        return Finish(bytes);
    }

    public bool TryCopyTo(Span<byte> destination)
    {
        if (!IsValid || destination.Length < 32)
            return false;
        _bytes!.AsSpan().CopyTo(destination);
        return true;
    }

    public bool Equals(SceneContentFingerprint other)
    {
        if (_bytes is null || other._bytes is null)
            return _bytes is null && other._bytes is null;
        return _bytes.AsSpan().SequenceEqual(other._bytes);
    }

    public override bool Equals(object? obj) => obj is SceneContentFingerprint other && Equals(other);

    public override int GetHashCode()
    {
        if (_bytes is not { Length: 32 } bytes)
            return 0;
        // FNV-1a 64-bit over all digest bytes, folded to a 32-bit hash.
        ulong hash = 14695981039346656037UL;
        foreach (var value in bytes)
        {
            hash ^= value;
            hash *= 1099511628211UL;
        }
        return unchecked((int)(hash ^ (hash >> 32)));
    }

    public override string ToString()
        => IsValid ? "contentfp:" + Convert.ToHexString(_bytes!).ToLowerInvariant() : "contentfp:invalid";

    internal const int CanonicalTextLength = 74;

    /// <summary>Writes the exact UTF-8 text of the valid canonical <see cref="ToString"/> (74 ASCII bytes).</summary>
    internal void WriteCanonicalText(Span<byte> destination)
    {
        if (!IsValid)
            throw new InvalidOperationException("Cannot write canonical text for an invalid SceneContentFingerprint.");
        if (destination.Length < CanonicalTextLength)
            throw new ArgumentException("Destination is too small for canonical fingerprint text.", nameof(destination));
        "contentfp:"u8.CopyTo(destination);
        ReadOnlySpan<byte> hex = "0123456789abcdef"u8;
        var bytes = _bytes!;
        for (var i = 0; i < bytes.Length; i++)
        {
            destination[10 + i * 2] = hex[bytes[i] >> 4];
            destination[11 + i * 2] = hex[bytes[i] & 0x0F];
        }
    }

    public static bool operator ==(SceneContentFingerprint left, SceneContentFingerprint right) => left.Equals(right);
    public static bool operator !=(SceneContentFingerprint left, SceneContentFingerprint right) => !left.Equals(right);

    private static SceneContentFingerprint Finish(List<byte> bytes) => new(SHA256.HashData(bytes.ToArray()));

    private static void WriteHeader(List<byte> bytes, byte kind)
    {
        bytes.Add(kind);
        WriteUInt32(bytes, 1);
    }

    private static void WritePoint(List<byte> bytes, ScenePoint point)
    {
        if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
            throw new ArgumentOutOfRangeException(nameof(point), "Coordinates must be finite.");
        WriteDouble(bytes, point.X);
        WriteDouble(bytes, point.Y);
    }

    private static void WriteStyle(List<byte> bytes, SceneStyle style)
    {
        bytes.Add(style.FillColor.HasValue ? (byte)1 : (byte)0);
        if (style.FillColor is { } fill)
            WriteColor(bytes, fill);
        bytes.Add(style.StrokeColor.HasValue ? (byte)1 : (byte)0);
        if (style.StrokeColor is { } stroke)
            WriteColor(bytes, stroke);
        WriteDouble(bytes, style.StrokeWidth);
        WriteDouble(bytes, style.MarkerRadius);
    }

    private static void WriteColor(List<byte> bytes, SceneColor color)
    {
        bytes.Add(color.R);
        bytes.Add(color.G);
        bytes.Add(color.B);
        bytes.Add(color.A);
    }

    private static void WriteDouble(List<byte> bytes, double value)
    {
        if (!double.IsFinite(value))
            throw new ArgumentOutOfRangeException(nameof(value), "Fingerprint coordinates and style values must be finite.");
        if (value == 0d)
            value = 0d; // normalize negative zero to positive zero
        var bits = unchecked((ulong)BitConverter.DoubleToInt64Bits(value));
        for (var shift = 0; shift < 64; shift += 8)
            bytes.Add((byte)(bits >> shift));
    }

    private static void WriteUInt32(List<byte> bytes, uint value)
    {
        bytes.Add((byte)value);
        bytes.Add((byte)(value >> 8));
        bytes.Add((byte)(value >> 16));
        bytes.Add((byte)(value >> 24));
    }
}
