using AuraEngine.Framework;
using AuraEngine.Profile;
using AuraEngine.Sandbox.Blocks;
using AuraEngine.Sandbox.Items;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;

namespace AuraEngine.Sandbox;

public class IdTables : IIdTable
{
    public class TypeMetadata
    {
        public required string TableBaseType { get; set; }
        public required string[] TableTypes { get; set; }
    }
    private class TemplateTable
    {
        private readonly Type _baseType;

        public TypeMetadata Save()
        {
            string[] types = new string[this._types.Count];
            for (int i = 0; i < types.Length; i++) types[i] = this._types.ElementAt(i).Key.AssemblyQualifiedName!;
            return new()
            {
                TableBaseType = this._baseType.AssemblyQualifiedName!,
                TableTypes = types
            };
        }

        private readonly ISandboxTemplate[] _objs = new ISandboxTemplate[IDType.MaxValue];

        private readonly Dictionary<Type, IDType> _types = [];
        private Dictionary<string, IDType> _namespaceIndex = [];

        private IDType _used = 0;

        public TemplateTable(Type baseType)
        {
            this._baseType = baseType;
        }
        public TemplateTable(Type baseType, Type[] data)
        {
            this._baseType = baseType;
            foreach (var type in data)
            {
                this._types.Add(type, this._used);
                ISandboxTemplate cur = (ISandboxTemplate)Activator.CreateInstance(type)!;
                this._objs[this._used] = cur;
                this._namespaceIndex.Add(cur.NamespaceIdentifier, this._used);
                this._used++;
            }
        }
        public IDType Find(ISandboxTemplate obj)
        {
            return this._namespaceIndex[obj.NamespaceIdentifier];
        }
        public IDType Find(string namespaceIdentifier)
        {
            IDType ret = this._namespaceIndex[namespaceIdentifier];
            if (ret >= this._used)
                throw new InvalidOperationException($"The object {namespaceIdentifier} is not registered in table.");
            return ret;
        }
        public (IDType type, bool updated) Register(ISandboxTemplate obj)
        {
            if (this._used >= IDType.MaxValue) throw new InvalidOperationException("No more IDs available in this table.");
            if (this._types.TryGetValue(obj.GetType(), out IDType id))
            {
                if (this._objs[id].NamespaceIdentifier != obj.NamespaceIdentifier)
                    throw new InvalidImplementationException("A template instance must have const namespace identifier");
                this._objs[id] = obj;
                return (id, false);
            }
            this._types.Add(obj.GetType(), this._used);
            this._namespaceIndex.Add(obj.NamespaceIdentifier, this._used);
            this._objs[this._used] = obj;
            return (this._used++, true);
        }

        public object this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => this._objs[index];
        }
    }

    private class TableMetadatas
    {
        public required TypeMetadata[] Metadatas { get; set; }
    }
    private IProfileEntry? _tableMetadatasProfile;
    private IProfileEntry TableMetadatasProfile => this._tableMetadatasProfile ??= this._world.Files.LoadOrCreate(
        this.Path,
        () => new TableMetadatas()
        {
            Metadatas = [],
        });

    private readonly Dictionary<string, TemplateTable> _templateTables; 
    private TemplateTable _blockTable = null!;
    private TemplateTable _itemTable = null!;
    private TemplateTable _entityTable = null!;

    private readonly World _world;

    public IdTables(World world)
    {
        this._templateTables = [];
        this._world = world;
        this.TableMetadatasProfile.BeforeSave = this.Flush;
        this.Initialize(); 
        RegisterDefaultIDs();
    }

    private void RegisterDefaultIDs()
    {
        this.Register(new VoidTerrain());
        this.Register(new VoidOverlay());
        this.Register(new BarrierOverlay());
        this.Register(new VoidItem());
    }

    private static readonly string SaveDirectory = "Metadata";
    private static readonly string SaveExtension = "dat";

    private string Path => System.IO.Path.Combine(
        FileBuffer.WorldDirectory, this._world.Settings.DirectoryName,
        SaveDirectory, $"idt.{SaveExtension}");

    private bool _initialized = false;

    private void Flush()
    {
        if (!this._updated) return;
        var metadatas = new TableMetadatas()
        {
            Metadatas = [.. this._templateTables.Values.Select(t => t.Save())]
        };
        this.TableMetadatasProfile.Save(metadatas);
        this._updated = false;
    }
    /// <summary>
    /// Initializes the template tables by reflecting all types that implement ISandboxTemplate.
    /// </summary>
    public void Initialize()
    {
        if (this._initialized) return;
        this._initialized = true;
        if (this.TableMetadatasProfile.TryDeseralize<TableMetadatas>(out var metadatas))
        {
            // load existing tables from metadata
            foreach (var target in metadatas.Metadatas)
            {
                Type baseType = Type.GetType(target.TableBaseType)!
                    ?? throw new InvalidOperationException($"Failed to load base type {target.TableBaseType}.");
                Type[] data = new Type[target.TableTypes.Length];
                for (int i = 0; i < data.Length; i++) data[i] = Type.GetType(target.TableTypes[i])!
                    ?? throw new InvalidOperationException($"Failed to load type {target.TableTypes[i]}.");
                var table = new TemplateTable(baseType, data);
                this._templateTables[baseType.Name] = table;
            }
        }

        // get all abstract types implemented ISandboxTemplate and push it as key to template tables
        foreach (var type in GameStates.InitializeData.LoadedAssemblies!
                     .SelectMany(s => s.GetTypes())
                     .Where(p => p.GetCustomAttribute<WorldTemplateAttribute>() != null))
        {
            if (this._templateTables.ContainsKey(type.Name))
            {
                // already loaded by profile
                continue;
            }
            if (typeof(ISandboxTemplate).IsAssignableFrom(type) && type.IsAbstract)
                this._templateTables[type.Name] = new(type);
            else
                throw new InvalidImplementationException($"Template Type {type.Name} for table to maintaining must be abstract and implement ISandboxTemplate");
        }
        this._itemTable = this._templateTables[typeof(ItemTemplate).Name];
        this._blockTable = this._templateTables[typeof(BlockTemplate).Name];
        this._entityTable = this._templateTables[typeof(EntityTemplate).Name];
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public BlockTemplate GetBlock(IDType id)
    { 
        return this._blockTable[id] as BlockTemplate ?? throw new KeyNotFoundException($"BlockTemplate with ID {id} not found.");
    } 
    /// <summary>
    /// Attempts to retrieve the block template associated with the specified identifier.
    /// </summary>
    /// <param name="id">The identifier of the block to retrieve.</param>
    /// <returns>The block template corresponding to the specified id, or <c>null</c> if block is not registered.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public BlockTemplate? TryGetBlock(IDType id)
    {
        return this._blockTable[id] as BlockTemplate;
    }
    public IslandTemplate GetIsland(IDType id)
    { 
        return this._templateTables[typeof(IslandTemplate).Name][id] as IslandTemplate ?? throw new KeyNotFoundException($"IslandTemplate with ID {id} not found.");
    }
    public ItemTemplate? TryGetItem(IDType id)
    {
        return this._itemTable[id] as ItemTemplate;
    }
    public ItemTemplate GetItem(IDType id)
    {
        return this._itemTable[id] as ItemTemplate ?? throw new KeyNotFoundException($"ItemTemplate with ID {id} not found.");
    } 

    public EntityTemplate GetEntity(IDType id)
    {
        return this._entityTable[id] as EntityTemplate ?? throw new KeyNotFoundException($"EntityTemplate with ID {id} not found.");
    }

    private readonly object _registerLock = new();
    private bool _updated = false;

    internal IDType Register(ISandboxTemplate info)
    {
        Type? t = info.GetType();
        while (t != null)
        {
            if (this._templateTables.ContainsKey(t.Name)) break;
            t = t.BaseType;
        }
        if (t is null) throw new ArgumentException(nameof(info), "Info must be derived from a sandbox template abstract type");
        lock (this._registerLock)
        {
            var table = this._templateTables[t.Name];
            (IDType result, bool updated) = table.Register(info);
            this._updated |= updated;
            return result;
        }
    }

    public IDType GetIdFor<T>(string namespaceIdentifier)
    { 
        if (!this._templateTables.TryGetValue(typeof(T).Name, out var table))
            throw new InvalidOperationException($"type {typeof(T).Name} is not a valid table type");
        return table.Find(namespaceIdentifier);
    }
}