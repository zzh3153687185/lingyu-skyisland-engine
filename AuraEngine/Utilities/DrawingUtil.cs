using AuraEngine.Framework;
using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace AuraEngine.Utilities
{
    public static class DrawingUtil
    {
        private static RenderTarget2D? _current = null;

        /// <summary>
        /// Applies the specified render target as the current render target for drawing operations.
        /// If target is null, objects will directly draw to window.
        /// </summary>
        /// <param name="target"></param>
        public static void UseRenderTarget(this RenderTarget2D? target)
        {
            if (target == _current) return;
            _current = target;
            GameStates.Global.Device.SetRenderTarget(target);
        }

        public static void Clear(col color)
        {
            GameStates.Global.Device.Clear(color);
        }

        public static void DrawLine(vec2 P1, vec2 P2, float width, col cl1, col cl2, float depth, Texture2D texture)
        {
            vec2 Centre = (P1 + P2) / 2;
            float Angle = Direction(P2, P1);
            float dist = GetDistance(P1, P2) + 2;
            DrawLine(Centre, Angle, dist, width, cl1, cl2, depth, texture);
        }
        public static void DrawLine(vec2 Centre, float angleDeg, float length, float width, col cl1, col cl2, float depth, Texture2D texture)
        {
            vec2 v1 = Polar(angleDeg, length / 2f);
            vec2 v2 = -v1;
            v1 += Centre; v2 += Centre;
            vec2 del = Polar(angleDeg + 90, width / 2f);
            vec2 p1 = v1 + del, p2 = v2 + del;
            vec2 p3 = v1 - del, p4 = v2 - del;
            GameStates.Global.SpriteBatch.DrawVertex(texture, depth,
                new Vp3ct(new(p1, depth), cl1, new(0, 0)),
                new Vp3ct(new(p2, depth), cl2, new(0, 1)),
                new Vp3ct(new(p4, depth), cl2, new(1, 1)),
                new Vp3ct(new(p3, depth), cl1, new(1, 0))
                );
        }
        public static void DrawLine(vec2 P1, vec2 P2, float width, col cl, float depth, Texture2D texture, float distAdjust = 2.0f)
        {
            vec2 Centre = (P1 + P2) / 2;
            float angle = Direction(P1, P2);
            float dist = GetDistance(P1, P2) + distAdjust;
            DrawLine(Centre, angle, dist, width, cl, depth, texture);
        }
        extension(GameWindow window)
        {
            public vec2 Size => window.ClientBounds.Size.ToVector2();
        } 
        public static void DrawLine(vec2 Centre, float angleDeg, float length, float width, col cl, float depth, Texture2D texture)
        {
            vec2 v1 = Polar(angleDeg, length / 2f);
            vec2 v2 = -v1;
            v1 += Centre; v2 += Centre;
            vec2 del = Polar(angleDeg + 90, width / 2f);
            vec2 p1 = v1 + del, p2 = v2 + del;
            vec2 p3 = v1 - del, p4 = v2 - del;
            GameStates.Global.SpriteBatch.DrawVertex(texture, depth,
                new Vp3ct(new(p1, depth), cl, new(0, 0)),
                new Vp3ct(new(p2, depth), cl, new(0, 1)),
                new Vp3ct(new(p4, depth), cl, new(1, 1)),
                new Vp3ct(new(p3, depth), cl, new(1, 0))
                );
        }

        private static MatrixTransformShader? _fullscreenEffect;
        
        internal static void ClearAndFillWith(RenderTarget2D back)
        {
            int width = back.Width, height = back.Height;
            if (_current is null)
                throw new InvalidOperationException("You cannot clear screen with a texture");
            if (_current.Width != width || _current.Height != height)
                throw new ArgumentException(nameof(back), "The source target used for clear buffer must be in same size with dst target");

            var device = GameStates.Global.Device;
            _fullscreenEffect ??= MatrixTransformShader.NewVP2T();
            device.Clear(col.Transparent);

            Vp2t[] vertices =
            [
                new Vp2t(new(-1, 1), new Vector2(0, 0)),
                new Vp2t(new(1, 1), new Vector2(1, 0)),
                new Vp2t(new(-1, -1), new Vector2(0, 1)),
                new Vp2t(new(1, -1), new Vector2(1, 1))
            ];

            device.SamplerStates[0] = SamplerState.PointClamp;
            _fullscreenEffect.Projection = Matrix.CreateOrthographicOffCenter(-1, 1, -1, 1, 0, 1);

            _fullscreenEffect.ApplyParameters();
            _fullscreenEffect.ApplyEffect();
            device.Textures[0] = back;
            device.DrawUserPrimitives(PrimitiveType.TriangleStrip, vertices, 0, 2);
        }
        internal static void ClearAndFillWith(IShader shader)
        { 
            if (_current is null)
                throw new InvalidOperationException("You cannot clear screen with a shader");

            var device = GameStates.Global.Device;
            _fullscreenEffect ??= MatrixTransformShader.NewVP2T();
            device.Clear(col.Transparent);

            Vp2t[] vertices =
            [
                new Vp2t(new(-1, 1), new Vector2(0, 0)),
                new Vp2t(new(1, 1), new Vector2(1, 0)),
                new Vp2t(new(-1, -1), new Vector2(0, 1)),
                new Vp2t(new(1, -1), new Vector2(1, 1))
            ];

            device.SamplerStates[0] = SamplerState.PointClamp;
            _fullscreenEffect.Projection = Matrix.CreateOrthographicOffCenter(-1, 1, -1, 1, 0, 1); 
            _fullscreenEffect.ApplyParameters();
            _fullscreenEffect.ApplyEffect();
            shader["iResolution"]?.SetValue(_current.Size);
            shader.ApplyParameters();
            shader.ApplyEffect();
            device.Textures[0] = Textures.PixUnit;
            device.DrawUserPrimitives(PrimitiveType.TriangleStrip, vertices, 0, 2);
        }

        extension(EffectParameter parameter)
        {
            public void SetValue(vec2 v)
            {
                parameter.SetValue(new Vector2(v.X, v.Y));
            } 
            public void SetValue(vec3 v)
            {
                parameter.SetValue(new Vector3(v.X, v.Y, v.Z));
            }
            public void SetValue(vec4 v)
            {
                parameter.SetValue(new Vector4(v.X, v.Y, v.Z, v.W));
            }
        }

        extension(RenderTarget2D tar)
        {
            public int GLFrameBufferID
            {
                get
                {
                    // fuck monogame 
                    throw new NotImplementedException();
                }
            }
        }
        extension(Texture2D tex)
        { 
            public vec2 Size
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get => tex.Bounds.Size.ToVector2();
            }
            public vec2i SizeI
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get => tex.Bounds.Size;
            }
            public void Dump()
            {
                string folder = "Dump";
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, tex.Name.ReplaceIfEmpty("texture") + DateTime.Now.ToString("yyyy_M_d_H_m_s") + ".png");
                FileStream fs = new(path, FileMode.OpenOrCreate);
                tex.SaveAsPng(fs, tex.Width, tex.Height);
                fs.Close();
            }
        }
        extension(Texture tex)
        {
            public int GLTextureID
            {
                get
                {
                    // fuck monogame
                    var t = tex.GetType();
                    FieldInfo? f = null;
                    while (t != null)
                    {
                        f = t.GetField("glTexture", BindingFlags.NonPublic | BindingFlags.Instance);
                        if (f != null) break;
                        t = t.BaseType;
                    }
                    if (f is null)
                        throw new InvalidOperationException("Cannot find glMipmap field. Monogame version may be different.");
                    object? v = f.GetValue(tex);
                    return v is null ? -1 : Convert.ToInt32(v);
                }
            }
        }
    }
}

