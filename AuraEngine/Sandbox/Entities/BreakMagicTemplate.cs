using AuraEngine.Framework;
using AuraEngine.Framework.Render;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox.Entities;

public sealed class BreakMagicTemplate : EntityTemplate
{
    public BreakMagicTemplate()
    {
        this.EntityDataType = typeof(BreakMagicEntityData);
    }

    private class BreakMagicEntityData() : EntityData
    {
        [JsonIgnore]
        public RenderTarget2D? RenderTarget { get; set; }

        [JsonIgnore]
        public BreakMagicAnimationShader Shader { get; set; } = new(0.07f);
    }

    bool _registered = false;

    public override EntityData CreateEntityData(World world)
    {
        if (!_registered)
        {
            world.WorldTables.Register(this);
            _registered = true;
        }
        var ret = new BreakMagicEntityData
        { 
            TemplateId = this.GetId(world.WorldTables)
        };
        ret.Shader.Intensity = 6f;
        ret.Shader.Seed = new vec2(GetRandom(-10.0f, 10.0f), GetRandom(-10.0f, 10.0f));
        return ret;
    }

    public override void Delete(IWorldEntity self)
    {
        var data = self.Data as BreakMagicEntityData
            ?? throw new InvalidImplementationException("Template updated an entity which is not break magic instance.");
        data.RenderTarget?.Dispose();
    }

    public override void UIPreDraw(IWorldEntity self, IFrameEventArgs args)
    {
        var data = self.Data as BreakMagicEntityData
            ?? throw new InvalidImplementationException("Template updated an entity which is not break magic instance.");
        data.RenderTarget ??= new RenderTarget2D(
            GameStates.Global.Device,
            Math.Max(1, Math.Min(1024, (int)(48 * data.Scale.X))), 48, 
            false,
            SurfaceFormat.Color,
            DepthFormat.None,
            0,
            RenderTargetUsage.DiscardContents
        );
        var renderTarget = data.RenderTarget;
        renderTarget.UseRenderTarget(); 
        DrawingUtil.ClearAndFillWith(data.Shader);

        data.UIData.UITexture = renderTarget;
        data.UIData.UICoordSourceXY = new(vec2.Zero, renderTarget.Size);
    }

    public override void UIUpdate(IWorldEntity self, IUIUpdateArgs args)
    {
        var data = self.Data as BreakMagicEntityData
            ?? throw new InvalidImplementationException("Template updated an entity which is not break magic instance.");
        data.Shader.Update(args);
        data.UIData.ZMode = ZMode.None;
        data.UIData.UISize = vec2.One;
        data.UIData.UVAnchor = new(0.0f, 0.5f);
        if (data.Shader.Time >= 1.3f) 
            self.Delete();
    }

    public override void Behave(IWorldEntity self, World world)
    {
    }
}
