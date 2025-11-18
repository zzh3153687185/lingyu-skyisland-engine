using AuraEngine.Framework;
using AuraEngine.Profile;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;

namespace AuraEngine.Sandbox;

public class IdTables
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

        private readonly object[] _objs = new object[IDType.MaxValue];

        private readonly Dictionary<Type, IDType> _types = [];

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
                this._objs[this._used] = Activator.CreateInstance(type)!;
                this._used++;
            }
        }

        public (IDType type, bool updated) Register(object obj)
        {
            if (this._used >= IDType.MaxValue) throw new InvalidOperationException("No more IDs available in this table.");
            if (this._types.TryGetValue(obj.GetType(), out IDType id))
            {
                this._objs[id] = obj;
                return (id, false);
            }
            this._types.Add(obj.GetType(), this._used);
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

    private readonly Dictionary<Type, TemplateTable> _templateTables;
    private TemplateTable _blockTable = null!;

    private readonly World _world;

    public IdTables(World world)
    {
        this._templateTables = [];
        this._world = world;
        this.TableMetadatasProfile.BeforeSave = this.Flush;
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
        if (this.TableMetadatasProfile.DeserializeSuccessful)
        {
            var metadatas = (TableMetadatas)this.TableMetadatasProfile.DeserializedData;
            // load existing tables from metadata
            foreach (var target in metadatas.Metadatas)
            {
                Type baseType = Type.GetType(target.TableBaseType)!
                    ?? throw new InvalidOperationException($"Failed to load base type {target.TableBaseType}.");
                Type[] data = new Type[metadatas.Metadatas.Length];
                for (int i = 0; i < data.Length; i++) data[i] = Type.GetType(target.TableTypes[i])!
                    ?? throw new InvalidOperationException($"Failed to load type {target.TableTypes[i]}.");
                var table = new TemplateTable(baseType, data);
                this._templateTables[baseType] = table;
            }
        }

        // get all abstract types implemented ISandboxTemplate and push it as key to template tables
        foreach (var type in GameStates.InitializeData.LoadedAssemblies!
                     .SelectMany(s => s.GetTypes())
                     .Where(p => typeof(ISandboxTemplate).IsAssignableFrom(p) && !p.IsInterface && p.IsAbstract))
        {
            if (this._templateTables.ContainsKey(type))
            {
                // already loaded by profile
                continue;
            }
            this._templateTables[type] = new(type);
        }
        this._blockTable = this._templateTables[typeof(BlockTemplate)];
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public BlockTemplate GetBlock(IDType id)
    { 
        return this._blockTable[id] as BlockTemplate ?? throw new KeyNotFoundException($"BlockTemplate with ID {id} not found.");
    }
    public IslandTemplate GetIsland(IDType id)
    { 
        return this._templateTables[typeof(IslandTemplate)][id] as IslandTemplate ?? throw new KeyNotFoundException($"IslandTemplate with ID {id} not found.");
    }

    private readonly object _registerLock = new();
    private bool _updated = false;

    internal IDType Register(ISandboxTemplate info)
    {
        lock (this._registerLock)
        {
            Type t = info.GetType().BaseType ?? throw new ArgumentException("Info must be derived from a sandbox template abstract type", nameof(info));
            this.Initialize(); // make sure all types exist
            (IDType result, bool updated) = this._templateTables[t].Register(info);
            this._updated |= updated;
            return result;
        }
    }
}