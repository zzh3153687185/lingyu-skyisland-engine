using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using OpenTK.Graphics.ES11;
using System.Collections.Generic;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class WorldBlockDrawer
    {
        private class AtlasDrawer : GameEntity<IWorldSceneData>
        {
            private readonly IAtlasManager _atlasManager; 
            private IBlockTableInteracter _blockTableInteracter = null!;

            public AtlasDrawer(IAtlasManager ins)
            {
                this._atlasManager = ins; 
            }

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                _blockTableInteracter = SceneData.SyncInteractManager.BlockTable;
            }

            List<IDType> _unsolved = [];

            public override void Draw(IFrameEventArgs args)
            {
                var surf = (BlockAtlasSurface)this.Surface;
                foreach (IDType blkId in this._atlasManager.FetchDirtyBlockIds())
                {
                    var template = this._blockTableInteracter.TryGetBlock(blkId);
                    if (template == null)
                    {
                        _unsolved.Add(blkId);
                        continue;
                    }
                    if (template.Texture == null) continue;
                    surf.Write(template.Texture, template.SourceRect, this._atlasManager.TryGetIndex(blkId));
                }
            }

            public override void Update(IFrameEventArgs args)
            {
            }
        }
    }
}
