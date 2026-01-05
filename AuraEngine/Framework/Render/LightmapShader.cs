using Microsoft.Xna.Framework;

namespace AuraEngine.Framework.Render;

public class LightmapShader : MGShader
{
    public LightmapShader() : base(Shaders.EffLightmapVP2T)
    {
    }

    public override void ApplyParameters()
    {
        this.InnerEffect.Parameters["WorldViewProjection"].SetValue(this.World * this.View * this.Projection);
        this.InnerEffect.Parameters["iOutIntensity"].SetValue(this.IntensityOut);
        this.InnerEffect.Parameters["iInIntensity"].SetValue(this.IntensityIn);
        this.InnerEffect.Parameters["iColor"].SetValue(this.LightColor);
    }

    // Uniform variables 
    // matrix WorldViewProjection

    //float iOutIntensity;
    //float iInIntensity;
    //float3 iColor;

    public Matrix World { get; set; } = Matrix.Identity;
    public Matrix View { get; set; } = Matrix.Identity;
    public Matrix Projection { get; set; } = Matrix.Identity;

    public float IntensityIn { get; set; }
    public float IntensityOut { get; set; }
    public vec3 LightColor { get; set; }
}
