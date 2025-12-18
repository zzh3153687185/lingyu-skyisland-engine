using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox.Slots;
using System;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox;

public interface IEquipmentSlot
{
    [JsonIgnore]
    EquipmentSlotType EquipmentType { get; }

    event SlotEventHandler<ISlotEventArgs> EquipmentChanged;
}

public delegate void SlotEventHandler<T>(IItemSlot obj, T args);