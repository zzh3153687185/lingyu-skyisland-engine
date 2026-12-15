using AuraEngine.Framework;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Framework.SimpleControls;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Slots;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Reflection.Metadata.Ecma335;

namespace AuraEngine.Scenes.Worlds;

public class ContainerView : AuraControl<object, IWorldSceneData>
{
    private class SlotView(IWorldSceneData data)
    {
        public IReadonlySlot? Slot { get; set; }
        public bool Hover { get; set; }

        public rect Area { get; set; }
        private vec3 _col;
        private IWorldSceneData _data = data;
        private float _textureAlpha = 0.0f;

        public void Update(IFrameEventArgs args)
        {
            _col = vec3.Lerp(_col, Hover ? HoverSlotBackColor.ToVector3() : SlotBackColor.ToVector3(), args.TimeElapsed * 0.2f);
            if (Slot is not null)
            {
                var itemId = Slot.Stored.ItemId;
                var item = this._data.SyncInteractManager.IdTable.GetItem(itemId);
                _texture = item.ItemConfig.Icon;
                _itemCount = Slot.Stored.Count;
            }
            else
            {
                _texture = null;
            }
            _textureAlpha = Lerp(_textureAlpha, _texture is null ? 0.0f : 1.0f, 0.2f * args.TimeElapsed);
        }

        private long _itemCount;

        public float ItemIconMargin { get; set; } = 4.0f;
        public col HoverSlotBackColor { get; set; } = new(0.35f, 0.5f, 0.8f);
        public col SlotBackColor { get; set; } = new col(0.3f, 0.45f, 0.65f);
        public col SlotBoundColor { get; set; } = new col(0.4f, 0.6f, 1.0f);
        public col SlotBoundShadowColor { get; set; } = new col(0.3f, 0.4f, 0.6f);
        public col HighlightColor { get; set; } = new col(0.9f, 0.8f, 0.6f);
        public float SlotBoundWidth { get; set; } = 2f;
        public vec2 SlotBoundShadowOffset = vec2.One;

        private Texture2D? _texture;

        public float Depth { get; set; }
        public SlotDisplayState DisplayState { get; internal set; }

        public void Draw(IFrameEventArgs args)
        {
            var spb = GameStates.Global.SpriteBatch;
            var area = this.Area;
            spb.Draw(
                Textures.PixUnit, area, null,
                new col(new col(_col), 0.875f), 0.0f, vec2.Zero, vec2.One, SpriteEffects.None, this.Depth);
            if (_texture is not null)
            {
                spb.Draw(
                    _texture,
                    new rect(area.TopLeft + vec2.One * ItemIconMargin, area.Size - vec2.One * 2 * ItemIconMargin),
                    null, col.White * _textureAlpha, 0.0f, vec2.Zero, vec2.One, SpriteEffects.None,
                    this.Depth + 0.005f
                );
                if(_itemCount > 1)
                {
                    FontWrapper unifont = Fonts.Unifont;
                    string numString = _itemCount.ToString();
                    float scale = 1.0f;
                    vec2 sz = unifont.MeasureString(numString) * scale;
                    spb.DrawString(
                        unifont, numString, this.Area.BottomRight - sz - vec2.One,
                        col.White, 0.0f, vec2.Zero, scale, SpriteEffects.None, this.Depth + 0.008f
                    );
                    spb.DrawString(
                        unifont, numString, this.Area.BottomRight - sz + vec2.One,
                        new col(0.3f, 0.3f, 0.3f), 0.0f, vec2.Zero, scale, SpriteEffects.None, this.Depth + 0.005f
                    );
                }
            }
            for (int i = 0; i < 4; i++)
            {
                DrawingUtil.DrawLine(
                    area[i], area[i + 3],
                    this.SlotBoundWidth, this.SlotBoundColor, this.Depth + 0.01f, Textures.PixUnit);
                if (i < 2) continue;
                DrawingUtil.DrawLine(
                    area[i] + this.SlotBoundShadowOffset, area[i + 3] + this.SlotBoundShadowOffset,
                    this.SlotBoundWidth, this.SlotBoundShadowColor, this.Depth + 0.011f, Textures.PixUnit);
            }
            if (this.DisplayState == SlotDisplayState.Highlight)
            {
                rect area2 = new(area.TopLeft - vec2.One * 2f, area.Size + vec2.One * 4f);
                for (int i = 0; i < 4; i++)
                {
                    DrawingUtil.DrawLine(
                        area2[i], area2[i + 3],
                        this.SlotBoundWidth, this.HighlightColor, this.Depth + 0.013f, Textures.PixUnit);
                }
            }
        }
    }

    private readonly SlotView[] _slots;

    public ContainerView(int length)
    {
        this._slots = new SlotView[length];
        this.Anchor = vec2.Zero;
        this.Text = string.Empty;
    }

    public override void Initialize(ISceneData data)
    {
        base.Initialize(data);
        for (int i = 0; i < this._slots.Length; i++)
        {
            this._slots[i] = new(this.SceneData);
        }
    } 

    public void SetSlots(IItemSlot[] slots)
    {
        for (int i = 0; i < Math.Min(slots.Length, this._slots.Length); i++)
        {
            this._slots[i].Slot = slots[i];
        }
    }

    public void SetSlotDisplay(int i, SlotDisplayState state)
    {
        this._slots[i].DisplayState = state;
    }

    public IReadonlySlot? this[int id]
    {
        get
        {
            return this._slots[id].Slot;
        }
    }

    public int LineCount { get; set; } = 1;
    public int LineCapacity { get; set; } = 9;
    public int TopLineIndex { get; set; } = 0;

    public float MarginLeft { get; set; } = 9f;
    public float MarginRight { get; set; } = 9f;
    public float MarginTop { get; set; } = 8f;
    public float MarginBottom { get; set; } = 7f;

    public float BoundWidth { get; set; } = 3f;

    public vec2 SlotSize { get; set; } = vec2.One * 64f;
    public rect Area { get; set; }
    public vec2 BoundShadowOffset { get; set; } = vec2.One * 2f;

    public col BackColor { get; set; } = new col(0.3f, 0.45f, 0.7f);
    public col BoundColor { get; set; } = new col(0.4f, 0.6f, 1.0f);
    public col BoundShadowColor { get; set; } = new col(0.3f, 0.4f, 0.6f);
    public col OutBoundColor { get; set; } = new col(0.1f, 0.1f, 0.12f);

    public override bool MouseHover => this.Area.Contains(MouseSystem.RawPosition);

    private readonly vec2[] _outBound = new vec2[16];
    private readonly Vp2t[] _outBoundVertices = new Vp2t[16];
    private static readonly vec2[] _offsets = [
       -vec2.UnitY,
        vec2.UnitX,
        vec2.UnitY,
       -vec2.UnitX,
    ];
    static int[] _indices = [
        0, 1, 2, 1, 2, 3,
        2, 3, 4, 3, 4, 5,
        4, 5, 6, 5, 6, 7,
        6, 7, 8, 7, 8, 9,
        8, 9, 10, 9, 10, 11,
        10, 11, 12, 11, 12, 13,
        12, 13, 14, 13, 14, 15,
        14, 15, 0, 15, 0, 1
    ];

    public override void Draw(IFrameEventArgs args)
    {
        // draw back
        rect area = this.Area;
        rect back = new(
            area.TopLeft - new vec2(this.MarginLeft, this.MarginTop),
            area.Size + new vec2(this.MarginLeft + this.MarginRight, this.MarginTop + this.MarginBottom)
        );
        var spb = GameStates.Global.SpriteBatch;
        spb.Draw(
            Textures.PixUnit, back, null,
            new col(this.BackColor, 0.875f), 0.0f, vec2.Zero, vec2.One, SpriteEffects.None, this.Depth);
        for (int i = 0; i < 4; i++)
        {
            DrawingUtil.DrawLine(
                back[i], back[i + 3],
                this.BoundWidth, this.BoundColor, this.Depth + 0.01f, Textures.PixUnit);
            this._outBound[i * 4] = back[i] + _offsets[i] * 2f + _offsets[(i + 1) & 3] * 2f;
            this._outBound[i * 4 + 1] = back[i] + _offsets[i] * (BoundWidth + 2f);
            this._outBound[i * 4 + 2] = back[i + 1] + _offsets[i] * 2f - _offsets[(i + 1) & 3] * 2f;
            this._outBound[i * 4 + 3] = back[i + 1] + _offsets[i] * (BoundWidth + 2f);
           // if (i < 2) continue;
            float sign = i < 2 ? -1 : 1;
            DrawingUtil.DrawLine(
                back[i] + this.BoundShadowOffset * sign, back[i + 3] + this.BoundShadowOffset * sign,
                this.BoundWidth, this.BoundShadowColor, this.Depth + 0.011f, Textures.PixUnit);
        }
        for(int i = 0; i < 16; i++)
        {
            this._outBoundVertices[i] = new(this._outBound[i], vec2.Zero);
        }
        spb.DrawVertex(Textures.PixUnit, this.Depth + 0.012f, _indices, OutBoundColor, vertices: this._outBoundVertices);
         
        for (int i = this.TopLineIndex; i < this._slots.Length; i++)
        {
            var slot = this._slots[i]; 
            slot.Depth = this.Depth + 0.02f;
            slot.Draw(args);
        }
    }
    protected virtual void AlignSlots()
    {
        var uiMng = this.SceneData.PlayState.EnabledController.ControlCollection;
        int x = 0, y = 0;
        bool hover = uiMng.MouseOnTarget == this;
        vec2 offset =
            (this.Area.Size - this.SlotSize) /
            new vec2(Math.Max(1, this.LineCapacity - 1), Math.Max(1, this.LineCount - 1));
        for (int i = this.TopLineIndex; i < this._slots.Length; i++)
        {
            var slot = this._slots[i];
            slot.Area = new rect(this.Area.TopLeft + offset * new vec2(x, y), this.SlotSize);
            slot.Hover = hover && slot.Area.Contains(MouseSystem.RawPosition);
            x++;
            if (x == this.LineCapacity)
            {
                x = 0;
                y++;
            }
            if (y == this.LineCount) break;
        }
    }
    public int GetHoveredSlotIndex()
    {
        for (int i = this.TopLineIndex; i < this._slots.Length; i++)
        {
            if (this._slots[i].Hover)
                return i;
        }
        return -1;
    }

    public override void Update(IFrameEventArgs args)
    {
        foreach (var slot in this._slots) slot.Update(args);
        AlignSlots();
    }
}
