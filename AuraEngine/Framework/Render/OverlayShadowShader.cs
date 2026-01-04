using Microsoft.Xna.Framework;
using AuraEngine.Utilities;

namespace AuraEngine.Framework.Render;

public class OverlayShadowShader() : MGShader(Shaders.EffOverlayShadowVP4T3)
{  
    public override void ApplyParameters()
    {
        this.InnerEffect.Parameters["WorldViewProjection"].SetValue(this.World * this.View * this.Projection);

        this.InnerEffect.Parameters["iAtlasTexel"]?.SetValue(this.AtlasTexel);
        this.InnerEffect.Parameters["iAtlasOffset"]?.SetValue(this.AtlasOffset);
        this.InnerEffect.Parameters["iTileUVSize"]?.SetValue(TileUVSize);

        this.InnerEffect.Parameters["iIntensity"]?.SetValue(this.Intensity);
        this.InnerEffect.Parameters["iShadowColor"]?.SetValue(this.ShadowColor); 
        this.InnerEffect.Parameters["iLightDirection"]?.SetValue(vec3.Normalize(this.LightDirection));
    }

    // Uniform variables 
    // matrix WorldViewProjection
    // float2 iAtlasTexel;
    // float2 iAtlasOffset;
    // float2 iTileUVSize;
    // float iIntensity;
    // float3 iShadowColor;
    // float3 iLightDirection;

    public Matrix World { get; set; } = Matrix.Identity;
    public Matrix View { get; set; } = Matrix.Identity;
    public Matrix Projection { get; set; } = Matrix.Identity;

    public vec2 AtlasTexel { get; set; }
    public vec2 AtlasOffset { get; set; }
    public vec2 TileUVSize { get; set; }
    public float Intensity { get; set; } = 0.5f;
    public vec3 ShadowColor { get; set; } = new(0.0f, 0.0f, 0.0f);
    public vec3 LightDirection { get; internal set; }
}
