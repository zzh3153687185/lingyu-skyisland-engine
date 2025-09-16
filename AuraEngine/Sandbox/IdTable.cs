using System;
using System.Collections.Generic;
using System.Dynamic;
using System.Linq;

namespace AuraEngine.Sandbox;

public class IdTables
{
    private class TemplateTable
    {
        object[] _objs = new object[IDType.MaxValue];
        int _used = 0;

        public int Register(object obj)
        {
            if (_used >= IDType.MaxValue) throw new InvalidOperationException("No more IDs available in this table.");
            _objs[_used] = obj;
            return _used++;
        }

        public object this[int index]
        {
            get => _objs[index];
        }
    }
    private readonly Dictionary<Type, TemplateTable> _templateTables;

    private readonly WorldBuffer _buffer;
    private readonly WorldSettings _settings;

    [Obsolete("For serialization only. Use IdTable(WorldSettings settings) instead.")]
    public IdTables()
    {
        _buffer = null!;
        _templateTables = null!;
        _settings = null!;
    }

    public int RegisterCount { get; private set; } = 0;

    public IdTables(WorldSettings settings, WorldBuffer buffers)
    {
        this._templateTables = [];
        this._buffer = buffers;
        this._settings = settings;
    }

    bool _initialized = false;

    /// <summary>
    /// Initializes the template tables by reflecting all types that implement ISandboxTemplate.
    /// </summary>
    void Initialize()
    {
        if (_initialized) return;
        _initialized = true;
        // get all interfaces implemented ISandboxTemplate and push it as key to template tables
        foreach (var type in AppDomain.CurrentDomain.GetAssemblies()
                     .SelectMany(s => s.GetTypes())
                     .Where(p => typeof(ISandboxTemplate).IsAssignableFrom(p) && !p.IsInterface && !p.IsAbstract))
        {
            _templateTables[type] = new();
        }
    }

    public BlockTemplate GetBlock(IDType id)
    {
        Initialize();
        return _templateTables[typeof(BlockTemplate)][id] as BlockTemplate ?? throw new KeyNotFoundException($"BlockTemplate with ID {id} not found.");
    }
    public IslandTemplate GetIsland(IDType id)
    {
        Initialize();
        return _templateTables[typeof(IslandTemplate)][id] as IslandTemplate ?? throw new KeyNotFoundException($"IslandTemplate with ID {id} not found.");
    }

    internal void Register(ISandboxTemplate info) 
    {
        Type t = info.GetType();
        Initialize(); // make sure all types exist
        _templateTables[t].Register(info);
    }
}
