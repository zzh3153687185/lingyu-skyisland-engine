using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace AuraEngine.Framework.SimpleControls;

public class VertexButton<SData>(vec2[] bounds) : VertexButton<EmptyControlData, SData>(bounds) 
    where SData : class, ISceneData
{ }

public class VertexButton<CData, SData> : AuraControl<CData, SData> 
    where CData : class, IControlData, new() where SData : class, ISceneData
{
    public col DefaultBoundColor { get; set; } = new col(0.35f, 0.35f, 0.35f);
    public col MouseOnBoundColor = new col(0.5f, 0.5f, 0.5f);
    public col ClickedBoundColor = new col(0.7f, 0.6f, 0.4f);

    private vec2[] _bounds;

    public VertexButton(vec2[] bounds)
    {
        this._bounds = bounds;
        vec2 gravity = vec2.Zero;
        this.Depth = 0.1f;
        for(int i = 0; i < bounds.Length; i++) 
        {
            gravity += bounds[i];
        }
        gravity /= bounds.Length;
        this.Centre = gravity;
    }

    public col BackgroundColor { get; set; }

    private float _degreeMouseOn = 0.0f;
    private float _degreeClicked = 0.0f;
    private bool _mouseOn = false;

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
        _degreeClicked = 1.0f;
    }

    public override void Update(IFrameEventArgs args)
    {
        base.Update(args);
        _mouseOn = InPolygon(this._bounds, this.Surface.GetMouseXY());
        if (MouseSystem.IsLeftClick() && _mouseOn)
            this.OnLeftClick(args);
        _degreeMouseOn = Lerp(_degreeMouseOn, _mouseOn ? 1f : 0f, args.TimeElapsed * 0.2f);
        _degreeClicked = Lerp(_degreeClicked, 0.0f, args.TimeElapsed * 0.15f);
    }

    public override void Draw(IFrameEventArgs args)
    {
        base.Draw(args);
        var spb = GameStates.Global.SpriteBatch;

        VertexPositionColorTexture[] _vertices = new VertexPositionColorTexture[_bounds.Length];
        for(int i = 0; i <  _bounds.Length; i++) 
        {
            _vertices[i] = new VertexPositionColorTexture(new vec3(_bounds[i].X, _bounds[i].Y, 0), BackgroundColor, vec2.Zero);
        }
        spb.DrawVertex(Textures.PixUnit, 0.0f, _vertices);
        for(int i = 0; i < _bounds.Length; i++)
        {
            vec2 u1 = _bounds[i], u2 = _bounds[(i + 1) % _bounds.Length];
            DrawingUtil.DrawLine(
                u1, u2, 3f,
                col.Lerp(col.Lerp(DefaultBoundColor, MouseOnBoundColor, _degreeMouseOn), ClickedBoundColor, _degreeClicked),
                0.05f, Textures.PixUnit
            );
        }
    }
}
