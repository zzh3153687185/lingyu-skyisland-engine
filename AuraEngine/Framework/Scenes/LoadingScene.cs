
using AuraEngine.Framework.Initialize;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework;
using System.Threading.Tasks;

namespace AuraEngine.Framework.Scenes
{
    [MainScene]
    internal sealed class LoadingScene : Scene<ILoadingSceneData>
    {
        internal sealed class LoadingSceneData(LoadingScene scene) : SceneData<SurfaceManager, ComponentManager<LoadingSceneData>>, ILoadingSceneData
        {
            public override float SceneTime => scene.SceneTime;

            public int LoadPhase => scene.LoadPhase;
            public int LoadTotal => scene.LoadTotal;
        }
        private int LoadPhase => GameStates.InitializeData.InitializedMethodCount;
        private int LoadTotal => GameStates.InitializeData.InitializeMethods?.Count ?? 1;

        private readonly Task _loadingTask;

        public LoadingScene()
        {
            this.Data = new LoadingSceneData(this);
            this._loadingTask = Task.Run(GameStates.InitializeContent);
        }

        private void RenderShader()
        {
            ISurface surf = this.Data.SurfaceManager.Default;
            ShaderProduction<Shader> prod = surf.AppendProduction(
                new ShaderProduction<Shader>(this.Data.ShaderManager.Create(Shaders.AnimInit))
            );
            prod.Shader.TickSpeed = 2 / 125f;
        }

        private bool _shaderInitialized = false;

        public override void Update(GameTime args)
        {
            if (!this._shaderInitialized && IsLightContentLoaded)
            {
                // Start to render the shader when the light content is loaded.
                // Light content include shaders. We cannot do it before that because the shader assets is not ready yet.
                this.RenderShader();
                this._shaderInitialized = true;
            }
            // if task is finished, change to the UI scene.
            if (this._loadingTask.IsCompleted)
            {
                GameStates.ChangeScene(new UIScene());
            }
            base.Update(args);
        }
    }
}
