using AuraEngine.Profile;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox.Slots;

public abstract partial class ItemContainer
{
    private bool _dirty = false;

    private IProfileEntry? _profile = null!;

    public const string CONTAINER_DIRECTORY = "Containers";
    public const string CONTAINER_EXTENSION = "dat";

    private string Path => System.IO.Path.Combine(
        FileBuffer.WorldDirectory, this._world!.Settings.DirectoryName,
        CONTAINER_DIRECTORY, $"{this.Id}.{CONTAINER_EXTENSION}");

    public bool Deleted { get; private set; }

    private bool _deletingAccess = false;

    private ItemContainer()
    {
        this.Slots = null!;
        this._deletingAccess = true;
    }
    private class DeleteAccessingItemContainer() : ItemContainer() { }

    [JsonSerializable(typeof(ContainerSerializeData))]
    private partial class ContainerProfileDataJsonContext : JsonSerializerContext
    {
    }
    private class ContainerSerializeData
    {
        [JsonPropertyName("S")]
        public required ItemSlotData[] Slots { get; set; }

        [JsonPropertyName("T")]
        public required string[] TypeNames { get; set; }
    }

    private void LoadSlots()
    {
        if (this._world == null) return;
        this._profile = this._world.Files.Load(this.Path);
        if (this._profile.LoadSuccessful)
        {
            if (!this._profile.TryDeseralize<ContainerSerializeData>(out var data, ContainerProfileDataJsonContext.Default.Options))
                return;
            this.Slots = new IItemSlot[data.Slots.Length];
            for (int i = 0; i < data.Slots.Length; i++)
            {
                this.Slots[i] = new InfinityItemSlot(0, i) { Stored = data.Slots[i].Stored ?? ItemRegistery.None };
            }
        }
    }

    private void LoadAll()
    {
        if (this._world == null) return;
        for (int i = 0; i < this.Slots.Length; i++) this.Slots[i].Stored = new();
        this._profile = this._world.Files.Load(this.Path);
        this._profile.BeforeSave += () =>
        {
            this.FlushToProfile(false);
        };
        if (this._profile.LoadSuccessful)
        {
            if (!this._profile.TryDeseralize<ContainerSerializeData>(
                out var data, 
                ContainerProfileDataJsonContext.Default.Options
            ))
                return;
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
        if (!this._dirty || this.Deleted || this._profile == null) return;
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

    public virtual void Delete(object sender, IDeleteEventArgs args)
    {
        if (this._world == null) return;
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
        this._profile?.Delete();
        this.Deleted = true;

        // prevent deadlock, delete the items in next ticks
        if (toRecursiveDelete.Count > 0)
            this._world.GameTicks.RegisterOnce(w =>
            {
                foreach (var cid in toRecursiveDelete)
                {
                    var tar = this._world.GeneratingBuffers.Container.TryAccess<ItemContainer>(cid);
                    if (tar == null)
                    {
                        tar = new DeleteAccessingItemContainer();
                        tar.InitializeLocal(this._world, cid);
                    }
                    tar.Delete(this, args);
                }
            });
    }


    private bool _disposed = false;

    public void Dispose()
    {
        if (this._disposed) return;
        this._disposed = true;
        if (this._profile != null)
        {
            this.FlushToProfile(true);
            this._profile.Dispose();
        }
    }
}
