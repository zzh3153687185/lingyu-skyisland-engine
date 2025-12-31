using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace AuraEngine.Framework.Render;

public class FluidShadowShader : MGShader
{
    public FluidShadowShader() : base(Shaders.EffFluidShadowVP2)
    {
    } 

    public override void ApplyParameters()
    {
        base.ApplyParameters();
        if (FluidInfo is null) throw new InvalidOperationException("You must bind the water info buffer");
    
        // write matrix
        InnerEffect.Parameters["WorldViewProjection"]?.SetValue(this.WorldViewProjection);

        // write uniform variables 
        InnerEffect.Parameters["iTileCount"]?.SetValue(this.TileCount);
        InnerEffect.Parameters["iWaterInfoTexel"]?.SetValue(this.WaterInfoTexel);
        InnerEffect.Parameters["iShadowMapTexel"]?.SetValue(this.ShadowMapTexel); 
        InnerEffect.Parameters["iDistortIntensity"]?.SetValue(this.DistortIntensity);
        InnerEffect.Parameters["iIntensity"]?.SetValue(this.Intensity);

        this.UniformSamplers.Clear();
        this.UniformSamplers.Add(this.FluidInfo);
    }

    // uniform variables: 

    //float2 iTileCount;
    //float2 iWaterInfoTexel;
    //float2 iShadowMapTexel; 
    //float iDistortIntensity;
    //float iIntensity;
    //matrix WorldViewProjection

    public Texture2D FluidInfo { get; set; } = null!;

    public Matrix WorldViewProjection { get; set; } = Matrix.Identity;
     
    public vec2 TileCount { get; set; } = new vec2(4.0f, 4.0f);
    public vec2 ShadowMapTexel { get; set; } 
    protected vec2 WaterInfoTexel => new(1.0f / FluidInfo.Width, 1.0f / FluidInfo.Height);
    public float DistortIntensity { get; set; } = 4.0f;
    public float Intensity { get; set; } = 1.0f;
}
