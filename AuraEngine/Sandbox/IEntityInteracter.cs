using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Entities;
using System;

namespace AuraEngine.Sandbox;

public interface IEntityBuffer
{
    IWorldEntity<TData> Create<TData>(EntityTemplate template, vec2 location = default, float rotationDeg = 0, vec2? scale = null) where TData : IEntityData;
    IWorldEntity<TData> Create<TData>(ushort templateId, vec2 location = default, float rotationDeg = 0, vec2? scale = null) where TData : IEntityData, new();
    ReadOnlySpan<IWorldEntity> GetIn(recti groupWorldArea);
    IWorldEntity<IPlayerEntityData> GetPlayer(PlayerIdentityToken token);
}