using System.Runtime.InteropServices;
using AuraEngine.Utilities;

namespace AuraEngine.Framework.Render;

public class StepSampleShader : MGShader
{
    public StepSampleShader() : base(Shaders.EffStepSample)
    {
    } 

    public override void ApplyParameters()
    {
        base.ApplyParameters(); 
        InnerEffect.Parameters["iLightPosUV"]?.SetValue(this.LightPosUV);
        InnerEffect.Parameters["iIntensity"]?.SetValue(this.Intensity);
        InnerEffect.Parameters["iFromIn"]?.SetValue(this.FromIn);
    }

    // Uniform variables 
    // float2 iLightPosUV;
    // float iIntensity;
    // float iFromIn

    public vec2 LightPosUV { get; set; } = vec2.One * 0.5f;

    public float FromIn { get; set; } = 0.0f;

    public float Intensity { get; set; } = 0.0f;
}
