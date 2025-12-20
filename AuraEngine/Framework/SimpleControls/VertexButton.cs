using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Framework.SimpleControls;

public class VertexButton<SData> : VertexButton<EmptyControlData, SData>
    where SData : class, ISceneData
{
    public VertexButton() : base() { }
    public VertexButton(vec2[] bounds) : base(bounds) { }
}

public class VertexButton<CData, SData> : AuraControl<CData, SData>,
    IVertexButtonStyle, IStyledControl<IVertexButtonStyle>
    where CData : class, IControlData, new() where SData : class, ISceneData
{
    public void ApplyStyle(IVertexButtonStyle style)
    {
        this.DefaultBoundColor = style.DefaultBoundColor;
        this.MouseOnBoundColor = style.MouseOnBoundColor;
        this.ClickedBoundColor = style.ClickedBoundColor;
        this.BackgroundColor = style.BackgroundColor;
        ((IStyledControl<IControlStyle>)this).ApplyStyle(style);
    } 

    public col DefaultBoundColor { get; set; } = new col(0.35f, 0.35f, 0.35f);
    public col MouseOnBoundColor { get; set; } = new col(0.5f, 0.5f, 0.5f);
    public col ClickedBoundColor { get; set; } = new col(0.7f, 0.6f, 0.4f);

    private vec2[]? _bounds;

    public vec2[] Bounds
    {
        set
        {
            this._bounds = value;
            vec2 gravity = vec2.Zero;
            this.Depth = 0.1f;
            for (int i = 0; i < value.Length; i++)
            {
                gravity += value[i];
            }
            gravity /= value.Length;
            this.Centre = gravity;
        }
    }

    public VertexButton() { }
    public VertexButton(vec2[] bounds)
    {
        this._bounds = bounds;
        vec2 gravity = vec2.Zero;
        this.Depth = 0.1f;
        for (int i = 0; i < bounds.Length; i++)
        {
            gravity += bounds[i];
        }
        gravity /= bounds.Length;
        this.Centre = gravity;
    }

    public col BackgroundColor { get; set; }

    private float _degreeMouseOn = 0.0f;
    private float _degreeClicked = 0.0f;
    private bool _mouseHover = false;
    public override bool MouseHover => _mouseHover;

    public event GameEventHandler<IControlEventArgs<CData>>? LeftClick;

    private struct ControlEventArgsImpl : IControlEventArgs<CData>
    {
        public ControlEventArgsImpl(CData data, float sceneTime)
        {
            this.ControlData = data;
            this.SceneTime = sceneTime;
        }
        public float SceneTime { get; }
        public CData ControlData { get; }
    }

    protected void OnLeftClick(IFrameEventArgs args)
    {
        LeftClick?.Invoke(this, new ControlEventArgsImpl(this.ControlData, args.SceneTime));
        this._degreeClicked = 1.0f;
    }

    public override void Update(IFrameEventArgs args)
    {
        if (this._bounds == null) return;
        base.Update(args);
        this._mouseHover = this.InteractEnabled && InPolygon(this._bounds, this.Surface.GetMouseXY());
        if (MouseSystem.IsLeftClick() && this._mouseHover)
            this.OnLeftClick(args);
        this._degreeMouseOn = Lerp(this._degreeMouseOn, this._mouseHover ? 1f : 0f, args.TimeElapsed * 0.2f);
        this._degreeClicked = Lerp(this._degreeClicked, 0.0f, args.TimeElapsed * 0.15f);
    }

    public override void Draw(IFrameEventArgs args)
    {
        if (this._bounds == null) return;
        base.Draw(args);
        var spb = GameStates.Global.SpriteBatch;

        VertexPositionColorTexture[] _vertices = new VertexPositionColorTexture[this._bounds.Length];
        for (int i = 0; i < this._bounds.Length; i++)
        {
            _vertices[i] = new VertexPositionColorTexture(new vec3(this._bounds[i].X, this._bounds[i].Y, 0), this.BackgroundColor, vec2.Zero);
        }
        spb.DrawVertex(Textures.PixUnit, 0.0f, _vertices);
        for (int i = 0; i < this._bounds.Length; i++)
        {
            vec2 u1 = this._bounds[i], u2 = this._bounds[(i + 1) % this._bounds.Length];
            DrawingUtil.DrawLine(
                u1, u2, 3f,
                col.Lerp(col.Lerp(this.DefaultBoundColor, this.MouseOnBoundColor, this._degreeMouseOn), this.ClickedBoundColor, this._degreeClicked),
                0.05f, Textures.PixUnit
            );
        }
    }
}
