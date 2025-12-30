using AuraEngine.Utilities;

namespace AuraEngine.Scenes.Worlds;

public class GroupStepOverlayShadowManager : GroupRenderStepManager 
{
    public override bool BeginDraw()
    {
        var target = this.SceneData.SurfaceManager.World.ShadowMapTarget;
        if (target is null) return false;
        target.UseRenderTarget();
        DrawingUtil.Clear(col.Transparent);
        return true;
    }
}
