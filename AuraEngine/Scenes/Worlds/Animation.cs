using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public partial class Animation : GameObject<IWorldSceneData>, IAnimation
    {
        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);
            this.SceneData.SyncInteractManager.InitiativeInteracter.AfterOverlayBreak += this.InitiativeInteracter_AfterBlockBreak;
        }

        private void InitiativeInteracter_AfterBlockBreak(IBlockBreakArgs args)
        {
            this.AddInstance(new BlockBreakAnimation(args)
            {
                Surface = this.SceneData.SurfaceManager.World
            });
        }

        public override void Update(IFrameEventArgs args)
        {
        }
    }
}
