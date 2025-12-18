using AuraEngine.Profile;
using AuraEngine.Utilities;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox.Slots;

public abstract partial class ItemContainer
{
    public int Id { get; private set; }
    public IItemSlot[] Slots { get; private set; }
    private World? _world;
    private bool _initialized = false;

    /// <summary>
    /// Create a new item container. You must manually instantiate all alots of the array before local initialize.
    /// </summary>
    /// <param name="name"></param>
    /// <param name="slotCount"></param>
    public ItemContainer(int slotCount)
    {
        this.Slots = new IItemSlot[slotCount];
    }

    public virtual void BeforeInitialize(IdTables idt)
    {

    }

    public void InitializeLocal(World world, int id)
    {
        if (this._initialized) return;
        if(_deletingAccess)
        {
            this.LoadSlots();
            _initialized = true;
            return;
        }
        this.BeforeInitialize(world.WorldTable);
        _world = world;
        _initialized = true;
        this.Id = id;
        this.ConfigureIndexer();
        this.LoadAll();
    }

    private class ItemSlotData
    {
        [JsonPropertyName("S")]
        public ItemRegistery? Stored { get; set; }

        [JsonPropertyName("D")]
        public string? SlotData { get; set; } = null!;

        [JsonPropertyName("I")]
        public int DataTypeIndex { get; set; } = -1;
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

    private void ConfigureIndexer()
    {
        this._containerIndexer = new(this.Slots);
    }
}
