using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Blocks;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Reflection.Metadata.Ecma335;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class PlayerController
    {
        private class OverlayHighlight : GameEntity<IWorldSceneData>
        {
            BrimHighlightShader _shader = null!;
            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                _shader = this.SceneData.ShaderManager.Create<BrimHighlightShader>();
            }

            public override void Draw(IFrameEventArgs args)
            {
                var mouseHandler = this.SceneData.PlayerController.MouseHandler;
                rect area = new(vec2.Floor(mouseHandler.WorldPosition), vec2.One);
                vec2i chkCoord = vec2.Floor(mouseHandler.WorldPosition / BlockChunk.CHUNK_SIZE);
                vec2i localCoord = vec2.Floor(mouseHandler.WorldPosition) - chkCoord * BlockChunk.CHUNK_SIZE;
                IReadonlyBlockChunk? chk = this.SceneData.SyncInteractManager.ChunkBuffer.GetChunkAt(chkCoord);
                if (chk is null) return;
                CellData blk = chk[localCoord];
                var spb = GameStates.Global.SpriteBatch;
                if (blk.Overlay == VoidOverlay.ID)
                {
                    // highlight the terrain by adding a semi-transparent white block
                    spb.Draw(Textures.PixUnit, area, col.White * 0.15f);
                    
                    for(int i = 0; i < 4; i++)
                    {
                        DrawingUtil.DrawLine(area[i], area[i + 1], 0.04f, new col(0.1f, 0.1f, 0.1f), 0.01f, Textures.PixUnit, 0.0f);
                    }
                }
                else
                {
                    var atlasMng = this.SceneData.BlockDrawer.BlockAtlasManager; 
                    var template = this.SceneData.SyncInteractManager.IdTable.GetBlock(blk.Overlay);
                    vec2 offset = template.RenderConfig.GetOffset(vec2.Floor(mouseHandler.WorldPosition));
                    _shader.HighlightColor = mouseHandler.LeftClickValidity switch { 
                        InteractValidityState.Valid => new col(0.2f, 1.0f, 0.5f),
                        InteractValidityState.Invalid => col.Red,
                        InteractValidityState.NoEffect => col.Silver,
                        _ => col.Transparent
                    };
                    var spr = template.Sprite;
                    if (spr is null) return;
                    var config = template.RenderConfig;
                    var texture = spr[Math.Max(0, config.SpriteSetIndex)];
                    var src = new rect(vec2.Zero, texture.Size);
                    _shader.SolidAddition = new vec3(0.0f, 0.0f, 0.2f);
                    _shader.TexelSize = vec2.One / texture.Size;
                    _shader.SourceArea = new(src.TopLeft / texture.Size, src.Size / texture.Size);
                    if (src.Size.X > 32.5f || src.Size.Y > 32.5f) {
                        float w = src.Size.X / 32f, h = src.Size.Y / 32f;
                        area = new(
                            area.X + 0.5f - w * 0.5f, area.Y + 1f - h, w, h
                        );
                    }

                    // use shader to highlight the overlay
                    spb.Draw(
                        texture, offset + area, src, 
                        col.White, 0.0f, vec2.Zero, vec2.One, 
                        SpriteEffects.None, 0.0f, _shader
                    );
                }
            }

            public override void Update(IFrameEventArgs args)
            {

            }
        }
    }
}
