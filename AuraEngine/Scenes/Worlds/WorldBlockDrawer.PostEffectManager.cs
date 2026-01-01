using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Utilities;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class WorldBlockDrawer
    {
        private class PostEffectManager : GameObject<IWorldSceneData>
        {
            WorldLightingShader? _lighting;

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                var surf = this.SceneData.SurfaceManager.World;
                this.RunWhen(x => surf.LightMapTarget is not null, () => {
                    var prodLighting = surf.AppendProduction(ShaderProduction.CreateManaged<WorldLightingShader>(data));
                    _lighting = prodLighting.Shader;
                    _lighting.LightMap = surf.LightMapTarget;
                });
            }

            public override void Update(IFrameEventArgs args)
            {
                var surf = this.SceneData.SurfaceManager.World;
                if(_lighting is not null)
                    _lighting.LightMap = surf.LightMapTarget;
            }
        }
    }
}
