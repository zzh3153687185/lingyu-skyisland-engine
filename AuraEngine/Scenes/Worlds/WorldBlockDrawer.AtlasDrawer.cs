using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using OpenTK.Graphics.ES11;
using System;
using System.Collections.Generic;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class WorldBlockDrawer
    {
        private class AtlasDrawer : GameEntity<IWorldSceneData>
        {
            private readonly IAtlasManager _atlasManager; 
            private IIdTables _blockTableInteracter = null!;

            public AtlasDrawer(IAtlasManager ins)
            {
                this._atlasManager = ins; 
            }

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                _blockTableInteracter = SceneData.SyncInteractManager.IdTable;
            } 

            public override void Draw(IFrameEventArgs args)
            {
                var surf = (BlockAtlasSurface)this.Surface;
                foreach (IDType blkId in this._atlasManager.FetchDirtyBlockIds())
                {
                    var template = this._blockTableInteracter.GetBlock(blkId); 
                    var sprite = template.Sprite;
                    if (sprite is null) continue;
                    Texture2D tex;
                    rect src;
                    int idx = template.RenderConfig.SpriteSetIndex;
                    if (idx < 0)
                    {
                        tex = sprite.NeutralTile;
                        src = sprite.NeutralSourceRect;
                    }
                    else
                    {
                        tex = sprite[idx];
                        if(tex.Size != surf.BlockTextureSize)
                        {
                            throw new NotImplementedException();
                        }
                        src = new(vec2.Zero, surf.BlockTextureSize);
                    }
                    surf.Write(tex, src, this._atlasManager.TryGetIndex(blkId));
                }
            }

            public override void Update(IFrameEventArgs args)
            {
            }
        }
    }
}
