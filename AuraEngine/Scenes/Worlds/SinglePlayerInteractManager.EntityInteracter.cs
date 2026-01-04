using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Entities;
using System;
using System.Collections.Generic;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class SinglePlayerInteractManager 
    {
        private class EntityInteracter(World world) : GameObject<IWorldSceneData>, IEntityInteracter
        {
            private readonly World _world = world;

            public IWorldEntity<IPlayerEntityData> GetPlayer(PlayerIdentityToken token)
            {
                return _world.DataBuffers.Entities.GetPlayer(token);
            }

            public override void Update(IFrameEventArgs args)
            {
                _world.DataBuffers.Entities.UIUpdate(args);
            }

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
            }

            public ReadOnlySpan<IWorldEntity> GetIn(recti groupWorldArea)
            {
                return _world.DataBuffers.Entities.GetIn(groupWorldArea);
            }
        }
    }
}
