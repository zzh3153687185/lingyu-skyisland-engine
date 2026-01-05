using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Entities;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class SinglePlayerInteractManager 
    {
        private class EntityInteracter(World world) : GameObject<IWorldSceneData>, IEntityBuffer
        {
            private readonly World _world = world;

            public IWorldEntity<IPlayerEntityData> GetPlayer(PlayerIdentityToken token)
            {
                return _world.DataBuffers.Entities.GetPlayer(token);
            }

            private class UIUpdateArgs : IUIUpdateArgs
            {
                public required IFrameEventArgs Args { get; set; } 
                public required IOfflineRenderQueue OfflineRenderQueue { get; set; } 
                public required IWorldBufferProvider WorldBufferProvider { get; set; }

                float IFrameEventArgs.TimeElapsed => Args.TimeElapsed;
                float IGameEventArgs.SceneTime => Args.SceneTime;
            }

            UIUpdateArgs? _args;

            public override void Update(IFrameEventArgs args)
            {
                _args ??= new UIUpdateArgs
                {
                    Args = args,
                    OfflineRenderQueue = this.SceneData.OfflineRenderQueue,
                    WorldBufferProvider = _world
                };

                _world.DataBuffers.Entities.UIUpdate(_args);
            }

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                GameStates.BeforeDraw += this.GameStates_BeforeDraw;
                this.Destroy += (_, _) => { GameStates.BeforeDraw -= this.GameStates_BeforeDraw; };
            }

            FrameEventArgs _args2 = new();

            private void GameStates_BeforeDraw(GameTime obj)
            {
                _args2.SceneTime = (float)obj.TotalGameTime.TotalSeconds * 62.5f;
                _args2.TimeElapsed = (float)obj.ElapsedGameTime.TotalSeconds * 62.5f;
                _world.DataBuffers.Entities.UIPreDraw(_args2);
            }

            public ReadOnlySpan<IWorldEntity> GetIn(recti groupWorldArea)
            {
                return _world.DataBuffers.Entities.GetIn(groupWorldArea);
            }

            public IWorldEntity<TData> Create<TData>(EntityTemplate template, vec2 location = default, float rotation = 0, vec2? scale = null) where TData : IEntityData
            {
                return _world.DataBuffers.Entities.Create<TData>(template, location, rotation, scale);
            }

            public IWorldEntity<TData> Create<TData>(ushort templateId, vec2 location = default, float rotation = 0, vec2? scale = null) where TData : IEntityData, new()
            {
                return _world.DataBuffers.Entities.Create<TData>(templateId, location, rotation, scale);
            }
        }
    }
}
