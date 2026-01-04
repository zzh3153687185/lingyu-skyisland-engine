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
    } 
}
