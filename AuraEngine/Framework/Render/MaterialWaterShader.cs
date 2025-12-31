using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Runtime.InteropServices;

namespace AuraEngine.Framework.Render;

public class MaterialWaterShader : MGShader
{
    private MaterialWaterShader(Effect eff) : base(eff) { }

    public static MaterialWaterShader NewVP2T()
    {
        return new(Shaders.MatWaterVP2T);
    }

    public static MaterialWaterShader NewVP3T()
    {
        return new(Shaders.MatWaterVP3T);
    }

    public override void ApplyParameters()
    {
        base.ApplyParameters();
        if (WaterInfo is null) throw new InvalidOperationException("You must bind the water info buffer");
        var device = GameStates.Global.Device;

        // write matrix
        InnerEffect.Parameters["WorldViewProjection"]?.SetValue(this.WorldViewProjection);

        // write uniform variables
        InnerEffect.Parameters["iAtlasOffset"]?.SetValue(this.AtlasOffset);
        InnerEffect.Parameters["iAtlasTexel"]?.SetValue(this.AtlasTexel);
        InnerEffect.Parameters["iTileUVSize"]?.SetValue(this.TileUVSize);
        InnerEffect.Parameters["iTileCount"]?.SetValue(this.TileCount);
        InnerEffect.Parameters["iWaterInfoTexel"]?.SetValue(this.WaterInfoTexel);
        InnerEffect.Parameters["iExpectedHeight"]?.SetValue(this.ExpectedHeight);
        InnerEffect.Parameters["iDistortIntensity"]?.SetValue(this.DistortIntensity);
        InnerEffect.Parameters["iIntensity"]?.SetValue(this.Intensity);

        this.UniformSamplers.Clear();
        this.UniformSamplers.Add(this.WaterInfo);
    }

    // uniform variables: 

    //float2 iAtlasOffset;
    //float2 iTileUVSize;
    //float2 iTileCount;
    //float2 iWaterInfoTexel;
    //float iExpectedHeight;
    //float iDistortIntensity; 
    //float iIntensity
    //matrix WorldViewProjection

    public Texture2D WaterInfo { get; set; } = null!;

    public Matrix WorldViewProjection { get; set; } = Matrix.Identity;

    public vec2 AtlasOffset { get; set; }
    public vec2 AtlasTexel { get; set; }
    public vec2 TileUVSize { get; set; }
    public vec2 TileCount { get; set; } = new vec2(4.0f, 4.0f);
    public float ExpectedHeight { get; set; } = 0.2f;
    protected vec2 WaterInfoTexel => new(1.0f / WaterInfo.Width, 1.0f / WaterInfo.Height);
    public float DistortIntensity { get; set; } = 4.0f;
    public float Intensity { get; set; } = 1.0f;
}
