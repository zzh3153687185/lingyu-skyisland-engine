using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using OpenTK.Graphics.ES11;
using System;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public partial class Animation
    {
        private class BlockBreakAnimation : GameEntity<IWorldSceneData>
        {
            vec2i _worldCoord;
            IDType _blkId;
            ShatterShader _shader = null!;

            public BlockBreakAnimation(IBlockBreakArgs args) 
            {
                _blkId = args.OldBlockId;
                _worldCoord = args.WorldCoord;
                this.Destroy += this.BlockBreakAnimation_Destroy;
            }

            private void BlockBreakAnimation_Destroy(IGameObject obj, IDestroyEventArgs args)
            {
                _shader.InstanceDestroy(args);
            }

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                _shader = this.SceneData.ShaderManager.Create<ShatterShader>();
            }

            public override void Draw(IFrameEventArgs args)
            { 
                if (_texture is null) return;
                var spb = GameStates.Global.SpriteBatch;
                spb.Draw(
                    _texture,_area + _offset, new rect(vec2.Zero, _texture.Size),
                    col.White, 0.0f, vec2.Zero, vec2.One, SpriteEffects.None, 0.0f,
                    _shader
                );
            }

            rect _area;
            vec2 _offset = vec2.Zero;
            Texture2D? _texture;

            public override void Update(IFrameEventArgs args)
            {  
                _shader.CoordTL = vec2.Zero;
                _shader.CoordBR = vec2.One;
                _area = new(this._worldCoord, vec2.One);
                BlockTemplate template = SceneData.SyncInteractManager.IdTable.GetBlock(_blkId); 
                var config = template.RenderConfig;
                _offset = config.GetOffset(_worldCoord);
                _texture = template.Sprite?[Math.Max(0, config.SpriteSetIndex)];
                if(_texture is not null)
                { 
                    if (_texture.Size.X > 32.5f || _texture.Size.Y > 32.5f)
                    {
                        float w = _texture.Size.X / 32f, h = _texture.Size.Y / 32f;
                        _area = new(
                            _area.X + 0.5f - w * 0.5f, _area.Y + 1f - h, w, h
                        );
                    }
                }
            }
        }
    }
}
