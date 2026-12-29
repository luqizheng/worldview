using System;
using System.Collections.Generic;
using WorldView.Presentation.Identity;
using WorldView.Presentation.Scene.Chunking;
using WorldView.Presentation.Scene.Lod;

namespace WorldView.Presentation.Scene.Caching;

/// <summary>
/// Bounded deterministic LRU cache used by PRA-05 chunk/fragment caches. Entries are immutable
/// values; eviction only drops cache references and never mutates published snapshots.
/// </summary>
public sealed class BoundedLruCache<TKey, TValue>
    where TKey : notnull
{
    private readonly object _gate = new();
    private readonly int _maxEntries;
    private readonly long _maxLogicalBytes;
    private readonly Func<TValue, long> _sizeOf;
    private readonly Dictionary<TKey, LinkedListNode<Entry>> _entries;
    private readonly LinkedList<Entry> _lru = new();

    private long _retainedBytes;
    private long _peakRetainedBytes;
    private long _hits;
    private long _misses;
    private long _evictions;

    public BoundedLruCache(int maxEntries, long maxLogicalBytes, Func<TValue, long> sizeOf, IEqualityComparer<TKey>? comparer = null)
    {
        if (maxEntries < 0)
            throw new ArgumentOutOfRangeException(nameof(maxEntries));
        if (maxLogicalBytes < 0)
            throw new ArgumentOutOfRangeException(nameof(maxLogicalBytes));
        _maxEntries = maxEntries;
        _maxLogicalBytes = maxLogicalBytes;
        _sizeOf = sizeOf ?? throw new ArgumentNullException(nameof(sizeOf));
        _entries = new Dictionary<TKey, LinkedListNode<Entry>>(comparer);
    }

    public int MaxEntries => _maxEntries;
    public long MaxLogicalBytes => _maxLogicalBytes;

    public int Count
    {
        get { lock (_gate) return _entries.Count; }
    }

    public long RetainedBytes
    {
        get { lock (_gate) return _retainedBytes; }
    }

    public long PeakRetainedBytes
    {
        get { lock (_gate) return _peakRetainedBytes; }
    }

    public long Hits
    {
        get { lock (_gate) return _hits; }
    }

    public long Misses
    {
        get { lock (_gate) return _misses; }
    }

    public long Evictions
    {
        get { lock (_gate) return _evictions; }
    }

    public bool TryGet(TKey key, out TValue value)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var node))
            {
                _hits++;
                _lru.Remove(node);
                _lru.AddFirst(node);
                value = node.Value.Value;
                return true;
            }
            _misses++;
            value = default!;
            return false;
        }
    }

    /// <summary>
    /// Reads an entry without touching LRU order or hit/miss counters. Used only to plan
    /// parallel chunk builds; the sequential replay loop still performs authoritative
    /// TryGet/Set accounting in visible-chunk order.
    /// </summary>
    internal bool TryPeek(TKey key, out TValue value)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var node))
            {
                value = node.Value.Value;
                return true;
            }
            value = default!;
            return false;
        }
    }

    /// <summary>Inserts or replaces an entry and enforces both caps strictly.</summary>
    public bool Set(TKey key, TValue value)
    {
        var size = _sizeOf(value);
        if (size < 0)
            throw new InvalidOperationException("Cache entry size must be non-negative.");
        if (_maxEntries == 0 || _maxLogicalBytes == 0 || size > _maxLogicalBytes)
            return false;

        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var existing))
            {
                _retainedBytes -= existing.Value.Size;
                _lru.Remove(existing);
                _entries.Remove(key);
            }

            while (true)
            {
                var countOk = _entries.Count + 1 <= _maxEntries;
                var bytesOk = size <= _maxLogicalBytes - _retainedBytes;
                if (countOk && bytesOk)
                    break;
                if (_lru.Last is not { } tail)
                    break;
                _lru.RemoveLast();
                _entries.Remove(tail.Value.Key);
                _retainedBytes -= tail.Value.Size;
                _evictions++;
            }

            if (_entries.Count + 1 > _maxEntries || size > _maxLogicalBytes - _retainedBytes)
                return false;

            var node = new LinkedListNode<Entry>(new Entry(key, value, size));
            _lru.AddFirst(node);
            _entries.Add(key, node);
            _retainedBytes += size;
            if (_retainedBytes > _peakRetainedBytes)
                _peakRetainedBytes = _retainedBytes;
            return true;
        }
    }

    public bool Remove(TKey key)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(key, out var node))
                return false;
            _entries.Remove(key);
            _lru.Remove(node);
            _retainedBytes -= node.Value.Size;
            return true;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _entries.Clear();
            _lru.Clear();
            _retainedBytes = 0;
        }
    }

    private sealed record Entry(TKey Key, TValue Value, long Size);
}

/// <summary>Fragment cache key: style-independent fragment identity inputs, no viewport identity.</summary>
public readonly record struct FragmentCacheKey(
    string SourceItemId,
    SceneContentFingerprint SourceContentFingerprint,
    Guid MapSpaceId,
    string PartitionSchemeId,
    int PartitionSchemeVersion,
    int PartitionLevel,
    long ChunkX,
    long ChunkY,
    string ClipAlgorithmVersion,
    string LodPolicyVersion,
    LodLevel LodLevel,
    string RepresentationVersion,
    int Ordinal)
{
    public static FragmentCacheKey Create(
        SceneContentItem sourceItem,
        ChunkAddress address,
        LodSelection lodSelection,
        int ordinal = 0,
        string clipAlgorithmVersion = RenderFragmentFactory.ClipAlgorithmVersion)
    {
        ArgumentNullException.ThrowIfNull(sourceItem);
        ArgumentNullException.ThrowIfNull(lodSelection);
        return new FragmentCacheKey(
            sourceItem.ItemId,
            sourceItem.ContentFingerprint,
            address.MapSpaceId,
            address.PartitionSchemeId,
            address.PartitionSchemeVersion,
            address.PartitionLevel,
            address.ChunkX,
            address.ChunkY,
            clipAlgorithmVersion,
            lodSelection.PolicyVersion,
            lodSelection.Level,
            lodSelection.RepresentationVersion,
            ordinal);
    }

    public static FragmentCacheKey From(RenderFragment fragment)
    {
        ArgumentNullException.ThrowIfNull(fragment);
        return new FragmentCacheKey(
            fragment.SourceItemId,
            fragment.SourceContentFingerprint,
            fragment.ChunkAddress.MapSpaceId,
            fragment.ChunkAddress.PartitionSchemeId,
            fragment.ChunkAddress.PartitionSchemeVersion,
            fragment.ChunkAddress.PartitionLevel,
            fragment.ChunkAddress.ChunkX,
            fragment.ChunkAddress.ChunkY,
            fragment.ClipAlgorithmVersion,
            fragment.LodPolicyVersion,
            fragment.LodLevel,
            fragment.RepresentationVersion,
            fragment.Ordinal);
    }
}

public sealed class FragmentCache
{
    private readonly BoundedLruCache<FragmentCacheKey, RenderFragment> _cache;

    public FragmentCache(int maxEntries, long maxLogicalBytes)
    {
        _cache = new BoundedLruCache<FragmentCacheKey, RenderFragment>(
            maxEntries, maxLogicalBytes, static fragment => EstimateSize(fragment));
    }

    public bool TryGet(RenderFragment fragment, out RenderFragment value)
        => _cache.TryGet(FragmentCacheKey.From(fragment), out value);

    public bool TryGet(FragmentCacheKey key, out RenderFragment value)
        => _cache.TryGet(key, out value);

    public bool Set(RenderFragment fragment) => _cache.Set(FragmentCacheKey.From(fragment), fragment);
    public bool Set(FragmentCacheKey key, RenderFragment fragment) => _cache.Set(key, fragment);
    public bool Remove(FragmentCacheKey key) => _cache.Remove(key);
    public void Clear() => _cache.Clear();
    public int MaxEntries => _cache.MaxEntries;
    public int Count => _cache.Count;
    public long RetainedBytes => _cache.RetainedBytes;
    public long PeakRetainedBytes => _cache.PeakRetainedBytes;
    public long Hits => _cache.Hits;
    public long Misses => _cache.Misses;
    public long Evictions => _cache.Evictions;

    internal static long EstimateSize(RenderFragment fragment)
    {
        // Deterministic logical payload estimate, not a total managed/native memory guarantee.
        const long HeaderBytes = 256;
        return HeaderBytes + fragment.DerivedVertexCount * 16L;
    }
}

/// <summary>Chunk scene cache key: reusable across pans because viewport/generation/DPI are absent.</summary>
public sealed record ChunkSceneCacheKey(
    SceneContentIdentity SourceContentIdentity,
    Guid MapSpaceId,
    string PartitionSchemeId,
    int PartitionSchemeVersion,
    int PartitionLevel,
    long ChunkX,
    long ChunkY,
    string LodPolicyVersion,
    LodLevel LodLevel,
    string RepresentationVersion,
    string StyleRevision,
    string LargeFeaturePolicyKey,
    string VisibleSetPolicyKey = "identity")
{
    public static ChunkSceneCacheKey Create(
        SceneContentIdentity sourceContentIdentity,
        ChunkAddress address,
        LodSelection lodSelection,
        string styleRevision,
        string largeFeaturePolicyKey,
        string visibleSetPolicyKey = "identity")
    {
        ArgumentNullException.ThrowIfNull(lodSelection);
        if (string.IsNullOrWhiteSpace(styleRevision))
            throw new ArgumentException("StyleRevision must be non-empty.", nameof(styleRevision));
        if (string.IsNullOrWhiteSpace(largeFeaturePolicyKey))
            throw new ArgumentException("LargeFeaturePolicyKey must be non-empty.", nameof(largeFeaturePolicyKey));
        if (string.IsNullOrWhiteSpace(visibleSetPolicyKey))
            throw new ArgumentException("VisibleSetPolicyKey must be non-empty.", nameof(visibleSetPolicyKey));
        return new ChunkSceneCacheKey(
            sourceContentIdentity,
            address.MapSpaceId,
            address.PartitionSchemeId,
            address.PartitionSchemeVersion,
            address.PartitionLevel,
            address.ChunkX,
            address.ChunkY,
            lodSelection.PolicyVersion,
            lodSelection.Level,
            lodSelection.RepresentationVersion,
            styleRevision,
            largeFeaturePolicyKey,
            visibleSetPolicyKey);
    }

    public static ChunkSceneCacheKey From(
        ChunkSceneProduct product,
        SceneContentIdentity sourceContentIdentity,
        string styleRevision)
    {
        ArgumentNullException.ThrowIfNull(product);
        if (string.IsNullOrWhiteSpace(styleRevision))
            throw new ArgumentException("StyleRevision must be non-empty.", nameof(styleRevision));
        return new ChunkSceneCacheKey(
            sourceContentIdentity,
            product.Address.MapSpaceId,
            product.Address.PartitionSchemeId,
            product.Address.PartitionSchemeVersion,
            product.Address.PartitionLevel,
            product.Address.ChunkX,
            product.Address.ChunkY,
            product.LodSelection.PolicyVersion,
            product.LodSelection.Level,
            product.LodSelection.RepresentationVersion,
            styleRevision,
            product.LargeFeaturePolicyKey,
            product.VisibleSetPolicyKey);
    }
}

public sealed class ChunkSceneCache
{
    private readonly BoundedLruCache<ChunkSceneCacheKey, ChunkSceneProduct> _cache;

    public ChunkSceneCache(int maxEntries, long maxLogicalBytes)
    {
        _cache = new BoundedLruCache<ChunkSceneCacheKey, ChunkSceneProduct>(
            maxEntries, maxLogicalBytes, static product => product.LogicalBytes);
    }

    public bool TryGet(ChunkSceneCacheKey key, out ChunkSceneProduct value) => _cache.TryGet(key, out value);
    internal bool TryPeek(ChunkSceneCacheKey key, out ChunkSceneProduct value) => _cache.TryPeek(key, out value);
    public bool Set(ChunkSceneCacheKey key, ChunkSceneProduct value) => _cache.Set(key, value);
    public bool Remove(ChunkSceneCacheKey key) => _cache.Remove(key);
    public void Clear() => _cache.Clear();
    public int Count => _cache.Count;
    public long RetainedBytes => _cache.RetainedBytes;
    public long PeakRetainedBytes => _cache.PeakRetainedBytes;
    public long Hits => _cache.Hits;
    public long Misses => _cache.Misses;
    public long Evictions => _cache.Evictions;
}

public sealed record ChunkCacheDiagnostics(
    long FragmentHits,
    long FragmentMisses,
    long FragmentEvictions,
    int FragmentEntries,
    long FragmentRetainedBytes,
    long ChunkHits,
    long ChunkMisses,
    long ChunkEvictions,
    int ChunkEntries,
    long ChunkRetainedBytes);