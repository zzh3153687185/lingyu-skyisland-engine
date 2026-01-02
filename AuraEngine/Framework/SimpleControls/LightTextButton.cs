using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Framework.SimpleControls;

public class LightTextButton : LightTextButton<EmptyControlData, ISceneData>
{
    public LightTextButton() { }
    public LightTextButton(string text) : base(text) { }
}

public class LightTextButton<SData> : LightTextButton<EmptyControlData, SData>
    where SData : class, ISceneData
{
    public LightTextButton() { }
    public LightTextButton(string text) : base(text) { }
}

public class LightTextButton<CData, SData> : AuraControl<CData, SData>
    where CData : class, IControlData, new() where SData : class, ISceneData
{
    public LightTextButton() { }
    public LightTextButton(string text) : base(text) { }

    private PointLightShader _shd = null!;
    public override void Initialize(ISceneData data)
    {
        base.Initialize(data);
        base.Shader = null;
        this._shd = this.SceneData.ShaderManager.Create<PointLightShader>();
        this.Depth = 0.1f;
    }
    private float _mouseOnAnim = 0.0f;

    public float MouseOffLight { get; set; } = 0.3f;
    public float MouseOnLight { get; set; } = 0.4f;
    public col MouseOffTextColor { get; set; } = col.White;
    public col MouseOnTextColor { get; set; } = new(1.0f, 0.9f, 0.7f);

    /// <summary>
    /// When true, forces the button to display in highlighted state (like mouse hover).
    /// Used for keyboard navigation.
    /// </summary>
    public bool ForceHighlight { get; set; } = false;

    private bool _mouseOn = false;
    public override bool MouseHover => _mouseOn || ForceHighlight;

    public override void Update(IFrameEventArgs args)
    {
        base.Update(args);

        vec2 textSize = this.MeasureString();
        var area = new rect(this.Centre - textSize / 2f, textSize);
        if (InteractEnabled && (ForceHighlight || (_mouseOn = area.Contains(this.Surface.GetMouseXY()))))
        {
            this._mouseOnAnim = Lerp(this._mouseOnAnim, 1.0f, args.TimeElapsed * 0.2f);
            if (MouseSystem.IsLeftClick() && _mouseOn)
            {
                this.OnLeftClick();
            }
        }
        else
        {
            this._mouseOnAnim = Lerp(this._mouseOnAnim, 0.0f, args.TimeElapsed * 0.2f);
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
            null, col.Lerp(col.White, col.Gold, this._mouseOnAnim), 0.0f,
            textSize / 2f, vec2.One * Lerp(1.65f, 1.8f, this._mouseOnAnim), SpriteEffects.None,
            0.9f, this._shd
        );
        this._shd.Intensity = Lerp(MouseOffLight, MouseOnLight, this._mouseOnAnim);
        this._shd.Radius = new vec2(0.45f, 0.5f);
        this._shd.OutIntensity = 0.0f;
        this._shd.Gamma = 0.5f;
        base.Color = col.Lerp(MouseOffTextColor, MouseOnTextColor, this._mouseOnAnim);

        base.Draw(args);
    }
}
