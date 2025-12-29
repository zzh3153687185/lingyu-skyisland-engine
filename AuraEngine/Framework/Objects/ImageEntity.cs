using AuraEngine.Framework.Render;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Framework.Objects
{
    public class ImageEntity(Texture2D? texture) : ImageEntity<ISceneData>(texture) { }
    public class ImageEntity<T>(Texture2D? texture) : GameEntity<T> where T : class, ISceneData
    {
        public Texture2D? Texture { get; set; } = texture;
        private vec2? _anchor = null;
        public rect? Source { private get; set; } = null; 
        public vec2 Centre { get; set; } = vec2.Zero;
        public vec2 ScaleXY { get; set; } = vec2.One;
        public float Scale { set => this.ScaleXY = new vec2(value); }
        public col Color { get; set; } = col.White;
        public float Alpha { get; set; } = 1.0f;
        public vec2 Anchor
        {
            private get => this._anchor ?? (
                Source != null ? 
                    Source.Value.Size / 2f : 
                    (this.Texture?.Size / 2f ?? vec2.Zero)
            );
            set => this._anchor = value;
        }
        public float Depth { get; set; }
        public bool Visible { private get; set; } = true;
        public IShader? Shader { get; set; } = null;

        public sealed override void Draw(IFrameEventArgs args)
        {
            if (!this.Visible || this.Texture is null) return;
            var spb = GameStates.Global.SpriteBatch; 
            spb.Draw(
                this.Texture,
                position: this.Centre,
                sourceRectangle: this.Source,
                color: this.Color * Alpha,
                rotation: 0.0f,
                anchor: this.Anchor,
                scale: this.ScaleXY,
                effects: SpriteEffects.None,
                depth: this.Depth,
                specificShader: this.Shader 
            );
        }
        public override void Update(IFrameEventArgs args)
        {
            // ImageEntity does not need to update anything by default.
        }
    }
}
