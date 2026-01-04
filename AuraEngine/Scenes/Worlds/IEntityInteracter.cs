using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Entities;
using System;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IEntityInteracter
    {
        ReadOnlySpan<IWorldEntity> GetIn(recti groupWorldArea);
        IWorldEntity<IPlayerEntityData> GetPlayer(PlayerIdentityToken token);
    }
}