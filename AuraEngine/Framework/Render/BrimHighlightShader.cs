using AuraEngine.Utilities;

namespace AuraEngine.Framework.Render;

public class BrimHighlightShader : MGShader
{
    public BrimHighlightShader() : base(Shaders.EffStepSample)
    {
    } 

    public override void ApplyParameters()
    {
        base.ApplyParameters(); 
        InnerEffect.Parameters["iHighlightColor"]?.SetValue(this.HighlightColor); 
    }

    // Uniform variables 
    // float4 iHighlightColor

    public vec4 HighlightColor { get; set; }
}
