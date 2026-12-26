using System;
using System.Collections.Generic;

namespace WorldView.Presentation.Text;

/// <summary>
/// Bounded least-recently-used cache for presentation-owned payloads (PRA-04 P2 §6 / §13.6).
/// Hard caps: entry count and logical payload bytes, whichever is reached first. Hits promote
/// recency; eviction removes the least-recently-used entry; an entry larger than the whole byte
/// budget (or whose accounting overflows) is returned to the caller but not cached. All index
/// structures are bounded by the entry cap — there is no secondary unbounded dictionary.
/// Operations are synchronous; the owner serializes access (UI/render thread).
/// </summary>
public sealed class BoundedLruCache<TKey, TValue>
    where TKey : notnull
{
    private sealed class Entry
    {
        internal Entry(TKey key, TValue value, long payloadBytes, long sequence)
        {
            Key = key;
            Value = value;
            PayloadBytes = payloadBytes;
            Sequence = sequence;
        }

        internal TKey Key { get; }
        internal TValue Value { get; }
        internal long PayloadBytes { get; }
        internal long Sequence { get; }
    }

    private readonly Dictionary<TKey, LinkedListNode<Entry>> _index;
    private readonly LinkedList<Entry> _recency = new();
    private readonly int _capacityEntries;
    private readonly long _capacityBytes;
    private readonly Func<TValue, long> _payloadSize;
    private readonly Action<TValue>? _onEvicted;
    private long _payloadBytes;
    private long _nextSequence;

    private long _hits;
    private long _misses;
    private long _additions;
    private long _evictions;
    private long _bypassOversize;
    private long _bypassOverflow;
    private long _replaced;

    public BoundedLruCache(
        string name,
        int capacityEntries,
        long capacityBytes,
        Func<TValue, long> payloadSize,
        IEqualityComparer<TKey>? comparer = null,
        Action<TValue>? onEvicted = null)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Cache name must be non-blank.", nameof(name));
        if (capacityEntries < 1) throw new ArgumentOutOfRangeException(nameof(capacityEntries));
        if (capacityBytes < 1) throw new ArgumentOutOfRangeException(nameof(capacityBytes));
        Name = name;
        _capacityEntries = capacityEntries;
        _capacityBytes = capacityBytes;
        _payloadSize = payloadSize ?? throw new ArgumentNullException(nameof(payloadSize));
        _onEvicted = onEvicted;
        _index = new Dictionary<TKey, LinkedListNode<Entry>>(comparer);
    }

    public string Name { get; }
    public int CapacityEntries => _capacityEntries;
    public long CapacityBytes => _capacityBytes;
    public int Count => _index.Count;
    public long PayloadBytes => _payloadBytes;
    public bool IsDisposed { get; private set; }

    public CacheStatistics Statistics => new(
        _hits, _misses, _additions, _evictions, _bypassOversize, _bypassOverflow, _replaced, Count, _payloadBytes);

    public bool TryGet(TKey key, out TValue value)
    {
        ThrowIfDisposed();
        if (_index.TryGetValue(key, out var node))
        {
            _hits++;
            _recency.Remove(node);
            _recency.AddFirst(node);
            value = node.Value.Value;
            return true;
        }

        _misses++;
        value = default!;
        return false;
    }

    /// <summary>
    /// Attempts to cache <paramref name="value"/> under <paramref name="key"/>. Returns whether the
    /// entry was admitted. Oversized or accounting-overflow entries are bypassed (caller still uses
    /// the value). A non-admitted insertion never mutates existing state.
    /// </summary>
    public bool TryAdd(TKey key, TValue value)
    {
        ThrowIfDisposed();
        long size;
        try
        {
            size = _payloadSize(value);
            if (size < 0) throw new OverflowException();
        }
        catch (OverflowException)
        {
            _bypassOverflow++;
            return false;
        }

        if (size > _capacityBytes)
        {
            _bypassOversize++;
            return false;
        }

        if (_index.TryGetValue(key, out var existing))
        {
            // Same key replacement: remove the old accounting first; never leave two nodes per key.
            RemoveNode(existing, notifyEviction: true);
            _replaced++;
        }

        while (_index.Count >= _capacityEntries || _payloadBytes > _capacityBytes - size)
        {
            var oldest = _recency.Last;
            if (oldest is null)
            {
                _bypassOverflow++;
                return false;
            }

            RemoveNode(oldest, notifyEviction: true);
            _evictions++;
        }

        long nextTotal;
        try
        {
            nextTotal = checked(_payloadBytes + size);
        }
        catch (OverflowException)
        {
            _bypassOverflow++;
            return false;
        }

        if (nextTotal > _capacityBytes)
        {
            _bypassOverflow++;
            return false;
        }

        var sequence = checked(++_nextSequence);
        var node = new LinkedListNode<Entry>(new Entry(key, value, size, sequence));
        _recency.AddFirst(node);
        _index.Add(key, node);
        _payloadBytes = nextTotal;
        _additions++;
        return true;
    }

    public bool Remove(TKey key)
    {
        ThrowIfDisposed();
        if (!_index.TryGetValue(key, out var node))
            return false;
        RemoveNode(node, notifyEviction: true);
        return true;
    }

    public void Clear()
    {
        ThrowIfDisposed();
        ClearCore(notifyEviction: true);
    }

    /// <summary>Disposes the cache: drops every retained payload reference and rejects further use.</summary>
    public void Dispose()
    {
        if (IsDisposed)
            return;
        IsDisposed = true;
        ClearCore(notifyEviction: true);
    }

    private void ThrowIfDisposed()
    {
        if (IsDisposed)
            throw new ObjectDisposedException(Name);
    }

    private void RemoveNode(LinkedListNode<Entry> node, bool notifyEviction)
    {
        _recency.Remove(node);
        _index.Remove(node.Value.Key);
        _payloadBytes -= node.Value.PayloadBytes;
        if (notifyEviction && _onEvicted is not null)
            _onEvicted(node.Value.Value);
    }

    private void ClearCore(bool notifyEviction)
    {
        if (notifyEviction && _onEvicted is not null)
        {
            var current = _recency.First;
            while (current is not null)
            {
                var next = current.Next;
                _onEvicted(current.Value.Value);
                current = next;
            }
        }

        _index.Clear();
        _recency.Clear();
        _payloadBytes = 0;
    }
}

public readonly record struct CacheStatistics(
    long Hits,
    long Misses,
    long Additions,
    long Evictions,
    long BypassesOversize,
    long BypassesOverflow,
    long Replacements,
    int EntryCount,
    long PayloadBytes);