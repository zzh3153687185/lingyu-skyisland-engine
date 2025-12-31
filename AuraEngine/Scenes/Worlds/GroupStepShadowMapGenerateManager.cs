using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Scenes.Worlds;

public class GroupStepShadowMapGenerateManager : GroupRenderStepManager
{
    AuraSpriteBatch _spb;
    public GroupStepShadowMapGenerateManager()
    {
        _spb = new(GameStates.Global.Device);
        this.Destroy += this.GroupStepShadowMapGenerateManager_Destroy;
    }

    public override void Initialize(ISceneData data)
    {
        base.Initialize(data);
        this._cloud = this.SceneData.ShaderManager.Create<CloudAnimationShader>();
        _cloud.TickSpeed = 0.00025f / 62.5f;
    }

    private void GroupStepShadowMapGenerateManager_Destroy(IGameObject obj, IDestroyEventArgs args)
    {
        this._cloud.InstanceDestroy(args);
    }

    private CloudAnimationShader _cloud = null!;
    DepthStencilState? _oldStencilState;

    public override bool BeginDraw(IRenderGroupArgs args)
    {
        var target = this.SceneData.SurfaceManager.World.ShadowMapTarget;
        if (target is null) return false;
        target.UseRenderTarget();
        DrawingUtil.Clear(col.Transparent);
        var device = GameStates.Global.Device;
        var spb = _spb;
        var rect = args.VisibleAreaF;
        _oldStencilState = device.DepthStencilState;
        device.DepthStencilState = DepthStencilState.None;
        this._cloud.DrawArea = rect;
        this._cloud.CloudColor = new vec3(0.1f, 0.1f, 0.1f);
        this._cloud.CloudScale = 0.002f;
        this._cloud.Intensity = 0.2f;
        // before drawing object shadows, use shader to generate cloud shadow.

        spb.Begin(effect: this._cloud);
        spb.Draw(Textures.PixUnit, new rect(vec2.Zero, target.Size));
        spb.End();

        return true;
    }

    public override void EndDraw()
    {
        var device = GameStates.Global.Device;
        device.DepthStencilState = _oldStencilState;
        base.EndDraw();
    }
}
