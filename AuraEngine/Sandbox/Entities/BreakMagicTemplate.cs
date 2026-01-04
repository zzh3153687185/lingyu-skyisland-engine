using AuraEngine.Framework;
using AuraEngine.Framework.Render;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox.Entities;

public sealed class BreakMagicTemplate : EntityTemplate
{ 
    private class BreakMagicEntityData() : EntityData
    {
        [JsonIgnore]
        public RenderTarget2D RenderTarget { get; } = new RenderTarget2D(
            GameStates.Global.Device,
            256, 256,
            false,
            SurfaceFormat.Color,
            DepthFormat.None,
            0,
            RenderTargetUsage.DiscardContents);

        [JsonIgnore]
        public BreakMagicAnimationShader Shader { get; set; } = new(0.01f);
    }

    bool _registered = false;

    public override EntityData CreateEntityData(World world)
    {
        if (!_registered)
        {
            world.WorldTables.Register(this);
            _registered = true;
        }
        return new BreakMagicEntityData();
    }

    public override void Delete(IWorldEntity worldEntity)
    { 
    }

    public override void UIPreDraw(IWorldEntity self, IFrameEventArgs args)
    {
        var data = self.Data as BreakMagicEntityData
            ?? throw new InvalidImplementationException("Template updated an entity which is not break magic instance.");
        var renderTarget = data.RenderTarget;
        renderTarget.UseRenderTarget(); 
        DrawingUtil.ClearAndFillWith(data.Shader);

    }

    public override void UIUpdate(IWorldEntity self, IUIUpdateArgs args)
    {
        var data = self.Data as BreakMagicEntityData
            ?? throw new InvalidImplementationException("Template updated an entity which is not break magic instance.");
        data.Shader.Update(args);
    }

    public override void Behave(IWorldEntity self, World world)
    {
    }
}
