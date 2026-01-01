using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Framework.Render;

public class WorldLightingShader : MGShader
{ 
    public WorldLightingShader() : base(Shaders.EffWorldLighting)
    { 
    }

    public override void ApplyParameters()
    {
        base.ApplyParameters();
        if (this.LightMap is null)
            throw new InvalidImplementationException("Cannot use this shader before setting lightmap.");

        this.UniformSamplers.Clear();
        this.UniformSamplers.Add(this.LightMap);
    } 

   public Texture2D? LightMap { get; set; }
}
