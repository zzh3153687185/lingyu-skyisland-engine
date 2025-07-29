using AuraEngine.Framework.Initialize;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AuraEngine.Framework.Scenes
{
    [MainScene]
    internal sealed class LoadingScene : Scene<ILoadingSceneData>
    {
        internal sealed class LoadingSceneData(LoadingScene scene) : SceneData<SurfaceManager, ComponentManager<LoadingSceneData>>, ILoadingSceneData
        {
            public override float SceneTime => scene.SceneTime;
        }

        public LoadingScene()
        {
            this.Data = new LoadingSceneData(this);
        }
    }
}
