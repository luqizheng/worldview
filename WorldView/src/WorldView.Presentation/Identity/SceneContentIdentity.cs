using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using WorldView.Application.Abstractions;
using WorldView.Domain.Time;

namespace WorldView.Presentation.Identity;

/// <summary>
/// Identity of a content-projection scene. Equality includes the identity schema version,
/// so digests produced by different encodings can never compare equal.
/// </summary>
public readonly struct SceneContentIdentity : IEquatable<SceneContentIdentity>
{
    public const int CurrentSchemaVersion = 2;

    private readonly byte[]? _digest;

    private SceneContentIdentity(int schemaVersion, byte[] digest)
    {
        IdentitySchemaVersion = schemaVersion;
        _digest = (byte[])digest.Clone();
    }

    public int IdentitySchemaVersion { get; }
    public bool IsValid => IdentitySchemaVersion > 0 && _digest is { Length: 32 };

    public static SceneContentIdentity ComputeBlankScene(PresentationContext context)
    {
        var bytes = SceneContentIdentityCanonicalizer.SerializeBlankScene(context);
        return new SceneContentIdentity(1, SHA256.HashData(bytes));
    }

    public static SceneContentIdentity Compute(
        PresentationContext context,
        MapInitialStateContentIdentity mapInitialState,
        SpatialReferenceDefinitionIdentity spatialReference)
    {
        var bytes = SceneContentIdentityCanonicalizer.Serialize(context, mapInitialState, spatialReference);
        return new SceneContentIdentity(CurrentSchemaVersion, SHA256.HashData(bytes));
    }

    public byte[] ToByteArray()
        => _digest is { Length: 32 } digest
            ? (byte[])digest.Clone()
            : throw new InvalidOperationException("SceneContentIdentity is uninitialized.");

    public string ToHex()
        => Convert.ToHexString(ToByteArray()).ToLowerInvariant();

    public bool Equals(SceneContentIdentity other)
        => IdentitySchemaVersion == other.IdentitySchemaVersion
            && ((_digest is null && other._digest is null)
                || (_digest is not null && other._digest is not null && _digest.AsSpan().SequenceEqual(other._digest)));

    public override bool Equals(object? obj) => obj is SceneContentIdentity other && Equals(other);

    public override int GetHashCode()
    {
        if (_digest is not { Length: 32 } digest)
            return 0;
        return HashCode.Combine(
            IdentitySchemaVersion,
            BitConverter.ToInt32(digest, 0),
            BitConverter.ToInt32(digest, 8),
            BitConverter.ToInt32(digest, 16),
            BitConverter.ToInt32(digest, 24));
    }

    public override string ToString()
        => IsValid ? $"SCID/{IdentitySchemaVersion}:{ToHex()}" : "SCID/invalid";

    public static bool operator ==(SceneContentIdentity left, SceneContentIdentity right) => left.Equals(right);
    public static bool operator !=(SceneContentIdentity left, SceneContentIdentity right) => !left.Equals(right);
}

/// <summary>
/// Byte-exact SCID/2 encoder. ContextFingerprint schema 1 is deliberately untouched:
/// this identity omits ViewportGeneration while retaining all semantic context fields.
/// </summary>
internal static class SceneContentIdentityCanonicalizer
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    internal static byte[] SerializeBlankScene(PresentationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.MapId == Guid.Empty || context.RootHistoryId == Guid.Empty || context.BranchId == Guid.Empty)
            throw new ArgumentException("Presentation context contains an empty identity.", nameof(context));
        if (context.SceneAssemblerVersion != PresentationAssemblerVersions.BlankScene)
            throw new ArgumentException("SCID/1 is reserved for the source-free blank-scene assembler v1.", nameof(context));
        if (context.WorldStateRevision is not WorldStateRevision.NotEvaluated)
            throw new ArgumentException("The current M1 blank-scene path requires WorldStateRevision.NotEvaluated.", nameof(context));
        if (context.Projection is not ProjectionDefinition.NotConfigured)
            throw new ArgumentException("The current M1 blank-scene path requires ProjectionDefinition.NotConfigured.", nameof(context));

        var styleTokenBytes = EncodeString(context.StyleToken, nameof(context));
        var fontTokenBytes = EncodeString(context.FontToken, nameof(context));

        var buffer = new List<byte>(capacity: 160);
        buffer.AddRange(Encoding.ASCII.GetBytes("SCID"));
        WriteInt32(buffer, 1);
        WriteGuid(buffer, context.MapId);
        if (context.BranchId is { } branch)
        {
            buffer.Add(0x01);
            WriteGuid(buffer, branch);
        }
        else
        {
            buffer.Add(0x00);
        }
        WriteGuid(buffer, context.RootHistoryId);
        WriteInt64(buffer, context.HistoricalTime.DayNumber);
        WriteInt32(buffer, context.HistoricalTime.OffsetSeconds);
        buffer.Add(0x01); // WorldStateRevision.NotEvaluated
        buffer.Add(0x01); // ProjectionDefinition.NotConfigured
        WriteEncodedString(buffer, styleTokenBytes);
        WriteEncodedString(buffer, fontTokenBytes);
        WriteInt32(buffer, context.SceneAssemblerVersion);
        return buffer.ToArray();
    }

    internal static byte[] Serialize(
        PresentationContext context,
        MapInitialStateContentIdentity mapInitialState,
        SpatialReferenceDefinitionIdentity spatialReference)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(mapInitialState);
        ArgumentNullException.ThrowIfNull(spatialReference);

        Validate(context, mapInitialState, spatialReference);

        // Encode each string once. These exact validated byte arrays are the bytes emitted.
        var spatialReferenceIdBytes = EncodeString(spatialReference.SpatialReferenceId, nameof(spatialReference));
        var styleTokenBytes = EncodeString(context.StyleToken, nameof(context));
        var fontTokenBytes = EncodeString(context.FontToken, nameof(context));
        byte[]? projectionDefinitionIdBytes = null;
        byte[]? projectionDefinitionVersionBytes = null;
        if (context.Projection is ProjectionDefinition.Configured projection)
        {
            projectionDefinitionIdBytes = EncodeString(projection.DefinitionId, nameof(context));
            projectionDefinitionVersionBytes = EncodeString(projection.DefinitionVersion, nameof(context));
        }

        var buffer = new List<byte>(capacity: 256);
        buffer.AddRange(Encoding.ASCII.GetBytes("SCID"));
        WriteInt32(buffer, SceneContentIdentity.CurrentSchemaVersion);
        WriteGuid(buffer, mapInitialState.ProjectId);
        WriteGuid(buffer, context.MapId);
        WriteGuid(buffer, mapInitialState.RevisionId);

        if (context.BranchId is { } branch)
        {
            buffer.Add(0x01);
            WriteGuid(buffer, branch);
        }
        else
        {
            buffer.Add(0x00);
        }

        WriteGuid(buffer, context.RootHistoryId);
        WriteInt64(buffer, context.HistoricalTime.DayNumber);
        WriteInt32(buffer, context.HistoricalTime.OffsetSeconds);

        switch (context.WorldStateRevision)
        {
            case WorldStateRevision.NotEvaluated:
                buffer.Add(0x01);
                break;
            case WorldStateRevision.Evaluated evaluated:
                buffer.Add(0x02);
                WriteString(buffer, evaluated.RevisionIdentity);
                break;
            default:
                throw new ArgumentException("Unknown WorldStateRevision subtype.", nameof(context));
        }

        switch (context.Projection)
        {
            case ProjectionDefinition.NotConfigured:
                buffer.Add(0x01);
                break;
            case ProjectionDefinition.Configured configured:
                buffer.Add(0x02);
                WriteEncodedString(buffer, projectionDefinitionIdBytes!);
                WriteEncodedString(buffer, projectionDefinitionVersionBytes!);
                break;
            default:
                throw new ArgumentException("Unknown ProjectionDefinition subtype.", nameof(context));
        }

        WriteEncodedString(buffer, spatialReferenceIdBytes);
        WriteInt32(buffer, spatialReference.DefinitionVersion);
        WriteLowerSha256(buffer, spatialReference.DefinitionFingerprint);
        WriteEncodedString(buffer, styleTokenBytes);
        WriteEncodedString(buffer, fontTokenBytes);
        WriteInt32(buffer, context.SceneAssemblerVersion);
        return buffer.ToArray();
    }

    private static void Validate(
        PresentationContext context,
        MapInitialStateContentIdentity mapInitialState,
        SpatialReferenceDefinitionIdentity spatialReference)
    {
        if (mapInitialState.ProjectId == Guid.Empty || mapInitialState.MapId == Guid.Empty || mapInitialState.RevisionId == Guid.Empty)
            throw new ArgumentException("Map Initial State identity fields must be non-empty.", nameof(mapInitialState));
        if (spatialReference.ProjectId == Guid.Empty || string.IsNullOrWhiteSpace(spatialReference.SpatialReferenceId)
            || spatialReference.DefinitionVersion < 1 || !IsLowerSha256(spatialReference.DefinitionFingerprint))
            throw new ArgumentException("Spatial Reference identity is invalid.", nameof(spatialReference));
        if (context.MapId == Guid.Empty || context.RootHistoryId == Guid.Empty || context.BranchId == Guid.Empty)
            throw new ArgumentException("Presentation context contains an empty identity.", nameof(context));
        if (mapInitialState.MapId != context.MapId)
            throw new ArgumentException("Map Initial State MapId must equal PresentationContext.MapId.", nameof(mapInitialState));
        if (mapInitialState.ProjectId != spatialReference.ProjectId)
            throw new ArgumentException("Map Initial State and Spatial Reference ProjectId must match.");
        if (context.SceneAssemblerVersion != PresentationAssemblerVersions.ContentProjection)
            throw new ArgumentException("SCID/2 content identity requires SceneAssemblerVersion 3.", nameof(context));
        if (context.WorldStateRevision is not WorldStateRevision.NotEvaluated)
            throw new ArgumentException("The current M1 content path requires WorldStateRevision.NotEvaluated.", nameof(context));
    }

    private static void WriteGuid(List<byte> buffer, Guid value) => buffer.AddRange(value.ToByteArray());

    private static void WriteInt32(List<byte> buffer, int value)
    {
        var n = unchecked((uint)value);
        buffer.Add((byte)n);
        buffer.Add((byte)(n >> 8));
        buffer.Add((byte)(n >> 16));
        buffer.Add((byte)(n >> 24));
    }

    private static void WriteInt64(List<byte> buffer, long value)
    {
        var n = unchecked((ulong)value);
        for (var shift = 0; shift < 64; shift += 8)
            buffer.Add((byte)(n >> shift));
    }

    private static byte[] EncodeString(string value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("SCID strings cannot be blank.", paramName);
        var bytes = StrictUtf8.GetBytes(value);
        if (bytes.Length is < 1 or > 65535)
            throw new ArgumentException("SCID strings must encode to 1..65535 UTF-8 bytes.", paramName);
        return bytes;
    }

    private static void WriteEncodedString(List<byte> buffer, byte[] bytes)
    {
        WriteInt32(buffer, bytes.Length);
        buffer.AddRange(bytes);
    }

    private static void WriteLowerSha256(List<byte> buffer, string value)
    {
        if (!IsLowerSha256(value))
            throw new ArgumentException("DefinitionFingerprint must be 64 lowercase SHA-256 hex characters.", nameof(value));
        for (var i = 0; i < value.Length; i += 2)
            buffer.Add(Convert.ToByte(value.Substring(i, 2), 16));
    }

    private static void ValidateString(string value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("SCID strings cannot be blank.", paramName);
        var bytes = StrictUtf8.GetBytes(value);
        if (bytes.Length is < 1 or > 65535)
            throw new ArgumentException("SCID strings must encode to 1..65535 UTF-8 bytes.", paramName);
    }

    private static bool IsLowerSha256(string? value)
    {
        if (value is null || value.Length != 64)
            return false;
        foreach (var c in value)
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')))
                return false;
        return true;
    }
}
