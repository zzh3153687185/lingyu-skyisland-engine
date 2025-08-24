using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Framework.Objects
{
    public class TextEntity<T> : GameEntity<T> where T : class, ISceneData
    {
        public FontWrapper Font { get; set; } = Fonts.Unifont;
        private vec2? _anchor = null;
        public string Text { private get; set; } = string.Empty;
        public vec2 Centre { private get; set; } = vec2.Zero;
        public float Scale { private get; set; } = 1.0f;
        public col Color { private get; set; } = col.White;
        public vec2 Anchor
        {
            private get => this._anchor ?? this.Font.MeasureString(this.Text) * 0.5f;
            set => this._anchor = value;
        }
        public bool Visible { private get; set; } = true;
        public float Depth { get; set; }

        public sealed override void Draw(IFrameEventArgs args)
        {
            if (!this.Visible) return;
            var spb = GameStates.Global.SpriteBatch;
            if (string.IsNullOrEmpty(this.Text)) return;
            spb.DrawString(
                this.Font,
                text: this.Text,
                position: this.Centre,
                color: this.Color,
                rotation: 0.0f,
                origin: this.Anchor,
                scale: this.Scale,
                effects: SpriteEffects.None,
                layerDepth: this.Depth,
                specificShader: Shaders.EffTransparent
            );
        }
        public override void Update(IFrameEventArgs args)
        {
            // TextEntity does not need to update anything by default.
        }
    }
}
