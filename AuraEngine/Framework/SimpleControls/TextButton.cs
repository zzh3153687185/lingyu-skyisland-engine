using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Framework.SimpleControls;

public class TextButton : TextButton<EmptyControlData, ISceneData>
{
    public TextButton() { }
    public TextButton(string text) : base(text) { }
}

public class TextButton<SData> : TextButton<EmptyControlData, SData>
    where SData : class, ISceneData
{
    public TextButton() { }
    public TextButton(string text) : base(text) { }
}

public class TextButton<CData, SData> : AuraControl<CData, SData>
    where CData : class, IControlData, new() where SData : class, ISceneData
{
    public TextButton() { }
    public TextButton(string text) : base(text) { }

    private PointLightShader _shd = null!;
    public override void Initialize(ISceneData data)
    {
        base.Initialize(data);
        base.Shader = null;
        this._shd = this.SceneData.ShaderManager.Create<PointLightShader>();
        this.Depth = 0.1f;
    }
    private float _mouseOn = 0.0f;
    public override void Update(IFrameEventArgs args)
    {
        base.Update(args);

        vec2 textSize = this.MeasureString();
        var area = new rect(this.Centre - textSize / 2f, textSize);
        if (InteractEnabled && area.Contains(this.Surface.GetMouseXY()))
        {
            this._mouseOn = Lerp(this._mouseOn, 1.0f, args.TimeElapsed * 0.2f);
            if (MouseSystem.IsLeftClick())
            {
                this.OnLeftClick();
            }
        }
        else
        {
            this._mouseOn = Lerp(this._mouseOn, 0.0f, args.TimeElapsed * 0.2f);
        }
        this.ShadowOffset = vec2.One * 1.5f;
        this.ShadowColor = new col(0.1f, 0.1f, 0.1f, 1f);
    }
    public event GameEventHandler<IGameEventArgs>? LeftClick;
    protected void OnLeftClick()
    {
        LeftClick?.Invoke(this, IGameEventArgs.Empty);
    }
    public override void Draw(IFrameEventArgs args)
    {
        vec2 textSize = this.MeasureString();
        // draw a light as background for text
        var spb = GameStates.Global.SpriteBatch;
        spb.Draw(
            Textures.PixUnit,
            new rect(this.Centre - textSize / 2f, textSize),
            null, col.Lerp(col.White, col.Gold, this._mouseOn), 0.0f,
            textSize / 2f, vec2.One * Lerp(1.65f, 1.8f, this._mouseOn), SpriteEffects.None,
            0.9f, this._shd
        );
        this._shd.Intensity = Lerp(0.3f, 0.4f, this._mouseOn);
        this._shd.Radius = new vec2(0.45f, 0.5f);
        this._shd.OutIntensity = 0.0f;
        this._shd.Gamma = 0.5f;
        base.Color = col.Lerp(col.White, new col(1.0f, 0.9f, 0.7f, 1.0f), this._mouseOn);

        base.Draw(args);
    }
}
