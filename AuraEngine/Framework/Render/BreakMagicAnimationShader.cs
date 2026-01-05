using System.Runtime.InteropServices;

namespace AuraEngine.Framework.Render;

public class BreakMagicAnimationShader : MGShader
{ 
    public BreakMagicAnimationShader(float tickSpeed) : base(Shaders.AnimBreakMagic)
    {
        this.TickSpeed = tickSpeed;
    }

    public override void ApplyParameters()
    {
        base.ApplyParameters(); 
        InnerEffect.Parameters["iMagicColor1"]?.SetValue(this.MagicColor1);
        InnerEffect.Parameters["iMagicColor2"]?.SetValue(this.MagicColor2);
        InnerEffect.Parameters["iWidth"]?.SetValue(this.Width);
        InnerEffect.Parameters["iSeed"]?.SetValue(this.Seed);
        InnerEffect.Parameters["iIntensity"]?.SetValue(this.Intensity);
    }

    // uniform variables:
    //float3 iMagicColor1;
    //float3 iMagicColor2;
    //float iWidth;
    //float2 iSeed;
    //float iIntensity;

    public vec3 MagicColor1 { get; set; } = new vec3(0.2f, 0.6f, 1.0f);
    public vec3 MagicColor2 { get; set; } = new vec3(0.2f, 1.0f, 0.6f);
    public float Width { get; set; } = 0.55f;
    public vec2 Seed { get; set; } = new vec2(0.0f, 0.0f);
    public float Intensity { get; set; } = 6.0f;
}
