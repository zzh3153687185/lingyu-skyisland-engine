using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using System.Runtime.CompilerServices;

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

    vec3 CloudColor(float scale)
    {
        return new(
            Lerp(0.1f, 0.9f, SmoothStep(0.05f, 0.48f, scale)),
            Lerp(0.1f, 0.6f, SmoothStep(0.1f, 0.53f, scale)),
            Lerp(0.1f, 0.3f, SmoothStep(0.15f, 0.58f, scale))
        );
    }

    public override bool BeginDraw(IRenderGroupArgs args)
    {
        var target = this.SceneData.SurfaceManager.World.ShadowMapTarget;
        if (target is null) return false;
        var device = GameStates.Global.Device;
        var spb = _spb;
        var scale = this.SceneData.SyncInteractManager.TimeInteracter.DayIntensityScale();
        var rect = args.VisibleAreaF;
        _oldStencilState = device.DepthStencilState;
        var zState = DepthStencilState.None;
        device.DepthStencilState = zState;

        this._cloud.DrawArea = rect;
        this._cloud.CloudColor = this.CloudColor(scale);
        this._cloud.CloudScale = 0.002f;
        this._cloud.Intensity = 0.2f * Lerp(1.0f, 0.0f, scale * scale);
        // before drawing object shadows, use shader to generate cloud shadow. 
        vec2i bufferSize = new(target.Size * 0.5f);
        var buffer = RenderProduction.GetBuffer(bufferSize.X, bufferSize.Y);
        buffer.UseRenderTarget();
        DrawingUtil.Clear(col.Transparent);
        spb.Begin(
            samplerState: SamplerState.PointClamp, 
            depthStencilState: zState, 
            effect: this._cloud);
        spb.Draw(Textures.PixUnit, new rect(vec2.Zero, buffer.Size));
        spb.End();

        target.UseRenderTarget();
        DrawingUtil.Clear(col.Transparent);
        spb.Begin(
            samplerState: SamplerState.PointClamp,
            depthStencilState: zState);
        spb.Draw(buffer, new rect(vec2.Zero, target.Size));
        spb.End();

        RenderProduction.ReleaseBuffer(buffer);

        device.BlendState = _groupBlendState;

        return true;
    }

    private static BlendState _groupBlendState = new()
    {
        AlphaSourceBlend = Blend.One,
        ColorSourceBlend = Blend.SourceAlpha,
        AlphaDestinationBlend = Blend.One,
        ColorDestinationBlend = Blend.InverseSourceAlpha,
        AlphaBlendFunction = BlendFunction.Max,
        ColorBlendFunction = BlendFunction.Add
    };

    public override void EndDraw()
    {
        var device = GameStates.Global.Device;
        device.DepthStencilState = _oldStencilState;
        base.EndDraw();
    }
}
