using AuraEngine.Utilities;

namespace AuraEngine.Framework.Render;

public class ShatterShader : MGShader
{ 
    public ShatterShader() : base(Shaders.EffShatter)
    {
        this.TickSpeed = 1.0f / 62.5f;
    }

    public override void ApplyParameters()
    {
        base.ApplyParameters();
        this.InnerEffect.Parameters["iCoordTL"]?.SetValue(this.CoordTL);
        this.InnerEffect.Parameters["iCoordBR"]?.SetValue(this.CoordBR);
    } 

    public vec2 CoordTL { get; set; }
    public vec2 CoordBR { get; set; }
}
