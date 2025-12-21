using AuraEngine.Utilities;

namespace AuraEngine.Framework.Render;

public class ColorTransformShader : MGShader
{
    public ColorTransformShader() : base(Shaders.EffColorTransform)
    {
    } 

    public override void ApplyParameters()
    {
        base.ApplyParameters();  
        InnerEffect.Parameters["iFactor"]?.SetValue(this.Factor);
        InnerEffect.Parameters["iOffset"]?.SetValue(this.Offset);
    }

    // Uniform variables  
    // float3 iFactor;
    // float3 iOffset;

    /// <summary>
    /// Gets or sets the scaling factor applied to the color vector transformation.
    /// </summary>
    public vec3 Factor { get; set; } = vec3.One;

    /// <summary>
    /// Gets or sets the color addition.
    /// </summary>
    public vec3 Offset { get; set; }
}
