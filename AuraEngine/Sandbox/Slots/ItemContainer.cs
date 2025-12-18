using AuraEngine.Profile;
using AuraEngine.Utilities;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox.Slots;

public abstract class ItemContainer
{
    public int Id { get; private set; }
    public IItemSlot[] Slots { get; private set; }
    private World _world = null!;

    /// <summary>
    /// Create a new item container. You must manually instantiate all alots of the array.
    /// </summary>
    /// <param name="name"></param>
    /// <param name="slotCount"></param>
    public ItemContainer(int slotCount)
    {
        this.Slots = new IItemSlot[slotCount];
    }

    bool _deletingAccess = false;

    private ItemContainer()
    {
        this.Slots = null!;
        _deletingAccess = true;
    }
    private class DeleteAccessingItemContainer() : ItemContainer() { }

    public void Initialize(World world, int id)
    {
        if (this._initialized) return;
        if(_deletingAccess)
        {
            this.LoadSlots();
            _initialized = true;
            return;
        }
        _world = world;
        _initialized = true;
        this.Id = id;
        this.ConfigureIndexer();
        this.LoadAll();
    }
    private bool _initialized = false;

    private class ItemSlotData
    {
        [JsonPropertyName("S")]
        public ItemRegistery? Stored { get; set; }

        [JsonPropertyName("D")]
        public string? SlotData { get; set; } = null!;

        [JsonPropertyName("I")]
        public int DataTypeIndex { get; set; } = -1;
    }
    private class ContainerSerializeData
    {
        [JsonPropertyName("S")]
        public required ItemSlotData[] Slots { get; set; }

        [JsonPropertyName("T")]
        public required string[] TypeNames { get; set; }
    }

    private bool _dirty = false;

    private IProfileEntry _profile = null!;

    public const string CONTAINER_DIRECTORY = "Containers";
    public const string CONTAINER_EXTENSION = "dat";

    private string Path => System.IO.Path.Combine(
        FileBuffer.WorldDirectory, this._world.Settings.DirectoryName,
        CONTAINER_DIRECTORY, $"{this.Id}.{CONTAINER_EXTENSION}");

    public bool Deleted { get; private set; }

    private void LoadSlots()
    {
        this._profile = this._world.Files.Load(this.Path);
        if (this._profile.LoadSuccessful)
        {
            string json = Encoding.UTF8.GetString(this._profile.Data);
            ContainerSerializeData? data = JsonSerializer.Deserialize<ContainerSerializeData>(json);
            if (data == null) return;
            this.Slots = new IItemSlot[data.Slots.Length];
            for(int i = 0; i < data.Slots.Length; i++)
            {
                this.Slots[i] = new InfinityItemSlot(0, i) { Stored = data.Slots[i].Stored ?? ItemRegistery.None };
            }
        }
    }

    [MemberNotNull(nameof(_profile))]
    private void LoadAll()
    {
        for (int i = 0; i < this.Slots.Length; i++) this.Slots[i].Stored = new();
        this._profile = this._world.Files.Load(this.Path);
        this._profile.BeforeSave += () =>
        {
            this.FlushToProfile(false);
        };
        if (this._profile.LoadSuccessful)
        {
            string json = Encoding.UTF8.GetString(this._profile.Data);
            ContainerSerializeData? data = JsonSerializer.Deserialize<ContainerSerializeData>(json);
            if (data != null)
            {
                Type?[] types = new Type?[data.TypeNames.Length];
                for (int i = 0; i < data.TypeNames.Length; i++)
                {
                    types[i] = Type.GetType(data.TypeNames[i]);
                }
                for (int i = 0; i < Math.Min(data.Slots.Length, this.Slots.Length); i++)
                {
                    ItemSlotData sdat = data.Slots[i];
                    if (sdat == null) continue;
                    this.Slots[i].Stored = sdat.Stored ?? ItemRegistery.None;
                    Type? type = types[sdat.DataTypeIndex];
                    if (type == null) continue;
                    object? slotData = sdat.SlotData != null ? JsonSerializer.Deserialize(sdat.SlotData, type) : null;
                    this.Slots[i].SlotData = slotData ?? Activator.CreateInstance(type)!;
                }
            }
        }
    }

    public void FlushToProfile(bool writeFile)
    {
        if (!this._dirty || Deleted) return;
        this._dirty = false;
        ItemSlotData[] data = new ItemSlotData[this.Slots.Length];
        Dictionary<Type, int> types = [];
        for (int i = 0; i < this.Slots.Length; i++)
        {
            data[i] = new();
            if (this.Slots[i].Stored != ItemRegistery.None)
                data[i].Stored = this.Slots[i].Stored;
            data[i].SlotData = JsonSerializer.Serialize(this.Slots[i].SlotData);
            Type t = this.Slots[i].SlotData.GetType();
            if (types.TryGetValue(t, out int idx))
                data[i].DataTypeIndex = idx;
            else
            {
                data[i].DataTypeIndex = types.Count;
                types.Add(t, types.Count);
            }
        }
        ContainerSerializeData dat = new()
        {
            Slots = data,
            TypeNames = new string[types.Count]
        };
        foreach (var kvp in types) dat.TypeNames[kvp.Value] = kvp.Key.AssemblyQualifiedName!;
        string json = JsonSerializer.Serialize(dat);
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        this._profile.Save(bytes, writeFile);
    }

    public void Delete(object sender, IDeleteEventArgs args)
    {
        var idt = this._world.WorldTable;
        List<int> toRecursiveDelete = [];
        foreach (IItemSlot slot in this.Slots)
        {
            ItemTemplate item = idt.GetItem(slot.Stored.ItemId);
            if (item.ItemConfig.HasDeleteAction)
                item.Delete(this, args);

            int? containerId = slot.Stored.Tag.ContainerId;

            if (containerId.HasValue)
            {
                int cid = containerId.Value;
                toRecursiveDelete.Add(cid);
                continue;
            } 
        }
        this._profile.Delete();
        this.Deleted = true;

        // prevent deadlock, delete the items in next ticks
        if (toRecursiveDelete.Count > 0)
            this._world.GameTicks.RegisterOnce(w =>
            {
                foreach (var cid in toRecursiveDelete)
                {
                    var tar = _world.GeneratingBuffers.Container.TryAccess<ItemContainer>(cid);
                    if (tar == null)
                    {
                        tar = new DeleteAccessingItemContainer();
                        tar.Initialize(_world, cid);
                    }
                    tar.Delete(this, args);
                }
            });
    }

    private ContainerIndexer _containerIndexer = null!;
    private class ContainerIndexer
    {
        private readonly IItemSlot[] _slots;
        public ContainerIndexer(IItemSlot[] slots)
        {
            this._slots = slots;
        }

        /// <summary>
        /// Finds the index of the most suitable first slot that can accept the specified item, or returns the index of the first
        /// empty slot if no suitable slot is found.
        /// </summary>
        /// <param name="port">The port of slot</param>
        /// <param name="itemId">The id of the item to locate a suitable slot for.</param>
        /// <param name="ipt">The property tag associated with the item.</param>
        /// <returns>The zero-based index of the first slot that can merge the specified item; if no such slot exists, the index
        /// of the first empty slot; otherwise, -1 if all slots are occupied and none can accept the item.</returns>
        public int FindIndex(int port, IDType itemId, ItemPropertyTag ipt)
        {
            // TO DO: this method is slow. You should use data structure to optimize this method.
            int firstEmpty = -1;
            for (int i = 0; i < this._slots.Length; i++)
            {
                if (this._slots[i].Port != port) continue;
                if (this._slots[i].CanMerge(new(itemId, 0, ipt)))
                    return i;
                else if (this._slots[i].Stored == ItemRegistery.None)
                    firstEmpty = i;
            }
            return firstEmpty;
        }

        /// <summary>
        /// Attempts to insert the specified items into all slots associated with the given port, merging where
        /// possible.
        /// </summary>
        /// <remarks>The method first attempts to merge items with compatible slots before performing
        /// additional insert attempts. Items that cannot be inserted remain in the returned ItemRegistery.</remarks>
        /// <param name="port">The port number identifying the set of slots into which the items will be inserted.</param>
        /// <param name="items">The collection of items to insert. Items may be partially or fully inserted depending on slot availability
        /// and merge compatibility.</param>
        /// <returns>An ItemRegistery containing any items that could not be inserted into the slots.</returns>
        public ItemRegistery Insert(int port, ItemRegistery items)
        {
            // TO DO: this method is slow. You should use data structure to optimize this method.
            for (int i = 0; i < this._slots.Length; i++)
            {
                if (this._slots[i].Port != port) continue;
                if (!this._slots[i].CanMerge(items)) continue;
                items = this._slots[i].TryInsert(items);
                if (items.Count == 0) return items;
            }
            for (int i = 0; i < this._slots.Length; i++)
            {
                if (this._slots[i].Port != port) continue;
                items = this._slots[i].TryInsert(items);
                if (items.Count == 0) return items;
            }
            return items;
        }

        /// <summary>
        /// Retrieves items from slots matching the specified port and optional filters, up to the specified capacity.
        /// </summary>
        /// <remarks>If multiple slots match the specified criteria, items are fetched from each in order
        /// until the requested capacity is reached or no more matching items are available. The method aggregates items
        /// with the same item ID and property tag.</remarks>
        /// <param name="port">The port number to match when selecting slots from which to fetch items.</param>
        /// <param name="itemId">An optional item identifier to filter which items are fetched. If specified, only items with this ID are
        /// considered.</param>
        /// <param name="ipt">An optional item property tag to further filter which items are fetched. If specified, only items with this
        /// tag are considered.</param>
        /// <param name="capacity">The maximum number of items to fetch. Must be greater than or equal to zero. Defaults to <see
        /// cref="long.MaxValue"/>.</param>
        /// <returns>An <see cref="ItemRegistery"/> containing the items fetched from the matching slots. If no items match the
        /// criteria, returns <see cref="ItemRegistery.None"/>.</returns>
        public ItemRegistery Fetch(int port, IDType? itemId = null, ItemPropertyTag? ipt = null, long capacity = long.MaxValue)
        {
            // TO DO: this method is slow. You should use data structure to optimize this method.
            ItemRegistery g = ItemRegistery.None;
            for (int i = 0; i < this._slots.Length; i++)
            {
                if (this._slots[i].Port != port) continue;
                if (this._slots[i].Stored == ItemRegistery.None) continue;
                if (itemId.HasValue && this._slots[i].Stored.ItemId != itemId.Value) continue;
                if (ipt != null && this._slots[i].Stored.Tag != ipt) continue;
                if (g == ItemRegistery.None)
                {
                    g = this._slots[i].Fetch(capacity);
                    capacity -= g.Count;
                    itemId = g.ItemId; ipt = g.Tag;
                }
                else
                {
                    ItemRegistery h = this._slots[i].Fetch(capacity);
                    capacity -= h.Count;
                    g += h;
                }
                if (capacity == 0) break;
            }
            return g;
        }
    }
    public ItemRegistery Fetch(int port, IDType? itemId = null, ItemPropertyTag? ipt = null, long capacity = long.MaxValue)
    {
        this._dirty = true;
        return this._containerIndexer.Fetch(port, itemId, ipt, capacity);
    }
    public ItemRegistery Insert(int port, ItemRegistery items)
    {
        this._dirty = true;
        return this._containerIndexer.Insert(port, items);
    }
    public int FindIndex(int port, IDType itemId, ItemPropertyTag ipt)
        => this._containerIndexer.FindIndex(port, itemId, ipt);

    private void ConfigureIndexer()
    {
        this._containerIndexer = new(this.Slots);
    }

    private bool _disposed = false;

    public void Dispose()
    {
        if (this._disposed) return;
        this._disposed = true;
        this.FlushToProfile(true);
        this._profile.Dispose();
    }
}
