using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace AuraEngine.Framework.Objects
{
    public class TextEntity : TextEntity<ISceneData>
    {
        public TextEntity() { }
        public TextEntity(string text) { this.Text = text; }
    }
    public class TextEntity<T> : GameEntity<T> where T : class, ISceneData
    {
        public TextEntity() { }
        public TextEntity(string text) { this.Text = text; }

        public FontWrapper Font { get; set; } = Fonts.Unifont;
        private vec2? _anchor = null;
        public string Text { protected get; set; } = string.Empty;
        public vec2 Centre { get; set; } = vec2.Zero;
        public float Scale { protected get; set; } = 1.0f;
        public col Color { protected get; set; } = col.White;
        public col ShadowColor { protected get; set; } = col.Transparent;
        public vec2 ShadowOffset { protected get; set; } = new vec2(2.0f, 2.0f);
        public vec2 Anchor
        {
            protected get => this._anchor ?? this.Font.MeasureString(this.Text) * 0.5f;
            set => this._anchor = value;
        }
        public float Alpha { protected get; set; } = 1.0f;
        public IShader? Shader { protected get; set; } = Shaders.EffTransparent;
        public bool Visible { protected get; set; } = true;
        public float Depth { get; set; }

        /// <summary>
        /// Measure the size of the scaled text in pixels.
        /// </summary>
        /// <returns></returns>
        public vec2 MeasureString()
        {
            return this.Font.MeasureString(this.Text) * this.Scale;
        } 

        public override void Draw(IFrameEventArgs args)
        {
            if (!this.Visible) return;
            var spb = GameStates.Global.SpriteBatch;
            if (string.IsNullOrEmpty(this.Text)) return;
            if (ShadowColor != col.Transparent)
            {
                spb.DrawString(
                    this.Font,
                    text: this.Text,
                    position: this.Centre + this.ShadowOffset,
                    color: this.ShadowColor * Alpha,
                    rotation: 0.0f,
                    origin: this.Anchor,
                    scale: this.Scale,
                    effects: SpriteEffects.None,
                    layerDepth: this.Depth - 0.0001f,
                    specificShader: Shader
                );
            } 
            spb.DrawString(
                this.Font,
                text: this.Text,
                position: this.Centre,
                color: this.Color * Alpha,
                rotation: 0.0f,
                origin: this.Anchor,
                scale: this.Scale,
                effects: SpriteEffects.None,
                layerDepth: this.Depth,
                specificShader: Shader
            );
        }
        public override void Update(IFrameEventArgs args)
        {
            // TextEntity does not need to update anything by default.
        }
    }
}
