using AuraEngine.Framework;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using OpenTK.Graphics.OpenGL;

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
                new VertexPositionColorTexture(new(p1, depth), cl1, new(0, 0)),
                new VertexPositionColorTexture(new(p2, depth), cl2, new(0, 1)),
                new VertexPositionColorTexture(new(p4, depth), cl2, new(1, 1)),
                new VertexPositionColorTexture(new(p3, depth), cl1, new(1, 0))
                );
        }
        public static void DrawLine(vec2 P1, vec2 P2, float width, col cl, float depth, Texture2D texture)
        {
            vec2 Centre = (P1 + P2) / 2;
            float angle = Direction(P1, P2);
            float dist = GetDistance(P1, P2) + 2;
            DrawLine(Centre, angle, dist, width, cl, depth, texture);
        }
        public static vec2 GetSize(this GameWindow window)
        {
            return window.ClientBounds.Size.ToVector2();
        } 
        extension(Texture2D tex)
        {
            public vec2 Size
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get => tex.Bounds.Size.ToVector2();
            }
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
                new VertexPositionColorTexture(new(p1, depth), cl, new(0, 0)),
                new VertexPositionColorTexture(new(p2, depth), cl, new(0, 1)),
                new VertexPositionColorTexture(new(p4, depth), cl, new(1, 1)),
                new VertexPositionColorTexture(new(p3, depth), cl, new(1, 0))
                );
        }
        private static int GetGlTextureId(Texture2D tex)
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
            if (f == null)
                throw new InvalidOperationException("Cannot find glMipmap field. Monogame version may be different.");
            object? v = f.GetValue(tex);
            return v == null ? -1 : Convert.ToInt32(v);
        }
        public static void GenerateMipmaps(this RenderTarget2D renderTarget)
        { 
            if (renderTarget == null) throw new ArgumentNullException(nameof(renderTarget));
            int mipLevels = renderTarget.LevelCount;
            if (mipLevels <= 1) return;

            RenderTarget2D? old = _current;
            UseRenderTarget(null);

            int texId = GetGlTextureId(renderTarget);

            GL.BindTexture(TextureTarget.Texture2D, texId);
            GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
            GL.BindTexture(TextureTarget.Texture2D, 0);

            if (old != null) UseRenderTarget(old);
        }
    }
} 

