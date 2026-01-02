using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;

namespace AuraEngine.Framework.SimpleControls;

public class InputBox : AuraControl<object, ISceneData>
{
    protected vec2 CursorPlace { get; private set; }
    public int CursorIndex1 { get; private set; } = 0;
    public int CursorIndex2 { get; private set; } = 0;
    public rect Bound { get; init; }
    public col DefaultBoundColor { get; set; } = new col(0.35f, 0.35f, 0.35f);
    public col MouseOnBoundColor = new col(0.5f, 0.5f, 0.5f);
    public col FocusOnBoundColor = new col(0.7f, 0.6f, 0.4f);

    public override bool MouseHover => this._mouseHover;

    private bool _mouseHover;

    public override void Initialize(ISceneData data)
    {
        base.Initialize(data);
        this.Anchor = vec2.Zero;
    } 

    private float _mouseOnDegree = 0.0f;
    private float _focusOnDegree = 0.0f;
    private float _time = 0.0f;

    public bool IsFocused => this._onFocus;

    private bool _onFocus = false;

    public void OnFocus()
    {
        this._onFocus = true;
    }
    public void OffFocus()
    {
        this._onFocus = false;
    }

    private int _previewCursorIndex;

    private float MeasureWidth(int bound)
    {
        vec2 v = this.Font.MeasureString(this.Text[..bound]) * this.Scale;
        return v.X;
    }

    private void CalcPreviewPos()
    {
        int l = 0, r = this.Text.Length;
        float delx = this.Surface.GetMouseXY().X - this.Bound.Left;
        while (l < r)
        {
            int mid = (l + r + 1) >> 1;
            if (delx >= this.MeasureWidth(mid)) l = mid;
            else r = mid - 1;
        }
        this._previewCursorIndex = l;
    }

    public override void Update(IFrameEventArgs args)
    {
        this.Centre = this.Bound.TopLeft + new vec2(5, 5);
        this._time += args.TimeElapsed;
        this.Depth = 0.05f;
        bool mouseOn = this.Bound.Contains(this.Surface.GetMouseXY());
        this._mouseHover = mouseOn;
        if (mouseOn) this.CalcPreviewPos();
        if (MouseSystem.IsLeftClick())
        {
            this._onFocus = mouseOn;
            if (this._onFocus) { this._time = 0.0f; this.CursorIndex1 = this.CursorIndex2 = this._previewCursorIndex; }
            else this.CursorIndex1 = this.CursorIndex2 = 0;
        }
        this._mouseOnDegree = Lerp(this._mouseOnDegree, mouseOn ? 1 : 0, args.TimeElapsed * 0.2f);
        this._focusOnDegree = Lerp(this._focusOnDegree, this._onFocus ? 1 : 0, args.TimeElapsed * 0.2f);
        if (!this._onFocus) return;
        this.CursorPlace = this.Bound.BottomLeft + this.MeasureWidth(this.CursorIndex2) * vec2.UnitX;
        var imm = (this.SceneData as IImmData)?.IMM;
        imm?.MoveInputMethod((vec2i)this.CursorPlace);
        base.Update(args);
        string g = (imm ?? InputMethodManager.Instance).Read();
        if (g.Contains('\b')) this.DeleteText(g.Length);
        else if (g.NotNullOrEmpty()) this.AppendText(g);
        if (GameStates.KeyInput.OnPress(Keys.Right)) this.CursorRight();
        else if (GameStates.KeyInput.OnPress(Keys.Left)) this.CursorLeft();

        if (mouseOn) this.CalcPreviewPos();
        if (MouseSystem.IsLeftDown()) this.CursorIndex2 = this._previewCursorIndex;
    }

    private void CursorRight()
    {
        if (this.CursorIndex2 < this.Text.Length)
            this.CursorIndex2++;

        if (!GameStates.KeyInput.Hold(Keys.LeftShift))
            this.CursorIndex1 = this.CursorIndex2;
    }
    private void CursorLeft()
    {
        if (this.CursorIndex2 > 0)
            this.CursorIndex2--;

        if (!GameStates.KeyInput.Hold(Keys.LeftShift))
            this.CursorIndex1 = this.CursorIndex2;
    }

    private bool RemoveTextBetweenCursors()
    {
        if (this.CursorIndex1 == this.CursorIndex2) return false;

        if (this.CursorIndex1 > this.CursorIndex2) (this.CursorIndex1, this.CursorIndex2) = (this.CursorIndex2, this.CursorIndex1);
        this.Text = this.Text[..this.CursorIndex1] + (this.CursorIndex2 >= this.Text.Length ? string.Empty : this.Text[this.CursorIndex2..]);

        this.CursorIndex2 = this.CursorIndex1;
        return true;
    }

    private void DeleteText(int len)
    {
        this._time = 0.0f;
        if (this.RemoveTextBetweenCursors()) len--;
        if (this.CursorIndex1 == 0 || len == 0) return;

        this.Text = this.Text[..(this.CursorIndex1 - Math.Min(this.CursorIndex1, len))] + this.Text[this.CursorIndex1..];
        this.CursorIndex1 -= len;
        this.CursorIndex2 = this.CursorIndex1;
    }
    private void AppendText(string s)
    {
        _ = this.RemoveTextBetweenCursors();
        this._time = 0.0f;
        this.Text = this.CursorIndex1 switch
        {
            0 => s + this.Text,
            _ when this.CursorIndex1 == this.Text.Length => this.Text + s,
            _ => this.Text[..this.CursorIndex1] + s + this.Text[this.CursorIndex1..],
        };
        this.CursorIndex1 += s.Length;
        this.CursorIndex2 = this.CursorIndex1;
    }

    public override void Draw(IFrameEventArgs args)
    {
        if (!this.Visible) return;
        var spb = GameStates.Global.SpriteBatch;
        base.Draw(args);
        // back
        spb.Draw(
            Textures.PixUnit, this.Bound, null,
            col.Black, 0f, vec2.Zero, vec2.One,
            SpriteEffects.None, 0.0f
        );
        // bound
        col boundCol = col.Lerp(col.Lerp(this.DefaultBoundColor, this.MouseOnBoundColor, this._mouseOnDegree), this.FocusOnBoundColor, this._focusOnDegree);
        var vertexs = this.Bound.GetVertexs();
        for (int i = 0; i < 4; i++)
        {
            vec2 v1 = vertexs[i], v2 = vertexs[(i + 1) & 3];
            DrawingUtil.DrawLine(v1, v2, 3f, boundCol, 0.1f, Textures.PixUnit);
        }
        // cursor
        vec2 pos1 = this.Centre + this.MeasureWidth(this.CursorIndex1) * vec2.UnitX;
        if (this.CursorIndex1 == this.CursorIndex2)
        {
            if (this._time % 50f < 25f && this._onFocus)
                DrawingUtil.DrawLine(
                    pos1 + new vec2(0, 2f), pos1 + new vec2(0, this.Bound.Height - 12f),
                    1f, col.White, 0.15f, Textures.PixUnit);
        }
        else
        {
            vec2 pos2 = this.Centre + this.MeasureWidth(this.CursorIndex2) * vec2.UnitX;
            if (this._onFocus)
                DrawingUtil.DrawLine(
                    pos2 + new vec2(0, 0f), pos2 + new vec2(0, this.Bound.Height - 12f),
                    1f, col.Silver, 0.15f, Textures.PixUnit);
            spb.Draw(
                Textures.PixUnit, new rect(pos1 + new vec2(0, -1), new vec2(pos2.X - pos1.X, this.Bound.Height - 10f)), null,
                new col(0.2f, 0.36f, 0.05f), 0f, vec2.Zero, vec2.One,
                SpriteEffects.None, 0.025f
            );
        }
        // cursor preview
        if (this._mouseOnDegree > 0.25f)
        {
            float _coli = this._mouseOnDegree * (1 - this._focusOnDegree);
            vec2 posp = this.Centre + this.MeasureWidth(this._previewCursorIndex) * vec2.UnitX;
            DrawingUtil.DrawLine(
                posp + new vec2(0, 5f), posp + new vec2(3, 2),
                2f, col.Silver * _coli, 0.15f, Textures.PixUnit);
            DrawingUtil.DrawLine(
                posp + new vec2(0, 5f), posp + new vec2(-3, 2),
                2f, col.Silver * _coli, 0.15f, Textures.PixUnit);
        }
    }
}
