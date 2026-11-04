using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace AuraEngine.Framework.Render
{
    public partial class AuraSpriteBatch
    {
        private readonly AuraSpriteBatcher _batcher;

        private SpriteSortMode _sortMode;
        private BlendState? _blendState;
        private SamplerState? _samplerState;
        private DepthStencilState? _depthStencilState;
        private RasterizerState? _rasterizerState;

        private IShader? _effect;

        protected GraphicsDevice _graphicDevice;

        private readonly SpriteEffect _spriteEffect;
        private readonly EffectPass _spritePass;

        private SamplerState _defaultState;

        private static SamplerState NearestSample { get; set; } = null!;
        public SamplerState DefaultState { set => this._defaultState = value; }

        public AuraSpriteBatch(GraphicsDevice graphicsDevice)
        {
            this._graphicDevice = graphicsDevice;
            this._spriteEffect = new(graphicsDevice);
            this._spritePass = this._spriteEffect.CurrentTechnique.Passes[0];
            this._beginCalled = false;
            this._batcher = new(graphicsDevice, this);

            if (NearestSample is null)
            {
                SamplerState state = new()
                {
                    AddressU = TextureAddressMode.Clamp,
                    AddressV = TextureAddressMode.Clamp,
                    AddressW = TextureAddressMode.Clamp,
                    MaxMipLevel = 0,
                    MipMapLevelOfDetailBias = 0,
                    MaxAnisotropy = 0,

                    ComparisonFunction = CompareFunction.Never,
                    Filter = TextureFilter.Point
                };
                NearestSample = state;
            }
            this._defaultState = NearestSample;
        }
        private bool _beginCalled = false;

        private void CheckValid(Texture2D texture)
        {
            ArgumentNullException.ThrowIfNull(texture);

            if (!this._beginCalled)
            {
                throw new InvalidOperationException("Draw was called, but Begin has not yet been called. Begin must be called successfully before you can call Draw.");
            }
        }

        private void CheckValid(SpriteFont spriteFont, string text)
        {
            ArgumentNullException.ThrowIfNull(spriteFont);

            ArgumentNullException.ThrowIfNull(text);

            if (!this._beginCalled)
            {
                throw new InvalidOperationException("DrawString was called, but Begin has not yet been called. Begin must be called successfully before you can call DrawString.");
            }
        }

        private float _depthBuffer = 0.0000f;

        public void Begin(
            SpriteSortMode sortMode = SpriteSortMode.Deferred,
            BlendState? blendState = null,
            SamplerState? samplerState = null,
            DepthStencilState? depthStencilState = null,
            RasterizerState? rasterizerState = null,
            IShader? effect = null,
            Matrix? transform = null
        )
        {
            if (this._beginCalled)
            {
                throw new InvalidOperationException("Begin cannot be called again until End has been successfully called.");
            }
            this._sortMode = sortMode;
            this._blendState = blendState ?? BlendState.AlphaBlend;
            this._samplerState = samplerState ?? this._defaultState;
            this._depthStencilState = depthStencilState ?? DepthStencilState.None;
            this._rasterizerState = rasterizerState ?? RasterizerState.CullNone;
            this._effect = effect;
            Matrix tmp = transform ?? Matrix.Identity;
            tmp.M33 = 1.0f;
            this._spriteEffect.TransformMatrix = tmp;

            if (sortMode == SpriteSortMode.Immediate)
            {
                this.Setup();
            }

            this._beginCalled = true; this._depthBuffer = 0.0000f;
        }

        public void End()
        {
            if (!this._beginCalled)
            {
                throw new InvalidOperationException("Begin must be called before calling End.");
            }

            this._beginCalled = false;
            if (this._sortMode != SpriteSortMode.Immediate)
            {
                this.Setup();
            }

            this._batcher.DrawBatch(this._sortMode);
        }
        private void Setup()
        {
            GraphicsDevice obj = this._graphicDevice;
            obj.BlendState = this._blendState;
            obj.DepthStencilState = this._depthStencilState;
            obj.RasterizerState = this._rasterizerState;
            obj.SamplerStates[0] = this._samplerState; 
            this._spritePass.Apply();
        }

        private float TextureSortKey(float depth)
        {
            return this._sortMode switch
            {
                SpriteSortMode.Texture => throw new Exception("SB monogame"),
                SpriteSortMode.FrontToBack => depth * 10,
                SpriteSortMode.BackToFront => depth * (-10),
                _ => 0
            };
        }

        public void Draw(Texture2D texture, RectangleF origin, RectangleF? source, Color color, float rotation, vec2 anchor, vec2 scale, SpriteEffects effects, float depth, IShader? specificShader = null)
        {
            specificShader ??= this._effect;
            float sortKey = this.TextureSortKey(depth) + this._depthBuffer;
            this._depthBuffer += 0.000001f;
            vec2 realAnchor = anchor + new vec2(origin.X, origin.Y);
            vec2[] pos = [
                -anchor,                                // TL
                new vec2(origin.Width, 0) - anchor,  // TR
                new vec2(0, origin.Height) - anchor, // BL
                origin.Size - anchor                    // BR
            ];
            if ((effects & SpriteEffects.FlipVertically) != 0) scale *= -vec2.UnitY;

            if ((effects & SpriteEffects.FlipHorizontally) != 0) scale *= -vec2.UnitX;
            if (scale != vec2.One)
            {
                for (int i = 0; i < 4; i++) pos[i] *= scale;
            }
            if (MathF.Abs((MathUtil.AngleDeg(rotation) + 0.005f) % 360) > 0.01f) // Requires rotating
            {
                for (int i = 0; i < 4; i++)
                {
                    pos[i] = MathUtil.RotateRad(pos[i], rotation);
                }
            }
            Vp3ct vTL, vTR, vBL, vBR;
            vec2 tTL, tTR, tBL, tBR; 

            if (source.HasValue)
            {
                RectangleF area = source.Value;
                Rectangle full = texture.Bounds;
                float l = area.X / full.Width;
                float r = (area.X + area.Width) / full.Width;
                float t = area.Y / full.Height;
                float b = (area.Y + area.Height) / full.Height;

                tTL = new(l, t);
                tTR = new(r, t);
                tBL = new(l, b);
                tBR = new(r, b);
            }
            else
            {
                tTL = vec2.Zero;
                tTR = vec2.UnitX;
                tBL = vec2.UnitY;
                tBR = vec2.One;
            }

            vTL = new(new(pos[0] + realAnchor, 0), color, tTL);
            vTR = new(new(pos[1] + realAnchor, 0), color, tTR);
            vBL = new(new(pos[2] + realAnchor, 0), color, tBL);
            vBR = new(new(pos[3] + realAnchor, 0), color, tBR);

            this._batcher.Insert(new RectangleItem(vTL, vTR, vBL, vBR, texture, sortKey, specificShader));
            this.FlushIfNeeded();
        }
        public void Draw(Texture2D texture, vec2 position, RectangleF? sourceRectangle, Color color, float rotation, vec2 anchor, vec2 scale, SpriteEffects effects, float depth, IShader? specificShader = null)
        {
            this.CheckValid(texture);
            vec2 topLeft = position - anchor;
            RectangleF rect = new(topLeft, sourceRectangle != null ?
                sourceRectangle.Value.Size :
                texture.Bounds.Size.ToVector2());

            this.Draw(texture, rect, sourceRectangle, color, rotation, anchor, scale, effects, depth, specificShader);
        }
        public void Draw(Texture2D texture, vec2 centre, RectangleF? sourceRectangle, Color color, float rotation, vec2 anchor, float scale, SpriteEffects effects, float depth, IShader? specificShader = null)
        {
            this.Draw(texture, centre, sourceRectangle, color, rotation, anchor, new vec2(scale, scale), effects, depth, specificShader);
        }
        public void Draw(Texture2D texture, vec2 centre, Color color, float rotation, vec2 anchor, float scale, float depth)
        {
            this.Draw(texture, centre, null, color, rotation, anchor, new vec2(scale, scale), SpriteEffects.None, depth);
        }
        public void Draw(Texture2D texture, vec2 centre, Color color)
        {
            this.Draw(texture, centre, null, color, 0, texture.Bounds.Size.ToVector2() / 2f, new vec2(1, 1), SpriteEffects.None, 0);
        }
        public void Draw(Texture2D texture, vec2 centre)
        {
            this.Draw(texture, centre, null, col.White, 0, texture.Bounds.Size.ToVector2() / 2f, new vec2(1, 1), SpriteEffects.None, 0);
        }
        public void Draw(Texture2D texture, vec2 centre, RectangleF? sourceRectangle, Color color, float rotation, vec2 anchor, float scale, float depth)
        {
            this.Draw(texture, centre, sourceRectangle, color, rotation, anchor, new vec2(scale, scale), SpriteEffects.None, depth);
        }
        public void Draw(Texture2D texture, RectangleF rect1, RectangleF rect2, Color color, float rotation, vec2 anchor, SpriteEffects se, float depth)
        {
            this.Draw(texture, rect1, rect2, color, rotation, anchor, vec2.One, se, depth);
        }
        public void Draw(Texture2D texture, RectangleF rect1, RectangleF rect2, Color color)
        {
            this.Draw(texture, rect1, rect2, color, 0, texture.Bounds.Size.ToVector2() / 2f, vec2.One, SpriteEffects.None, 0.0f);
        }

        public void Draw(Texture2D texture, RectangleF bounds, Color color, IShader? specificShader = null)
        {
            this.Draw(texture, bounds, null, color, 0, texture.Bounds.Size.ToVector2() / 2f, vec2.One, SpriteEffects.None, 0.0f, specificShader);
        }
        public void Draw(Texture2D texture, RectangleF bounds, IShader? specificShader = null)
        {
            this.Draw(texture, bounds, null, col.White, 0, texture.Bounds.Size.ToVector2() / 2f, vec2.One, SpriteEffects.None, 0.0f, specificShader);
        }
        public void Draw(Texture2D texture, RectangleF bounds, float depth, IShader? specificShader = null)
        {
            this.Draw(texture, bounds, null, col.White, 0, texture.Bounds.Size.ToVector2() / 2f, vec2.One, SpriteEffects.None, depth, specificShader);
        }


        /// <summary>
        /// Give the vertexs information of sprite to draw on the current RenderTarget
        /// </summary>
        /// <param name="texture">the texture sprite</param>
        /// <param name="vertices">The vertexs given. Make them in clockwise order! </param>
        /// <param name="depth">The depth to sort</param>
        public void DrawVertex(Texture2D texture, float depth, params Vp3ct[] vertices)
        {
            this._batcher.Insert(new VertexItem(texture, this.TextureSortKey(depth), vertices, null));
        }
        /// <summary>
        /// Give the vertexs information of sprite to draw on the current RenderTarget
        /// </summary>
        /// <param name="texture">the texture sprite</param>
        /// <param name="vertices">The vertexs given. Make them in clockwise order! </param>
        /// <param name="depth">The depth to sort</param>
        public void DrawVertex(Texture2D texture, float depth, int[] indices, IShader? specificShader = null, params Vp3ct[] vertices)
        {
            this._batcher.Insert(new VertexItem(texture, this.TextureSortKey(depth), indices, vertices, specificShader ?? this._effect));
        }
        /// <summary>
        /// Give the vertexs information of sprite to draw on the current RenderTarget
        /// </summary>
        /// <param name="texture">the texture sprite</param>
        /// <param name="vertices">The vertexs given. Make them in clockwise order! </param>
        /// <param name="depth">The depth to sort</param>
        public void DrawVertex(Texture2D texture, float depth, int[] indices ,col color, IShader? specificShader = null, params Vp2t[] vertices)
        {
            Vp3ct[] v = new Vp3ct[vertices.Length];
            for (int i = 0; i < v.Length; i++) v[i] = new(new(vertices[i].Position, 0.0f), color, vertices[i].TexCoord);
            this._batcher.Insert(new VertexItem(texture, this.TextureSortKey(depth), indices, v, specificShader ?? this._effect));
        }
        /// <summary>
        /// Give the vertexs information of sprite to draw on the current RenderTarget
        /// </summary>
        /// <param name="texture">the texture sprite</param>
        /// <param name="vertices">The vertexs given. Make them in clockwise order! </param>
        /// <param name="depth">The depth to sort</param>
        public void DrawVertex(Texture2D texture, float depth, IShader? specificShader = null, params Vp3c[] vertices)
        {
            Vp3ct[] vpctVertexs = new Vp3ct[vertices.Length];
            float t = 99999f, b = -99999f, l = 99999f, r = -99999f;
            for (int i = 0; i < vertices.Length; i++)
            {
                t = MathF.Min(t, vertices[i].Position.Y);
                b = MathF.Max(b, vertices[i].Position.Y);
                l = MathF.Min(l, vertices[i].Position.X);
                r = MathF.Max(r, vertices[i].Position.X);
            }

            for (int i = 0; i < vertices.Length; i++)
            {
                float u = (vertices[i].Position.X - l) / (r - l);
                float v = (vertices[i].Position.Y - t) / (b - t);
                vpctVertexs[i] = new(vertices[i].Position, vertices[i].Color, new(u, v));
            }

            this._batcher.Insert(new VertexItem(texture, this.TextureSortKey(depth), vpctVertexs, specificShader ?? this._effect));
        }
        /// <summary>
        /// Give the vertexs information of sprite to draw on the current RenderTarget
        /// </summary>
        /// <param name="texture">the texture sprite</param>
        /// <param name="vertexs">The vertexs given. Make them in clockwise order! </param>
        /// <param name="depth">The depth to sort</param>
        public void DrawVertex(Texture2D texture, float depth, int[] indices, IShader? specificShader = null, params Vp3c[] vertexs)
        {
            Vp3ct[] vpctVertexs = new Vp3ct[vertexs.Length];
            float t = 99999f, b = -99999f, l = 99999f, r = -99999f;
            for (int i = 0; i < vertexs.Length; i++)
            {
                t = MathF.Min(t, vertexs[i].Position.Y);
                b = MathF.Max(b, vertexs[i].Position.Y);
                l = MathF.Min(l, vertexs[i].Position.X);
                r = MathF.Max(r, vertexs[i].Position.X);
            }

            for (int i = 0; i < vertexs.Length; i++)
            {
                float u = (vertexs[i].Position.X - l) / (r - l);
                float v = (vertexs[i].Position.Y - t) / (b - t);
                vpctVertexs[i] = new(vertexs[i].Position, vertexs[i].Color, new(u, v));
            }

            this._batcher.Insert(new VertexItem(texture, this.TextureSortKey(depth), indices, vpctVertexs, specificShader ?? this._effect));
        }
        public void DrawString(FontWrapper font, string text, vec2 position, Color color, IShader? specificShader = null)
            => DrawString(font, text, position, color, specificShader, null);

        public unsafe void DrawString(FontWrapper font, string text, vec2 position, Color color, IShader? specificShader, SamplerState? samplerState)
        {
            SpriteFont spriteFont = font.Font;
            this.CheckValid(spriteFont, text);
            float sortKey = 0;
            vec2 zero = vec2.Zero;
            bool flag = true;
            fixed (SpriteFont.Glyph* ptr = spriteFont.Glyphs)
            {
                foreach (char c in text)
                {
                    switch (c)
                    {
                        case '\n':
                            zero = new vec2(0.0f, zero.Y + spriteFont.LineSpacing);
                            flag = true;
                            continue;
                        case '\r':
                            continue;
                    }

                    SpriteFont.Glyph* ptr2 = ptr + font.GetGlyphIndexOrDefault(c);
                    if (flag)
                    {
                        zero = new(Math.Max(ptr2->LeftSideBearing, 0f), zero.Y);
                        flag = false;
                    }
                    else
                    {
                        zero += vec2.UnitX * (spriteFont.Spacing + ptr2->LeftSideBearing);
                    }

                    vec2 vector = zero;
                    vector += ptr2->Cropping.Size;
                    vector += position;
                    vec2 _texCoordTL, _texCoordBR; _texCoordTL = new(ptr2->BoundsInTexture.X, ptr2->BoundsInTexture.Y);
                    _texCoordBR = new(
                        ptr2->BoundsInTexture.X + ptr2->BoundsInTexture.Width,
                        ptr2->BoundsInTexture.Y + ptr2->BoundsInTexture.Height
                    );
                    vec2 _uvTL, _uvBR;
                    _uvTL = _texCoordTL / spriteFont.Texture.Size;
                    _uvBR = _texCoordBR / spriteFont.Texture.Size; 
                    SpriteBatchItem spriteBatchItem;
                    spriteBatchItem = new RectangleItem(vector.X, vector.Y, (float)ptr2->BoundsInTexture.Width, (float)ptr2->BoundsInTexture.Height, color, _uvTL, _uvBR, 0.0f, spriteFont.Texture, sortKey, specificShader ?? this._effect);
                    spriteBatchItem.SamplerOverride = samplerState;

                    this._batcher.Insert(spriteBatchItem);
                    zero += vec2.UnitX * (ptr2->Width + ptr2->RightSideBearing);
                }
            }

            this.FlushIfNeeded();
        }
        public void DrawString(FontWrapper spriteFont, string text, vec2 position, Color color, float rotation, vec2 origin, float scale, SpriteEffects effects, float layerDepth, IShader? specificShader = null)
            => DrawString(spriteFont, text, position, color, rotation, origin, scale, effects, layerDepth, specificShader, null);

        public void DrawString(FontWrapper spriteFont, string text, vec2 position, Color color, float rotation, vec2 origin, float scale, SpriteEffects effects, float layerDepth, IShader? specificShader, SamplerState? samplerState)
        {
            vec2 scale2 = new(scale, scale);
            this.DrawString(spriteFont, text, position, color, rotation, origin, scale2, effects, layerDepth, specificShader, samplerState);
        }

        public void DrawString(FontWrapper font, string text, vec2 position, Color color, float rotation, vec2 origin, vec2 scale, SpriteEffects effects, float layerDepth, IShader? specificShader = null)
            => DrawString(font, text, position, color, rotation, origin, scale, effects, layerDepth, specificShader, null);

        public unsafe void DrawString(FontWrapper font, string text, vec2 position, Color color, float rotation, vec2 origin, vec2 scale, SpriteEffects effects, float layerDepth, IShader? specificShader, SamplerState? samplerState)
        {
            SpriteFont spriteFont = font.Font;
            this.CheckValid(spriteFont, text);
            float sortKey = this.TextureSortKey(layerDepth);
            vec2 zero = vec2.Zero;
            bool flag = (effects & SpriteEffects.FlipVertically) == SpriteEffects.FlipVertically;
            bool flag2 = (effects & SpriteEffects.FlipHorizontally) == SpriteEffects.FlipHorizontally;
            if (flag || flag2)
            {
                vec2 size = spriteFont.MeasureString(text);
                if (flag2)
                {
                    origin *= -vec2.UnitX;
                    zero = new(0f - size.X, zero.Y);
                    scale *= -vec2.UnitX;
                }

                if (flag)
                {
                    origin *= -vec2.UnitY;
                    zero = new(zero.X, (float)spriteFont.LineSpacing - size.Y);
                    scale *= -vec2.UnitY;
                }
            }

            Matrix matrix = Matrix.Identity;
            float num = 0f;
            float num2 = 0f;
            if (rotation == 0f)
            {
                matrix.M11 = flag2 ? (0f - scale.X) : scale.X;
                matrix.M22 = flag ? (0f - scale.Y) : scale.Y;
                matrix.M41 = ((zero.X - origin.X) * matrix.M11) + position.X;
                matrix.M42 = (zero.Y - origin.Y) * matrix.M22 + position.Y;
            }
            else
            {
                num = MathF.Cos(rotation);
                num2 = MathF.Sin(rotation);
                matrix.M11 = (flag2 ? -scale.X : scale.X) * num;
                matrix.M12 = (flag2 ? -scale.X : scale.X) * num2;
                matrix.M21 = (flag ? -scale.Y : scale.Y) * (0f - num2);
                matrix.M22 = (flag ? -scale.Y : scale.Y) * num;
                matrix.M41 = ((zero.X - origin.X) * matrix.M11) + ((zero.Y - origin.Y) * matrix.M21) + position.X;
                matrix.M42 = ((zero.X - origin.X) * matrix.M12) + ((zero.Y - origin.Y) * matrix.M22) + position.Y;
            }

            vec2 zero2 = vec2.Zero;
            bool flag3 = true;
            fixed (SpriteFont.Glyph* ptr = spriteFont.Glyphs)
            {
                foreach (char c in text)
                {
                    switch (c)
                    {
                        case '\n':
                            zero2 = new(0, zero2.Y + spriteFont.LineSpacing);
                            flag3 = true;
                            continue;
                        case '\r':
                            continue;
                    }

                    SpriteFont.Glyph* ptr2 = ptr + font.GetGlyphIndexOrDefault(c);
                    if (flag3)
                    {
                        zero2 = new(Math.Max(ptr2->LeftSideBearing, 0f), zero2.Y);
                        flag3 = false;
                    }
                    else
                    {
                        zero2 += vec2.UnitX * (spriteFont.Spacing + ptr2->LeftSideBearing);
                    }

                    vec2 position2 = zero2;
                    if (flag2)
                    {
                        position2 += vec2.UnitX * ptr2->BoundsInTexture.Width;
                    }

                    position2 += vec2.UnitX * ptr2->Cropping.X;
                    if (flag)
                    {
                        position2 += vec2.UnitY * (ptr2->BoundsInTexture.Height - spriteFont.LineSpacing);
                    }
                    // My adjust of position X:
                    position2 += vec2.UnitX * ((ptr2->Cropping.Width - ptr2->BoundsInTexture.Width) / 2f);

                    position2 += vec2.UnitY * ptr2->Cropping.Y;
                    position2 = position2 * matrix;

                    vec2 _texCoordTL, _texCoordBR;
                    _texCoordTL = new(ptr2->BoundsInTexture.X, ptr2->BoundsInTexture.Y);
                    _texCoordBR = new(
                        ptr2->BoundsInTexture.X + ptr2->BoundsInTexture.Width, 
                        ptr2->BoundsInTexture.Y + ptr2->BoundsInTexture.Height
                    );
                    vec2 _uvTL, _uvBR; 
                    _uvTL = _texCoordTL / spriteFont.Texture.Size; 
                    _uvBR = _texCoordBR / spriteFont.Texture.Size;
                    SpriteBatchItem spriteBatchItem;
                    if (rotation == 0f)
                    {
                        spriteBatchItem = new RectangleItem(position2.X, position2.Y, (float)ptr2->BoundsInTexture.Width * scale.X, (float)ptr2->BoundsInTexture.Height * scale.Y, color, _uvTL, _uvBR, layerDepth, spriteFont.Texture, sortKey, specificShader ?? this._effect);
                    }
                    else
                    {
                        spriteBatchItem = new RectangleItem(position2.X, position2.Y, 0f, 0f, (float)ptr2->BoundsInTexture.Width * scale.X, (float)ptr2->BoundsInTexture.Height * scale.Y, num2, num, color, _uvTL, _uvBR, layerDepth, spriteFont.Texture, sortKey, specificShader ?? this._effect);
                    }
                    spriteBatchItem.SamplerOverride = samplerState;
                    this._batcher.Insert(spriteBatchItem);
                    zero2 += vec2.UnitX * (ptr2->Width + ptr2->RightSideBearing);
                }
            }

            this.FlushIfNeeded();
        }

        internal void FlushIfNeeded()
        {
            if (this._sortMode == SpriteSortMode.Immediate)
            {
                this._batcher.DrawBatch(this._sortMode);
            }
        }
    }
}
