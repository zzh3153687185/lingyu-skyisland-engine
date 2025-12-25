using AuraEngine.Utilities;
using System.Runtime.InteropServices;

namespace AuraEngine.Framework.Render;

public class BrimHighlightShader : MGShader
{
    public BrimHighlightShader() : base(Shaders.EffBrimHighlight)
    {
    } 

    public override void ApplyParameters()
    {
        base.ApplyParameters(); 
        InnerEffect.Parameters["iHighlightColor"]?.SetValue(this.HighlightColor); 
        InnerEffect.Parameters["iSolidAddition"]?.SetValue(this.SolidAddition); 
        InnerEffect.Parameters["iTexelSize"]?.SetValue(this.TexelSize);
        InnerEffect.Parameters["iCoordTL"]?.SetValue(this.SourceArea.TopLeft);
        InnerEffect.Parameters["iCoordBR"]?.SetValue(this.SourceArea.BottomRight);
    }

    // Uniform variables 

    //float2 iTexelSize;
    //float3 iSolidAddition;
    //float4 iHighlightColor;
    //float2 iCoordTL;
    //float2 iCoordBR;

    public vec4 HighlightColor { get; set; }
    public vec3 SolidAddition { get; set; }
    public vec2 TexelSize { get; set; }
    public rect SourceArea { get; set; }
}
