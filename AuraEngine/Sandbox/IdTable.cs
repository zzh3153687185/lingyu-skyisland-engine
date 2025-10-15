using AuraEngine.Framework;
using System;
using System.Collections.Generic;
using System.Dynamic;
using System.Linq;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox;

public class IdTables
{
    private class TemplateTable
    {
        object[] _objs = new object[IDType.MaxValue];

        Dictionary<Type, IDType> _types = [];

        IDType _used = 0;

        public IDType Register(object obj)
        {
            if (_used >= IDType.MaxValue) throw new InvalidOperationException("No more IDs available in this table.");
            if (_types.TryGetValue(obj.GetType(), out IDType id))
            {
                _objs[id] = obj;
                return id;
            }
            _types.Add(obj.GetType(), _used);
            _objs[_used] = obj;
            return _used++;
        }

        public object this[int index]
        {
            get => _objs[index];
        }
    }

    private readonly Dictionary<Type, TemplateTable> _templateTables;

    private readonly WorldSettings _settings;

    public IdTables(WorldSettings settings)
    {
        this._templateTables = [];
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
        // get all abstract types implemented ISandboxTemplate and push it as key to template tables
        foreach (var type in GameStates.InitializeData.LoadedAssemblies!
                     .SelectMany(s => s.GetTypes())
                     .Where(p => typeof(ISandboxTemplate).IsAssignableFrom(p) && !p.IsInterface && p.IsAbstract))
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

    object _registerLock = new();

    internal IDType Register(ISandboxTemplate info)
    {
        lock (_registerLock)
        {
            Type t = info.GetType().BaseType ?? throw new ArgumentException("Info must be derived from a sandbox template abstract type", nameof(info));
            Initialize(); // make sure all types exist
            IDType result = _templateTables[t].Register(info);
            return result;
        }
    }
}