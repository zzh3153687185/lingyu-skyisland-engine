using AuraEngine.Utilities;

namespace AuraEngine.Framework.Render;

public class ShatterShader : MGShader
{ 
    public ShatterShader() : base(Shaders.EffShatter)
    {
        this.TickSpeed = 2.4f / 62.5f;
    }

    public override void ApplyParameters()
    {
        base.ApplyParameters();
        this.InnerEffect.Parameters["iCoordTL"]?.SetValue(this.CoordTL);
        this.InnerEffect.Parameters["iCoordBR"]?.SetValue(this.CoordBR);
        this.InnerEffect.Parameters["iPieces"]?.SetValue(this.Pieces);
    }

    public vec2 Pieces { get; set; } = vec2.One * 30.0f;
    public vec2 CoordTL { get; set; }
    public vec2 CoordBR { get; set; }
}
