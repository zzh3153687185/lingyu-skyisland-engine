using AuraEngine.Profile;
using AuraEngine.Sandbox.Slots;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata.Ecma335;
using System.Threading;
using System.Threading.Tasks;

namespace AuraEngine.Sandbox;

public partial class WorldBuffer
{
    public partial class ContainerBuffer : IDisposable, IContainerBuffer
    {
        private readonly World _world;
        private readonly ReaderWriterLockSlim _rwLock = new(LockRecursionPolicy.NoRecursion);

        public ContainerBuffer(World world)
        {
            this._world = world;
            world.GameTicks.RegisterScheduled(62.5f * 60f, this.EvictContainer); // 1 minute every eviction
            Directory.CreateDirectory(System.IO.Path.Combine(
                FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory,
                this._world.Settings.DirectoryName, ItemContainer.CONTAINER_DIRECTORY
            ));
            this._profile = world.Files.Load(this.Path);
            this._profile.BeforeSave += () =>
            {
                this.FlushToProfile(false);
            };

            try
            {
                _rwLock.EnterWriteLock();

                if (!this._profile.LoadSuccessful || !this._profile.TryDeseralize(out this._data!))
                {
                    this._dirty = true;
                    this._data = new() { ReloadAfterEvictMap = [], RecycledMap = [], TypeNames = [], TypeMap = [] };
                }
                this.LoadData();
            }
            finally
            {
                _rwLock.ExitWriteLock();
            }
        }

        private void LoadData()
        {
            Type[] types = new Type[this._data.TypeNames.Length];
            for (int i = 0; i < types.Length; i++)
            {
                string typeName = this._data.TypeNames[i];
                types[i] = Type.GetType(typeName)
                    ?? throw new ModuleMissingException($"Cannot found type {typeName}. Did you removed mods you have already used in this world?");
            }
            for (int i = 0; i < this._data.AllocatedCount; i++)
            {
                this._containerEntries.Add(new()
                {
                    ReloadAfterEvictCount = this._data.ReloadAfterEvictMap[i],
                    Recycled = this._data.RecycledMap[i],
                    ContainerType = types[this._data.TypeMap[i]]
                });
                if (_containerEntries[i].Recycled)
                    _recycledQueue.Enqueue(i);
            }
        }

        public void Dispose()
        {
            GC.SuppressFinalize(this);
            _rwLock?.Dispose();

            foreach (var entry in _containerEntries)
            {
                if (entry.Recycled) continue;
                entry.Container?.Dispose();
                entry.Container = null;
            }

            this.FlushToProfile(true);
        }

        private int _evictCycle = 0;
        public void EvictContainer(IScheduledEventArgs args)
        {
            List<int> toDispose = [];

            try
            {
                _rwLock.EnterWriteLock();

                foreach (int i in this._evictCandicates[this._evictCycle])
                {
                    var entry = this._containerEntries[i];

                    if (entry.Container is null) 
                        continue;

                    if (entry.Container.Deleted)
                    {
                        entry.Recycled = true;
                        _recycledQueue.Enqueue(i);
                        continue;
                    } 

                    if (entry.UnusedTime >= 1)
                    {
                        toDispose.Add(i);
                    }
                    else
                    {
                        entry.UnusedTime = 1;
                    }
                }

                if (toDispose.Count > 0)
                {
                    foreach (int i in toDispose)
                    {
                        var entry = this._containerEntries[i];
                        if (entry.ReloadAfterEvictCount < 10)
                        {
                            entry.Container?.Dispose();
                            entry.UnusedTime = 0;
                            entry.Container = null;
                        }
                    }
                    this._evictCandicates[this._evictCycle].RemoveAll(s =>
                        this._containerEntries[s].Container is null ||
                        this._containerEntries[s].ReloadAfterEvictCount >= 10 ||
                        this._containerEntries[s].Recycled
                    );
                }
                this._evictCycle = (this._evictCycle + 1) & 3;
            }
            finally
            {
                _rwLock.ExitWriteLock();
            }
        }

        private static readonly string SaveDirectory = "Metadata";
        private static readonly string SaveExtension = "dat";

        private string Path => System.IO.Path.Combine(
            FileBuffer.WorldDirectory, this._world.Settings.DirectoryName,
            SaveDirectory, $"cbuf.{SaveExtension}");

        private readonly IProfileEntry _profile;

        private bool _dirty = false;

        private class ProfileData
        {
            public int AllocatedCount { get; set; } = 0;
            public required int[] ReloadAfterEvictMap { get; set; }
            public required bool[] RecycledMap { get; set; }
            public required string[] TypeNames { get; set; }
            public required int[] TypeMap { get; set; }
        }

        private class ContainerEntry
        {
            public ItemContainer? Container { get; set; }
            public int UnusedTime { get; set; } = 0;
            public int ReloadAfterEvictCount { get; set; } = 0;
            public bool Recycled { get; set; } = false;
            public required Type ContainerType { get; set; }
        }

        private readonly List<ContainerEntry> _containerEntries = [];
        private readonly List<int>[] _evictCandicates =
        [
            [], [], [], []
        ];

        private Queue<int> _recycledQueue = [];

        private readonly ProfileData _data;

        public void FlushToProfile(bool writeFile = false)
        {
            if (!this._dirty) return;
            this._dirty = false;

            Dictionary<Type, int> types = [];
            try
            {
                _rwLock.EnterReadLock(); 
                this._data.AllocatedCount = this._containerEntries.Count;
                this._data.RecycledMap = new bool[this._data.AllocatedCount];
                this._data.TypeMap = new int[this._data.AllocatedCount];
                this._data.ReloadAfterEvictMap = new int[this._data.AllocatedCount];
                for (int i = 0; i < this._data.AllocatedCount; i++)
                {
                    this._data.ReloadAfterEvictMap[i] = this._containerEntries[i].ReloadAfterEvictCount;
                    this._data.RecycledMap[i] = this._containerEntries[i].Recycled;
                    Type type = this._containerEntries[i].ContainerType;
                    if(!types.TryGetValue(type, out int id))
                    {
                        id = types.Count;
                        types.Add(type, id);
                    }
                    this._data.TypeMap[i] = id;
                }
                this._data.TypeNames = new string[types.Count];
                foreach (var (type, i) in types)
                {
                    this._data.TypeNames[i] = type.AssemblyQualifiedName!;
                }
                this._profile.Save(this._data, writeFile);
            }
            finally
            {
                _rwLock.ExitReadLock();
            }
        }

        public int Create<T>() where T : ItemContainer, new()
        {
            int c;

            try
            {
                _rwLock.EnterWriteLock();

                if (_recycledQueue.Count == 0)
                { 
                    c = this._containerEntries.Count;
                    this._evictCandicates[c & 3].Add(c);

                    T container = new();
                    container.InitializeLocal(_world, c);
                    this._containerEntries.Add(new ContainerEntry { Container = container, ContainerType = container.GetType() });
                }
                else
                {
                    c = _recycledQueue.Dequeue();
                    this._evictCandicates[c & 3].Add(c);

                    T container = new();
                    container.InitializeLocal(_world, c);

                    this._containerEntries[c] = new ContainerEntry { Container = container, ContainerType = container.GetType() };
                }
                this._dirty = true;
            }
            finally
            {
                _rwLock.ExitWriteLock();
            }

            return c;
        }

        public T? TryAccess<T>(int id) where T : ItemContainer
        {
            T? result = null;
            try
            {
                _rwLock.EnterReadLock();

                if (id < 0 || id >= this._containerEntries.Count || _containerEntries[id].Recycled) 
                    return null;

                ItemContainer? c = this._containerEntries[id].Container;
                if (c is not T container) 
                    return null;

                result = container;
                this._containerEntries[id].UnusedTime = 0;
            }
            finally
            {
                _rwLock.ExitReadLock();
            }

            return result;
        }

        public T Access<T>(int id) where T : ItemContainer 
        {
            try
            { 
                _rwLock.EnterUpgradeableReadLock();

                if (id < 0 || id >= this._containerEntries.Count)
                    throw new ArgumentOutOfRangeException(nameof(id));

                if (this._containerEntries[id].Recycled)
                    throw new ArgumentException($"Container at id {id} has been recycled.", nameof(id));

                ItemContainer? c = this._containerEntries[id].Container;
                if (c is not null && c is not T)
                    throw new InvalidOperationException($"Container at id {id} is not {typeof(T).Name}.");

                if (c is not null && c is T resultRead)
                {
                    this._containerEntries[id].UnusedTime = 0;
                    return resultRead;
                }
                 
                try
                {
                    _rwLock.EnterWriteLock();

                     c = this._containerEntries[id].Container;
                    if (c != null && c is T resultDoubleCheck)
                    {
                        this._containerEntries[id].UnusedTime = 0;
                        return resultDoubleCheck;
                    }

                    Type target = this._containerEntries[id].ContainerType;
                    T? result = Activator.CreateInstance(target) as T ?? 
                        throw new InvalidOperationException($"At file id {id} data type is {target.Name}, which cannot implicit cast to {typeof(T).Name}");
                    result.InitializeLocal(_world, id);
                    this._containerEntries[id].Container = result;
                    this._containerEntries[id].UnusedTime = 0;
                    this._containerEntries[id].ReloadAfterEvictCount++;
                    _dirty = true;
                     
                    if (!this._evictCandicates[id & 3].Contains(id))
                    {
                        this._evictCandicates[id & 3].Add(id);
                    }

                    return result;
                }
                finally
                {
                    _rwLock.ExitWriteLock();
                }
            }
            finally
            {
                _rwLock.ExitUpgradeableReadLock();
            }
        } 
          
        public List<T> BatchAccess<T>(List<int> ids) where T : ItemContainer 
        {
            List<T> result = new(ids.Count);

            try
            {
                _rwLock.EnterReadLock();

                foreach (int id in ids)
                {
                    if (id >= 0 && id < this._containerEntries.Count && !_containerEntries[id].Recycled)
                    {
                        ItemContainer? c = this._containerEntries[id].Container;
                        if (c is T container)
                        {
                            result.Add(container);
                            this._containerEntries[id].UnusedTime = 0;
                        }
                    }
                }
            }
            finally
            {
                _rwLock.ExitReadLock();
            }

            return result;
        }
         
        public ContainerStats GetStats()
        {
            try
            {
                _rwLock.EnterReadLock();

                return new ContainerStats
                {
                    TotalCount = _containerEntries.Count,
                    ActiveContainers = _containerEntries.Count(e => e.Container != null),
                    InactiveContainers = _containerEntries.Count(e => e.Container is null),
                    LivingPerCycle =
                    [
                        _evictCandicates[0].Count,
                        _evictCandicates[1].Count,
                        _evictCandicates[2].Count,
                        _evictCandicates[3].Count
                    ]
                };
            }
            finally
            {
                _rwLock.ExitReadLock();
            }
        }

        public Task<T> AccessAsync<T>(int inventoryId) where T : ItemContainer 
        {
            return Task.Run(() => this.Access<T>(inventoryId));
        }

        public class ContainerStats
        {
            public int TotalCount { get; init; }
            public int ActiveContainers { get; init; }
            public int InactiveContainers { get; init; }
            public int[] LivingPerCycle { get; init; } = [];
        }
    }
}
