using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;

namespace AuraEngine.Framework;

public class Scheduler<TKey, TValue>
    where TValue : class, ISchedulable
    where TKey : notnull
{ 
    private class CacheItem
    {
        public TValue Value { get; }
        public bool ReferenceBit { get; set; }
        public LinkedListNode<TKey> Node { get; }

        public CacheItem(TValue value, LinkedListNode<TKey> node)
        {
            Value = value;
            ReferenceBit = true;  
            Node = node;
        }
    } 

    #region fields

    private readonly Dictionary<TKey, CacheItem> _cache;
    private readonly LinkedList<TKey> _accessOrder; 
    private readonly Func<TKey, TValue> _valueFactory;
    private readonly object _lock = new();

    private int _currentSize;
    private int _maxCount;
    private int _evictionCount;

    #endregion

    #region properties
     
    public int Count => _currentSize;
     
    public int CurrentSize => _currentSize;
     
    public int MaxCount
    {
        get => _maxCount;
        set
        {
            lock (_lock)
            {
                _maxCount = value;
                EnsureCapacity();
            }
        }
    }
     
    public int EvictionCount => _evictionCount;

    #endregion 

    public Scheduler(int maxSize, Func<TKey, TValue> valueFactory)
    {
        if (maxSize <= 0)
            throw new ArgumentException("Capacity must be positive", nameof(maxSize));

        _maxCount = maxSize;
        _valueFactory = valueFactory ?? throw new ArgumentNullException(nameof(valueFactory));
        _cache = new Dictionary<TKey, CacheItem>();
        _accessOrder = new LinkedList<TKey>();
    }
     
     
    public TValue GetOrAdd(TKey key)
    {
        lock (_lock)
        {
            if (_cache.TryGetValue(key, out var item))
            { 
                item.ReferenceBit = true;
                MoveToTail(item.Node); 
                return item.Value;
            }
             
            var value = _valueFactory(key);
             
            EnsureCapacity();
             
            var node = _accessOrder.AddLast(key);
            item = new CacheItem(value, node);
            _cache[key] = item;

            _currentSize++; 

            return value;
        }
    }
     
    public bool TryGetValue(TKey key, out TValue value)
    {
        lock (_lock)
        {
            if (_cache.TryGetValue(key, out var item))
            {
                item.ReferenceBit = true;
                MoveToTail(item.Node); 
                value = item.Value;
                return true;
            }

            value = default!;
            return false;
        }
    }
     
    public bool Unload(TKey key)
    {
        lock (_lock)
        {
            if (!_cache.TryGetValue(key, out var item))
                return false;

            UnloadItem(key, item);
            return true;
        }
    }
     
    public void Clear()
    {
        lock (_lock)
        {
            var keys = _cache.Keys.ToList();
            foreach (var key in keys)
            {
                if (_cache.TryGetValue(key, out var item))
                {
                    UnloadItem(key, item);
                }
            }

            _cache.Clear();
            _accessOrder.Clear();
            _currentSize = 0;
        }
    }
     
    public bool Preload(TKey key)
    {
        lock (_lock)
        {
            if (_cache.ContainsKey(key))
                return false;

            GetOrAdd(key);
            return true;
        }
    }
     
    public IEnumerable<TKey> GetLoadedKeys()
    {
        lock (_lock)
        {
            return [.. _cache.Keys];
        }
    }
     
    public CacheStats GetStats()
    {
        lock (_lock)
        {
            return new CacheStats
            {
                Count = _cache.Count,
                CurrentSize = _currentSize,
                MaxSize = _maxCount,
                EvictionCount = _evictionCount
            };
        }
    } 

    #region 
     
    private void EnsureCapacity()
    {
        while (_currentSize >= _maxCount && _cache.Count > 0)
        {
            EvictOne();
        }
    }
     
    private void EvictOne()
    {
        var node = _accessOrder.First;

        while (node != null)
        {
            if (_cache.TryGetValue(node.Value, out var item))
            {
                if (item.ReferenceBit)
                { 
                    item.ReferenceBit = false;
                    MoveToTail(node);
                    node = _accessOrder.First;
                }
                else
                { 
                    UnloadItem(node.Value, item);
                    _evictionCount++;
                    break;
                }
            }
            else
            { 
                var toRemove = node;
                node = node.Next;
                _accessOrder.Remove(toRemove);
            }
        }
    }
     
    private void UnloadItem(TKey key, CacheItem item)
    {
        try
        { 
            item.Value.Unload();
             
            _cache.Remove(key);
            _accessOrder.Remove(item.Node);
            _currentSize--; 
        }
        catch (Exception ex)
        { 
            Debug.WriteLine($"Exception occured when disposing {key}: {ex.Message}");
        }
    }
     
    private void MoveToTail(LinkedListNode<TKey> node)
    {
        if (node.List == _accessOrder)
        {
            _accessOrder.Remove(node);
            _accessOrder.AddLast(node);
        }
    }

    #endregion

    public readonly struct CacheStats
    {
        public int Count { get; init; }
        public long CurrentSize { get; init; }
        public long MaxSize { get; init; }
        public int EvictionCount { get; init; }

        public readonly double UsagePercent => MaxSize > 0 ? (double)CurrentSize / MaxSize * 100 : 0;
    }
}

 