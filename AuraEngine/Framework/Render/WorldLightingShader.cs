using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Framework.Render;

public class WorldLightingShader : MGShader
{ 
    public WorldLightingShader() : base(Shaders.EffWorldLighting)
    { 
    }

    public override void ApplyParameters()
    {
        // Resize can replace the target during BeginDraw, after the last Update.
        // Resolve it here so this frame never samples the disposed previous target.
        if(this.SceneData is AuraEngine.Scenes.Worlds.IWorldSceneData world)
            this.LightMap=world.SurfaceManager.World.LightMapTarget;
        base.ApplyParameters();
        if (this.LightMap is null)
            throw new InvalidImplementationException("Cannot use this shader before setting lightmap.");

        this.UniformSamplers.Clear();
        this.UniformSamplers.Add(this.LightMap);
    } 

   public Texture2D? LightMap { get; set; }
}
