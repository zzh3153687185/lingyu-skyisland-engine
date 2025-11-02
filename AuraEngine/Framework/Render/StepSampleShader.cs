namespace AuraEngine.Framework.Render;

public class StepSampleShader : Shader
{
    public StepSampleShader() : base(Shaders.EffStepSample)
    {
    } 

    public override void ApplyParameters()
    {
        base.ApplyParameters(); 
        InnerEffect.Parameters["iLightPosUV"]?.SetValue(this.LightPosUV);
        InnerEffect.Parameters["iIntensity"]?.SetValue(this.Intensity);
    }

    // Uniform variables 
    // float2 iLightPosUV;
    // float iIntensity;

    public vec2 LightPosUV { get; set; } = vec2.One * 0.5f;

    public float Intensity { get; set; } = 0.0f;
}
