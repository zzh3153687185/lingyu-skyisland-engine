using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Scenes.Worlds;

public class GroupStepLightMapGenerateManager : GroupRenderStepManager
{
    AuraSpriteBatch _spb;
    public GroupStepLightMapGenerateManager()
    {
        _spb = new(GameStates.Global.Device);
        this.Destroy += this.GroupStepLightMapGenerateManager_Destroy;
    }

    public override void Initialize(ISceneData data)
    {
        base.Initialize(data); 
    }

    private void GroupStepLightMapGenerateManager_Destroy(IGameObject obj, IDestroyEventArgs args)
    { 
    }
     
    DepthStencilState? _oldStencilState;

    public override bool BeginDraw(IRenderGroupArgs args)
    {
        var surf = this.SceneData.SurfaceManager.World;
        var target = surf.LightMapTarget;
        if (target is null) return false;
        target.UseRenderTarget();
        vec4 baseCol = SceneData.SyncInteractManager.TimeInteracter.LightmapBaseColor();
        DrawingUtil.Clear(new col(surf.LightColorRemap(baseCol.XYZ)));
        var device = GameStates.Global.Device;
        var spb = _spb;
        var rect = args.VisibleAreaF;
        _oldStencilState = device.DepthStencilState;
        device.DepthStencilState = DepthStencilState.None; 

        return true;
    }

    public override void EndDraw()
    {
        var device = GameStates.Global.Device;
        device.DepthStencilState = _oldStencilState;
        base.EndDraw();
    }
}
